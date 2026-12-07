using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CST.Avalonia.Models;
using CST.Avalonia.Services;
using CST.Avalonia.Services.Tools;
using CST.Conversion;
using CST.Navigation;
using CST.Tools;
using Moq;
using Xunit;

namespace CST.Avalonia.Tests.Tools
{
    /// <summary>
    /// End-to-end tests for the passage tool: resolve a paragraph reference to a start position in a temp
    /// UTF-16 book, read a bounded window, report citation refs + cursors. Script.Devanagari (identity).
    /// </summary>
    public class PassageToolTests
    {
        private static ISettingsService Settings(string dir)
        {
            var m = new Mock<ISettingsService>();
            m.SetupGet(s => s.Settings).Returns(new Settings { XmlBooksDirectory = dir });
            return m.Object;
        }

        private const string Xml =
            "<body><div id=\"dn1\" type=\"book\">" +
            "<pb ed=\"V\" n=\"1.0001\"/>" +
            "<p rend=\"bodytext\" n=\"5\">alpha bravo\u0964 charlie delta\u0964 echo foxtrot\u0964</p>" +
            "</div></body>";

        [Fact]
        public async Task FetchPassage_by_paragraph_returns_window_with_refs()
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                const string book = "s0101m.mul.xml";
                await File.WriteAllTextAsync(Path.Combine(dir, book), Xml, Encoding.Unicode);

                var tool = new PassageTool(Settings(dir));
                var r = await tool.FetchPassageAsync(new PassageRequest(
                    book, new NavigationReference.Paragraph(5), MaxChars: 15, OutputScript: Script.Devanagari));

                Assert.Contains("alpha", r.Text);
                Assert.Equal(5, r.ParagraphNumber);
                Assert.Equal("dn1", r.ParagraphBookCode);
                Assert.Equal("paragraph 5 (dn1)", r.NormalizedReference);
                Assert.Contains(r.Pages, p => p.Edition == PageEdition.Vri && p.Volume == 1 && p.Number == 1);
                Assert.NotNull(r.NextCursor);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        // A book with no paragraph numbers, as 15 corpus books are (#1193): only page breaks place the text. Each
        // break sits as it does in the corpus, one word into a paragraph and after any heading.
        private const string PageOnlyXml =
            "<body><p rend=\"centre\">title\u0964</p>" +
            "<p rend=\"bodytext\">zulu <pb ed=\"M\" n=\"0.0001\"/>alpha bravo\u0964 charlie delta\u0964</p>" +
            "<p rend=\"subhead\">rubric</p>" +
            "<p rend=\"bodytext\">echo <pb ed=\"M\" n=\"0.0002\"/>foxtrot golf\u0964 hotel india\u0964</p>" +
            "<p rend=\"bodytext\">juliet kilo\u0964</p>" +
            "<p rend=\"subhead\">caption</p>" +
            "<p rend=\"bodytext\">lima <pb ed=\"M\" n=\"0.0003\"/>mike november\u0964 oscar papa\u0964</p>" +
            "<p rend=\"bodytext\">quebec romeo\u0964</p>" +
            "</body>";

        private static async Task<PassageResult> FetchFromPageOnlyBook(PassageRequest request)
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                await File.WriteAllTextAsync(Path.Combine(dir, request.BookId), PageOnlyXml, Encoding.Unicode);
                return await new PassageTool(Settings(dir)).FetchPassageAsync(request);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public async Task FetchPassage_by_page_opens_at_the_paragraph_its_break_falls_in_and_runs_on()
        {
            // #1193: the window opens at the start of the paragraph the page's break falls in, so not
            // mid-sentence, and runs on for the budget rather than stopping at the next break: in e0901n-e0907n a
            // break marks each printed line, and the text below the readout's page is what is on screen.
            var r = await FetchFromPageOnlyBook(new PassageRequest(
                "e0901n.nrf.xml", new NavigationReference.Page(PageEdition.Myanmar, 2, 0),
                MaxChars: 2400, OutputScript: Script.Devanagari));

            Assert.StartsWith("echo foxtrot", r.Text);
            Assert.DoesNotContain("rubric", r.Text);  // the heading before the page's paragraph
            Assert.DoesNotContain("delta", r.Text);
            Assert.Contains("caption", r.Text);
            Assert.EndsWith("quebec romeo\u0964", r.Text);
            Assert.Null(r.ParagraphNumber);

            // Cited by the range of pages it covers: it opens in page 1's last paragraph.
            Assert.Equal("Myanmar pages 1-3", r.NormalizedReference);
            Assert.Equal(new[] { 1, 2, 3 }, r.Pages.Select(p => p.Number));
        }

        // "dhamma" in the corpus script, which is what a Latin selection is converted to before it is searched for.
        private const string Dhamma = "\u0927\u092E\u094D\u092E";

        private static async Task<PassageResult> SelectOnPage2(string xml)
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-sel-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                await File.WriteAllTextAsync(Path.Combine(dir, "e0901n.nrf.xml"), xml, Encoding.Unicode);
                return await new PassageTool(Settings(dir)).FetchPassageAsync(new PassageRequest(
                    "e0901n.nrf.xml", new NavigationReference.Page(PageEdition.Myanmar, 2, 0),
                    MaxChars: 2400, OutputScript: Script.Devanagari, SelectionText: "dhamma"));
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public async Task A_selection_above_the_page_break_is_found()
        {
            // The words before the break in its paragraph can be on screen too. Not found from the break over the
            // text the window shows, the search tries again from where the window opens, before running on down
            // the section, where a later copy of the words sits beyond the window.
            var filler = string.Concat(Enumerable.Repeat("filler words\u0964 ", 300));
            var xml = "<body><p rend=\"bodytext\">aa\u0964 <pb ed=\"M\" n=\"0.0001\"/>bb\u0964</p>" +
                      $"<p rend=\"bodytext\">{Dhamma} cc <pb ed=\"M\" n=\"0.0002\"/>dd\u0964</p>" +
                      $"<p rend=\"bodytext\">{filler}</p>" +
                      $"<p rend=\"bodytext\">{Dhamma} ff\u0964</p></body>";

            var r = await SelectOnPage2(xml);

            Assert.Contains("cc", r.Text);         // built around the occurrence above the break
            Assert.DoesNotContain("ff", r.Text);
        }

        [Fact]
        public async Task A_copy_after_the_page_break_beats_one_in_the_lead_in_above_it()
        {
            // The lead-in is usually above the viewport: the page readout is the last break at or before its top.
            // So where the words occur on both sides of the break, the copy after it is the one on screen.
            var xml = "<body><p rend=\"bodytext\">zz <pb ed=\"M\" n=\"0.0001\"/>yy\u0964</p>" +
                      $"<p rend=\"bodytext\">{Dhamma} aa\u0964 b1\u0964 b2\u0964 b3\u0964 b4\u0964 " +
                      $"<pb ed=\"M\" n=\"0.0002\"/>x1\u0964 x2\u0964 x3\u0964 {Dhamma} ee\u0964</p></body>";

            var r = await SelectOnPage2(xml);

            Assert.Contains("ee", r.Text);
            Assert.DoesNotContain("aa", r.Text);
        }

        [Fact]
        public async Task FetchPassage_by_a_page_the_book_does_not_have_finds_nothing()
        {
            var r = await FetchFromPageOnlyBook(new PassageRequest(
                "e0901n.nrf.xml", new NavigationReference.Page(PageEdition.Myanmar, 99, 0)));

            Assert.Equal("", r.Text);
            Assert.Equal("reference not found", r.NormalizedReference);
        }

        [Fact]
        public async Task A_paragraph_window_keeps_its_paragraph_citation()
        {
            // Citing by page is for page references only: a paragraph book's window is unchanged.
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                const string book = "s0101m.mul.xml";
                await File.WriteAllTextAsync(Path.Combine(dir, book), Xml, Encoding.Unicode);
                var r = await new PassageTool(Settings(dir)).FetchPassageAsync(new PassageRequest(
                    book, new NavigationReference.Paragraph(5), MaxChars: 2400, OutputScript: Script.Devanagari));

                Assert.Equal("paragraph 5 (dn1)", r.NormalizedReference);
                Assert.Contains("foxtrot", r.Text);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public void A_page_citation_with_a_gap_is_not_called_a_range()
        {
            // #914's rule, applied to pages: a range is a claim about everything between its ends. A window over
            // e0907n's extracts covers 1.25, 1.26, 1.30 ... and must not read as every page from 1.25 to 1.30.
            var pages = new[]
            {
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, 1, 25),
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, 1, 26),
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, 1, 30),
            };
            Assert.Equal("Myanmar page 1.25 through Myanmar page 1.30, not a continuous range",
                PassageTool.DescribePages(PageEdition.Myanmar, pages));

            // A change of volume is not a straight run either.
            var acrossVolumes = new[]
            {
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, 1, 300),
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, 2, 1),
            };
            Assert.Equal("Myanmar page 1.300 through Myanmar page 2.1, not a continuous range",
                PassageTool.DescribePages(PageEdition.Myanmar, acrossVolumes));
        }

        // A book with neither paragraph numbers nor page breaks, as e0608n and e0701n are (#1193): the app numbers
        // its passages, here per chapter and counted, since nothing is printed.
        private const string VerseOnlyXml =
            "<body><p rend=\"centre\">namo</p>" +
            "<p rend=\"chapter\">1. one</p>" +
            "<p rend=\"gatha1\">alpha bravo\u0964</p><p rend=\"gathalast\">charlie delta\u0965</p>" +
            "<p rend=\"bodytext\">echo foxtrot\u0964</p>" +
            "<p rend=\"chapter\">2. two</p>" +
            "<p rend=\"bodytext\">golf hotel\u0964</p>" +
            "<p rend=\"gatha1\">india juliet\u0964</p><p rend=\"gathalast\">kilo lima\u0965</p>" +
            "<p rend=\"bodytext\">mike november\u0964</p>" +
            "</body>";

        private static async Task<PassageResult> FetchFromVerseOnlyBook(PassageRequest request)
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-verse-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                await File.WriteAllTextAsync(Path.Combine(dir, request.BookId), VerseOnlyXml, Encoding.Unicode);
                return await new PassageTool(Settings(dir)).FetchPassageAsync(request);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public async Task FetchPassage_by_verse_opens_at_that_verse_and_is_cited_by_the_verses_it_covers()
        {
            var r = await FetchFromVerseOnlyBook(new PassageRequest(
                "e0701n.nrf.xml", new NavigationReference.Verse(2, 2), MaxChars: 2400, OutputScript: Script.Devanagari));

            Assert.StartsWith("india juliet", r.Text);
            Assert.DoesNotContain("golf", r.Text);
            Assert.Contains("mike november", r.Text);
            Assert.Null(r.ParagraphNumber);
            Assert.Equal("chapter 2, passages 2-3 (numbered by the app)", r.NormalizedReference);
        }

        [Fact]
        public async Task A_window_from_the_start_of_a_book_numbered_by_the_app_is_cited_by_its_verses()
        {
            // Not "start of book": every window of such a book names what it covers, however it was asked for.
            var r = await FetchFromVerseOnlyBook(new PassageRequest(
                "e0701n.nrf.xml", new NavigationReference.WholeBook(), MaxChars: 2400, OutputScript: Script.Devanagari));

            Assert.Equal(
                "chapter 1, passage 1 through chapter 2, passage 3, not a continuous range (numbered by the app)",
                r.NormalizedReference);
        }

        [Fact]
        public async Task A_verse_the_book_does_not_have_finds_nothing()
        {
            var r = await FetchFromVerseOnlyBook(new PassageRequest(
                "e0701n.nrf.xml", new NavigationReference.Verse(9, 2)));

            Assert.Equal("", r.Text);
            Assert.Equal("reference not found", r.NormalizedReference);
        }

        [Fact]
        public async Task A_selection_in_a_book_numbered_by_the_app_is_found_from_the_verse()
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-verse-sel-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // The selected words in the verse after the one on screen, and again far beyond it: the window is
                // built around the first copy from the verse on, the one on screen.
                var filler = string.Concat(Enumerable.Repeat("filler words\u0964 ", 300));
                var xml = VerseOnlyXml
                    .Replace("india juliet", Dhamma + " juliet")
                    .Replace("</body>", $"<p rend=\"bodytext\">{filler}</p><p rend=\"bodytext\">{Dhamma} oscar\u0964</p></body>");
                await File.WriteAllTextAsync(Path.Combine(dir, "e0701n.nrf.xml"), xml, Encoding.Unicode);
                var r = await new PassageTool(Settings(dir)).FetchPassageAsync(new PassageRequest(
                    "e0701n.nrf.xml", new NavigationReference.Verse(1, 2), MaxChars: 2400,
                    OutputScript: Script.Devanagari, SelectionText: "dhamma"));

                Assert.Contains(Dhamma + " juliet", r.Text);
                Assert.DoesNotContain("oscar", r.Text);
                // The context around a selection runs a few sentences each way, and with no div markup in such a
                // book nothing stops it at a chapter heading, so here it reaches back into chapter 1. The
                // citation names what it covers either way.
                Assert.EndsWith("(numbered by the app)", r.NormalizedReference);
                Assert.Contains("chapter 2, passage", r.NormalizedReference);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        // e0608n's shape (#1193): an unnumbered opening stanza, printed verse numbers, every verse ending with
        // the same refrain, an unnumbered coda.
        private static string PrintedVerseBook()
        {
            static string Num(int n) => "\u0965" + string.Concat(n.ToString().Select(c => (char)('\u0966' + (c - '0')))) + "\u0965";
            var sb = new StringBuilder("<body><p rend=\"chapter\">title</p>");
            sb.Append($"<p rend=\"gatha1\">opening stanza {Dhamma}\u0964</p><p rend=\"gathalast\">opening close\u0965</p>");
            for (int i = 1; i <= 12; i++)
                sb.Append($"<p rend=\"gatha1\">line{i} words\u0964</p><p rend=\"gathalast\">{Dhamma} refrain{Num(i)}</p>");
            sb.Append("<p rend=\"gatha1\">coda first\u0964</p><p rend=\"gathalast\">coda last\u0965</p></body>");
            return sb.ToString();
        }

        private static async Task<PassageResult> FetchFromPrintedVerseBook(PassageRequest request)
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-printed-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                await File.WriteAllTextAsync(Path.Combine(dir, request.BookId), PrintedVerseBook(), Encoding.Unicode);
                return await new PassageTool(Settings(dir)).FetchPassageAsync(request);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public async Task A_refrain_selected_in_one_verse_is_read_in_that_verse_not_the_first_copy()
        {
            // The adversarial review's case: every verse ends with the same words, so a search from any earlier
            // verse finds an earlier copy. Asked by the selection's own verse, the window holds that verse.
            var r = await FetchFromPrintedVerseBook(new PassageRequest(
                "e0608n.nrf.xml", new NavigationReference.Verse(9), MaxChars: 300,
                OutputScript: Script.Devanagari, SelectionText: "dhamma"));

            Assert.Contains("line9 words", r.Text);
            Assert.DoesNotContain("line2 ", r.Text);
            var m = System.Text.RegularExpressions.Regex.Match(r.NormalizedReference, @"^verses? (\d+)(?:-(\d+))?$");
            Assert.True(m.Success, r.NormalizedReference);
            int from = int.Parse(m.Groups[1].Value), to = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : from;
            Assert.InRange(9, from, to);
        }

        [Fact]
        public async Task Above_the_first_verse_the_window_opens_at_the_start_and_holds_the_opening_stanza()
        {
            var r = await FetchFromPrintedVerseBook(new PassageRequest(
                "e0608n.nrf.xml", new NavigationReference.Verse(0), MaxChars: 300, OutputScript: Script.Devanagari));

            Assert.StartsWith("title", r.Text);
            Assert.Contains("opening stanza", r.Text);
            Assert.StartsWith("1 unnumbered verse before verse", r.NormalizedReference);

            // And a selection in the stanza is found there.
            var s = await FetchFromPrintedVerseBook(new PassageRequest(
                "e0608n.nrf.xml", new NavigationReference.Verse(0), MaxChars: 300,
                OutputScript: Script.Devanagari, SelectionText: "dhamma"));
            Assert.Contains("opening stanza", s.Text);
        }

        [Fact]
        public async Task The_coda_after_the_last_verse_is_cited_as_unnumbered_verses_never_as_the_start_of_the_book()
        {
            var last = await FetchFromPrintedVerseBook(new PassageRequest(
                "e0608n.nrf.xml", new NavigationReference.Verse(12), MaxChars: 2400, OutputScript: Script.Devanagari));
            Assert.Equal("verse 12 and 1 unnumbered verse after it", last.NormalizedReference);

            // Paging on past the last verse: the window holds only the coda.
            var coda = await FetchFromPrintedVerseBook(new PassageRequest(
                "e0608n.nrf.xml", Cursor: PrintedVerseBook().IndexOf("coda first"), MaxChars: 2400,
                OutputScript: Script.Devanagari));
            Assert.Equal("1 unnumbered verse after verse 12", coda.NormalizedReference);
        }

        [Theory]
        [InlineData(0, 23, 0, 23, "Myanmar page 23")]
        [InlineData(2, 105, 2, 106, "Myanmar pages 2.105-2.106")]
        public void Page_citations_name_the_pages_the_window_covers(
            int volume, int number, int endVolume, int endNumber, string expected)
        {
            var pages = new[]
            {
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, volume, number),
                new CST.Search.SnippetPageRef(PageEdition.Vri, 1, 9),   // another edition: not cited
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, endVolume, endNumber),
            }.Distinct().ToArray();

            Assert.Equal(expected, PassageTool.DescribePages(PageEdition.Myanmar, pages));
        }

        [Fact]
        public async Task FetchPassage_missing_book_returns_empty()
        {
            var tool = new PassageTool(Settings("/nonexistent"));
            var r = await tool.FetchPassageAsync(new PassageRequest("x.xml", new NavigationReference.WholeBook()));

            Assert.Equal("", r.Text);
            Assert.Null(r.NextCursor);
        }

        [Fact]
        public async Task FetchPassage_rejects_a_bookId_outside_the_catalog_no_arbitrary_read()
        {
            // #301: a bookId that isn't an exact catalog file name must never be opened — an ABSOLUTE path makes
            // Path.Combine discard the corpus dir, so without the catalog guard this would read an arbitrary file.
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-trav-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var secret = Path.Combine(Path.GetTempPath(), "cst-secret-" + Guid.NewGuid().ToString("N") + ".txt");
            await File.WriteAllTextAsync(secret, "SECRETDATA", Encoding.Unicode);
            try
            {
                var tool = new PassageTool(Settings(dir));

                var abs = await tool.FetchPassageAsync(new PassageRequest(secret, new NavigationReference.WholeBook()));
                Assert.Equal("unknown book", abs.NormalizedReference);
                Assert.Equal("", abs.Text);                    // file never read
                Assert.DoesNotContain("SECRET", abs.Text);

                var rel = await tool.FetchPassageAsync(new PassageRequest("../../etc/hosts", new NavigationReference.WholeBook()));
                Assert.Equal("unknown book", rel.NormalizedReference);
            }
            finally
            {
                try { File.Delete(secret); } catch { }
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
