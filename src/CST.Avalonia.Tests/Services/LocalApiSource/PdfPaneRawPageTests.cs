using System;
using System.IO;
using System.Threading.Tasks;
using CST.Avalonia.Services;
using CST.Avalonia.ViewModels;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Writer;
using Xunit;

namespace CST.Avalonia.Tests.Services.LocalApiSource;

/// <summary>
/// The PDF pane opened by <c>open_source</c> (#1188): a PDF page given as is skips the print-page mapping, and
/// <see cref="PdfDisplayViewModel.Loaded"/> reports the page shown, which is what the API answers with.
/// </summary>
public class PdfPaneRawPageTests : IDisposable
{
    private readonly string _pdf = Path.Combine(Path.GetTempPath(), $"cst-pane-{Guid.NewGuid():N}.pdf");

    public PdfPaneRawPageTests()
    {
        ReactiveUiTestInit.Ensure();
        var builder = new PdfDocumentBuilder();
        for (int i = 0; i < 3; i++) builder.AddPage(PageSize.A4);
        File.WriteAllBytes(_pdf, builder.Build());
    }

    public void Dispose() => File.Delete(_pdf);

    private sealed class LocalPdf(string path) : ISharePointService
    {
        public Task<string?> DownloadPdfAsync(string sharePointPath) => Task.FromResult<string?>(path);
        public Task<PdfFile?> GetPdfAsync(string sharePointPath) => Task.FromResult<PdfFile?>(new PdfFile(path, null));
        public string GetLocalPdfPath(string sharePointPath) => path;
        public bool PdfExistsLocally(string sharePointPath) => true;
        public Task<(bool Success, string Message)> TestConnectionAsync() => Task.FromResult((true, ""));
        public Task<string[]> ListFilesAsync(string folderPath) => Task.FromResult(Array.Empty<string>());
    }

    [Fact]
    public async Task A_raw_PDF_page_is_shown_as_given_and_the_pages_are_counted()
    {
        var pane = new PdfDisplayViewModel("s0101m.mul.xml", Sources.SourceType.Burmese1957, printPage: 200,
            new LocalPdf(_pdf), pdfPage: 2);
        Assert.Equal(2, await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(3, pane.PageCount);
    }

    [Fact]
    public async Task A_print_page_goes_through_the_mapping_as_View_Source_does()
    {
        var expected = Sources.Inst.GetSource("s0101m.mul.xml", Sources.SourceType.Burmese1957)!.PdfPageFor(1);
        var pane = new PdfDisplayViewModel("s0101m.mul.xml", Sources.SourceType.Burmese1957, printPage: 1,
            new LocalPdf(_pdf));
        Assert.Equal(expected, await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Null(pane.PageCount);
    }

    [Fact]
    public async Task A_missing_page_is_judged_by_the_mapping_for_the_version_on_disk()
    {
        // The fake reports no hash, so the pane uses the latest mapping, as it does for an unlisted version.
        foreach (var book in Books.Inst)
            foreach (var type in Sources.Inst.GetAvailableSources(book.FileName))
            {
                var source = Sources.Inst.GetSource(book.FileName, type)!;
                if (source.ForVersion(null).MissingPages.Length == 0) continue;
                int missing = source.ForVersion(null).MissingPages[0];
                var pane = new PdfDisplayViewModel(book.FileName, type, missing, new LocalPdf(_pdf));
                await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
                Assert.True(pane.PrintPageMissingFromScan);
                var present = new PdfDisplayViewModel(book.FileName, type, missing + 1000, new LocalPdf(_pdf));
                await present.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
                Assert.False(present.PrintPageMissingFromScan);
                return;
            }
        Assert.Fail("no mapping lists a missing page");
    }

    [Fact]
    public async Task A_PDF_named_by_path_opens_without_any_book()
    {
        var pane = new PdfDisplayViewModel(string.Empty, Sources.SourceType.BurmeseAnya, printPage: 1,
            new LocalPdf(_pdf), pdfPage: 3, sharePointPath: "01 - Burmese-CST/unmapped.pdf");
        Assert.Equal(3, await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.False(pane.PrintPageMissingFromScan);
    }

    [Fact]
    public async Task A_failed_load_completes_with_no_page()
    {
        var pane = new PdfDisplayViewModel("s0101m.mul.xml", Sources.SourceType.Burmese1957, printPage: 1,
            sharePointService: null);
        Assert.Null(await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
