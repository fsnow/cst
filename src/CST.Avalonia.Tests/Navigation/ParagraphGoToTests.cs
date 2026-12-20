using System.Linq;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Navigation
{
    /// <summary>
    /// Go To with a paragraph number that repeats within a book (#447 step 3): the section being read first, then
    /// each section around it out to the whole book; one paragraph at the first level holding the number is the
    /// target, several are offered.
    /// </summary>
    public class ParagraphGoToTests
    {
        // Numbering restarts per chapter. Chapter 2 holds a vagga; chapter 3 holds only paragraph 1.
        private const string Book =
            "<div type=\"book\" id=\"kn1\"><head rend=\"book\">Khuddaka</head>" +
            "<div type=\"chapter\" id=\"kn1_1\"><head rend=\"chapter\">One</head><p n=\"1\">a</p><p n=\"2\">b</p></div>" +
            "<div type=\"chapter\" id=\"kn1_2\"><head rend=\"chapter\">Two</head><p n=\"1\">c</p>" +
            "<div type=\"vagga\" id=\"kn1_2_1\"><head rend=\"title\">Two-A</head><p n=\"2\">d</p><p n=\"3\">e</p></div></div>" +
            "<div type=\"chapter\" id=\"kn1_3\"><head rend=\"chapter\">Three</head><p n=\"1\">f</p></div>" +
            "</div>";

        private static ParagraphGoToResult Go(string xml, int n, string? section) =>
            ParagraphGoTo.Resolve(BookMarkers.Build(xml), n, section);

        [Fact]
        public void A_number_in_the_section_being_read_goes_there()
        {
            var r = Go(Book, 1, "kn1_2");

            Assert.Equal("para1_kn1_2", r.Anchor);
            Assert.Empty(r.Candidates);
        }

        [Fact]
        public void A_number_not_in_the_innermost_section_is_looked_for_in_the_one_around_it()
        {
            // Reading in the vagga kn1_2_1; paragraph 1 is not there, and chapter kn1_2 holds exactly one.
            Assert.Equal("para1_kn1_2", Go(Book, 1, "kn1_2_1").Anchor);
        }

        [Fact]
        public void Several_matches_at_the_first_level_that_holds_the_number_are_offered()
        {
            // Reading in chapter 3, which has no paragraph 2; the book has two, in chapter 1 and in vagga kn1_2_1.
            var r = Go(Book, 2, "kn1_3");

            Assert.Null(r.Anchor);
            Assert.Equal(new[] { "para2_kn1_1", "para2_kn1_2_1" }, r.Candidates.Select(c => c.Anchor).ToArray());
            // Named by the headings inside the level the search stopped at (the book), outermost first.
            Assert.Equal(new[] { "One" }, r.Candidates[0].Headings.ToArray());
            Assert.Equal(new[] { "Two", "Two-A" }, r.Candidates[1].Headings.ToArray());
        }

        [Fact]
        public void A_number_that_occurs_once_in_the_book_is_gone_to_from_anywhere()
        {
            Assert.Equal("para3_kn1_2_1", Go(Book, 3, "kn1_1").Anchor);
        }

        [Fact]
        public void With_no_section_known_the_whole_book_is_searched()
        {
            var r = Go(Book, 1, null);

            Assert.Null(r.Anchor);
            Assert.Equal(3, r.Candidates.Count);
        }

        [Fact]
        public void A_section_the_book_does_not_have_searches_the_whole_book()
        {
            Assert.Equal(3, Go(Book, 1, "kn9_9").Candidates.Count);
        }

        [Fact]
        public void A_number_the_book_lacks_is_reported_not_found()
        {
            var r = Go(Book, 99, "kn1_1");

            Assert.False(r.Found);
            Assert.Null(r.Anchor);
            Assert.Empty(r.Candidates);
        }

        [Fact]
        public void A_number_repeated_within_one_section_goes_to_its_first()
        {
            // [fsnow, 2026-11-22: "First instance is fine in those cases."]
            var xml = "<div id=\"kn14_16\"><p n=\"223\">a</p><p n=\"224\">b</p><p n=\"223\">c</p></div>";

            var r = Go(xml, 223, null);

            Assert.Equal("para223_kn14_16", r.Anchor);
            Assert.Empty(r.Candidates);
        }

        [Fact]
        public void Overlapping_ranges_in_one_section_are_one_place_not_a_choice()
        {
            // abh08t.nrf has "45-6" then "46-7", and no div ids; s0501a.att has "4-5" and "5-6" in one section.
            Assert.Equal("para45-6", Go("<p n=\"45-6\">a</p><p n=\"46-7\">b</p>", 46, null).Anchor);
            Assert.Equal("para4-5_s_7", Go("<div id=\"s_7\"><p n=\"4-5\">a</p><p n=\"5-6\">b</p></div>", 5, "s_7").Anchor);
        }

        [Fact]
        public void A_section_holding_the_number_only_inside_a_range_is_offered()
        {
            // abh01a.att, 6: exact in one section, only inside "1-6" in another. [fsnow, 2026-12-19: "yes"]
            var xml = "<div id=\"a_1\"><p n=\"6\">x</p></div><div id=\"a_2\"><p n=\"1-6\">y</p></div>";

            var r = Go(xml, 6, null);

            Assert.Equal(new[] { "para6_a_1", "para1-6_a_2" }, r.Candidates.Select(c => c.Anchor).ToArray());
        }

        [Fact]
        public void Within_one_section_the_exact_number_beats_a_range_that_covers_it()
        {
            // abh03a.att's "7-10" before a standalone 7 (#446).
            var xml = "<div id=\"a_1\"><p n=\"7-10\">x</p><p n=\"7\">y</p></div>";

            Assert.Equal("para7_a_1", Go(xml, 7, null).Anchor);
        }

        [Fact]
        public void A_book_without_sections_goes_to_the_first_of_a_repeated_number()
        {
            // No div tells the repeats apart and no anchor addresses the second, so there is nothing to offer.
            Assert.Equal("para1", Go("<p n=\"1\">a</p><p n=\"1\">b</p>", 1, null).Anchor);
        }

        [Fact]
        public void A_number_inside_a_ranged_paragraph_goes_to_the_range_by_its_written_number()
        {
            // The page's anchor is "para" + @n as written.
            var xml = "<div type=\"book\" id=\"vin2\"><p n=\"16-26\">a</p></div>";

            Assert.Equal("para16-26_vin2", Go(xml, 20, "vin2").Anchor);
        }

        [Fact]
        public void In_a_multi_volume_the_sub_book_being_read_is_searched_first()
        {
            var xml =
                "<div type=\"book\" id=\"an5\"><div id=\"an5_1\"><p n=\"1\">a</p></div></div>" +
                "<div type=\"book\" id=\"an6\"><div id=\"an6_1\"><p n=\"1\">b</p></div>" +
                "<div id=\"an6_2\"><p n=\"9\">c</p></div></div>";

            // Reading in an6_2; paragraph 1 is not in that section but is once in the sub-book around it.
            Assert.Equal("para1_an6_1", Go(xml, 1, "an6_2").Anchor);
        }

        [Fact]
        public void A_candidate_whose_sections_have_no_heading_is_named_by_the_nearest_heading_above()
        {
            var xml =
                "<div id=\"b\"><head>Book</head>" +
                "<div id=\"b_1\"><p n=\"1\">a</p></div>" +
                "<div id=\"b_2\"><head>Second</head><p n=\"1\">b</p></div></div>";

            var r = Go(xml, 1, null);

            Assert.Equal(new[] { "Book" }, r.Candidates[0].Headings.ToArray());
            Assert.Equal(new[] { "Second" }, r.Candidates[1].Headings.ToArray());
        }
    }
}
