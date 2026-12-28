using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CST.Avalonia.ViewModels;
using Serilog;

namespace CST.Avalonia.Services.LocalApi;

/// <summary>What opening a PDF pane came to. <paramref name="LoadFinished"/> is false while the PDF is still
/// loading; once it is true, a null <paramref name="PdfPage"/> means the load failed.</summary>
public sealed record SourcePresentResult(bool Presented, string? Error = null, bool LoadFinished = false,
    int? PdfPage = null, int? PageCount = null, bool PrintPageMissing = false, string? WindowId = null,
    string? Note = null, bool BadRequest = false, bool Overtaken = false);

/// <summary>Opens a source PDF pane: the one UI step of <see cref="SourceService"/>, kept behind an interface so
/// the service's rules are testable without a window. (#1188)</summary>
public interface ISourcePresenter
{
    /// <param name="sharePointPath">A PDF named by its path, for which the book and source are not used.</param>
    /// <param name="windowId">A PDF tab to load this into instead of a new one (#1190).</param>
    /// <param name="volume">The printed page's volume, which picks the PDF of a book with one per volume (#546).</param>
    /// <param name="division">The id of the book div the page is in, which picks the mapping of a text whose page
    /// numbers start over inside one volume (#1205).</param>
    /// <param name="zoom">A percentage; null keeps the tab's zoom, or the viewer's own in a new tab (#1261).</param>
    /// <param name="left">The horizontal position, as in the windows listing; null centres the page (#1261).</param>
    Task<SourcePresentResult> OpenAsync(string bookFileName, Sources.SourceType sourceType, int? volume,
        string? division, int printPage, int? pdfPage, string? sharePointPath, string? windowId, double? zoom,
        double? left, CancellationToken ct);

    /// <summary>Every open book and PDF tab, or null when there is no reader window.</summary>
    Task<IReadOnlyList<WindowInfo>?> ListWindowsAsync(CancellationToken ct);
}

/// <summary>
/// Opens the pane through the same <see cref="CstDockFactory.OpenPdf(string, Sources.SourceType, int, int?, string?, int?, string?, double?, double?)"/>
/// that View Source uses, then waits a short while for the PDF to load so the page can be reported. A PDF that is
/// not cached yet can take minutes to download; the pane still opens at the page once it arrives.
/// </summary>
internal sealed class SourcePresenter : ISourcePresenter
{
    private static readonly TimeSpan LoadWait = TimeSpan.FromSeconds(5);
    private readonly ILogger _logger = Log.ForContext<SourcePresenter>();

    public async Task<SourcePresentResult> OpenAsync(string bookFileName, Sources.SourceType sourceType,
        int? volume, string? division, int printPage, int? pdfPage, string? sharePointPath, string? windowId,
        double? zoom, double? left, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        const string NoWindow = "CST Reader is not presentable (no reader window is available).";
        var (pane, load, generation, error, badRequest, note) = await Dispatcher.UIThread
            .InvokeAsync<(PdfDisplayViewModel?, Task<int?>?, int, string?, bool, string?)>(() =>
        {
            if ((App.MainWindow?.DataContext as LayoutViewModel)?.Factory is not CstDockFactory factory)
                return (null, null, 0, NoWindow, false, null);
            string? note = null;
            if (!string.IsNullOrWhiteSpace(windowId))
            {
                if (factory.FindBookTab(windowId) != null)
                    return (null, null, 0, $"Window '{windowId}' is a book tab; move it with navigate.", true, null);
                if (factory.FindPdfTab(windowId) is { } tab)
                {
                    // The tab's own browser loads the new URL: nothing is re-parented. (#1190)
                    factory.ShowTab(tab);
                    var retargeted = tab.Retarget(bookFileName, sourceType, printPage, pdfPage, sharePointPath, volume, division, zoom, left);
                    return (tab, retargeted, tab.LoadGeneration, null, false, null);
                }
                note = $"Window '{windowId}' is no longer open, so a new tab was opened.";
            }
            var opened = factory.OpenPdf(bookFileName, sourceType, printPage, pdfPage, sharePointPath, volume, division, zoom, left);
            return opened == null
                ? (null, null, 0, NoWindow, false, null)
                : (opened, opened.Loaded, opened.LoadGeneration, null, false, note);
        });
        if (pane == null || load == null)
        {
            _logger.Warning("open_source: {Error}", error);
            return new SourcePresentResult(false, error, BadRequest: badRequest);
        }

        var finished = await Task.WhenAny(load, Task.Delay(LoadWait, ct));
        if (finished != load)
            return new SourcePresentResult(true, WindowId: pane.Id, Note: note);
        // A null page from a load that a later request to the same tab replaced is not a failure. Read on the UI
        // thread, where the generation changes.
        if (load.Result == null
            && await Dispatcher.UIThread.InvokeAsync(() => pane.LoadGeneration != generation))
            return new SourcePresentResult(true, LoadFinished: true, WindowId: pane.Id, Note: note, Overtaken: true);
        return new SourcePresentResult(true, LoadFinished: true, PdfPage: load.Result, PageCount: pane.PageCount,
            PrintPageMissing: pane.PrintPageMissingFromScan, WindowId: pane.Id, Note: note);
    }

    public async Task<IReadOnlyList<WindowInfo>?> ListWindowsAsync(CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        // Async for the PDF tabs' zoom and position, which the browser may answer from another thread. (#1261)
        return await Dispatcher.UIThread.InvokeAsync<IReadOnlyList<WindowInfo>?>(async () =>
        {
            if ((App.MainWindow?.DataContext as LayoutViewModel)?.Factory is not CstDockFactory factory)
                return null;
            var list = new System.Collections.Generic.List<WindowInfo>();
            var tabs = factory.OpenTabs();
            // One browser lists the viewers of every PDF tab.
            var host = tabs.Select(t => (t.Tab as PdfDisplayViewModel)?.Browser?.Invoke().Host).FirstOrDefault(h => h != null);
            var viewers = await PdfViewerPosition.ReadAllAsync(host, Log.ForContext<SourcePresenter>());
            foreach (var (tab, front, floating) in tabs)
            {
                if (tab is BookDisplayViewModel book)
                    list.Add(new WindowInfo(book.Id, "book", book.Title ?? book.Book.FileName, front, floating,
                        BookId: book.Book.FileName, Zoom: book.ZoomPercent));
                else if (tab is PdfDisplayViewModel pdf)
                {
                    var page = pdf.ShownPdfPage;
                    var at = PdfViewerPosition.For(pdf.Browser?.Invoke().Address, viewers);
                    var zoom = await pdf.ReadZoomAsync();
                    // Until the viewer applies the zoom it was given, its position means nothing yet.
                    if (at is { } a && !(Math.Abs(a.Percent - (zoom ?? a.Percent)) < 0.5)) at = null;
                    list.Add(new WindowInfo(pdf.Id, "pdf", pdf.Title ?? "", front, floating,
                        BookId: string.IsNullOrEmpty(pdf.BookFilename) ? null : pdf.BookFilename,
                        Pdf: pdf.SharePointPath, PdfPage: page, Zoom: zoom, Left: at?.Left, VisiblePage: at?.Page));
                }
            }
            return list;
        });
    }
}
