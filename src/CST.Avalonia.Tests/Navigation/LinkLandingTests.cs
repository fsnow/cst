using System.Collections.Generic;
using System.Linq;
using CST;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Navigation
{
    /// <summary>Where a Links item opens (#174): which file of a text, and which anchor.</summary>
    public class LinkLandingTests
    {
        private static (LinkText, BookMarkers) T(string file, string xml) => (LinkText.Parse(file), BookMarkers.Build(xml));

        private static (string File, string? Anchor) Go(int? n, string[] sections, params (LinkText, BookMarkers)[] targets)
        {
            var (t, a) = LinkLanding.Choose(targets, n, sections);
            return (t.ToString(), a);
        }

        // An AN-shaped commentary: numbering restarts in each vagga.
        private const string Commentary =
            "<div type=\"book\" id=\"an1\"><div id=\"an1_1\"><p n=\"1\">a</p><p n=\"5\">b</p></div>" +
            "<div id=\"an1_2\"><p n=\"1\">c</p><p n=\"5\">d</p></div></div>";

        [Fact]
        public void The_same_paragraph_in_the_same_section_opens()
        {
            // The reader is at ¶5 of an1_2; the bare para5 would be an1_1's.
            Assert.Equal(("c.xml", "para5_an1_2"), Go(5, new[] { "an1_2", "an1" }, T("c.xml", Commentary)));
        }

        [Fact]
        public void A_section_the_target_skips_opens_at_the_end_of_its_previous_section()
        {
            // s0510a comments on kn10_43, then kn10_49. From kn10_44 ¶1: kn10_43, not the chapter's first ¶1 (kn10_2).
            // [fsnow, 2026-12-19] "End of previous section"
            var t = T("s0510a.att.xml", "<div type=\"book\" id=\"kn10\">" +
                "<div id=\"kn10_2\"><p n=\"1\">a</p></div>" +
                "<div id=\"kn10_43\"><p n=\"1\">b</p><p n=\"2\">c</p><p n=\"1\">d</p></div>" +
                "<div id=\"kn10_49\"><p n=\"1\">e</p></div></div>");

            Assert.Equal(("s0510a.att.xml", "para1_kn10_43"), Go(1, new[] { "kn10_44", "kn10" }, t));
            // No ¶5 in kn10_43: its last ¶ before 5.
            Assert.Equal(("s0510a.att.xml", "para2_kn10_43"), Go(5, new[] { "kn10_44", "kn10" }, t));
        }

        [Fact]
        public void Before_every_section_the_target_has_the_home_opens()
        {
            var t = T("c.xml", "<div type=\"book\" id=\"kn10\"><div id=\"kn10_5\"><p n=\"1\">a</p></div></div>");

            Assert.Equal(("c.xml", "kn10"), Go(1, new[] { "kn10_2", "kn10" }, t));
        }

        [Fact]
        public void A_paragraph_the_commentary_lacks_opens_at_the_nearest_one_before_it_in_the_section()
        {
            // [fsnow, 2026-12-19] "Nearest ¶ before". ¶3 is in neither vagga; an1_2's nearest below it is ¶1.
            Assert.Equal(("c.xml", "para1_an1_2"), Go(3, new[] { "an1_2", "an1" }, T("c.xml", Commentary)));
        }

        [Fact]
        public void Of_two_files_the_one_with_the_nearest_paragraph_before_wins()
        {
            // s0101m ¶140 into the Abhinavaṭīkā: no ¶140; s0104t's last below it is ¶138, s0105t starts at ¶150.
            var first = T("s0104t.nrf.xml", "<p n=\"1\">a</p><p n=\"138\">b</p><p n=\"149\">c</p>");
            var second = T("s0105t.nrf.xml", "<p n=\"150\">d</p>");

            Assert.Equal(("s0104t.nrf.xml", "para138"), Go(140, new[] { "dn1_1", "dn1" }, first, second));
        }

        [Fact]
        public void The_nearest_paragraph_before_is_not_looked_for_in_the_previous_section()
        {
            // ¶3 in an1_2, whose only paragraph is ¶4: an1_1's ¶1 is in another section, so the section opens.
            var t = T("c.xml", "<div type=\"book\" id=\"an1\"><div id=\"an1_1\"><p n=\"1\">a</p></div>" +
                "<div id=\"an1_2\"><p n=\"4\">b</p></div></div>");

            Assert.Equal(("c.xml", "an1_2"), Go(3, new[] { "an1_2", "an1" }, t));
        }

        [Fact]
        public void A_paragraph_before_every_one_in_the_section_opens_at_the_section()
        {
            var t = T("c.xml", "<div type=\"book\" id=\"an1\"><div id=\"an1_2\"><p n=\"4\">a</p></div></div>");

            Assert.Equal(("c.xml", "an1_2"), Go(2, new[] { "an1_2", "an1" }, t));
        }

        [Fact]
        public void A_paragraph_missing_from_the_book_div_is_not_taken_from_another_book_div()
        {
            // vin01a ¶4 in the Pārājika (vin1) into vin06t: ¶4 is only in the Pācittiya (vin3). [review, 2026-12-19]
            var t = T("vin06t.nrf.xml", "<div type=\"book\" id=\"vin1\"><div id=\"vin1_1\"><p n=\"2-3\">a</p></div></div>" +
                "<div type=\"book\" id=\"vin3\"><div id=\"vin3_1\"><p n=\"4\">b</p></div></div>");

            Assert.Equal(("vin06t.nrf.xml", "para2-3_vin1_1"), Go(4, new[] { "vin1_1", "vin1" }, t));
        }

        [Fact]
        public void A_section_without_the_paragraph_opens_at_its_start_not_at_a_wider_sections_paragraph()
        {
            // s0501m ¶1 in kn1_2 into s0501a, whose kn1_2 has no numbered paragraph; kn1_5's ¶1 is another sutta's.
            // [fsnow, 2026-12-19] "Stay in the section"
            var t = T("s0501a.att.xml", "<div type=\"book\" id=\"kn1\"><div id=\"kn1_2\"><p>x</p></div>" +
                "<div id=\"kn1_5\"><p n=\"1\">y</p></div></div>");

            Assert.Equal(("s0501a.att.xml", "kn1_2"), Go(1, new[] { "kn1_2", "kn1" }, t));
        }

        [Fact]
        public void A_text_in_two_files_opens_the_file_holding_the_paragraph()
        {
            // The DN1 Abhinavaṭīkā: ¶1-149 in s0104t, ¶150-559 in s0105t; neither has divs.
            var first = T("s0104t.nrf.xml", "<p n=\"1\">a</p><p n=\"149\">b</p>");
            var second = T("s0105t.nrf.xml", "<p n=\"150\">c</p><p n=\"300\">d</p>");

            Assert.Equal(("s0105t.nrf.xml", "para300"), Go(300, new[] { "dn1_2", "dn1" }, first, second));
            Assert.Equal(("s0104t.nrf.xml", "para1"), Go(1, new[] { "dn1_1", "dn1" }, first, second));
        }

        [Fact]
        public void Among_files_holding_the_paragraph_the_one_with_the_readers_section_wins()
        {
            // The Paṭṭhāna's mūla files all number from 1; only one holds the section being read.
            var m7 = T("abh03m7.mul.xml", "<div type=\"book\" id=\"abh7\"><div id=\"abh7_1\"><p n=\"1\">a</p></div></div>");
            var m8 = T("abh03m8.mul.xml", "<div type=\"book\" id=\"abh7\"><div id=\"abh7_2\"><p n=\"1\">b</p></div></div>");

            Assert.Equal(("abh03m8.mul.xml", "para1_abh7_2"), Go(1, new[] { "abh7_2", "abh7" }, m7, m8));
        }

        [Fact]
        public void A_number_inside_a_ranged_paragraph_opens_the_range()
        {
            var t = T("c.xml", "<div type=\"book\" id=\"vin2\"><p n=\"16-26\">a</p></div>");

            Assert.Equal(("c.xml", "para16-26_vin2"), Go(20, new[] { "vin2" }, t));
        }

        [Fact]
        public void A_work_named_by_its_div_is_searched_only_inside_it()
        {
            // abh02t: the mūlaṭīkā abh2 and the anuṭīkā abh2a both number from 1.
            var xml = "<div type=\"book\" id=\"abh2\"><p n=\"1\">a</p></div><div type=\"book\" id=\"abh2a\"><p n=\"1\">b</p></div>";
            var anutika = (LinkText.Parse("abh02t.tik.xml#abh2a"), BookMarkers.Build(xml));

            Assert.Equal(("abh02t.tik.xml#abh2a", "para1_abh2a"), Go(1, new[] { "abh2_1", "abh2" }, anutika));
        }

        [Fact]
        public void A_work_in_the_same_file_is_entered_at_its_matching_section()
        {
            // abh02t: the anuṭīkā (abh2a) numbers its sections as the mūlaṭīkā (abh2) does. From abh2_2 ¶1 the
            // anuṭīkā's ¶1 in abh2a_2, not its first ¶1 (in abh2a_1).
            var xml = "<div type=\"book\" id=\"abh2\"><div id=\"abh2_1\"><p n=\"1\">a</p></div><div id=\"abh2_2\"><p n=\"1\">b</p></div></div>" +
                "<div type=\"book\" id=\"abh2a\"><div id=\"abh2a_1\"><p n=\"1\">c</p></div><div id=\"abh2a_2\"><p n=\"1\">d</p></div></div>";
            var anutika = (LinkText.Parse("abh02t.tik.xml#abh2a"), BookMarkers.Build(xml));

            Assert.Equal(("abh02t.tik.xml#abh2a", "para1_abh2a_2"), Go(1, new[] { "abh2_2", "abh2" }, anutika));
        }

        [Fact]
        public void With_no_paragraph_known_the_readers_section_opens()
        {
            Assert.Equal(("c.xml", "an1_2"), Go(null, new[] { "an1_2", "an1" }, T("c.xml", Commentary)));
        }

        [Fact]
        public void With_nothing_to_go_by_the_first_file_opens_at_the_top()
        {
            Assert.Equal(("c.xml", null), Go(null, new string[0], T("c.xml", "<p n=\"1\">a</p>")));
            Assert.Equal(("abh02t.tik.xml#abh2a", "abh2a"),
                Go(null, new string[0], (LinkText.Parse("abh02t.tik.xml#abh2a"), BookMarkers.Build("<p/>"))));
        }
    }
}
