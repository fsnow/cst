using System;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CST.Avalonia.ViewModels;
using Serilog;

namespace CST.Avalonia.Services.LocalApi;

/// <summary>What opening a PDF pane came to. <paramref name="LoadFinished"/> is false while the PDF is still
/// loading; once it is true, a null <paramref name="PdfPage"/> means the load failed.</summary>
public sealed record SourcePresentResult(bool Presented, string? Error = null, bool LoadFinished = false,
    int? PdfPage = null, int? PageCount = null, bool PrintPageMissing = false);

/// <summary>Opens a source PDF pane: the one UI step of <see cref="SourceService"/>, kept behind an interface so
/// the service's rules are testable without a window. (#1188)</summary>
public interface ISourcePresenter
{
    /// <param name="sharePointPath">A PDF named by its path, for which the book and source are not used.</param>
    Task<SourcePresentResult> OpenAsync(string bookFileName, Sources.SourceType sourceType, int printPage,
        int? pdfPage, string? sharePointPath, CancellationToken ct);
}

/// <summary>
/// Opens the pane through the same <see cref="CstDockFactory.OpenPdf(string, Sources.SourceType, int, int?)"/>
/// that View Source uses, then waits a short while for the PDF to load so the page can be reported. A PDF that is
/// not cached yet can take minutes to download; the pane still opens at the page once it arrives.
/// </summary>
internal sealed class SourcePresenter : ISourcePresenter
{
    private static readonly TimeSpan LoadWait = TimeSpan.FromSeconds(5);
    private readonly ILogger _logger = Log.ForContext<SourcePresenter>();

    public async Task<SourcePresentResult> OpenAsync(string bookFileName, Sources.SourceType sourceType,
        int printPage, int? pdfPage, string? sharePointPath, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var pane = await Dispatcher.UIThread.InvokeAsync(() =>
        {
            if ((App.MainWindow?.DataContext as LayoutViewModel)?.Factory is not CstDockFactory factory)
                return null;
            return factory.OpenPdf(bookFileName, sourceType, printPage, pdfPage, sharePointPath);
        });
        if (pane == null)
        {
            _logger.Warning("open_source: no reader window could take the PDF for {Book}", bookFileName);
            return new SourcePresentResult(false, "CST Reader is not presentable (no reader window is available).");
        }

        var finished = await Task.WhenAny(pane.Loaded, Task.Delay(LoadWait, ct));
        if (finished != pane.Loaded)
            return new SourcePresentResult(true);
        return new SourcePresentResult(true, LoadFinished: true, PdfPage: pane.Loaded.Result, PageCount: pane.PageCount,
            PrintPageMissing: pane.PrintPageMissingFromScan);
    }
}
