using System;
using System.IO;
using System.Linq;
using System.Text;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Search
{
    /// <summary>
    /// The verse numbers the app gives a book with neither paragraph numbers nor page breaks (#1193). The scheme
    /// is an agent's [suggestion]: the maintainer chose "verse numbers generated in the app" and deferred the
    /// details. See <see cref="GeneratedVerses"/>.
    /// </summary>
    public class GeneratedVersesTests
    {
        // Devanagari, escaped as the repo requires: a double danda, the digits 1, 2 and 3, a danda.
        private const string DD = "\u0965";
        private const string D = "\u0964";
        private static string N(int n) => DD + new string(n.ToString().Select(c => (char)('\u0966' + (c - '0'))).ToArray()) + DD;

        private static string P(string rend, string text) => $"<p rend=\"{rend}\">{text}</p>\n";

        // e0608n's shape [observed, 2026-12-06]: an unnumbered opening stanza, verses closing on a printed
        // number, a mid-verse line marked gathalast, a number on a line marked gatha1, an unnumbered coda.
        private static readonly string PrintedBook =
            "<body>" + P("centre", "namo") + P("chapter", "title") +
            P("gatha1", "open a" + D) + P("gathalast", "open b" + DD) +
            P("gatha1", "one a" + D) + P("gathalast", "one b" + N(1)) +
            P("gatha1", "two a" + D) + P("gathalast", "two b" + D) + P("gathalast", "two c" + N(2)) +
            P("gatha1", "three a" + D) + P("gatha1", "three b" + N(3)) +
            P("gatha1", "coda a" + D) + P("gathalast", "coda b" + DD) +
            "</body>";

        // e0701n's shape: chapters, verse runs of two to four lines, prose paragraphs, a subhead.
        private static readonly string CountedBook =
            "<body>" + P("centre", "namo") + P("book", "name") +
            P("chapter", "1. one") +
            P("gatha1", "v1a" + D) + P("gathalast", "v1b" + DD) +
            P("bodytext", "prose one" + D) +
            P("chapter", "2. two") +
            P("bodytext", "prose two" + D) + P("subhead", "sub") +
            P("gatha1", "v2a" + D) + P("gatha2", "v2b" + D) + P("gatha3", "v2c" + D) + P("gathalast", "v2d" + DD) +
            P("bodytext", "prose three" + D) +
            "</body>";

        private static string Text(string xml, GeneratedVerse u) =>
            System.Text.RegularExpressions.Regex.Replace(xml.Substring(u.Start, u.End - u.Start), "<[^>]*>", "|");

        [Fact]
        public void A_centered_last_line_ends_its_verse()
        {
            var xml = "<body>" + P("chapter", "t") +
                P("gatha1", "c1a" + D) + P("gathacentrelast", "c1b" + DD) +
                P("gatha1", "c2a" + D) + P("gathacentrelast", "c2b" + DD) + "</body>";
            var v = GeneratedVerses.Build(xml)!;

            Assert.True(v.AllVerse);
            Assert.Equal(2, v.Units.Count);
            Assert.Contains("c1b", Text(xml, v.Units[0]));
            Assert.Contains("c2b", Text(xml, v.Units[1]));
        }

        [Fact]
        public void Printed_numbers_are_used_where_the_book_prints_them()
        {
            var v = GeneratedVerses.Build(PrintedBook)!;

            Assert.True(v.Printed);
            Assert.True(v.AllVerse);
            Assert.False(v.Chaptered);
            Assert.Equal(new[] { 1, 2, 3 }, v.Units.Select(u => u.Number));
        }

        [Fact]
        public void A_printed_verse_runs_from_the_end_of_the_last_to_the_line_with_its_number()
        {
            var v = GeneratedVerses.Build(PrintedBook)!;

            Assert.Contains("one a", Text(PrintedBook, v.Units[0]));
            Assert.DoesNotContain("open", Text(PrintedBook, v.Units[0]));   // the unnumbered opening is not verse 1
            Assert.Contains("two a", Text(PrintedBook, v.Units[1]));        // a mid-verse gathalast does not end it
            Assert.Contains("two c", Text(PrintedBook, v.Units[1]));
            Assert.Contains("three a", Text(PrintedBook, v.Units[2]));      // a number on a gatha1 line ends it
            Assert.DoesNotContain("coda", Text(PrintedBook, v.Units[2]));
        }

        [Fact]
        public void Without_printed_numbers_the_app_counts_verses_and_prose_per_chapter()
        {
            var v = GeneratedVerses.Build(CountedBook)!;

            Assert.False(v.Printed);
            Assert.False(v.AllVerse);
            Assert.True(v.Chaptered);
            Assert.Equal("passage", v.UnitName);
            Assert.Equal(new[] { (1, 1), (1, 2), (2, 1), (2, 2), (2, 3) }, v.Units.Select(u => (u.Chapter, u.Number)));

            Assert.Contains("v1a", Text(CountedBook, v.Units[0]));
            Assert.Contains("v1b", Text(CountedBook, v.Units[0]));
            Assert.Contains("v2a", Text(CountedBook, v.Units[3]));
            Assert.Contains("v2d", Text(CountedBook, v.Units[3]));             // a four-line verse is one unit
        }

        [Fact]
        public void A_book_of_verse_alone_with_one_heading_is_one_run_of_verses()
        {
            var xml = "<body>" + P("chapter", "t") + P("gatha1", "a" + D) + P("gathalast", "b" + DD) +
                      P("gatha1", "c" + D) + P("gathalast", "d" + DD) + "</body>";
            var v = GeneratedVerses.Build(xml)!;

            Assert.False(v.Chaptered);
            Assert.Equal("verse", v.UnitName);
            Assert.Equal("verse 2", v.Name(v.Units[1]));
            Assert.Equal("2", v.Label(v.Units[1]));
            Assert.Equal("cstverse-2", v.AnchorName(v.Units[1]));
        }

        [Fact]
        public void Labels_name_and_find_by_chapter()
        {
            var v = GeneratedVerses.Build(CountedBook)!;

            Assert.Equal("2.3", v.Label(v.Units[4]));
            Assert.Equal("chapter 2, passage 3", v.Name(v.Units[4]));
            Assert.Same(v.Units[4], v.Find(3, 2));
            Assert.Null(v.Find(3, 1));

            Assert.True(GeneratedVerses.TryParseLabel("2.3", out var c, out var n));
            Assert.Equal((2, 3), (c, n));
            Assert.True(GeneratedVerses.TryParseLabel("312", out c, out n));
            Assert.Equal((0, 312), (c, n));
            Assert.False(GeneratedVerses.TryParseLabel("*", out _, out _));
            // "0" is the readout above the first verse: before it, number 0.
            Assert.True(GeneratedVerses.TryParseLabel(GeneratedVerses.BeforeFirstLabel, out c, out n));
            Assert.Equal((0, 0), (c, n));
            Assert.False(GeneratedVerses.TryParseLabel("1.0", out _, out _));
            Assert.False(GeneratedVerses.TryParseLabel(null, out _, out _));
        }

        [Fact]
        public void A_citation_is_a_range_only_where_the_numbers_run_straight_through()
        {
            var v = GeneratedVerses.Build(CountedBook)!;
            var u = v.Units;

            Assert.Equal("chapter 2, passage 2 (numbered by the app)", v.Describe(u[3].Start, u[3].End));
            Assert.Equal("chapter 2, passages 1-3 (numbered by the app)", v.Describe(u[2].Start, u[4].End));
            // Across a chapter, where the count restarts (#914).
            Assert.Equal(
                "chapter 1, passage 2 through chapter 2, passage 1, not a continuous range (numbered by the app)",
                v.Describe(u[1].Start, u[2].End));
            // A heading alone overlaps no unit, and is placed by its neighbour, never as "start of book".
            Assert.Equal("before chapter 1, passage 1 (numbered by the app)", v.Describe(0, u[0].Start));
            Assert.Equal("after chapter 2, passage 3 (numbered by the app)", v.Describe(u[4].End, CountedBook.Length));
        }

        [Fact]
        public void Unnumbered_verses_at_the_edges_of_a_window_are_counted()
        {
            var v = GeneratedVerses.Build(PrintedBook)!;
            var u = v.Units;

            Assert.Equal("1 unnumbered verse before verses 1-3 and 1 unnumbered verse after them",
                v.Describe(0, PrintedBook.Length));
            Assert.Equal("verse 3 and 1 unnumbered verse after it", v.Describe(u[2].Start, PrintedBook.Length));
            // A window in the coda alone, and in the headings alone.
            Assert.Equal("1 unnumbered verse after verse 3", v.Describe(u[2].End, PrintedBook.Length));
            Assert.Equal("before verse 1", v.Describe(0, PrintedBook.IndexOf("<p rend=\"gatha1\"")));
        }

        [Fact]
        public void Printed_numbers_are_cited_without_the_apps_mark()
        {
            var v = GeneratedVerses.Build(PrintedBook)!;
            Assert.Equal("verses 1-3", v.Describe(v.Units[0].Start, v.Units[2].End));
        }

        [Fact]
        public void Only_a_book_with_neither_paragraph_numbers_nor_page_breaks_is_numbered()
        {
            Assert.NotNull(BookMarkers.Build(CountedBook).Verses);
            Assert.Null(BookMarkers.Build(CountedBook.Replace("<p rend=\"bodytext\">prose one", "<p rend=\"bodytext\" n=\"1\">prose one")).Verses);
            Assert.Null(BookMarkers.Build(CountedBook.Replace("prose one", "prose <pb ed=\"M\" n=\"0.0001\"/>one")).Verses);
            Assert.Null(BookMarkers.Build("<body>" + P("centre", "x") + "</body>").Verses);   // nothing to number
        }

        // ---- Against the installed corpus -------------------------------------------------------------

        private static string Corpus(string book) =>
            File.ReadAllText(Path.Combine(InstalledCorpus.Directory, book), Encoding.Unicode);

        [CorpusFact]
        public void E0608n_is_numbered_by_its_printed_verse_numbers_1_to_1225()
        {
            // [observed, 2026-12-06] Every verse but an opening stanza and a two-verse coda ends on a printed
            // number, 1 to 1225, with none missing.
            var xml = Corpus("e0608n.nrf.xml");
            var v = BookMarkers.Build(xml).Verses!;

            Assert.True(v.Printed);
            Assert.False(v.Chaptered);
            Assert.Equal(Enumerable.Range(1, 1225), v.Units.Select(u => u.Number));
        }

        [CorpusFact]
        public void E0701n_is_counted_in_passages_across_its_five_chapters()
        {
            var xml = Corpus("e0701n.nrf.xml");
            var v = BookMarkers.Build(xml).Verses!;

            Assert.False(v.Printed);
            Assert.True(v.Chaptered);
            Assert.Equal("passage", v.UnitName);
            Assert.Equal(new[] { 1, 2, 3, 4, 5 }, v.Units.Select(u => u.Chapter).Distinct());
            // Each chapter counts from 1 without a gap.
            foreach (var chapter in v.Units.GroupBy(u => u.Chapter))
                Assert.Equal(Enumerable.Range(1, chapter.Count()), chapter.Select(u => u.Number));
        }
    }
}
