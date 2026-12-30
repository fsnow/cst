using System.Collections.Generic;
using System.IO;
using System.Linq;
using CST;
using CST.Avalonia.Services;
using CST.Avalonia.ViewModels;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Navigation
{
    /// <summary>
    /// The three Moggallāna books land on each other's rules by the kaṇḍa divs and rule numbers they share
    /// (#1269). Reads the installed corpus.
    /// </summary>
    public class MoggallanaLinksTests
    {
        private const string Rules = "e0801n.nrf.xml", Pancika = "e1201n.nrf.xml", Tika = "e0806n.nrf.xml";

        private static BookMarkers Markers(string file) =>
            BookMarkers.Build(File.ReadAllText(Path.Combine(InstalledCorpus.Directory, file), System.Text.Encoding.Unicode));

        private static string? Land(string to, BookMarkers markers, int? rule, params string[] sections) =>
            LinkLanding.Land(new List<(LinkText, BookMarkers)> { (new LinkText(to), markers) }, rule, sections, Books.LinkByOrder).Anchor;

        [CorpusFact]
        public void Every_rule_lands_on_itself_or_the_nearest_before_it_in_its_own_kanda()
        {
            var markers = new[] { Rules, Pancika, Tika }.ToDictionary(f => f, Markers);
            // The rule numbers of one kaṇḍa, up to the first that goes back: e0806n's closing verses, numbered
            // from 1, follow the rules of its last.
            static List<int> RulesOf(BookMarkers m, string kanda)
            {
                var rules = new List<int>();
                foreach (var p in m.ParagraphsBetween(0, int.MaxValue).Where(p => p.SectionId == kanda))
                {
                    if (rules.Count > 0 && p.First <= rules[^1]) break;
                    rules.Add(p.First);
                }
                return rules;
            }

            var wrong = new List<string>();
            int landed = 0;
            foreach (var from in markers.Keys)
                foreach (var to in markers.Keys.Where(k => k != from))
                    for (int k = 1; k <= 6; k++)
                    {
                        var kanda = $"mog_{k}";
                        var there = RulesOf(markers[to], kanda);
                        foreach (var rule in RulesOf(markers[from], kanda))
                        {
                            var anchor = Land(to, markers[to], rule, kanda, "mog");
                            var expected = $"para{there.Last(r => r <= rule)}_{kanda}";
                            landed++;
                            if (anchor != expected) wrong.Add($"{from} {kanda} rule {rule} -> {to}: {anchor}, not {expected}");
                        }
                    }
            Assert.True(landed > 3000, $"only {landed} rules checked");
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        }

        [CorpusFact]
        public void The_seventh_kanda_and_the_closing_verses_open_the_end_of_the_sixth()
        {
            // Every place listed is these books', and opens the last rule of the sixth in each of the other two.
            Assert.Equal(new[] { $"{Tika}#mog", $"{Rules}#mog", $"{Rules}#mog_7" }.OrderBy(x => x),
                Books.LinkToEndOfSection.Keys.OrderBy(x => x));
            foreach (var (from, section) in Books.LinkToEndOfSection)
                foreach (var to in new[] { Rules, Pancika, Tika }.Where(f => !from.StartsWith(f)))
                    Assert.Equal("para78_mog_6",
                        LinkLanding.EndOf(new List<(LinkText, BookMarkers)> { (new LinkText(to), Markers(to)) }, section).Anchor);
        }

        [CorpusTheory]
        [InlineData(Rules, "mog_7", 5, Pancika, "para78_mog_6")]
        [InlineData(Rules, "mog", 1, Tika, "para78_mog_6")]
        [InlineData(Tika, "mog", 5, Rules, "para78_mog_6")]
        [InlineData(Rules, "mog_6", 5, Pancika, "para5_mog_6")]
        [InlineData(Tika, "mog_2", 5, Rules, "para5_mog_2")]
        public void The_Links_menu_opens_the_place_worked_out_for_the_reader(string from, string section, int number, string to, string anchor)
        {
            var dir = InstalledCorpus.Directory;
            var entry = LinkedTexts.Links(dir).For(from, "mog").Single(e => e.Targets.Single().File == to);
            var landing = BookDisplayViewModel.LandingOf(dir, from, entry, number, section, "mog", stale: false,
                Markers(from), myanmarPage: "*", myanmarDiv: null);
            Assert.Equal((new LinkText(to), anchor), landing);
        }

        [CorpusFact]
        public void Only_the_closing_verses_are_numbered_outside_every_kanda()
        {
            // So a reader whose innermost section is mog is in the closing verses.
            foreach (var file in new[] { Rules, Pancika, Tika })
            {
                var m = Markers(file);
                int lastRule = m.AllParagraphs(78, "mog_6").Single().Position;
                var closing = m.ParagraphsBetween(0, int.MaxValue).Where(p => p.SectionId == "mog").ToList();
                Assert.Equal(file != Pancika, closing.Count > 0);
                Assert.All(closing,
                    p => Assert.True(p.Position > lastRule, $"{file} {p.RawNumber}"));
            }
        }

        [CorpusFact]
        public void With_no_position_reported_yet_a_link_opens_the_start()
        {
            foreach (var to in new[] { Rules, Pancika, Tika })
                Assert.Null(Land(to, Markers(to), null));
        }
    }
}
