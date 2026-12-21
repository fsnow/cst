using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using CST;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Navigation
{
    /// <summary>Links between texts without divs whose numbering restarts go to ¶N inside the chapter being read (#174).</summary>
    public class LinkByChapterTests
    {
        private static readonly LinkText Target = new("t.xml");

        // An unnumbered opening, chapters 1-3 (2 starting mid-page), an unnumbered closing, then a second run 1-2.
        // Devanagari digits: "\u0967." is "1.".
        private const string Xml =
            "<body><p rend=\"chapter\">Opening</p><pb ed=\"M\" n=\"0.0001\"/><p n=\"1\">x</p>" +
            "<p rend=\"chapter\">\u0967. One</p><p n=\"2\">x</p>" +
            "<pb ed=\"M\" n=\"0.0002\"/><p n=\"3\">x</p><p rend=\"chapter\">\u0968. Two</p><p n=\"4\">x</p>" +
            "<pb ed=\"M\" n=\"0.0003\"/><p rend=\"chapter\">(\u0969) Three</p><p n=\"5\">x</p>" +
            "<p rend=\"chapter\">Closing</p><p n=\"6\">x</p>" +
            "<pb ed=\"M\" n=\"0.0004\"/><p rend=\"chapter\">Second opening</p>" +
            "<p rend=\"chapter\">1. One again</p><pb ed=\"M\" n=\"0.0005\"/><p rend=\"chapter\">2. Two again</p></body>";

        private static readonly BookMarkers Markers = BookMarkers.Build(Xml);

        private static int At(string text) => Xml.IndexOf(text, System.StringComparison.Ordinal);

        // Chapters 1-3, numbered 1-6, then chapter 4, where the numbering restarts at 1.
        private const string Restart =
            "<body><pb ed=\"M\" n=\"0.0001\"/><p rend=\"chapter\">1. a</p><p n=\"1\">x</p><p n=\"2\">x</p>" +
            "<p rend=\"chapter\">2. b</p><p n=\"3\">x</p><p n=\"5\">x</p>" +
            "<pb ed=\"M\" n=\"0.0002\"/><p rend=\"chapter\">3. c</p><p n=\"6\">x</p>" +
            "<pb ed=\"M\" n=\"0.0003\"/><p rend=\"chapter\">4. d</p><p n=\"1\">x</p>" +
            "<pb ed=\"M\" n=\"0.0004\"/><p n=\"2\">x</p></body>";

        private static string? InChapter(int chapter, int? n, string xml = Restart) =>
            LinkLanding.ByChapter(Target, BookMarkers.Build(xml), chapter, n).Anchor;

        [Theory]
        [InlineData(1, 2, "para2")]     // the paragraph itself, where it is the first with its number
        [InlineData(2, 5, "para5")]
        [InlineData(2, 4, "para3")]     // a number the chapter lacks: the nearest ¶ before it there
        [InlineData(3, 9, "para6")]
        [InlineData(4, 1, "M0.0003")]   // the second ¶1: the page it starts on, since para1 finds the first
        [InlineData(4, 2, "M0.0004")]
        public void Paragraph_N_inside_chapter_K(int chapter, int n, string anchor)
        {
            Assert.Equal(anchor, InChapter(chapter, n));
        }

        [Fact]
        public void A_number_below_every_paragraph_of_the_chapter_opens_its_heading()
        {
            // Chapter 3 holds only ¶6: ¶2 is not there, and none is before it there.
            Assert.Equal("M0.0002", InChapter(3, 2));
        }

        [Fact]
        public void A_chapter_the_target_skips_opens_the_end_of_the_one_before()
        {
            var xml = "<body><pb ed=\"M\" n=\"0.0001\"/><p rend=\"chapter\">1. a</p><p n=\"1\">x</p><p n=\"4\">x</p>" +
                      "<pb ed=\"M\" n=\"0.0002\"/><p rend=\"chapter\">3. c</p><p n=\"9\">x</p></body>";
            Assert.Equal("para4", InChapter(2, 7, xml));
        }

        [Fact]
        public void Chapter_0_is_the_opening_before_chapter_1()
        {
            var xml = "<body><p rend=\"chapter\">Opening</p><p n=\"1\">x</p><pb ed=\"M\" n=\"0.0001\"/>" +
                      "<p rend=\"chapter\">1. a</p><p n=\"1\">x</p></body>";
            Assert.Equal("para1", InChapter(0, 1, xml));
            Assert.Null(InChapter(0, 5, Restart));   // a text with no opening: its start
        }

        [Fact]
        public void In_a_work_of_several_the_paragraph_anchor_names_the_work()
        {
            var xml = "<body><div id=\"a\" type=\"book\"><p rend=\"chapter\">1. a</p><p n=\"1\">x</p></div>" +
                      "<div id=\"b\" type=\"book\"><p rend=\"chapter\">1. a</p><p n=\"1\">x</p></div></body>";
            Assert.Equal("para1_b", LinkLanding.ByChapter(new LinkText("t.xml", "b"), BookMarkers.Build(xml), 1, 1).Anchor);
        }

        [Theory]
        [InlineData(1, "M0.0001")]
        [InlineData(2, "M0.0002")]   // the page in effect at the heading, which starts mid-page
        [InlineData(3, "M0.0003")]
        [InlineData(9, "M0.0003")]   // past the last chapter: the last
        public void Chapter_N_opens_the_page_its_heading_is_on(int n, string anchor)
        {
            Assert.Equal(anchor, LinkLanding.ByChapter(Target, Markers, n).Anchor);
        }

        [Fact]
        public void The_first_run_of_chapters_is_the_one_landed_in()
        {
            // "1. One again" in the second run is on page 4, not landed on.
            Assert.Equal("M0.0001", LinkLanding.ByChapter(Target, Markers, 1).Anchor);
        }

        [Fact]
        public void A_chapter_the_target_skips_opens_the_nearest_before()
        {
            var xml = "<body><pb ed=\"M\" n=\"0.0001\"/><p rend=\"chapter\">1. a</p><pb ed=\"M\" n=\"0.0002\"/>" +
                      "<p rend=\"chapter\">3. c</p></body>";
            Assert.Equal("M0.0001", LinkLanding.ByChapter(Target, BookMarkers.Build(xml), 2).Anchor);
        }

        [Fact]
        public void Chapter_0_or_none_opens_the_text_s_start()
        {
            Assert.Null(LinkLanding.ByChapter(Target, Markers, 0).Anchor);
            Assert.Equal("w", LinkLanding.ByChapter(new LinkText("t.xml", "w"), Markers, 0).Anchor);
            Assert.Null(LinkLanding.ByChapter(Target, BookMarkers.Build("<body><p>x</p></body>"), 2).Anchor);
        }

        [Fact]
        public void A_heading_before_any_page_opens_the_text_s_start()
        {
            var xml = "<body><p rend=\"chapter\">1. a</p><pb ed=\"M\" n=\"0.0001\"/><p rend=\"chapter\">2. b</p></body>";
            Assert.Null(LinkLanding.ByChapter(Target, BookMarkers.Build(xml), 1).Anchor);
        }

        [Fact]
        public void In_a_work_of_several_the_anchor_names_the_work()
        {
            // Both works number their pages from 1; the anchor is the page's id in the second.
            var xml = "<body><div id=\"a\" type=\"book\"><pb ed=\"M\" n=\"0.0001\"/><p rend=\"chapter\">1. a</p></div>" +
                      "<div id=\"b\" type=\"book\"><pb ed=\"M\" n=\"0.0001\"/><p rend=\"chapter\">1. a</p></div></body>";
            Assert.Equal("M0.0001_b", LinkLanding.ByChapter(new LinkText("t.xml", "b"), BookMarkers.Build(xml), 1).Anchor);
        }

        [Theory]
        [InlineData("Opening", 0)]
        [InlineData("\u0967. One", 1)]
        [InlineData("<p n=\"3\">", 1)]     // below chapter 1, on the page where chapter 2 starts
        [InlineData("\u0968. Two", 2)]
        [InlineData("(\u0969) Three", 3)]
        [InlineData("Closing", 3)]          // an unnumbered heading after a chapter keeps its number
        [InlineData("<p n=\"6\">", 3)]
        [InlineData("Second opening", 0)]   // an unnumbered heading before "1." opens a run
        [InlineData("2. Two again", 2)]
        public void The_chapter_being_read_is_the_last_heading_s_number(string at, int chapter)
        {
            Assert.Equal(chapter, LinkLanding.ChapterAt(Markers, At(at), null));
        }

        [Fact]
        public void Only_a_pair_listed_goes_by_chapter_in_either_direction()
        {
            var pairs = new List<(string, string)> { ("a.xml", "b.xml#w") };
            Assert.True(LinkLanding.GoesByChapter("a.xml", "b.xml#w", pairs));
            Assert.True(LinkLanding.GoesByChapter("b.xml#w", "a.xml", pairs));
            Assert.False(LinkLanding.GoesByChapter("a.xml", "b.xml", pairs));
            Assert.False(LinkLanding.GoesByChapter("a.xml", "c.xml", pairs));
        }

        [Fact]
        public void Land_goes_by_chapter_only_when_given_the_reader_s_chapter()
        {
            var targets = new[] { (Target, Markers) };
            var none = new Dictionary<string, int>();
            Assert.Equal("M0.0002", LinkLanding.Land(targets, 1, new string[0], none, readerChapter: 2).Anchor);
            Assert.Equal("para4", LinkLanding.Land(targets, 4, new string[0], none, readerChapter: 2).Anchor);
            Assert.Equal("para1", LinkLanding.Land(targets, 1, new string[0], none, readerChapter: null).Anchor);
        }

        [Theory]
        [InlineData(4, 2)]      // below chapter 2's heading, on the page where it starts: the page alone says chapter 1
        [InlineData(3, 1)]      // above it on the same page
        [InlineData(null, 1)]   // no paragraph number: the page's break
        [InlineData(5, 3)]
        public void The_reader_is_placed_by_page_and_paragraph(int? paragraph, int chapter)
        {
            var pos = CST.Avalonia.ViewModels.BookDisplayViewModel.ReaderPosition(Markers, paragraph == 5 ? "3" : "2", null, paragraph, null);
            Assert.Equal(chapter, LinkLanding.ChapterAt(Markers, pos!.Value, null));
        }

        [Fact]
        public void An_unresolved_page_places_no_reader()
        {
            Assert.Null(CST.Avalonia.ViewModels.BookDisplayViewModel.ReaderPosition(Markers, "*", null, 4, null));
        }

        [Theory]
        [InlineData("\u0967\u0968. x", 12)]
        [InlineData("12. x", 12)]
        [InlineData("(\u0969) x", 3)]
        [InlineData("Opening", null)]
        [InlineData("\u0967\u0968 x", null)]   // a number not followed by "." or ")" is not a chapter number
        public void A_heading_s_number(string text, int? number)
        {
            Assert.Equal(number, LinkLanding.LeadingNumber(text));
        }

        // ---- The corpus [observed, 2026-12-21] ----

        private static BookMarkers Corpus(string file) =>
            BookMarkers.Build(File.ReadAllText(Path.Combine(InstalledCorpus.Directory, file), Encoding.Unicode));

        [CorpusFact]
        public void Every_pair_listed_is_two_books()
        {
            foreach (var (a, b) in Books.LinkByChapter)
                foreach (var text in new[] { a, b })
                    Assert.Contains(Books.Inst, x => x.FileName == LinkText.Parse(text).File);
        }

        [CorpusTheory]
        [InlineData("vin05t.nrf.xml", null, 34)]
        [InlineData("vin08t.nrf.xml", null, 34)]
        [InlineData("abh06t.nrf.xml", "abh06t_1", 24)]
        [InlineData("abh08t.nrf.xml", null, 24)]
        public void Each_chapter_lands_on_the_page_its_own_heading_is_on(string file, string? div, int chapters)
        {
            // Recomputed from the text for every chapter, not only pinned: between the landed page's break and the
            // next break in the same text there is a heading that starts with that chapter's number.
            var markers = Corpus(file);
            var pages = markers.PagesWithDivisions(PageEdition.Myanmar).Where(p => div is null || p.Div == div).ToList();
            var headings = markers.ChapterHeadings().Where(h => div is null || h.Book == div).ToList();
            for (int k = 1; k <= chapters; k++)
            {
                var anchor = LinkLanding.ByChapter(new LinkText(file, div), markers, k).Anchor;
                var heading = headings.First(h => LinkLanding.LeadingNumber(h.Text) == k);
                if (anchor is null || anchor == div)
                {
                    // No page before the heading: the text's start, and no page break comes before it there.
                    Assert.DoesNotContain(pages, p => markers.PositionOfPageIn(PageEdition.Myanmar, p.Volume, p.Number, p.Div) < heading.Position);
                    continue;
                }
                var raw = anchor.Substring(1).Split('_')[0];
                int i = pages.FindIndex(p => markers.TryGetPageAnchor(PageEdition.Myanmar, p.Volume, p.Number, p.Div, out var r) && r == raw);
                Assert.True(i >= 0, $"{file} chapter {k}: {anchor} is not a page");
                int from = markers.PositionOfPageIn(PageEdition.Myanmar, pages[i].Volume, pages[i].Number, pages[i].Div);
                int to = i + 1 < pages.Count
                    ? markers.PositionOfPageIn(PageEdition.Myanmar, pages[i + 1].Volume, pages[i + 1].Number, pages[i + 1].Div)
                    : int.MaxValue;
                Assert.True(from <= heading.Position && heading.Position < to,
                    $"{file} chapter {k}: heading at {heading.Position} is not on {anchor} ({from}-{to})");
            }
        }

        [CorpusTheory]
        [InlineData("vin05t.nrf.xml", null, 1, "M0.0001")]
        [InlineData("vin05t.nrf.xml", null, 10, "M0.0046")]
        [InlineData("vin05t.nrf.xml", null, 34, "M0.0413")]
        [InlineData("vin08t.nrf.xml", null, 1, "M1.0011")]
        [InlineData("vin08t.nrf.xml", null, 34, "M2.0295")]
        [InlineData("abh06t.nrf.xml", "abh06t_1", 2, "M0.0019_abh06t_1")]
        [InlineData("abh06t.nrf.xml", "abh06t_1", 24, "M0.0180_abh06t_1")]
        [InlineData("abh08t.nrf.xml", null, 2, "M0.0019")]     // the purāṇaṭīkā's, not the abhinavaṭīkā's
        [InlineData("abh08t.nrf.xml", null, 11, "M0.0110")]
        public void Pinned_pages(string file, string? div, int chapter, string anchor)
        {
            Assert.Equal(anchor, LinkLanding.ByChapter(new LinkText(file, div), Corpus(file), chapter).Anchor);
        }

        [CorpusTheory]
        [InlineData("vin08t.nrf.xml", null, "vin05t.nrf.xml", null)]
        [InlineData("vin05t.nrf.xml", null, "vin08t.nrf.xml", null)]
        [InlineData("abh08t.nrf.xml", null, "abh06t.nrf.xml", "abh06t_1")]
        public void Where_the_number_is_the_first_of_its_kind_the_link_is_the_paragraph_itself(
            string fromFile, string? fromDiv, string toFile, string? toDiv)
        {
            // Every numbered paragraph of the reader's text, read from its own position: wherever the target holds the
            // number in the same chapter as its first copy, the link opens that paragraph by its own anchor - what
            // landing by number did before, and as precise.
            var from = Corpus(fromFile);
            var to = Corpus(toFile);
            var target = new LinkText(toFile, toDiv);
            int checkedCount = 0;
            foreach (var p in from.ParagraphsBetween(0, int.MaxValue).Where(p => p.Exact))
            {
                int chapter = LinkLanding.ChapterAt(from, p.Position, fromDiv);
                var copies = to.AllParagraphs(p.First, toDiv).Where(c => c.Exact).ToList();
                if (copies.Count == 0) continue;
                var first = copies[0];
                if (LinkLanding.ChapterAt(to, first.Position, toDiv) != chapter) continue;
                Assert.Equal(first.Anchor, LinkLanding.ByChapter(target, to, chapter, p.First).Anchor);
                checkedCount++;
            }
            Assert.True(checkedCount > 200, $"only {checkedCount} paragraphs checked");
        }

        [CorpusTheory]
        [InlineData("vin05t.nrf.xml", 1, "M0.0413")]   // chapter 34 restarts at 1: para1 would open chapter 1
        [InlineData("vin05t.nrf.xml", 3, "M0.0421")]
        [InlineData("vin05t.nrf.xml", 20, "M0.0434")]
        [InlineData("vin08t.nrf.xml", 3, "M2.0303")]
        [InlineData("vin08t.nrf.xml", 10, "M2.0322")]
        public void Chapter_34_lands_on_the_page_of_its_own_copy(string file, int n, string anchor)
        {
            Assert.Equal(anchor, LinkLanding.ByChapter(new LinkText(file), Corpus(file), 34, n).Anchor);
        }

        [CorpusFact]
        public void The_Abhidhammavatara_s_first_paragraphs_open_the_purana_tika_not_the_abhinava_tika()
        {
            // The purāṇaṭīkā numbers from ¶8; ¶1-7 exist only in the abhinavaṭīkā, where landing by number sent them.
            var abh08t = Corpus("abh08t.nrf.xml");
            for (int n = 1; n <= 7; n++)
                Assert.Null(LinkLanding.ByChapter(new LinkText("abh08t.nrf.xml"), abh08t, 1, n).Anchor);
            Assert.Equal("para8", LinkLanding.ByChapter(new LinkText("abh08t.nrf.xml"), abh08t, 1, 8).Anchor);
        }

        [CorpusFact]
        public void Every_link_from_the_Abhidhammavatara_opens_the_purana_tika()
        {
            // By number alone, a link from 530 of its 1416 numbered paragraphs opened the abhinavaṭīkā [observed,
            // 2026-12-21]: the purāṇaṭīkā has ranges ("14-5") and skips numbers that the abhinavaṭīkā has exactly. Each
            // landing here is resolved as the page does (the first a[name], a page's name) to a position, which must be
            // before the abhinavaṭīkā's first chapter heading, its Ganthārambhakathāvaṇṇanā.
            var abh06t = Corpus("abh06t.nrf.xml");
            var abh08t = Corpus("abh08t.nrf.xml");
            var target = new LinkText("abh08t.nrf.xml");
            var all = abh08t.ParagraphsBetween(0, int.MaxValue);
            int abhinava = abh08t.ChapterHeadings()[24].Position;
            Assert.Null(LinkLanding.LeadingNumber(abh08t.ChapterHeadings()[24].Text));
            int count = 0;
            foreach (var p in abh06t.ParagraphsBetween(0, int.MaxValue).Where(p => p.DivIds.Contains("abh06t_1")))
            {
                int chapter = LinkLanding.ChapterAt(abh06t, p.Position, "abh06t_1");
                var anchor = LinkLanding.ByChapter(target, abh08t, chapter, p.First).Anchor;
                int at = anchor is null ? 0
                    : anchor.StartsWith("para") ? all.First(q => q.Anchor == anchor).Position
                    : abh08t.PositionOfPageIn(PageEdition.Myanmar, int.Parse(anchor.Substring(1, anchor.IndexOf('.') - 1)),
                        int.Parse(anchor.Substring(anchor.IndexOf('.') + 1)), null);
                Assert.True(at >= 0 && at < abhinava, $"¶{p.RawNumber} (chapter {chapter}) opens {anchor}, at {at}");
                count++;
            }
            Assert.Equal(1416, count);
        }

        [CorpusFact]
        public void Chapter_1_of_the_purana_tika_has_no_page_before_it_so_opens_the_top()
        {
            Assert.Null(LinkLanding.ByChapter(new LinkText("abh08t.nrf.xml"), Corpus("abh08t.nrf.xml"), 1).Anchor);
        }

        [CorpusTheory]
        [InlineData("vin08t.nrf.xml", null, 34, 35)]
        [InlineData("vin05t.nrf.xml", null, 34, 35)]
        [InlineData("abh06t.nrf.xml", "abh06t_1", 24, 25)]
        [InlineData("abh08t.nrf.xml", null, 24, 49)]
        public void Reading_each_chapter_s_heading_gives_its_number(string file, string? div, int last, int headingCount)
        {
            // Every heading reads as its own number, the unnumbered ones as the opening (0) or the chapter before
            // (vin08t's Nigamanakathā); the abhinavaṭīkā in abh08t counts 0-24 again.
            var markers = Corpus(file);
            var headings = markers.ChapterHeadings().Where(h => div is null || h.Book == div).ToList();
            Assert.Equal(headingCount, headings.Count);
            var read = headings.Select(h => LinkLanding.ChapterAt(markers, h.Position, div)).ToList();
            for (int i = 0; i < headings.Count; i++)
                if (LinkLanding.LeadingNumber(headings[i].Text) is int n) Assert.Equal(n, read[i]);
            Assert.Equal(last, read.Max());
            Assert.Equal(last, read[^1]);
        }
    }
}
