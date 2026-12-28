using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using CST.Avalonia.Services;
using Xunit;

namespace CST.Avalonia.Tests.Services.LocalApiSource;

/// <summary>#1261: which PDF viewer's position is read, when the browser lists those of every tab.</summary>
public class PdfViewerPositionTests
{
    private readonly List<string> _detached = new();
    private const string Hangs = "hangs", Throws = "throws";

    // One viewer per answer, in order; an answer is what the script in that viewer gave, or null for an error.
    private PdfViewerPosition.Send Browser(params string?[] answers) => (method, parameters, session) => method switch
    {
        "Target.getTargets" => Task.FromResult<JsonNode?>(new JsonObject
        {
            ["targetInfos"] = new JsonArray(answers.Select((_, i) => (JsonNode)new JsonObject { ["targetId"] = $"t{i}" }).ToArray())
        }),
        "Target.attachToTarget" => Task.FromResult<JsonNode?>(new JsonObject { ["sessionId"] = (string?)parameters["targetId"] }),
        "Runtime.evaluate" => answers[int.Parse(session![1..])] switch
        {
            null => Task.FromResult<JsonNode?>(null),
            Hangs => new TaskCompletionSource<JsonNode?>().Task,
            Throws => Task.FromException<JsonNode?>(new System.InvalidOperationException()),
            var a => Task.FromResult(JsonNode.Parse($"{{\"result\":{{\"value\":{a}}}}}"))
        },
        "Target.detachFromTarget" => Detach((string)parameters["sessionId"]!),
        _ => Task.FromResult<JsonNode?>(null)
    };

    private Task<JsonNode?> Detach(string session)
    {
        lock (_detached) _detached.Add(session);
        return Task.FromResult<JsonNode?>(new JsonObject());
    }

    private static string At(string url, string left = "28.04") =>
        $"{{\"url\":\"{url}\",\"page\":7,\"percent\":150,\"left\":{left}}}";

    [Fact]
    public async Task Each_viewer_that_answers_is_read_and_a_tab_finds_its_own()
    {
        var all = await PdfViewerPosition.ReadAllAsync(Browser(At("file:///b.pdf", "1"), null, At("file:///a.pdf")));
        Assert.Equal(2, all.Count);
        Assert.Equal(new PdfViewerPosition.Reading("file:///a.pdf", 7, 28, 150), PdfViewerPosition.For("file:///a.pdf", all));
        Assert.Null(PdfViewerPosition.For("file:///c.pdf", all));
        Assert.Null(PdfViewerPosition.For(null, all));
    }

    [Fact]
    public async Task Viewers_that_hang_or_fail_cost_the_others_nothing_and_all_are_let_go()
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var all = await PdfViewerPosition.ReadAllAsync(Browser(Hangs, At("file:///a.pdf"), Throws, Hangs, Hangs));
        Assert.NotNull(PdfViewerPosition.For("file:///a.pdf", all));
        Assert.True(clock.Elapsed < 2.5 * PdfViewerPosition.ViewerTimeout, clock.Elapsed.ToString());   // not one after another
        Assert.Equal(new[] { "t0", "t1", "t2", "t3", "t4" }, _detached.Order());
    }

    [Fact]
    public async Task Two_tabs_with_the_same_address_give_null()
    {
        var all = await PdfViewerPosition.ReadAllAsync(Browser(At("file:///a.pdf"), At("file:///a.pdf", "5")));
        Assert.Null(PdfViewerPosition.For("file:///a.pdf", all));
    }
}
