using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Serilog;
using Xilium.CefGlue;

namespace CST.Avalonia.Services;

/// <summary>
/// Reads which page each open PDF shows, how far it is scrolled sideways, and its zoom. CEF itself gives only the zoom.
/// (#1261)
///
/// <para>
/// Chromium shows a PDF in a viewer page of its own that ExecuteScript cannot reach (#518). The browser's DevTools
/// protocol can: it lists the viewers as "webview" targets and runs a script in one. Any browser lists the viewers of
/// every PDF tab, so one read serves them all; a tab finds its own by the address it was given.
/// </para>
/// <para>The script uses the viewer's own objects, which a CEF upgrade may rename. A viewer that fails, or is still
/// loading, is left out.</para>
/// </summary>
internal static class PdfViewerPosition
{
    /// <summary><paramref name="Left"/> is in the units of the address's "zoom=percent,left,top": pixels of the page at
    /// 100%. <paramref name="Percent"/> is the zoom, and <paramref name="Page"/> the page showing most.</summary>
    internal readonly record struct Reading(string Url, int Page, double Left, double Percent);

    private static readonly TimeSpan ListTimeout = TimeSpan.FromSeconds(1);
    internal static readonly TimeSpan ViewerTimeout = TimeSpan.FromMilliseconds(700);

    private const string Script =
        "(()=>{const v=document.querySelector('pdf-viewer'),p=v.viewport,z=p.getZoom(),g=p.getMostVisiblePage();" +
        "return {url:v.browserApi.getStreamInfo().originalUrl,page:g+1,percent:z*100," +
        "left:p.position.x/z-p.pageDimensions_[g].x}})()";

    /// <summary>Every PDF viewer that answered, asked through any one browser.</summary>
    public static async Task<IReadOnlyList<Reading>> ReadAllAsync(CefBrowserHost? host, ILogger logger)
    {
        if (host == null) return [];
        try
        {
            var observer = new Observer(host);
            using var registration = host.AddDevToolsMessageObserver(observer);
            return await ReadAllAsync(observer.SendAsync);
        }
        catch (Exception ex)
        {
            logger.Warning("Could not read the PDF viewers' positions | {Details}", ex.Message);
            return [];
        }
    }

    /// <summary>The reading for the tab with <paramref name="address"/>, or null when there is none, or two tabs have the
    /// same address and there is no telling which is which.</summary>
    public static Reading? For(string? address, IEnumerable<Reading> readings)
    {
        var mine = readings.Where(r => r.Url == address).Take(2).ToList();
        return mine.Count == 1 ? mine[0] : null;
    }

    /// <summary>Sends a method, its parameters and a session (null for the page itself), and gives the result.</summary>
    internal delegate Task<JsonNode?> Send(string method, JsonObject parameters, string? session);

    internal static async Task<IReadOnlyList<Reading>> ReadAllAsync(Send send)
    {
        var targets = await send("Target.getTargets",
            new JsonObject { ["filter"] = new JsonArray(new JsonObject { ["type"] = "webview" }) }, null).WaitAsync(ListTimeout);
        var ids = targets?["targetInfos"]?.AsArray().Select(t => (string?)t?["targetId"]).OfType<string>().ToList() ?? [];
        // Side by side, each with its own time limit: one that hangs costs neither the others' answers nor more time.
        var readings = await Task.WhenAll(ids.Select(id => ReadOneAsync(send, id)));
        return readings.OfType<Reading>().ToList();
    }

    private static async Task<Reading?> ReadOneAsync(Send send, string targetId)
    {
        string? session = null;
        try
        {
            var attached = await send("Target.attachToTarget",
                new JsonObject { ["targetId"] = targetId, ["flatten"] = true }, null).WaitAsync(ViewerTimeout);
            session = (string?)attached?["sessionId"];
            if (session == null) return null;
            var answer = await send("Runtime.evaluate",
                new JsonObject { ["expression"] = Script, ["returnByValue"] = true }, session).WaitAsync(ViewerTimeout);
            // No value while a viewer is still loading, or if it is not a PDF viewer.
            var value = answer?["result"]?["value"];
            return (string?)value?["url"] is { } url && (int?)value["page"] is { } page
                   && (double?)value["left"] is { } left && (double?)value["percent"] is { } percent
                ? new Reading(url, page, Math.Round(left, 1), Math.Round(percent, 2)) : null;
        }
        catch (Exception)
        {
            return null;
        }
        finally
        {
            // Not waited for: the browser answers this one itself, but a viewer that hangs must not hold the caller.
            if (session != null)
                _ = send("Target.detachFromTarget", new JsonObject { ["sessionId"] = session }, null)
                    .ContinueWith(t => t.Exception, TaskScheduler.Default);
        }
    }

    private sealed class Observer(CefBrowserHost host) : CefDevToolsMessageObserver
    {
        // Observers of one browser hear each other's answers, so ids are never reused.
        private static int _lastId;
        private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonNode?>> _waiting = new();

        public Task<JsonNode?> SendAsync(string method, JsonObject parameters, string? session)
        {
            int id = Interlocked.Increment(ref _lastId);
            var message = new JsonObject { ["id"] = id, ["method"] = method, ["params"] = parameters };
            if (session != null) message["sessionId"] = session;
            var answer = _waiting[id] = new(TaskCreationOptions.RunContinuationsAsynchronously);

            // From CEF's own UI thread, which is Avalonia's only on macOS: elsewhere CEF sends the message but says it
            // did not, so a real failure could not be told.
            var send = new SendTask(host, Encoding.UTF8.GetBytes(message.ToJsonString()),
                () => answer.TrySetException(new InvalidOperationException($"{method} was not sent")));
            if (CefRuntime.CurrentlyOn(CefThreadId.UI)) send.Run();
            else if (!CefRuntime.PostTask(CefThreadId.UI, send)) send.Failed();
            return answer.Task;
        }

        private sealed class SendTask(CefBrowserHost host, byte[] message, Action failed) : CefTask
        {
            public void Failed() => failed();

            public void Run()
            {
                var pinned = GCHandle.Alloc(message, GCHandleType.Pinned);
                try
                {
                    if (!host.SendDevToolsMessage(pinned.AddrOfPinnedObject(), message.Length)) failed();
                }
                catch (Exception) { failed(); }
                finally { pinned.Free(); }
            }

            protected override void Execute() => Run();
        }

        protected override bool OnDevToolsMessage(CefBrowser browser, IntPtr message, int messageSize)
        {
            try
            {
                var node = JsonNode.Parse(Marshal.PtrToStringUTF8(message, messageSize));
                if ((int?)node?["id"] is { } id && _waiting.TryRemove(id, out var answer))
                    answer.TrySetResult(node["result"]);   // null for an error
            }
            catch (JsonException) { }
            return false;
        }

        protected override void OnDevToolsMethodResult(CefBrowser browser, int messageId, bool success, IntPtr result, int resultSize) { }
        protected override void OnDevToolsEvent(CefBrowser browser, string method, IntPtr parameters, int parametersSize) { }
        protected override void OnDevToolsAgentAttached(CefBrowser browser) { }
        protected override void OnDevToolsAgentDetached(CefBrowser browser) { }
    }
}
