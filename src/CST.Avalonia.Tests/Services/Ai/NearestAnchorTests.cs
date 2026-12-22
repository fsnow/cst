using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CST.Avalonia.Models;
using CST.Avalonia.Services;
using CST.Avalonia.Services.Ai;
using CST.Avalonia.Services.Tools;
using CST.Conversion;
using CST.Navigation;
using CST.Search;
using CST.Tools;
using Moq;
using Xunit;

namespace CST.Avalonia.Tests.Services.Ai;

/// <summary>
/// The Assistant places the reader by the anchor nearest the top of the view, a paragraph or a page break, and cites
/// the passage in one of three forms (#1194). A page carries the text it is in, so a book whose texts each number
/// their pages from 1 is read in the right one (#1229).
/// </summary>
public class NearestAnchorTests
{
    // Two texts, each numbering its pages from 1. In t1: page 1 before any numbered paragraph; page 2's break inside
    // paragraph 1; page 3's break in an unnumbered paragraph after it, with paragraph 2 below on the same page. In t2:
    // page 1 again, before t2's own paragraph 1.
    private const string Xml =
        "<body>" +
        "<div id=\"t1\" type=\"book\">" +
        "<p rend=\"chapter\">heading</p>" +
        "<p rend=\"bodytext\">aa <pb ed=\"M\" n=\"0.0001\"/>alpha one\u0964 bravo two\u0964</p>" +
        "<p rend=\"bodytext\" n=\"1\">charlie <pb ed=\"M\" n=\"0.0002\"/>three\u0964 delta four\u0964</p>" +
        "<p rend=\"bodytext\">echo <pb ed=\"M\" n=\"0.0003\"/>five\u0964 foxtrot six\u0964</p>" +
        "<p rend=\"bodytext\" n=\"2\">golf seven\u0964 hotel eight\u0964</p>" +
        "</div>" +
        "<div id=\"t2\" type=\"book\">" +
        "<p rend=\"bodytext\">india <pb ed=\"M\" n=\"0.0001\"/>nine\u0964 juliet ten\u0964</p>" +
        "<p rend=\"bodytext\" n=\"1\">kilo eleven\u0964</p>" +
        "</div>" +
        "</body>";

    private const string Book = "abh09t.nrf.xml";   // a catalog name; the content is the fixture's

    private static readonly PageEdition[] MyanmarOnly = { PageEdition.Myanmar };

    private static NavigationReference.Page Page(int number, string? div) =>
        new(PageEdition.Myanmar, number, 0, div);

    private static ISettingsService Settings(string dir)
    {
        var m = new Mock<ISettingsService>();
        m.SetupGet(s => s.Settings).Returns(new Settings { XmlBooksDirectory = dir });
        return m.Object;
    }

    private static Task<PassageResult> Fetch(NavigationReference reference, int maxChars = 12, string? selection = null) =>
        FetchFrom(Xml, reference, maxChars, selection);

    private static async Task<PassageResult> FetchFrom(string xml, NavigationReference reference, int maxChars = 12,
        string? selection = null)
    {
        var dir = Path.Combine(Path.GetTempPath(), "cst-nearest-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            await File.WriteAllTextAsync(Path.Combine(dir, Book), xml, Encoding.Unicode);
            return await new PassageTool(Settings(dir)).FetchPassageAsync(new PassageRequest(
                Book, reference, MaxChars: maxChars, OutputScript: Script.Devanagari, SelectionText: selection));
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---- Which anchor is nearer ----------------------------------------------------------------------------

    private static TopOfView Top(string? paragraph, int paragraphAt, params (string Page, string? Div, int At)[] myanmar) =>
        Head(false, paragraph, paragraphAt, myanmar);

    private static TopOfView Head(bool head, string? paragraph, int paragraphAt, params (string Page, string? Div, int At)[] myanmar) =>
        new(paragraph, paragraphAt, myanmar.Length == 0
            ? new Dictionary<PageEdition, (NavigationReference.Page, int)>()
            : new Dictionary<PageEdition, (NavigationReference.Page, int)>
            {
                [PageEdition.Myanmar] = (ParsePage(myanmar[0].Page, myanmar[0].Div), myanmar[0].At),
            }, head);

    private static NavigationReference.Page ParsePage(string page, string? div)
    {
        Assert.True(ReaderStateService.TryParsePage(page, out var volume, out var number));
        return new NavigationReference.Page(PageEdition.Myanmar, number, volume, string.IsNullOrEmpty(div) ? null : div);
    }

    [Fact]
    public void A_paragraph_mark_below_the_page_break_is_the_nearer_anchor()
    {
        var top = Top("2_t1", 900, ("0.0003", "t1", 800));
        Assert.Equal(new NavigationReference.Paragraph(2, "t1"), top.Nearest(PageEdition.Myanmar));
    }

    [Fact]
    public void A_page_break_below_the_paragraph_mark_is_the_nearer_anchor_and_carries_its_text()
    {
        var top = Top("1_t1", 100, ("0.0003", "t1", 800));
        Assert.Equal(Page(3, "t1"), top.Nearest(PageEdition.Myanmar));
    }

    [Fact]
    public void At_a_tie_the_paragraph_is_the_nearer()
    {
        // [observed] dn1: para299_dn1_3 and M1.0103 at the same position.
        Assert.Equal(new NavigationReference.Paragraph(299, "dn1_3"),
            Top("299_dn1_3", 38497, ("1.0103", "", 38497)).Nearest(PageEdition.Myanmar));
    }

    [Fact]
    public void At_a_section_head_the_earlier_of_the_sections_first_anchors_is_the_nearer()
    {
        // The page reports a section's first anchors on screen when a heading at the top pushed them down: the first of
        // them is where the section's text starts.
        Assert.Equal(new NavigationReference.Paragraph(150, "dn1_2"),
            Head(true, "150_dn1_2", 16765, ("1.0047", "", 16900)).Nearest(PageEdition.Myanmar));
        Assert.Equal(Page(47, null),
            Head(true, "150_dn1_2", 16900, ("0.0047", "", 16765)).Nearest(PageEdition.Myanmar));
        Assert.Equal(Page(47, null), Head(true, null, -1, ("0.0047", "", 16765)).Nearest(PageEdition.Myanmar));
    }

    [Fact]
    public void At_the_head_of_a_section_its_paragraph_wins_over_the_last_section_s_page()
    {
        // The review's case: a section begins mid-page, and its paragraphs 1-4 come before its first page break. The
        // status page readout looked DOWN to that break (#542); measured in the page, the last break above the top of
        // the view is the previous section's, and paragraph 1 is below it.
        var top = Top("1_kn12_2", 5000, ("2.0306", "kn12", 4200));
        Assert.Equal(new NavigationReference.Paragraph(1, "kn12_2"), top.Nearest(PageEdition.Myanmar));
    }

    [Fact]
    public void Above_every_paragraph_mark_the_page_places_the_reader()
    {
        // vin09t mid-book: no paragraph mark is above the top of the view (its 18 are in the last 0.5%).
        Assert.Equal(Page(50, null), Top(null, -1, ("0.0050", "", 70000)).Nearest(PageEdition.Myanmar));
    }

    [Fact]
    public void A_ranged_paragraph_mark_is_placed_by_its_first_number_as_the_readout_is()
    {
        Assert.Equal(new NavigationReference.Paragraph(548, "t1"),
            Top("548-9_t1", 900, ("0.0003", "t1", 800)).Nearest(PageEdition.Myanmar));
    }

    [Fact]
    public void With_no_page_in_the_edition_the_paragraph_mark_stands_and_with_neither_there_is_no_answer()
    {
        Assert.Equal(new NavigationReference.Paragraph(5), Top("5", 10).Nearest(PageEdition.Myanmar));
        Assert.Null(Top(null, -1).Nearest(PageEdition.Myanmar));
        Assert.Equal(new NavigationReference.Paragraph(5), Top("5", 10, ("0.0003", "", 0)).Nearest(null));
    }

    [Fact]
    public void The_status_field_parses_into_the_anchors_at_the_top_of_the_view()
    {
        var top = TopOfView.Parse("para5_kn1_2,1200;V,1.0042,,1100;M,0.0100,abh2a,1150;;;;");
        Assert.NotNull(top);
        Assert.Equal("5_kn1_2", top!.Paragraph);
        Assert.Equal(1200, top.ParagraphPosition);
        Assert.Equal((new NavigationReference.Page(PageEdition.Myanmar, 100, 0, "abh2a"), 1150), top.Pages[PageEdition.Myanmar]);
        Assert.Equal((new NavigationReference.Page(PageEdition.Vri, 42, 1), 1100), top.Pages[PageEdition.Vri]);
        Assert.False(top.SectionHead);
        Assert.Equal(new NavigationReference.Paragraph(5, "kn1_2"), top.Nearest(PageEdition.Myanmar));
        Assert.True(TopOfView.Parse("para5,1;;;;;;1")!.SectionHead);
    }

    [Theory]
    [InlineData("")]
    [InlineData(";;;;;;")]
    public void An_empty_status_field_or_one_with_nothing_in_it_is_handled(string field)
    {
        var top = TopOfView.Parse(field);
        if (field.Length == 0) Assert.Null(top);
        else Assert.Null(top!.Nearest(PageEdition.Myanmar));
    }

    [Theory]
    [InlineData("para5,x;;;;;;")]
    [InlineData("para5,1;M,0.0001,t1;;;;;")]
    [InlineData("p5,1;;;;;;")]
    [InlineData("para5,1;;;;;")]
    [InlineData("para5,1;;;;;;x")]
    public void A_malformed_status_field_is_refused(string field) => Assert.Null(TopOfView.Parse(field));

    [Fact]
    public void A_page_only_position_carries_its_text()
    {
        var (_, page, _, _) = ReaderStateService.ResolvePosition(
            "*", MyanmarOnly, e => e == PageEdition.Myanmar ? "1" : "*", hasPositionMarkers: true,
            divisionFor: e => e == PageEdition.Myanmar ? "t2" : null);

        Assert.Equal(Page(1, "t2"), page);
    }

    [Fact]
    public void The_reader_is_located_by_the_top_of_the_view_with_its_section_before_the_readouts()
    {
        var located = ReaderStateService.Locate(
            Top("1_kn12_2", 5000, ("2.0306", "kn12", 4200)), "9", "kn12_1", MyanmarOnly,
            e => e == PageEdition.Myanmar ? "2.307" : "*", hasPositionMarkers: true, divisionFor: _ => "kn12");
        Assert.Equal(1, located.Paragraph);
        Assert.Equal("kn12_2", located.Section);
        Assert.Null(located.Page);

        var onPage = ReaderStateService.Locate(
            Top("1_t1", 100, ("0.0003", "t1", 800)), "1", "t1", MyanmarOnly, _ => "3", hasPositionMarkers: true);
        Assert.Equal(Page(3, "t1"), onPage.Page);
        Assert.Null(onPage.Paragraph);
        Assert.Null(onPage.Section);
    }

    [Fact]
    public void Until_the_page_reports_the_top_of_the_view_the_readouts_place_the_reader()
    {
        var located = ReaderStateService.Locate(
            null, "9", "kn12_1", MyanmarOnly, _ => "2.307", hasPositionMarkers: true, divisionFor: _ => "kn12");
        Assert.Equal(9, located.Paragraph);
        Assert.Equal("kn12_1", located.Section);
    }

    // ---- The selection ---------------------------------------------------------------------------------------

    private static Dictionary<PageEdition, WebViewSelectionReader.SelectionPage> OnPage(bool after) =>
        new() { [PageEdition.Myanmar] = new(Page(3, "t1"), after) };

    [Fact]
    public void A_selection_goes_by_its_page_where_the_page_anchor_is_after_its_paragraph_anchor()
    {
        Assert.Equal((null, Page(3, "t1")),
            ReaderStateService.PlaceSelection("x", MyanmarOnly, OnPage(after: true), 1));
        Assert.Equal((1, null),
            ReaderStateService.PlaceSelection("x", MyanmarOnly, OnPage(after: false), 1));
        // No paragraph anchor before it: its page.
        Assert.Equal((null, Page(3, "t1")),
            ReaderStateService.PlaceSelection("x", MyanmarOnly, OnPage(after: false), null));
        // No selection: nothing to place.
        Assert.Equal((1, null), ReaderStateService.PlaceSelection("", MyanmarOnly, OnPage(after: true), 1));
    }

    [Fact]
    public void A_selections_page_is_its_passage_reference_when_it_has_no_paragraph()
    {
        var state = new ReaderState(Book, 2, "x", SelectionPage: Page(3, "t1"));
        Assert.Equal(Page(3, "t1"), state.PassageReference);
    }

    [Fact]
    public void A_selections_paragraph_still_wins_when_it_has_one()
    {
        var state = new ReaderState(Book, 2, "x", SelectionParagraph: 1, SelectionSection: "t1");
        Assert.Equal(new NavigationReference.Paragraph(1, "t1"), state.PassageReference);
    }

    [Fact]
    public void The_selection_script_reports_each_editions_page_with_its_text_and_order()
    {
        var parsed = WebViewSelectionReader.Parse(
            "{\"t\":\"x\",\"p\":\"\",\"s\":\"\",\"v\":\"\",\"g\":{\"M\":[\"0.0100\",\"abh2a\",1],\"V\":[\"3.0042\",\"\",0],\"P\":[\"x\",\"\",1]}}");

        Assert.NotNull(parsed);
        var pages = parsed!.Value.Pages;
        Assert.Equal(new WebViewSelectionReader.SelectionPage(
            new NavigationReference.Page(PageEdition.Myanmar, 100, 0, "abh2a"), true), pages[PageEdition.Myanmar]);
        Assert.Equal(new WebViewSelectionReader.SelectionPage(
            new NavigationReference.Page(PageEdition.Vri, 42, 3), false), pages[PageEdition.Vri]);
        Assert.False(pages.ContainsKey(PageEdition.Pts));   // not a page number
    }

    [Fact]
    public void A_selection_reply_without_pages_still_parses()
    {
        var parsed = WebViewSelectionReader.Parse("{\"t\":\"x\",\"p\":\"5\",\"s\":\"\",\"v\":\"\"}");
        Assert.NotNull(parsed);
        Assert.Equal(5, parsed!.Value.Paragraph);
        Assert.Empty(parsed.Value.Pages);
    }

    // ---- The passage and its citation ------------------------------------------------------------------------

    [Fact]
    public async Task A_page_in_the_second_text_is_read_there_not_in_the_first()
    {
        var second = await Fetch(Page(1, "t2"));
        Assert.Contains("nine", second.Text);
        Assert.DoesNotContain("alpha", second.Text);

        var first = await Fetch(Page(1, "t1"));
        Assert.Contains("alpha", first.Text);
    }

    [Fact]
    public async Task A_window_that_opens_inside_a_numbered_paragraph_is_cited_by_it()
    {
        var r = await Fetch(Page(2, "t1"));
        Assert.StartsWith("charlie", r.Text);
        Assert.Equal("paragraph 1 (t1)", r.NormalizedReference);
    }

    [Fact]
    public async Task A_window_in_unnumbered_text_after_a_paragraph_is_cited_by_page_after_it()
    {
        var r = await Fetch(Page(3, "t1"));
        Assert.StartsWith("echo", r.Text);
        // The page on screen, not the range the window covers (it opens a word early, on page 2).
        Assert.Equal("Myanmar page 3, after paragraph 1 (t1)", r.NormalizedReference);
    }

    [Fact]
    public async Task A_window_before_any_numbered_paragraph_of_its_section_is_cited_by_page_alone()
    {
        Assert.Equal("Myanmar page 1 (t1)", (await Fetch(Page(1, "t1"))).NormalizedReference);
        // t1's paragraphs are before it in the book, but not in its section; and the page names its text, not t1's
        // last page, which the word before t2's first break is counted on.
        Assert.Equal("Myanmar page 1 (t2)", (await Fetch(Page(1, "t2"))).NormalizedReference);
    }

    // A hangnum paragraph, the number alone with its verses following as unnumbered paragraphs (47% of the corpus's
    // numbered paragraphs), then a ranged paragraph followed by unnumbered prose.
    private const string VerseXml =
        "<body><div id=\"h1\" type=\"book\">" +
        "<p rend=\"hangnum\" n=\"1\">\u0967.</p>" +
        "<p rend=\"gatha1\">aa <pb ed=\"M\" n=\"0.0002\"/>verse one,</p>" +
        "<p rend=\"gathalast\">verse two\u0964</p>" +
        "<p rend=\"bodytext\">story <pb ed=\"M\" n=\"0.0004\"/>of the next verse\u0964</p>" +
        "<p rend=\"bodytext\" n=\"5-6\">ranged text\u0964</p>" +
        "<p rend=\"bodytext\">yy <pb ed=\"M\" n=\"0.0003\"/>zulu text\u0964</p>" +
        "</div></body>";

    [Fact]
    public async Task Verses_under_a_hangnum_number_are_cited_by_it()
    {
        // [fsnow, 2026-12-21] chose "Inside ¶N" for them.
        var r = await FetchFrom(VerseXml, Page(2, "h1"));
        Assert.StartsWith("aa", r.Text);
        Assert.Equal("paragraph 1 (h1)", r.NormalizedReference);
    }

    [Fact]
    public async Task Prose_after_the_verses_under_a_hangnum_number_keeps_the_literal_form()
    {
        // The exception is the verses he was asked about; the prose after them in the commentaries is often the next
        // story (s0513a1, s0502a).
        var r = await FetchFrom(VerseXml, Page(4, "h1"));
        Assert.StartsWith("story", r.Text);
        Assert.Equal("Myanmar page 4, after paragraph 1 (h1)", r.NormalizedReference);
    }

    [Fact]
    public async Task After_a_printed_range_the_citation_names_its_last_number()
    {
        var r = await FetchFrom(VerseXml, Page(3, "h1"));
        Assert.StartsWith("yy", r.Text);
        Assert.Equal("Myanmar page 3, after paragraph 6 (h1)", r.NormalizedReference);
    }

    [Fact]
    public async Task A_selection_on_the_page_is_found_in_that_text()
    {
        var r = await Fetch(Page(1, "t2"), selection: "juliet ten");
        Assert.Contains("juliet", r.Text);
        Assert.DoesNotContain("alpha", r.Text);
    }

    // ---- Against the installed corpus ----------------------------------------------------------------------

    [CorpusFact]
    public async Task In_vin09t_a_reader_mid_book_is_placed_and_cited_by_the_page_not_the_paragraph_at_its_end()
    {
        // [observed, 2026-12-06 review of #1193] vin09t's 18 numbered paragraphs are all in its last 0.5%. Mid-book
        // the paragraph readout is the first of them (#423), and the Assistant read the end of the book.
        var dir = InstalledCorpus.Directory;
        const string book = "vin09t.nrf.xml";
        var markers = BookMarkers.Build(File.ReadAllText(Path.Combine(dir, book), Encoding.Unicode));
        var pages = markers.Pages(PageEdition.Myanmar);
        var (volume, number) = pages[pages.Count / 2];
        var first = markers.ParagraphsBetween(0, int.MaxValue)[0];

        var page = Top(null, -1, ($"{volume}.{number}", "", 1)).Nearest(PageEdition.Myanmar);
        Assert.IsType<NavigationReference.Page>(page);

        var r = await new PassageTool(Settings(dir)).FetchPassageAsync(
            new PassageRequest(book, page, MaxChars: 600, OutputScript: Script.Latin));
        Assert.StartsWith("Myanmar page", r.NormalizedReference);
        Assert.DoesNotContain("paragraph", r.NormalizedReference);
        Assert.NotNull(r.NextCursor);
        Assert.True(r.NextCursor < first.Position, "The window is read from the middle of the book, not its end.");
    }

    [CorpusTheory]
    [InlineData("abh02t.tik.xml")]
    [InlineData("abh06t.nrf.xml")]
    [InlineData("abh09t.nrf.xml")]
    public async Task A_page_the_texts_of_a_book_share_is_read_in_the_text_it_names(string book)
    {
        // #1229: each text numbers its pages from 1. For every page number more than one text has, the window read
        // for each text ends inside that text's own book div. Measured from the div tags in the XML, not from the
        // lookup under test.
        var dir = InstalledCorpus.Directory;
        var xml = File.ReadAllText(Path.Combine(dir, book), Encoding.Unicode);
        var markers = BookMarkers.Build(xml);
        var tool = new PassageTool(Settings(dir));

        int checkedPages = 0;
        foreach (var (volume, number) in markers.Pages(PageEdition.Myanmar).Distinct())
        {
            var texts = markers.DivisionsWithPage(PageEdition.Myanmar, volume, number);
            if (texts.Count < 2) continue;
            foreach (var text in texts.Skip(1))
            {
                int start = xml.IndexOf($"<div id=\"{text}\"", StringComparison.Ordinal);
                Assert.True(start >= 0, text);
                int next = xml.IndexOf("type=\"book\"", xml.IndexOf('>', start), StringComparison.Ordinal);
                int end = next < 0 ? xml.Length : xml.LastIndexOf("<div", next, StringComparison.Ordinal);

                var r = await tool.FetchPassageAsync(new PassageRequest(
                    book, new NavigationReference.Page(PageEdition.Myanmar, number, volume, text), MaxChars: 200));
                int windowEnd = r.NextCursor ?? xml.Length;
                Assert.True(windowEnd > start && windowEnd <= end + 4000,
                    $"{book} page {volume}.{number} in {text}: window ends at {windowEnd}, the text is {start}-{end}");
                checkedPages++;
            }
        }
        Assert.True(checkedPages > 0, $"{book} has no page that two texts share");
    }
}
