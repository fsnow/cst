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
        public readonly System.Collections.Generic.List<string> Requested = new();
        public Task<string?> DownloadPdfAsync(string sharePointPath) => Task.FromResult<string?>(path);
        public Task<PdfFile?> GetPdfAsync(string sharePointPath)
        {
            Requested.Add(sharePointPath);
            return Task.FromResult<PdfFile?>(new PdfFile(path, null));
        }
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
    public async Task A_volume_opens_its_own_PDF_through_its_own_mapping()
    {
        // vin01a's volume 2 is a PDF of its own, print 1 at PDF 6 (#546).
        var spService = new LocalPdf(_pdf);
        var pane = new PdfDisplayViewModel("vin01a.att.xml", Sources.SourceType.Burmese1957, printPage: 1,
            spService, volume: 2);
        Assert.Equal(6, await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.EndsWith("/Pārājikakaṇḍa-aṭṭhakathā-2.pdf", spService.Requested[0]);
        Assert.EndsWith("/Pārājikakaṇḍa-aṭṭhakathā-2.pdf", pane.SharePointPath);

        // Retargeted to volume 1, the same tab loads the first PDF.
        var load = pane.Retarget("vin01a.att.xml", Sources.SourceType.Burmese1957, 1, null, null, volume: 1);
        Assert.Equal(15, await load.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.EndsWith("/Pārājikakaṇḍa-aṭṭhakathā-1.pdf", spService.Requested[1]);
    }

    [Fact]
    public async Task A_volume_with_no_scan_shows_the_placeholder_page()
    {
        var spService = new LocalPdf(_pdf);
        var pane = new PdfDisplayViewModel("e1007n.nrf.xml", Sources.SourceType.BurmeseAnya, printPage: 1,
            spService, volume: 2);
        Assert.Null(await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Empty(spService.Requested);       // no PDF is fetched
        Assert.True(pane.ShowsNoScanPlaceholder);
        Assert.Contains("no-scan-volume-2.html", pane.PdfUrl);
        var file = new Uri(pane.PdfUrl.Split('?')[0]).LocalPath;
        Assert.Contains("No scan of volume 2", File.ReadAllText(file));
        Assert.Null(pane.SharePointPath);

        // Retargeted to part 1, the same tab loads the PDF again.
        await pane.Retarget("e1007n.nrf.xml", Sources.SourceType.BurmeseAnya, 1, null, null, volume: 1)
            .WaitAsync(TimeSpan.FromSeconds(10));
        Assert.False(pane.ShowsNoScanPlaceholder);
        Assert.Single(spService.Requested);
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
    public async Task A_tab_retargeted_to_another_page_reports_the_new_one()
    {
        var pane = new PdfDisplayViewModel("s0101m.mul.xml", Sources.SourceType.Burmese1957, printPage: 1,
            new LocalPdf(_pdf), pdfPage: 1);
        Assert.Equal(1, await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
        var id = pane.Id;

        var load = pane.Retarget(string.Empty, Sources.SourceType.BurmeseAnya, 1, pdfPage: 3, sharePointPath: "x/other.pdf");

        Assert.Equal(3, await load.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(3, pane.TargetPage);
        Assert.Equal(id, pane.Id);                       // the same tab
        Assert.Equal("x/other.pdf", pane.SharePointPath);
        Assert.Contains("#page=3", pane.PdfUrl);
    }

    [Fact]
    public async Task A_load_overtaken_by_a_retarget_does_not_overwrite_it()
    {
        var pane = new PdfDisplayViewModel("s0101m.mul.xml", Sources.SourceType.Burmese1957, printPage: 1,
            new LocalPdf(_pdf), pdfPage: 2);
        var first = pane.Loaded;
        var second = pane.Retarget("s0101m.mul.xml", Sources.SourceType.Burmese1957, 1, pdfPage: 3, sharePointPath: null);
        await second.WaitAsync(TimeSpan.FromSeconds(10));
        await first.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(3, pane.TargetPage);
        Assert.Equal(3, await second);
    }

    // Downloads every path but one, which fails as a path no PDF has does.
    private sealed class FailsFor(string path, string failing) : ISharePointService
    {
        public Task<string?> DownloadPdfAsync(string sharePointPath) => Task.FromResult<string?>(path);
        public Task<PdfFile?> GetPdfAsync(string sharePointPath) =>
            Task.FromResult<PdfFile?>(sharePointPath == failing ? null : new PdfFile(path, null));
        public string GetLocalPdfPath(string sharePointPath) => path;
        public bool PdfExistsLocally(string sharePointPath) => true;
        public Task<(bool Success, string Message)> TestConnectionAsync() => Task.FromResult((true, ""));
        public Task<string[]> ListFilesAsync(string folderPath) => Task.FromResult(Array.Empty<string>());
    }

    [Fact]
    public async Task Every_retarget_gets_a_new_address_even_to_the_same_page()
    {
        // The same address, or one differing only in its #page fragment, may not make the browser load anything.
        var pane = new PdfDisplayViewModel(string.Empty, Sources.SourceType.BurmeseAnya, 1, new LocalPdf(_pdf),
            pdfPage: 2, sharePointPath: "x/a.pdf");
        await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        var first = pane.PdfUrl;
        Assert.DoesNotContain("?v=", first);    // a first load keeps the plain address

        await pane.Retarget(string.Empty, Sources.SourceType.BurmeseAnya, 1, 2, "x/a.pdf").WaitAsync(TimeSpan.FromSeconds(10));
        var second = pane.PdfUrl;
        await pane.Retarget(string.Empty, Sources.SourceType.BurmeseAnya, 1, 2, "x/a.pdf").WaitAsync(TimeSpan.FromSeconds(10));

        Assert.NotEqual(first, second);
        Assert.NotEqual(second, pane.PdfUrl);
        Assert.EndsWith("#page=2&navpanes=0", pane.PdfUrl);
    }

    [Fact]
    public async Task A_failed_retarget_lists_the_PDF_still_shown()
    {
        var pane = new PdfDisplayViewModel(string.Empty, Sources.SourceType.BurmeseAnya, 1,
            new FailsFor(_pdf, "x/missing.pdf"), pdfPage: 2, sharePointPath: "x/a.pdf");
        Assert.Equal(2, await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));

        var load = pane.Retarget(string.Empty, Sources.SourceType.BurmeseAnya, 1, 3, "x/missing.pdf");

        Assert.Null(await load.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal("x/a.pdf", pane.SharePointPath);
        Assert.Equal(2, pane.ShownPdfPage);
    }

    [Fact]
    public async Task An_overtaken_load_is_told_apart_by_its_generation()
    {
        var pane = new PdfDisplayViewModel(string.Empty, Sources.SourceType.BurmeseAnya, 1, new LocalPdf(_pdf),
            pdfPage: 1, sharePointPath: "x/a.pdf");
        await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        var first = pane.Retarget(string.Empty, Sources.SourceType.BurmeseAnya, 1, 2, "x/a.pdf");
        int firstGeneration = pane.LoadGeneration;
        var second = pane.Retarget(string.Empty, Sources.SourceType.BurmeseAnya, 1, 3, "x/a.pdf");

        Assert.Null(await first.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.NotEqual(firstGeneration, pane.LoadGeneration);
        Assert.Equal(3, await second.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Equal(3, pane.ShownPdfPage);
    }

    [Fact]
    public async Task A_failed_load_completes_with_no_page()
    {
        var pane = new PdfDisplayViewModel("s0101m.mul.xml", Sources.SourceType.Burmese1957, printPage: 1,
            sharePointService: null);
        Assert.Null(await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
    }
}
