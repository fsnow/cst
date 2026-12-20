using System.IO;
using System.Linq;
using System.Text;
using CST;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Navigation
{
    /// <summary>Links into a text whose paragraph numbers do not each name one place go by order (#174).</summary>
    public class LinkByOrderTests
    {
        private static readonly LinkText Target = new("t.xml");

        // A list of three rules, then the grammar: the same rules again, one per page, the second mistyped as 7.
        private const string Xml =
            "<body><pb ed=\"M\" n=\"0.0001\"/><p n=\"1\">a</p><p n=\"2\">b</p><p n=\"3\">c</p>" +
            "<pb ed=\"M\" n=\"0.0002\"/><p n=\"1\">a</p>" +
            "<pb ed=\"M\" n=\"0.0003\"/><p n=\"7\">b</p>" +
            "<pb ed=\"M\" n=\"0.0004\"/><p>more of b</p><p n=\"3\">c</p></body>";

        private static string? Land(int? n, string xml = Xml, int run = 2) =>
            LinkLanding.ByOrder(Target, BookMarkers.Build(xml), n, run).Anchor;

        [Theory]
        [InlineData(1, "M0.0002")]
        [InlineData(2, "M0.0003")]   // the second rule of the grammar, whatever its @n says
        [InlineData(3, "M0.0004")]   // the page the paragraph starts on
        [InlineData(9, "M0.0004")]   // past the run: its last paragraph
        public void Rule_N_opens_the_page_of_the_run_s_Nth_paragraph(int n, string anchor)
        {
            Assert.Equal(anchor, Land(n));
        }

        [Fact]
        public void The_first_run_is_the_list()
        {
            Assert.Equal("M0.0001", Land(3, run: 1));
        }

        [Theory]
        [InlineData(null)]
        [InlineData(0)]
        public void No_number_opens_the_run_s_start_never_para_N(int? n)
        {
            Assert.Equal("M0.0002", Land(n));
        }

        [Fact]
        public void A_link_into_a_text_that_goes_by_order_lands_by_order()
        {
            var targets = new[] { (Target, BookMarkers.Build(Xml)) };
            var byOrder = new System.Collections.Generic.Dictionary<string, int> { ["t.xml"] = 2 };
            Assert.Equal("M0.0003", LinkLanding.Land(targets, 2, new string[0], byOrder).Anchor);
            // Without the entry: by number, the first para2 - the list's.
            Assert.Equal("para2", LinkLanding.Land(targets, 2, new string[0], new System.Collections.Generic.Dictionary<string, int>()).Anchor);
        }

        [Fact]
        public void A_link_with_several_targets_lands_by_number()
        {
            var targets = new[] { (Target, BookMarkers.Build(Xml)), (new LinkText("u.xml"), BookMarkers.Build("<p n=\"5\">x</p>")) };
            var byOrder = new System.Collections.Generic.Dictionary<string, int> { ["t.xml"] = 2 };
            Assert.Equal("para2", LinkLanding.Land(targets, 2, new string[0], byOrder).Anchor);
        }

        [Fact]
        public void A_text_without_the_run_opens_at_its_start()
        {
            Assert.Null(Land(1, "<body><pb ed=\"M\" n=\"0.0001\"/><p n=\"1\">a</p></body>"));
        }

        [Fact]
        public void A_run_without_Myanmar_pages_opens_at_its_start()
        {
            Assert.Null(Land(1, "<body><p n=\"1\">a</p><p n=\"1\">a</p></body>"));
        }

        [Fact]
        public void Every_text_that_goes_by_order_is_a_book()
        {
            Assert.All(Books.LinkByOrder.Keys, f => Assert.Contains(Books.Inst, b => b.FileName == f));
        }

        // ---- The corpus as installed -----------------------------------------------------------------------

        private const string Kaccayana = "e0802n.nrf.xml";

        private static BookMarkers Markers(string file) =>
            BookMarkers.Build(File.ReadAllText(Path.Combine(InstalledCorpus.Directory, file), Encoding.Unicode));

        [CorpusFact]
        public void The_Kaccayana_s_grammar_is_the_673_rules_after_its_second_rule_1()
        {
            // The assumption the order rests on: the list and the grammar each hold rules 1-673, one paragraph each.
            var k = Markers(Kaccayana);
            var ones = k.AllParagraphs(1);
            Assert.Equal(2, ones.Count);
            Assert.Equal(2, Books.LinkByOrder[Kaccayana]);
            Assert.Equal(673, k.ParagraphCountFrom(ones[1].Position));
            Assert.Equal(1346, k.ParagraphCountFrom(0));
            // The Nyāsa comments on the same 673.
            var nyasa = Markers("e0815n.nrf.xml");
            Assert.Empty(nyasa.AllParagraphs(674));
            Assert.NotEmpty(nyasa.AllParagraphs(673));
        }

        [CorpusTheory]
        [InlineData(1, "M0.0039")]
        [InlineData(3, "M0.0040")]     // tattodantā sarā aṭṭha
        [InlineData(130, "M0.0090")]   // amussāduṃ, its @n 138
        [InlineData(138, "M0.0092")]
        [InlineData(328, "M0.0169")]
        [InlineData(673, "M0.0314")]
        public void A_link_from_the_Nyasa_opens_the_Kaccayana_page_of_its_rule(int rule, string anchor)
        {
            var (target, landed) = LinkLanding.ByOrder(new LinkText(Kaccayana), Markers(Kaccayana), rule, Books.LinkByOrder[Kaccayana]);
            Assert.Equal(Kaccayana, target.File);
            Assert.Equal(anchor, landed);
        }

        [CorpusFact]
        public void Every_rule_lands_in_the_grammar_not_the_list()
        {
            // The list's last rule is on page 38, and the grammar starts on 39.
            var k = Markers(Kaccayana);
            int run = Books.LinkByOrder[Kaccayana];
            int listEnd = k.AllParagraphs(673)[0].Position;
            for (int rule = 1; rule <= 673; rule++)
            {
                var anchor = LinkLanding.ByOrder(new LinkText(Kaccayana), k, rule, run).Anchor!;
                var parts = anchor.Substring(1).Split('.');
                int page = k.PositionOfPage(PageEdition.Myanmar, int.Parse(parts[1]), int.Parse(parts[0]));
                Assert.True(page > listEnd, $"rule {rule} opens {anchor}, in the list");
            }
            Assert.Equal("M0.0039", LinkLanding.ByOrder(new LinkText(Kaccayana), k, null, run).Anchor);
        }
    }
}
