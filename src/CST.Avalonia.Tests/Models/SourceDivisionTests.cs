using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Xsl;
using CST.Avalonia.Services;
using CST.Avalonia.Services.LocalApi;
using CST.Avalonia.ViewModels;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Models;

/// <summary>
/// Books that hold several texts, each numbering its pages from 1 inside one volume (#1205): abh02t, abh06t and
/// abh09t. Each text is a <c>&lt;div type="book"&gt;</c>, and the div id tells their pages apart, from the page
/// marker in the rendered book through View Source to the mapping in Sources.cs. The ids for abh06t and abh09t
/// were added to the corpus for this (tipitaka-xml PR #3412).
/// </summary>
public class SourceDivisionTests
{
    public SourceDivisionTests() => ReactiveUiTestInit.Ensure();

    private static Sources.Source Abh02t => Sources.Inst.GetSource("abh02t.tik.xml", Sources.SourceType.Burmese1957)!;
    private static Sources.Source Abh09t => Sources.Inst.GetSource("abh09t.nrf.xml", Sources.SourceType.Burmese1957)!;

    // --- Sources.cs -------------------------------------------------------------------------------------------

    [Fact]
    public void A_text_with_no_entry_gets_its_volumes_mapping()
    {
        Assert.Same(Abh02t, Abh02t.ForPage(null, null));
        Assert.Same(Abh02t, Abh02t.ForPage(null, "abh2"));
        Assert.Same(Abh02t, Abh02t.ForPage(0, "no-such-div"));
        // abh08t's volume 2 still picks its own PDF when the page is in no listed text.
        var abh08t = Sources.Inst.GetSource("abh08t.nrf.xml", Sources.SourceType.Burmese1957)!;
        Assert.Same(abh08t.ForVolume(2), abh08t.ForPage(2, "abh8"));
    }

    [Theory]
    // The original scan holds the anuṭīkā's print 2-3 twice (PDF 265-268), so print 4 is PDF 269.
    [InlineData("l5Sldb6kUSnwmD6RVtJiWj6oidk=", 1, 264)]
    [InlineData("l5Sldb6kUSnwmD6RVtJiWj6oidk=", 3, 266)]
    [InlineData("l5Sldb6kUSnwmD6RVtJiWj6oidk=", 4, 269)]
    [InlineData("l5Sldb6kUSnwmD6RVtJiWj6oidk=", 229, 494)]
    // The repaired copy drops the repeat.
    [InlineData("ubEpFTBoHU6S1R4pP1WKmeeh8Rs=", 1, 264)]
    [InlineData("ubEpFTBoHU6S1R4pP1WKmeeh8Rs=", 4, 267)]
    [InlineData("ubEpFTBoHU6S1R4pP1WKmeeh8Rs=", 229, 492)]
    public void Abh02ts_second_text_has_its_own_mapping(string hash, int print, int pdf)
    {
        var anutika = Abh02t.ForPage(null, "abh2a")!;
        Assert.NotSame(Abh02t, anutika);
        Assert.Equal(Abh02t.Path, anutika.Path);
        Assert.Equal(pdf, anutika.ForVersion(hash).PdfPageFor(print));
        // The first text keeps the book's mapping: print 1 at PDF 9 in either version.
        Assert.Equal(9, Abh02t.ForVersion(hash).PdfPageFor(1));
    }

    [Theory]
    // abh06t on its split copy, each start and end checked on screen 2026-12-14.
    [InlineData(null, 1, 13)]
    [InlineData(null, 186, 198)]
    [InlineData("abh06t_1", 186, 198)]
    [InlineData("abh06t_2", 1, 201)]
    [InlineData("abh06t_2", 160, 360)]
    [InlineData("abh06t_3", 1, 363)]
    [InlineData("abh06t_3", 100, 462)]
    [InlineData("abh06t_4", 1, 465)]
    [InlineData("abh06t_4", 34, 498)]
    public void Each_of_abh06ts_texts_opens_its_own_pages(string? division, int print, int pdf)
    {
        var abh06t = Sources.Inst.GetSource("abh06t.nrf.xml", Sources.SourceType.Burmese1957)!;
        Assert.Equal(pdf, abh06t.ForPage(null, division)!.ForVersion("aaUK7dwc8gBaXa34l4K0T9+inQQ=").PdfPageFor(print));
    }

    [Fact]
    public void Abh09ts_first_text_has_no_scan_and_its_second_uses_the_books_mapping()
    {
        Assert.Null(Abh09t.ForPage(null, "abh09t_1"));
        Assert.Same(Abh09t, Abh09t.ForPage(null, "abh09t_2"));
        // Listed, so the local API trusts it, but not a second PDF of the book.
        Assert.True(Abh09t.Divisions.ContainsKey("abh09t_2"));
        Assert.Single(Abh09t.AllPdfs);
    }

    [Fact]
    public void A_texts_mapping_counts_among_the_books_PDFs()
    {
        Assert.Contains(Abh02t.ForPage(null, "abh2a")!, Abh02t.AllPdfs);
        Assert.DoesNotContain(null, Abh09t.AllPdfs);
    }

    // --- The page markers -------------------------------------------------------------------------------------

    private const string TwoTexts =
        "<TEI.2><text><body>" +
        "<p rend=\"nikaya\">NIKAYA</p>" +
        "<div id=\"x_1\" n=\"x_1\" type=\"book\"><head rend=\"nikaya\">TITLE-ONE</head>" +
        "<p rend=\"bodytext\"><pb ed=\"M\" n=\"0.0001\"/>A</p><p rend=\"bodytext\"><pb ed=\"M\" n=\"0.0002\"/>B</p></div>" +
        "<p rend=\"centre\">NAMO</p>" +
        "<div id=\"x_2\" n=\"x_2\" type=\"book\"><head rend=\"chapter\">TITLE-TWO</head>" +
        "<p rend=\"bodytext\"><pb ed=\"M\" n=\"0.0001\"/>C</p>" +
        "<div id=\"x_2_1\" n=\"x_2_1\" type=\"chapter\"><p rend=\"bodytext\"><pb ed=\"M\" n=\"0.0002\"/>D</p></div></div>" +
        "<p rend=\"bodytext\"><pb ed=\"V\" n=\"0.0009\"/>OUTSIDE</p>" +
        "</body></text></TEI.2>";

    [Fact]
    public void BookMarkers_gives_each_page_break_its_text()
    {
        var pages = BookMarkers.Build(TwoTexts).PagesWithDivisions(PageEdition.Myanmar);
        Assert.Equal(new (int, int, string?)[] { (0, 1, "x_1"), (0, 2, "x_1"), (0, 1, "x_2"), (0, 2, "x_2") }, pages);
        Assert.Equal(new (int, int, string?)[] { (0, 9, null) },
            BookMarkers.Build(TwoTexts).PagesWithDivisions(PageEdition.Vri));
    }

    [Fact]
    public void BookMarkers_finds_a_page_in_a_named_text()
    {
        var m = BookMarkers.Build(TwoTexts);
        Assert.True(m.TryGetPageAnchor(PageEdition.Myanmar, 0, 2, "x_2", out var raw));
        Assert.Equal("0.0002", raw);
        Assert.False(m.TryGetPageAnchor(PageEdition.Myanmar, 0, 2, "x_3", out _));
        Assert.True(m.TryGetPageAnchor(PageEdition.Myanmar, 0, 2, null, out _));
        Assert.Equal(new[] { "x_1", "x_2" }, m.DivisionsWithPage(PageEdition.Myanmar, 0, 1));
        // A page outside any text names none.
        Assert.Empty(m.DivisionsWithPage(PageEdition.Vri, 0, 9));
    }

    [Fact]
    public void Go_To_a_page_names_the_text_being_read()
    {
        Assert.Equal("M0.0100_abh2a", GoToDialogViewModel.BuildPageAnchor("M", "100", "150", "abh2a"));
        Assert.Equal("M0.0100", GoToDialogViewModel.BuildPageAnchor("M", "100", "150", null));

        var vm = new BookDisplayViewModel(Books.Inst["abh02t.tik.xml"]);
        vm.UpdatePageReferences("*", "M0.0150", "*", "*", "*", ",abh2a,,,");
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        var goTo = new GoToDialogViewModel(vm, NavigationType.MyanmarPage) { InputNumber = "100" };
        goTo.NavigateCommand.Execute().Subscribe();
        Assert.Equal("M0.0100_abh2a", goTo.ConstructedAnchor);
    }

    private static string Render(string book)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
            dir = dir.Parent;
        var xsl = new XslCompiledTransform();
        xsl.Load(Path.Combine(dir!.FullName, "src", "CST.Avalonia", "xsl", "tipitaka.xsl"));
        var doc = new XmlDocument();
        doc.LoadXml(book);
        var args = new XsltArgumentList();
        args.AddParam("bookFontFamily", "", "serif");
        using var writer = new StringWriter();
        xsl.Transform(doc, args, writer);
        return Regex.Replace(writer.ToString(), @"\s+", " ");
    }

    [Fact]
    public void A_page_anchor_names_the_book_div_it_is_in()
    {
        var html = Render(TwoTexts);
        var anchors = Regex.Matches(html, "<a name=\"M0\\.000(\\d)\"(?: id=\"([^\"]*)\" data-div=\"([^\"]*)\")?")
            .Select(m => (m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value)).ToList();
        // Inside a nested chapter div the text is still the book div's. The id names the text, so each text's
        // page can be reached by it (#1215).
        Assert.Equal(new[] { ("1", "M0.0001_x_1", "x_1"), ("2", "M0.0002_x_1", "x_1"),
                             ("1", "M0.0001_x_2", "x_2"), ("2", "M0.0002_x_2", "x_2") }, anchors);
        // A marker outside any book div has no data-div.
        Assert.Matches("<a name=\"V0\\.0009\"\\s*>", html);
        // Each text's start is marked for the page tracker, a chapter div's is not.
        Assert.Matches("<a name=\"x_2\" data-book=\"1\"", html);
        Assert.Matches("<a name=\"x_2_1\"\\s*>", html);
    }

    [Fact]
    public void A_head_with_rend_nikaya_renders_as_its_own_paragraph()
    {
        // abh06t's first text title (tipitaka-xml #3412); with no template it rendered as unstyled bare text.
        Assert.Contains("<p class=\"nikaya\">TITLE-ONE</p>", Render(TwoTexts));
    }

    // --- open_source ------------------------------------------------------------------------------------------

    private static IReadOnlyList<(int, int, string?)> Run(string? div, int from, int to) =>
        Enumerable.Range(from, to - from + 1).Select(n => (0, n, div)).ToList();

    private static readonly IReadOnlyList<(int, int, string?)> Abh02tShape =
        Run("abh2", 1, 235).Concat(Run("abh2a", 1, 229)).ToList();

    [Fact]
    public void A_bare_page_opens_in_the_first_text_and_names_the_other()
    {
        var r = SourceService.ResolvePage("100", PageEdition.Myanmar, Abh02tShape, textMapped: _ => true);
        Assert.Equal("abh2", r.Division);
        Assert.Equal("M0.0100", r.BookPage);
        Assert.Contains("'abh2a'", r.Note);
    }

    [Fact]
    public void The_text_picks_the_later_run()
    {
        var r = SourceService.ResolvePage("100", PageEdition.Myanmar, Abh02tShape, text: "abh2a", textMapped: _ => true);
        Assert.Null(r.Error);
        Assert.Equal("abh2a", r.Division);
        Assert.Equal(100, r.PrintPage);
        Assert.Equal("M0.0100", r.BookPage);
        Assert.Null(r.Note);
    }

    [Fact]
    public void A_page_only_the_later_text_has_opens_there()
    {
        // abh09t's shape: the Mātikā runs 1-95, the Mohavicchedanī 1-488.
        var pages = Run("abh09t_1", 1, 95).Concat(Run("abh09t_2", 1, 488)).ToList();
        var r = SourceService.ResolvePage("300", PageEdition.Myanmar, pages, textMapped: _ => true);
        Assert.Equal("abh09t_2", r.Division);
        Assert.Equal("M0.0300", r.BookPage);
        Assert.Null(r.Note);
    }

    [Fact]
    public void In_a_book_whose_texts_are_not_mapped_a_later_run_is_still_flagged()
    {
        // abh06t until its later texts are measured.
        var pages = Run("abh06t_1", 1, 186).Concat(Run("abh06t_2", 1, 160)).ToList();
        var r = SourceService.ResolvePage("150", PageEdition.Myanmar, pages, text: "abh06t_2");
        Assert.Equal("abh06t_2", r.Division);
        Assert.Contains("probably the wrong page", r.Note);
    }

    [Fact]
    public void A_text_left_unlisted_is_flagged_even_when_another_text_is_listed()
    {
        // Once abh06t_2 is measured, abh06t_3 must not lose its warning just because the book has an entry.
        var pages = Run("abh06t_1", 1, 186).Concat(Run("abh06t_2", 1, 160)).Concat(Run("abh06t_3", 1, 100)).ToList();
        var listed = new HashSet<string> { "abh06t_2" };
        Assert.DoesNotContain("probably the wrong page",
            SourceService.ResolvePage("50", PageEdition.Myanmar, pages, text: "abh06t_2", textMapped: listed.Contains).Note ?? "");
        Assert.Contains("probably the wrong page",
            SourceService.ResolvePage("50", PageEdition.Myanmar, pages, text: "abh06t_3", textMapped: listed.Contains).Note);
    }

    [Fact]
    public void An_unknown_text_is_refused_with_the_books_texts()
    {
        var r = SourceService.ResolvePage("10", PageEdition.Myanmar, Abh02tShape, text: "abh2b");
        Assert.Contains("abh2, abh2a", r.Error);
        var plain = SourceService.ResolvePage("10", PageEdition.Myanmar, Run(null, 1, 50), text: "abh2a");
        Assert.Contains("not divided into texts", plain.Error);
    }

    // --- View Source ------------------------------------------------------------------------------------------

    [Fact]
    public void View_Source_carries_the_pages_text_to_the_PDF_pane()
    {
        var vm = new BookDisplayViewModel(Books.Inst["abh02t.tik.xml"]);
        var opened = new List<(string? Division, int Page)>();
        vm.OpenPdfRequested += (_, _, _, division, page) => opened.Add((division, page));
        vm.UpdatePageReferences("*", "M0.0150", "*", "*", "*", ",abh2a,,,");
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal("abh2a", vm.DivisionFor(PageEdition.Myanmar));
        Assert.Null(vm.DivisionFor(PageEdition.Vri));
        vm.RequestShowSource(secondary: false);
        Assert.Equal(new[] { ((string?)"abh2a", 150) }, opened);
    }

    [Fact]
    public void A_page_outside_any_text_carries_none()
    {
        Assert.Equal(new[] { "", "", "", "", "" }, BookDisplayViewModel.ParseDivisions(null));
        Assert.Equal(new[] { "a", "", "", "", "" }, BookDisplayViewModel.ParseDivisions("a"));
        Assert.Equal(new[] { "", "b", "", "", "e" }, BookDisplayViewModel.ParseDivisions(",b,,,e"));
    }

    // --- The PDF pane -----------------------------------------------------------------------------------------

    private sealed class LocalPdf(string path) : ISharePointService
    {
        public readonly List<string> Requested = new();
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
    public async Task A_text_with_no_scan_shows_the_placeholder_page()
    {
        var sp = new LocalPdf(typeof(SourceDivisionTests).Assembly.Location);
        var pane = new PdfDisplayViewModel("abh09t.nrf.xml", Sources.SourceType.Burmese1957, printPage: 10, sp,
            division: "abh09t_1");
        Assert.Null(await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Empty(sp.Requested);
        Assert.True(pane.ShowsNoScanPlaceholder);
        Assert.Contains("no-scan-this-text.html", pane.PdfUrl);
        Assert.Contains("No scan of this text", File.ReadAllText(new Uri(pane.PdfUrl.Split('?')[0]).LocalPath));
    }

    [Fact]
    public async Task A_text_with_its_own_mapping_opens_through_it()
    {
        var sp = new LocalPdf(typeof(SourceDivisionTests).Assembly.Location);
        // A version the mapping does not list gets the latest: the repaired copy, print 4 at PDF 267.
        var pane = new PdfDisplayViewModel("abh02t.tik.xml", Sources.SourceType.Burmese1957, printPage: 4, sp,
            division: "abh2a");
        await pane.Loaded.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(267, pane.TargetPage);
        Assert.Single(sp.Requested);
    }
}
