using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CST.Avalonia.Services.LocalApi;
using Xunit;

namespace CST.Avalonia.Tests.Services.LocalApiSource;

/// <summary>
/// <c>open_source</c> (#1188) up to the point it asks the reader to open a pane: consent, book and source
/// choice, and what the response says. The pane itself is a recording stand-in.
/// </summary>
public class SourceServiceTests
{
    private sealed class RecordingPresenter : ISourcePresenter
    {
        public readonly List<(string Book, Sources.SourceType Type, int PrintPage, int? PdfPage)> Opened = new();
        public readonly List<string?> Paths = new();
        public readonly List<int?> Volumes = new();
        public readonly List<string?> Divisions = new();
        public readonly List<string?> WindowIds = new();
        public readonly List<double?> Zooms = new();
        public readonly List<double?> Lefts = new();
        public IReadOnlyList<WindowInfo>? Windows = new List<WindowInfo>();

        public Task<IReadOnlyList<WindowInfo>?> ListWindowsAsync(CancellationToken ct) => Task.FromResult(Windows);
        public SourcePresentResult Result = new(true, LoadFinished: true, PdfPage: 42, PageCount: 100);

        public Task<SourcePresentResult> OpenAsync(string bookFileName, Sources.SourceType sourceType, int? volume,
            string? division, int printPage, int? pdfPage, string? sharePointPath, string? windowId,
            double? zoom, double? left, CancellationToken ct)
        {
            Opened.Add((bookFileName, sourceType, printPage, pdfPage));
            Volumes.Add(volume);
            Divisions.Add(division);
            Paths.Add(sharePointPath);
            WindowIds.Add(windowId);
            Zooms.Add(zoom);
            Lefts.Add(left);
            return Task.FromResult(Result);
        }
    }

    private readonly RecordingPresenter _presenter = new();
    private bool _consent = true;

    private SourceService Service() => new(_presenter, () => _consent, xmlBooksDirectory: null);

    private async Task<(SourceOutcome Outcome, SourceResponse Response)> Open(SourceRequest req) =>
        await Service().OpenAsync(req);

    [Fact]
    public async Task Without_consent_nothing_opens()
    {
        _consent = false;
        var (outcome, response) = await Open(new SourceRequest("s0101m"));
        Assert.Equal(SourceOutcome.ConsentDenied, outcome);
        Assert.False(response.Presented);
        Assert.Empty(_presenter.Opened);
    }

    [Fact]
    public async Task A_short_id_opens_the_books_first_source()
    {
        var (outcome, response) = await Open(new SourceRequest("s0101m", Page: "12"));
        Assert.Equal(SourceOutcome.Presented, outcome);
        Assert.Equal("s0101m.mul.xml", response.BookId);
        Assert.Equal("1957", response.Source);
        Assert.Equal(42, response.PdfPage);
        Assert.Equal(("s0101m.mul.xml", Sources.SourceType.Burmese1957, 12, (int?)null), _presenter.Opened[0]);
    }

    [Fact]
    public async Task A_pdf_page_goes_to_the_pane_as_given()
    {
        var (_, response) = await Open(new SourceRequest("s0101m", "2010", PdfPage: 7));
        Assert.Equal(Sources.SourceType.Burmese2010, _presenter.Opened[0].Type);
        Assert.Equal(7, _presenter.Opened[0].PdfPage);
        Assert.Null(response.BookPage);
    }

    [Fact]
    public async Task A_shared_PDF_lists_its_books()
    {
        var (_, response) = await Open(new SourceRequest("s0402m1", "1957"));
        Assert.Equal(new[] { "s0401m.mul.xml", "s0402m1.mul.xml", "s0402m2.mul.xml", "s0402m3.mul.xml" },
            response.BooksInPdf);
    }

    [Theory]
    [InlineData("nosuchbook", null, null, null, 2)]
    [InlineData("s0101m", "1958", null, null, 3)]   // not a source name
    [InlineData("s0101m", "pdf", null, null, 3)]    // not one this book has
    [InlineData("s0101m", null, "12", 3, 3)]        // both pages
    [InlineData("s0101m", null, null, 0, 3)]
    [InlineData("s0101m", null, "V1.0012", null, 3)] // another numbering
    public async Task Requests_that_cannot_be_met_open_nothing(string book, string? source, string? page,
        int? pdfPage, int expectedOutcome)
    {
        var expected = (SourceOutcome)expectedOutcome;
        var (outcome, response) = await Open(new SourceRequest(book, source, page, pdfPage));
        Assert.Equal(expected, outcome);
        Assert.False(response.Presented);
        Assert.NotNull(response.Error);
        Assert.Empty(_presenter.Opened);
    }

    [Fact]
    public async Task A_book_with_no_source_PDF_is_refused()
    {
        string? none = null;
        foreach (var b in Books.Inst)
            if (Sources.Inst.GetAvailableSources(b.FileName).Count == 0) { none = b.FileName; break; }
        if (none is null) return;   // every book has a source PDF: nothing to refuse
        var (outcome, _) = await Open(new SourceRequest(none));
        Assert.Equal(SourceOutcome.InvalidRequest, outcome);
    }

    [Fact]
    public async Task A_PDF_still_downloading_reports_no_page_and_says_why()
    {
        _presenter.Result = new SourcePresentResult(true);
        var (outcome, response) = await Open(new SourceRequest("s0101m"));
        Assert.Equal(SourceOutcome.Presented, outcome);
        Assert.Null(response.PdfPage);
        Assert.Contains("downloading", response.Note);
    }

    [Fact]
    public async Task A_page_missing_from_the_scan_is_noted_from_the_mapping_the_pane_used()
    {
        _presenter.Result = new SourcePresentResult(true, LoadFinished: true, PdfPage: 70, PrintPageMissing: true);
        var (_, response) = await Open(new SourceRequest("s0402a", Page: "68"));
        Assert.Contains("missing from this scan", response.Note);

        // The pane's mapping says the page is there (a repaired scan): no such note, whatever the original said.
        _presenter.Result = new SourcePresentResult(true, LoadFinished: true, PdfPage: 70);
        (_, response) = await Open(new SourceRequest("s0402a", Page: "68"));
        Assert.DoesNotContain("missing from this scan", response.Note ?? "");
    }

    [Fact]
    public async Task A_page_in_a_later_volume_opens_that_volumes_PDF()
    {
        // vin01a: volume 2 starts over at 1 in a PDF of its own (#546).
        var (outcome, response) = await Open(new SourceRequest("vin01a", Page: "2.0050"));
        Assert.Equal(SourceOutcome.Presented, outcome);
        Assert.Equal(2, _presenter.Volumes[0]);
        Assert.Equal(50, _presenter.Opened[0].PrintPage);
        Assert.EndsWith("/Pārājikakaṇḍa-aṭṭhakathā-2.pdf", response.Pdf);
        Assert.Equal(new[] { "vin01a.att.xml" }, response.BooksInPdf);

        (_, response) = await Open(new SourceRequest("vin01a", Page: "1.0050"));
        Assert.Equal(1, _presenter.Volumes[1]);
        Assert.EndsWith("/Pārājikakaṇḍa-aṭṭhakathā-1.pdf", response.Pdf);
    }

    [Fact]
    public async Task A_volume_with_no_scan_opens_the_placeholder_page_and_names_no_PDF()
    {
        // e1007n: no scan of part 2 has been found (2026-12-13).
        _presenter.Result = new SourcePresentResult(true, LoadFinished: true, PdfPage: null);
        var (outcome, response) = await Open(new SourceRequest("e1007n", Page: "2.0010"));
        Assert.Equal(SourceOutcome.Presented, outcome);
        Assert.Equal(2, _presenter.Volumes[0]);
        Assert.Null(response.Pdf);              // the book's PDF is part 1's: not the one asked for
        Assert.Empty(response.BooksInPdf!);
        Assert.Contains("placeholder page", response.Note);
        Assert.DoesNotContain("could not be loaded", response.Note);
    }

    [Fact]
    public async Task A_PDF_page_in_a_book_with_volume_PDFs_says_which_PDF_it_is()
    {
        var (_, response) = await Open(new SourceRequest("vin01a", PdfPage: 3));
        Assert.Null(_presenter.Volumes[0]);
        Assert.EndsWith("/Pārājikakaṇḍa-aṭṭhakathā-1.pdf", response.Pdf);
        Assert.Contains("first PDF", response.Note);
    }

    [Fact]
    public async Task A_PDF_page_past_the_end_is_noted()
    {
        var (_, response) = await Open(new SourceRequest("s0101m", PdfPage: 500));
        Assert.Contains("100 pages", response.Note);
    }

    [Fact]
    public async Task No_reader_window_is_a_conflict_not_a_success()
    {
        _presenter.Result = new SourcePresentResult(false, "no window");
        var (outcome, response) = await Open(new SourceRequest("s0101m"));
        Assert.Equal(SourceOutcome.NotPresented, outcome);
        Assert.False(response.Presented);
    }

    // ---- A PDF named by its SharePoint path. [fsnow, 2026-12-05] "I would like it to also take a SharePoint path"

    [Fact]
    public async Task A_mapped_PDF_path_opens_with_its_books_listed()
    {
        var path = Sources.Inst.GetSource("s0401m.mul.xml", Sources.SourceType.Burmese1957)!.Path;
        var (outcome, response) = await Open(new SourceRequest(null, PdfPage: 5, Pdf: "/" + path));
        Assert.Equal(SourceOutcome.Presented, outcome);
        Assert.Equal(path, response.Pdf);
        Assert.Equal(path, _presenter.Paths[0]);
        Assert.Equal(5, _presenter.Opened[0].PdfPage);
        Assert.Contains("s0402m1.mul.xml", response.BooksInPdf!);
        Assert.Null(response.Note);
    }

    [Fact]
    public async Task An_unmapped_PDF_path_opens_at_page_1_and_says_no_book_is_mapped()
    {
        var (outcome, response) = await Open(new SourceRequest(null, Pdf: "01 - Burmese-CST/Some new scan.pdf"));
        Assert.Equal(SourceOutcome.Presented, outcome);
        Assert.Null(_presenter.Opened[0].PdfPage);   // the pane opens a path at page 1, without counting pages
        Assert.Empty(response.BooksInPdf!);
        Assert.Contains("No book is mapped", response.Note);
    }

    [Fact]
    public async Task A_mapped_path_in_another_case_is_the_same_PDF()
    {
        var path = Sources.Inst.GetSource("s0401m.mul.xml", Sources.SourceType.Burmese1957)!.Path;
        var (_, response) = await Open(new SourceRequest(null, Pdf: path.ToLowerInvariant()));
        Assert.Equal(path, response.Pdf);
        Assert.Equal(path, _presenter.Paths[0]);
        Assert.Contains("s0401m.mul.xml", response.BooksInPdf!);
        Assert.Null(response.Note);
    }

    [Theory]
    [InlineData("s0101m", null, null)]   // a book as well
    [InlineData(null, "1957", null)]     // a source as well
    [InlineData(null, null, "12")]       // a book page as well
    public async Task A_PDF_path_takes_only_a_pdf_page(string? bookId, string? source, string? page)
    {
        var (outcome, _) = await Open(new SourceRequest(bookId, source, page, Pdf: "a/b.pdf"));
        Assert.Equal(SourceOutcome.InvalidRequest, outcome);
        Assert.Empty(_presenter.Opened);
    }

    [Fact]
    public async Task Neither_a_book_nor_a_path_is_refused()
    {
        var (outcome, _) = await Open(new SourceRequest(null));
        Assert.Equal(SourceOutcome.InvalidRequest, outcome);
    }

    [Theory]
    [InlineData("a/b.pdf", "a/b.pdf")]
    [InlineData("/a/b.pdf", "a/b.pdf")]
    [InlineData("_Source/a/b.pdf", "a/b.pdf")]
    [InlineData(" a/b.PDF ", "a/b.PDF")]
    [InlineData("a/../b.pdf", null)]
    [InlineData("../b.pdf", null)]
    [InlineData("//etc/b.pdf", "etc/b.pdf")]   // leading slashes go; what is left is still inside the library
    [InlineData("C:/x/b.pdf", null)]
    [InlineData("a\\b.pdf", null)]
    [InlineData("a/b.txt", null)]
    [InlineData("a//b.pdf", null)]
    [InlineData("a/./b.pdf", null)]
    [InlineData("", null)]
    [InlineData("a/x*.pdf", null)]         // characters OneDrive does not allow
    [InlineData("a/x?.pdf", null)]
    [InlineData("a/x|y.pdf", null)]
    [InlineData("a/b./c.pdf", null)]       // a name ending in a dot or a space
    [InlineData("a/.. /c.pdf", null)]
    [InlineData("a/ b/c.pdf", null)]
    [InlineData("a/x..y.pdf", "a/x..y.pdf")]   // dots inside a name are a name
    public void Paths_are_normalized_and_nothing_can_leave_the_library(string text, string? expected) =>
        Assert.Equal(expected, SourceService.NormalizePath(text));

    [Fact]
    public void A_decomposed_path_matches_the_composed_spelling_Sources_uses() =>
        Assert.Equal("a/\u0101.pdf", SourceService.NormalizePath("a/a\u0304.pdf"));

    // ---- windowId (#1190)

    [Fact]
    public async Task A_window_id_goes_to_the_pane_and_comes_back()
    {
        _presenter.Result = new SourcePresentResult(true, LoadFinished: true, PdfPage: 9, WindowId: "Pdf_x");
        var (_, response) = await Open(new SourceRequest("s0101m", PdfPage: 9, WindowId: " Pdf_x "));
        Assert.Equal("Pdf_x", _presenter.WindowIds[0]);
        Assert.Equal("Pdf_x", response.WindowId);
    }

    [Fact]
    public async Task The_panes_note_reaches_the_response()
    {
        _presenter.Result = new SourcePresentResult(true, LoadFinished: true, PdfPage: 9, WindowId: "Pdf_new",
            Note: "Window 'Pdf_old' is no longer open, so a new tab was opened.");
        var (_, response) = await Open(new SourceRequest("s0101m", PdfPage: 9, WindowId: "Pdf_old"));
        Assert.Contains("no longer open", response.Note);
    }

    [Fact]
    public async Task A_book_tabs_id_is_the_callers_mistake()
    {
        _presenter.Result = new SourcePresentResult(false, "Window 'Book_x' is a book tab; move it with navigate.",
            BadRequest: true);
        var (outcome, response) = await Open(new SourceRequest("s0101m", WindowId: "Book_x"));
        Assert.Equal(SourceOutcome.InvalidRequest, outcome);
        Assert.False(response.Presented);
        Assert.Contains("book tab", response.Error);

        var (byPath, _) = await Open(new SourceRequest(null, Pdf: "a/b.pdf", WindowId: "Book_x"));
        Assert.Equal(SourceOutcome.InvalidRequest, byPath);
    }

    [Fact]
    public async Task A_request_overtaken_by_a_later_one_says_so_rather_than_failing()
    {
        _presenter.Result = new SourcePresentResult(true, LoadFinished: true, WindowId: "Pdf_x", Overtaken: true);
        var (outcome, response) = await Open(new SourceRequest("s0101m", PdfPage: 9, WindowId: "Pdf_x"));
        Assert.Equal(SourceOutcome.Presented, outcome);
        Assert.Null(response.PdfPage);
        Assert.Contains("later request", response.Note);
        Assert.DoesNotContain("could not be loaded", response.Note);
    }

    [Fact]
    public async Task The_window_listing_needs_consent()
    {
        _consent = false;
        var (outcome, response) = await Service().ListWindowsAsync();
        Assert.Equal(SourceOutcome.ConsentDenied, outcome);
        Assert.Null(response.Windows);
    }

    [Fact]
    public async Task The_window_listing_passes_the_tabs_through()
    {
        _presenter.Windows = new List<WindowInfo> { new("Pdf_1", "pdf", "t", true, false, Pdf: "a/b.pdf", PdfPage: 4) };
        var (outcome, response) = await Service().ListWindowsAsync();
        Assert.Equal(SourceOutcome.Presented, outcome);
        Assert.Equal("Pdf_1", Assert.Single(response.Windows!).WindowId);
    }

    [Fact]
    public async Task A_zoom_goes_to_the_pane_and_none_stays_none()
    {
        await Open(new SourceRequest("s0101m", PdfPage: 7, Zoom: 122.4));
        await Open(new SourceRequest("s0101m", PdfPage: 8));
        await Open(new SourceRequest(null, Pdf: "a/b.pdf", Zoom: 80));
        Assert.Equal(new double?[] { 122.4, null, 80 }, _presenter.Zooms);
    }

    [Fact]
    public async Task A_position_needs_a_zoom()
    {
        var (outcome, response) = await Open(new SourceRequest("s0101m", PdfPage: 7, Left: 28));
        Assert.Equal(SourceOutcome.InvalidRequest, outcome);
        Assert.Contains("'left' needs 'zoom'", response.Error);
        // A tab's own zoom may not be known, and then the position would be lost without a word.
        Assert.Equal(SourceOutcome.InvalidRequest,
            (await Open(new SourceRequest("s0101m", PdfPage: 7, WindowId: "Pdf_1", Left: 28))).Item1);
        Assert.Equal(SourceOutcome.InvalidRequest,
            (await Open(new SourceRequest("s0101m", PdfPage: 7, Zoom: 100, Left: double.NaN))).Item1);
        Assert.Empty(_presenter.Opened);

        await Open(new SourceRequest("s0101m", PdfPage: 7, Zoom: 150, Left: 28));
        await Open(new SourceRequest("s0101m", PdfPage: 7, WindowId: "Pdf_1", Zoom: 150, Left: -4));
        Assert.Equal(new double?[] { 28, -4 }, _presenter.Lefts);
    }

    [Theory]
    [InlineData(24.9)]
    [InlineData(500.1)]
    [InlineData(1.5)]          // a factor, not a percentage
    [InlineData(-100)]
    [InlineData(double.NaN)]
    public async Task A_zoom_the_viewer_cannot_show_is_refused(double zoom)
    {
        var (outcome, response) = await Open(new SourceRequest("s0101m", PdfPage: 7, Zoom: zoom));
        Assert.Equal(SourceOutcome.InvalidRequest, outcome);
        Assert.Contains("25 to 500", response.Error);
        Assert.Empty(_presenter.Opened);
    }
}
