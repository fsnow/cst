using System.Linq;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Search
{
    public class BookMarkersTests
    {
        [Fact]
        public void DistinctBookCodes_lists_each_sub_book_once_in_order()
        {
            // A Multi book: paragraphs live under <div type="book" id="..."> sub-books (#266).
            var xml =
                "<div type=\"book\" id=\"an5\"><p n=\"1\">a</p><p n=\"2\">b</p></div>" +
                "<div type=\"book\" id=\"an6\"><p n=\"1\">c</p></div>" +
                "<div type=\"book\" id=\"an7\"><p n=\"1\">d</p><p n=\"2\">e</p></div>";

            var codes = BookMarkers.Build(xml).DistinctBookCodes();

            Assert.Equal(new[] { "an5", "an6", "an7" }, codes);   // first-appearance order, de-duplicated
        }

        // ---- Page positions, for books without paragraph numbers (#1193) ----

        [Fact]
        public void HasParagraphs_tells_a_book_without_paragraph_numbers_apart()
        {
            Assert.True(BookMarkers.Build("<p n=\"1\">a</p>").HasParagraphs);
            Assert.False(BookMarkers.Build("<pb ed=\"M\" n=\"0.0001\"/><p rend=\"bodytext\">a</p>").HasParagraphs);
        }

        [Fact]
        public void PositionOfPage_finds_a_page_by_volume_and_number()
        {
            var xml = "<pb ed=\"M\" n=\"1.0005\"/>a<pb ed=\"M\" n=\"2.0005\"/>b<pb ed=\"V\" n=\"0.0005\"/>c";
            var m = BookMarkers.Build(xml);

            Assert.Equal(xml.IndexOf("<pb ed=\"M\" n=\"2.0005\"/>"), m.PositionOfPage(PageEdition.Myanmar, 5, 2));
            Assert.Equal(xml.IndexOf("<pb ed=\"V\""), m.PositionOfPage(PageEdition.Vri, 5));
            Assert.Equal(-1, m.PositionOfPage(PageEdition.Myanmar, 6, 1));
            Assert.Equal(-1, m.PositionOfPage(PageEdition.Pts, 5, 0));

            // Page 5 is in two Myanmar volumes, so a number with no volume is ambiguous, not the first match.
            Assert.Equal(-1, m.PositionOfPage(PageEdition.Myanmar, 5));
        }

        [Fact]
        public void BookDivs_lists_a_work_without_numbered_paragraphs_which_DistinctBookCodes_misses()
        {
            // vin04t: the Kaṅkhāvitaraṇī-aṭṭhakathā (vin04t_3) has no numbered paragraph, yet a reader in it is in that
            // work, and the Links menu needs to know so. Book divs nested in another book div are not works. (#174)
            var xml =
                "<div type=\"book\" id=\"w1\"><p n=\"1\">a</p></div>" +
                "<div type=\"book\" id=\"w3\"><div type=\"book\" id=\"w3x\"><p rend=\"bodytext\">b</p></div></div>";
            var m = BookMarkers.Build(xml);
            Assert.Equal(new[] { "w1", "w3" }, m.BookDivs());
            Assert.Equal(new[] { "w1" }, m.DistinctBookCodes());
        }

        [Fact]
        public void DistinctBookCodes_is_empty_for_a_non_multi_book()
        {
            // No enclosing book div → paragraphs carry no sub-book code.
            var xml = "<div type=\"chapter\" id=\"c1\"><p n=\"1\">a</p><p n=\"2\">b</p></div>";
            Assert.Empty(BookMarkers.Build(xml).DistinctBookCodes());
        }

        // ---- Ranged paragraph @n (#446) ------------------------------------------------------------

        // 3,618 paragraphs across 87 of the 217 corpus files carry a non-integer @n. They used to fail
        // int.TryParse and be dropped from the index, which did not produce a MISSING citation but a WRONG
        // one: the lookup answered with the last paragraph it had indexed, i.e. the one before the block.

        [Theory]
        [InlineData("21", 21, 21)]           // the ordinary case, 97% of the corpus
        [InlineData("16-26", 16, 26)]        // a full range - vin02t.tik.xml
        [InlineData("196-7", 196, 197)]      // ABBREVIATED tail: 196..197, not 196..7
        [InlineData("266-7-8", 266, 268)]    // vin11t.nrf.xml; the next numbered paragraph there is 269
        [InlineData("292-3-6", 292, 296)]    // s0105t.nrf.xml; followed by 297
        [InlineData("18-19-20", 18, 20)]     // e0812n.nrf.xml, unabbreviated list form
        public void A_paragraph_number_spans_every_form_the_corpus_uses(string n, int first, int last)
        {
            Assert.True(BookMarkers.TryParseParagraphSpan(n, out var f, out var l));
            Assert.Equal(first, f);
            Assert.Equal(last, l);
        }

        [Fact]
        public void The_abbreviated_tail_is_expanded_not_taken_literally()
        {
            // The distinction the whole rule turns on. Read literally, "196-7" is a span from 196 down to 7
            // and would swallow 189 paragraphs; read as an abbreviation it is 196..197. 1,518 paragraphs use
            // this form, so getting it backwards would be worse than the bug being fixed.
            BookMarkers.TryParseParagraphSpan("196-7", out var f, out var l);

            Assert.Equal(196, f);
            Assert.Equal(197, l);
            Assert.Equal(2, l - f + 1);
        }

        [Theory]
        [InlineData("179-", 179, 179)]   // e0812n.nrf.xml - a real corpus typo; 179 is still a real paragraph
        public void A_trailing_hyphen_keeps_its_number_rather_than_being_dropped(string n, int first, int last)
        {
            // Discarding it would reintroduce exactly the defect this fixes: a paragraph missing from the
            // index means the NEXT lookup answers with an earlier one and calls it correct.
            Assert.True(BookMarkers.TryParseParagraphSpan(n, out var f, out var l));
            Assert.Equal(first, f);
            Assert.Equal(last, l);
        }

        [Theory]
        [InlineData("-")]        // e1207n.nrf.xml - a bare hyphen, no number at all
        [InlineData("")]
        [InlineData("   ")]
        [InlineData(null)]
        [InlineData("iv")]       // no digits: not a paragraph number we understand
        public void A_value_with_no_number_is_not_indexed(string? n)
        {
            Assert.False(BookMarkers.TryParseParagraphSpan(n, out _, out _));
        }

        [Fact]
        public void A_hit_inside_a_ranged_paragraph_is_no_longer_attributed_to_the_one_before_it()
        {
            // The reported bug, as a sequence. vin02t.tik.xml runs 13, 15, 16-26, 35 - so every hit inside
            // the range used to be reported as paragraph 15, a different paragraph, with nothing to signal
            // that anything had been approximated.
            var xml = "<p n=\"13\">a</p><p n=\"15\">b</p><p n=\"16-26\">TARGET</p><p n=\"35\">d</p>";
            var markers = BookMarkers.Build(xml);

            var pos = xml.IndexOf("TARGET");

            Assert.Equal(16, markers.RefsAt(pos).Number);   // was 15
        }

        [Fact]
        public void Every_number_inside_a_range_addresses_the_paragraph_that_contains_it()
        {
            // PositionOfParagraph returned -1 for any N inside a range, so addressing into these 3,618
            // paragraphs failed outright rather than landing slightly off.
            var xml = "<p n=\"15\">b</p><p n=\"16-26\">TARGET</p><p n=\"35\">d</p>";
            var markers = BookMarkers.Build(xml);
            var expected = xml.IndexOf("<p n=\"16-26\"");

            foreach (var n in new[] { 16, 20, 26 })
                Assert.Equal(expected, markers.PositionOfParagraph(n));

            Assert.Equal(-1, markers.PositionOfParagraph(27));   // past the range - still not there
            Assert.Equal(-1, markers.PositionOfParagraph(14));   // between 13 and 15 - still not there
        }

        [Fact]
        public void A_ranged_paragraph_keeps_its_sub_book_code()
        {
            // Multi books resolve a paragraph number within a sub-book; a ranged paragraph must not lose that
            // qualification on the way into the index.
            var xml = "<div type=\"book\" id=\"an5\"><p n=\"16-26\">TARGET</p></div>";
            var markers = BookMarkers.Build(xml);

            var refs = markers.RefsAt(xml.IndexOf("TARGET"));

            Assert.Equal(16, refs.Number);
            Assert.Equal("an5", refs.BookCode);
            Assert.Equal(xml.IndexOf("<p"), markers.PositionOfParagraph(20, "an5"));
            Assert.Equal(-1, markers.PositionOfParagraph(20, "an6"));
        }

        [Fact]
        public void A_backwards_span_is_read_as_a_typo_and_keeps_only_its_opening_number()
        {
            // abh05t.nrf.xml carries n="706-608" between 703-705 and 709-710, so the intent is 706-708 and
            // the 6 is a slip. Swapping the ends would invent a 99-paragraph block from a digit error, and
            // that block would then shadow every real paragraph from 608 to 705.
            Assert.True(BookMarkers.TryParseParagraphSpan("706-608", out var f, out var l));

            Assert.Equal(706, f);
            Assert.Equal(706, l);
        }

        [Fact]
        public void A_standalone_paragraph_beats_a_range_that_merely_covers_its_number()
        {
            // In 36 corpus files a ranged paragraph spans numbers that also exist in their own right —
            // abh03a.att.xml has 1,445 such overlaps. Handing those to the range would be worse than the -1
            // this returned before the fix: confidently wrong rather than absent.
            var xml = "<p n=\"7-10\">RANGE</p><p n=\"8\">EXACT</p>";
            var markers = BookMarkers.Build(xml);

            Assert.Equal(xml.IndexOf("<p n=\"8\""), markers.PositionOfParagraph(8));   // not the range
            Assert.Equal(xml.IndexOf("<p n=\"7-10\""), markers.PositionOfParagraph(9)); // only inside it
        }

        // ---- Pages across a span (#561) ---------------------------------------------------------------

        // /v1/occurrences reports the page at the HIT; /v1/passage reported the page at its window START.
        // For a window crossing a page break those are different pages, so the same text carried two
        // citations and nothing in either response said so. Measured across the corpus before the fix:
        // 1,881 of 12,508 sampled cursors disagreed.

        private const string TwoPages =
            "<pb ed=\"M\" n=\"1.10\"/>AAAA<p n=\"1\">first</p>" +
            "<pb ed=\"M\" n=\"1.11\"/>BBBB<p n=\"2\">second</p>" +
            "<pb ed=\"M\" n=\"1.12\"/>CCCC";

        [Fact]
        public void A_window_that_crosses_a_page_break_reports_both_pages()
        {
            var markers = BookMarkers.Build(TwoPages);

            // Ends AT the third break's tag, not at its text: the <pb/> opens before the characters that
            // follow it, so ending at "CCCC" would legitimately include page 12 as well.
            var pages = markers.PagesAcross(0, TwoPages.IndexOf("<pb ed=\"M\" n=\"1.12\"/>"));

            Assert.Equal(new[] { 10, 11 }, pages.Select(p => p.Number));
        }

        [Fact]
        public void The_first_page_is_the_one_the_window_opens_on()
        {
            // A caller reading only pages[0] must see exactly what it saw before this change.
            var markers = BookMarkers.Build(TwoPages);
            var start = TwoPages.IndexOf("BBBB");

            Assert.Equal(11, markers.PagesAcross(start, TwoPages.Length).First().Number);
            Assert.Equal(markers.RefsAt(start).Pages.First().Number,
                         markers.PagesAcross(start, TwoPages.Length).First().Number);
        }

        [Fact]
        public void A_window_within_one_page_reports_exactly_that_page()
        {
            var markers = BookMarkers.Build(TwoPages);
            var start = TwoPages.IndexOf("AAAA");

            var pages = markers.PagesAcross(start, start + 2);

            Assert.Equal(10, Assert.Single(pages).Number);
        }

        [Fact]
        public void The_hit_page_is_always_among_the_pages_of_a_window_containing_it()
        {
            // #561's invariant, stated directly: whatever occurrences cites for a hit must appear in what
            // passage cites for a window covering that hit. Verified across 12,508 corpus cursors; this
            // pins it at the unit level so a regression fails here first.
            var markers = BookMarkers.Build(TwoPages);
            var hit = TwoPages.IndexOf("second");

            var atHit = markers.RefsAt(hit).Pages;
            var across = markers.PagesAcross(0, TwoPages.Length);

            Assert.All(atHit, h => Assert.Contains(across, a =>
                a.Edition == h.Edition && a.Volume == h.Volume && a.Number == h.Number));
        }

        [Fact]
        public void A_break_exactly_at_the_exclusive_end_belongs_to_the_next_window()
        {
            // end is exclusive, so a page opening at it is the NEXT window's first page. Including it here
            // would make consecutive windows both claim the same page and overstate each one's extent.
            var markers = BookMarkers.Build(TwoPages);
            var secondBreak = TwoPages.IndexOf("<pb ed=\"M\" n=\"1.11\"/>");

            Assert.Equal(new[] { 10 }, markers.PagesAcross(0, secondBreak).Select(p => p.Number));
        }

        [Fact]
        public void An_empty_or_backwards_span_still_reports_the_page_it_starts_on()
        {
            var markers = BookMarkers.Build(TwoPages);
            var start = TwoPages.IndexOf("BBBB");

            Assert.Equal(11, Assert.Single(markers.PagesAcross(start, start)).Number);
            Assert.Equal(11, Assert.Single(markers.PagesAcross(start, start - 50)).Number);
        }

        [Fact]
        public void Editions_are_grouped_and_each_keeps_its_reading_order()
        {
            // A book whose numbering RESTARTS mid-volume must not have its pages re-sorted numerically —
            // that is #546's twelve, and re-ordering would report them out of reading sequence.
            var xml = "<pb ed=\"V\" n=\"1.5\"/><pb ed=\"M\" n=\"1.9\"/>a" +
                      "<pb ed=\"M\" n=\"1.3\"/>b<pb ed=\"V\" n=\"1.6\"/>c";
            var markers = BookMarkers.Build(xml);

            var pages = markers.PagesAcross(0, xml.Length);

            Assert.Equal(new[] { PageEdition.Vri, PageEdition.Vri, PageEdition.Myanmar, PageEdition.Myanmar },
                         pages.Select(p => p.Edition));
            Assert.Equal(new[] { 9, 3 }, pages.Where(p => p.Edition == PageEdition.Myanmar).Select(p => p.Number));
        }

        [Fact]
        public void An_edition_first_appearing_inside_the_span_can_take_the_first_slot()
        {
            // The case that makes "[0] is the page the passage starts on" FALSE, and the reason the doc
            // comment now says so. Myanmar has a break before the window; Vri does not, so Vri contributes
            // only the break inside it — and edition order puts Vri first. The entry at [0] therefore names
            // a page the window's opening text is not on. Callers must read the list, or filter to the
            // edition they mean. (fable review)
            var xml = "aaaa<pb ed=\"M\" n=\"1.1\"/>bbbb<pb ed=\"V\" n=\"2.7\"/>cccc";
            var markers = BookMarkers.Build(xml);
            var start = xml.IndexOf("bbbb");

            var atStart = markers.RefsAt(start).Pages;
            var across = markers.PagesAcross(start, xml.Length);

            Assert.Equal(PageEdition.Myanmar, Assert.Single(atStart).Edition);
            Assert.Equal(PageEdition.Vri, across.First().Edition);      // NOT the same as RefsAt's first
            Assert.Contains(across, p => p.Edition == PageEdition.Myanmar && p.Number == 1);
        }

        // ---- Sections: a paragraph number qualified by an enclosing div (#447) -----------------------

        // Khuddakapāṭha-shaped: the printed numbering restarts in each chapter.
        private const string Sectioned =
            "<div type=\"book\" id=\"kn1\">" +
            "<div type=\"chapter\" id=\"kn1_1\"><p n=\"1\">a</p><p n=\"2\">b</p></div>" +
            "<div type=\"chapter\" id=\"kn1_2\"><p n=\"1\">c</p>" +
            "<div type=\"vagga\" id=\"kn1_2_1\"><p n=\"2\">d</p></div></div>" +
            "</div>";

        [Fact]
        public void A_repeated_number_lists_every_paragraph_it_could_mean_with_its_section()
        {
            var matches = BookMarkers.Build(Sectioned).FindParagraph(1);

            Assert.Equal(new[] { "kn1_1", "kn1_2" }, matches.Select(m => m.SectionId).ToArray());
            Assert.All(matches, m => Assert.Equal("kn1", m.BookCode));
        }

        [Fact]
        public void A_section_qualifier_picks_out_one_paragraph()
        {
            var xml = Sectioned;
            var markers = BookMarkers.Build(xml);

            var matches = markers.FindParagraph(1, "kn1_2");

            Assert.Single(matches);
            Assert.Equal(xml.IndexOf("<p n=\"1\">c", System.StringComparison.Ordinal), matches[0].Position);
            Assert.Equal(matches[0].Position, markers.PositionOfParagraph(1, "kn1_2"));
        }

        [Fact]
        public void Any_enclosing_div_qualifies_not_only_the_innermost()
        {
            var markers = BookMarkers.Build(Sectioned);

            // kn1_2 encloses paragraph 2 in kn1_2_1, and is enough to pick it out.
            var matches = markers.FindParagraph(2, "kn1_2");

            Assert.Single(matches);
            Assert.Equal("kn1_2_1", matches[0].SectionId);   // the section is still the innermost div
        }

        [Fact]
        public void The_qualifier_matches_case_insensitively_and_the_section_keeps_the_documents_casing()
        {
            var matches = BookMarkers.Build(Sectioned).FindParagraph(1, "KN1_1");

            Assert.Equal("kn1_1", Assert.Single(matches).SectionId);
        }

        [Fact]
        public void A_qualifier_that_encloses_no_such_paragraph_finds_nothing()
        {
            var markers = BookMarkers.Build(Sectioned);

            Assert.Empty(markers.FindParagraph(2, "kn1_9"));
            Assert.Equal(-1, markers.PositionOfParagraph(2, "kn1_9"));
        }

        [Fact]
        public void A_bare_number_still_answers_with_the_first_paragraph()
        {
            // Unchanged on purpose: the AI assistant passes the reader's bare paragraph number, and refusing a
            // repeated one would break it until the reader reports its section (#447 step 2, #596).
            var xml = Sectioned;

            Assert.Equal(xml.IndexOf("<p n=\"1\">a", System.StringComparison.Ordinal),
                BookMarkers.Build(xml).PositionOfParagraph(1));
        }

        [Fact]
        public void A_sub_book_code_still_qualifies_in_a_multi_book()
        {
            var xml =
                "<div type=\"book\" id=\"an5\"><p n=\"1\">a</p></div>" +
                "<div type=\"book\" id=\"an6\"><p n=\"1\">c</p></div>";

            Assert.Equal(xml.IndexOf("<p n=\"1\">c", System.StringComparison.Ordinal),
                BookMarkers.Build(xml).PositionOfParagraph(1, "an6"));
        }

        [Fact]
        public void A_match_carries_its_written_number_its_divs_and_the_anchor_that_addresses_it()
        {
            var match = Assert.Single(BookMarkers.Build(Sectioned).FindParagraph(2, "kn1_2"));

            Assert.Equal("2", match.RawNumber);
            Assert.Equal(new[] { "kn1", "kn1_2", "kn1_2_1" }, match.DivIds.ToArray());
            Assert.Equal("para2_kn1_2_1", match.Anchor);
        }

        [Fact]
        public void A_ranged_match_is_addressed_by_its_number_as_written()
        {
            var match = Assert.Single(BookMarkers.Build("<p n=\"16-26\">x</p>").FindParagraph(20));

            Assert.Equal("para16-26", match.Anchor);
        }

        [Fact]
        public void EnclosingDivs_lists_a_divs_ancestors_and_itself_outermost_first()
        {
            var markers = BookMarkers.Build(Sectioned);

            Assert.Equal(new[] { "kn1", "kn1_2", "kn1_2_1" }, markers.EnclosingDivs("kn1_2_1").ToArray());
            Assert.Empty(markers.EnclosingDivs("kn9"));
        }

        [Fact]
        public void A_divs_heading_is_its_own_first_head_without_notes_or_tags()
        {
            var markers = BookMarkers.Build(
                "<div id=\"a\"><div id=\"a_1\"><head rend=\"chapter\">One <note>a note</note><hi rend=\"bold\">two</hi>\n  three</head>" +
                "<head>Second head</head><p n=\"1\">x</p></div></div>");

            Assert.Equal("One two three", markers.HeadingOf("a_1"));
            // a has no head of its own; its child's is not borrowed.
            Assert.Null(markers.HeadingOf("a"));
        }

        [Fact]
        public void A_paragraph_outside_every_div_has_no_section()
        {
            var match = Assert.Single(BookMarkers.Build("<p n=\"3\">x</p>").FindParagraph(3));

            Assert.Null(match.SectionId);
            Assert.Null(match.BookCode);
        }
    }
}
