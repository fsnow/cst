using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using CST;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Navigation
{
    /// <summary>
    /// The Links menu worked out from Books.Commentaries (#174): what each book is offered, how it is labelled, and
    /// which part of a multi-volume text is offered inside which book div.
    /// </summary>
    public class BookLinksTests
    {
        private const string Mula = "M\u016Bla", Attha = "A\u1E6D\u1E6Dhakath\u0101", Tika = "\u1E6C\u012Bk\u0101", Anutika = "Anu\u1E6D\u012Bk\u0101";
        private const string Linattha = "\u1E6C\u012Bk\u0101: L\u012Bnatthappak\u0101san\u0101", Abhinava = "\u1E6C\u012Bk\u0101: Abhinava\u1E6D\u012Bk\u0101";
        private const string Sarattha = "\u1E6C\u012Bk\u0101: S\u0101ratthad\u012Bpan\u012B", Vajira = "\u1E6C\u012Bk\u0101: Vajirabuddhi", Vimati = "\u1E6C\u012Bk\u0101: Vimativinodan\u012B";
        private const string NettiTika = "\u1E6C\u012Bk\u0101: Netti-\u1E6D\u012Bk\u0101", NettiVibhavini = "\u1E6C\u012Bk\u0101: Nettivibh\u0101vin\u012B";

        // The book divs of the files these tests touch, as the corpus has them (2026-12-19).
        private static readonly Dictionary<string, string[]> Divs = new()
        {
            ["vin01m.mul.xml"] = new[] { "vin1" }, ["vin01a.att.xml"] = new[] { "vin1" },
            ["vin02m1.mul.xml"] = new[] { "vin2" }, ["vin02m2.mul.xml"] = new[] { "vin3" },
            ["vin02m3.mul.xml"] = new[] { "vin4" }, ["vin02m4.mul.xml"] = new[] { "vin5" },
            ["vin02a1.att.xml"] = new[] { "vin2" }, ["vin02a2.att.xml"] = new[] { "vin3" },
            ["vin02a3.att.xml"] = new[] { "vin4" }, ["vin02a4.att.xml"] = new[] { "vin5" },
            ["vin02t.tik.xml"] = new[] { "vin2", "vin3", "vin4", "vin5" },
            ["vin06t.nrf.xml"] = new[] { "vin1", "vin2", "vin3", "vin4", "vin5" },
            ["vin07t.nrf.xml"] = new[] { "vin1", "vin2", "vin3", "vin4", "vin5" },
            ["abh02m.mul.xml"] = new[] { "abh2" }, ["abh02a.att.xml"] = new[] { "abh2" },
            ["abh02t.tik.xml"] = new[] { "abh2", "abh2a" },
            ["abh03a.att.xml"] = new[] { "abh3", "abh4", "abh5", "abh6", "abh7" },
            ["abh03t.tik.xml"] = new[] { "abh3", "abh4", "abh5", "abh6", "abh7" },
            ["abh05t.nrf.xml"] = new[] { "abh3", "abh4", "abh5", "abh6", "abh7" },
            ["abh03m1.mul.xml"] = new[] { "abh3" }, ["abh03m2.mul.xml"] = new[] { "abh4" },
            ["abh03m3.mul.xml"] = new[] { "abh5" }, ["abh03m4.mul.xml"] = new[] { "abh6" },
            ["abh03m5.mul.xml"] = new[] { "abh6" }, ["abh03m6.mul.xml"] = new[] { "abh6" },
            ["abh03m7.mul.xml"] = new[] { "abh7" }, ["abh03m8.mul.xml"] = new[] { "abh7" },
            ["abh03m9.mul.xml"] = new[] { "abh7" }, ["abh03m10.mul.xml"] = new[] { "abh7" },
            ["abh03m11.mul.xml"] = new[] { "abh7" },
            ["vin04t.nrf.xml"] = new[] { "vin04t_1", "vin04t_2", "vin04t_3" },
            ["vin09t.nrf.xml"] = new[] { "vin09t_1", "vin09t_2" },
            ["vin10t.nrf.xml"] = new[] { "vin10t_1", "vin10t_2" },
            ["vin11t.nrf.xml"] = new[] { "vin11t_1", "vin11t_2" },
            ["vin13t.nrf.xml"] = new[] { "vin13t_1", "vin13t_2", "vin13t_3", "vin13t_4", "vin13t_5" },
            ["abh06t.nrf.xml"] = new[] { "abh06t_1", "abh06t_2", "abh06t_3", "abh06t_4" },
            ["abh09t.nrf.xml"] = new[] { "abh09t_1", "abh09t_2" },
            ["s0518m.nrf.xml"] = new[] { "kn18" },
            ["e0801n.nrf.xml"] = new[] { "mogs", "mog" },
            ["e1201n.nrf.xml"] = new[] { "mog" },
            ["e0806n.nrf.xml"] = new[] { "mog" },
        };

        private static readonly BookLinks Links = new(Books.Inst, Books.Commentaries,
            f => Divs.TryGetValue(f, out var d) ? d : Array.Empty<string>());

        private static string[] Labels(string file, string? div = null) =>
            Links.For(file, div).Select(e => e.Label).ToArray();

        private static string[] Targets(string file, string? div, string label) =>
            Links.For(file, div).Single(e => e.Label == label).Targets.Select(t => t.ToString()).ToArray();

        [Fact]
        public void A_nikaya_mula_is_offered_its_one_commentary_and_one_tika_by_level_alone()
        {
            Assert.Equal(new[] { Attha, Tika }, Labels("s0201m.mul.xml"));
            Assert.Equal(new[] { Mula, Tika }, Labels("s0201a.att.xml"));
            Assert.Equal(new[] { Mula, Attha }, Labels("s0201t.tik.xml"));
        }

        [Fact]
        public void Two_tikas_on_the_DN1_atthakatha_are_each_named()
        {
            // [fsnow, 2026-12-19] "Ṭīkā: Abhinavaṭīkā"
            Assert.Equal(new[] { Attha, Linattha, Abhinava }, Labels("s0101m.mul.xml"));
            Assert.Equal(new[] { Mula, Linattha, Abhinava }, Labels("s0101a.att.xml"));
            Assert.Equal(new[] { "s0104t.nrf.xml", "s0105t.nrf.xml" }, Targets("s0101a.att.xml", null, Abhinava));
        }

        [Fact]
        public void A_tika_is_offered_the_other_tika_on_its_atthakatha_named_because_it_is_one_of_two()
        {
            Assert.Equal(new[] { Mula, Attha, Abhinava }, Labels("s0101t.tik.xml"));
            // The Abhinavaṭīkā's own other volume is the same text, not a link.
            Assert.Equal(new[] { Mula, Attha, Linattha }, Labels("s0105t.nrf.xml"));
        }

        [Fact]
        public void Inside_a_book_div_only_the_volumes_holding_it_are_offered()
        {
            // vin06t inside vin3 (the Pācittiya): its mūla and aṭṭhakathā are vin02m2 and vin02a2, not the Pārājika's.
            Assert.Equal(new[] { Mula, Attha, Sarattha, Vimati }, Labels("vin06t.nrf.xml", "vin3"));
            Assert.Equal(new[] { "vin02m2.mul.xml" }, Targets("vin06t.nrf.xml", "vin3", Mula));
            Assert.Equal(new[] { "vin02a2.att.xml" }, Targets("vin06t.nrf.xml", "vin3", Attha));
            Assert.Equal(new[] { "vin02t.tik.xml" }, Targets("vin06t.nrf.xml", "vin3", Sarattha));

            // Inside vin1 the Sāratthadīpanī is the two Pārājika files.
            Assert.Equal(new[] { "vin01t1.tik.xml", "vin01t2.tik.xml" }, Targets("vin06t.nrf.xml", "vin1", Sarattha));
        }

        [Fact]
        public void With_the_book_div_not_yet_known_every_volume_is_one_entry()
        {
            Assert.Equal(5, Targets("vin06t.nrf.xml", null, Mula).Length);
        }

        [Fact]
        public void A_tika_in_files_without_divs_is_offered_only_what_its_own_base_reaches()
        {
            // vin01t1 comments on vin01a alone; the Vajirabuddhi's other volumes are not reached through it.
            Assert.Equal(new[] { Mula, Attha, Vajira, Vimati }, Labels("vin01t1.tik.xml"));
            Assert.Equal(new[] { "vin01m.mul.xml" }, Targets("vin01t1.tik.xml", null, Mula));
        }

        [Fact]
        public void The_Abhidhamma_has_a_fourth_level()
        {
            // [fsnow, 2026-12-19] "yes" to "Anuṭīkā"
            Assert.Equal(new[] { Attha, Tika, Anutika }, Labels("abh01m.mul.xml"));
            Assert.Equal(new[] { Mula, Attha, Tika }, Labels("abh04t.nrf.xml"));
        }

        [Fact]
        public void Two_works_in_one_file_link_to_each_other()
        {
            // abh02t holds the Vibhaṅga mūlaṭīkā (abh2) and its anuṭīkā (abh2a).
            Assert.Equal(new[] { Mula, Attha, Anutika }, Labels("abh02t.tik.xml", "abh2"));
            Assert.Equal(new[] { "abh02t.tik.xml#abh2a" }, Targets("abh02t.tik.xml", "abh2", Anutika));
            Assert.Equal(new[] { Mula, Attha, Tika }, Labels("abh02t.tik.xml", "abh2a"));
            Assert.Equal(new[] { "abh02t.tik.xml#abh2" }, Targets("abh02t.tik.xml", "abh2a", Tika));
            Assert.Equal(new[] { "abh02a.att.xml" }, Targets("abh02t.tik.xml", "abh2a", Attha));
        }

        [Fact]
        public void A_work_spread_over_several_mula_files_offers_them_as_one_Mula()
        {
            // The Paṭṭhāna (abh7) is in five mūla files.
            Assert.Equal(new[] { "abh03m7.mul.xml", "abh03m8.mul.xml", "abh03m9.mul.xml", "abh03m10.mul.xml", "abh03m11.mul.xml" },
                Targets("abh03a.att.xml", "abh7", Mula));
            Assert.Equal(new[] { Mula, Tika, Anutika }, Labels("abh03a.att.xml", "abh7"));
        }

        [Fact]
        public void The_Nettivibhavini_comments_on_the_Netti_itself_and_sits_under_Tika()
        {
            // [fsnow, 2026-12-19] "yes" to the Nettivibhāvinī under Ṭīkā
            Assert.Equal(new[] { Attha, NettiTika, NettiVibhavini }, Labels("s0519m.mul.xml"));
            Assert.Equal(new[] { Mula, Attha, NettiTika }, Labels("s0501t.nrf.xml"));
        }

        [Fact]
        public void A_commentary_in_two_volumes_is_not_offered_its_own_other_volume()
        {
            Assert.Equal(new[] { Mula }, Labels("s0508a1.att.xml"));
            Assert.Equal(new[] { "s0508a1.att.xml", "s0508a2.att.xml" }, Targets("s0508m.mul.xml", null, Attha));
        }

        [Fact]
        public void A_book_with_no_relationships_has_no_links()
        {
            Assert.Empty(Labels("e0105n.nrf.xml"));
        }

        [Fact]
        public void Every_text_in_the_data_is_a_book()
        {
            var files = Books.Inst.Select(b => b.FileName).ToHashSet();
            Assert.All(Links.Texts, t => Assert.Contains(t.File, files));
        }

        [Fact]
        public void No_book_is_offered_two_texts_at_one_level_that_the_menu_cannot_tell_apart()
        {
            foreach (var book in Books.Inst)
                foreach (var div in Divs.TryGetValue(book.FileName, out var d) ? d.Cast<string?>().Append(null) : new string?[] { null })
                {
                    var labels = Labels(book.FileName, div);
                    Assert.True(labels.Length == labels.Distinct().Count(), $"{book.FileName} {div}: {string.Join(", ", labels)}");
                }
        }

        [Fact]
        public void An_entry_never_merges_texts_from_different_records_except_the_volumes_of_one_work()
        {
            // Grouping is by (level, name), so two unnamed texts at one level would merge silently. Today every
            // multi-target entry is one work in several volumes: either one record, or unnamed records that each
            // comment on the same base (s0508a1 and s0508a2 on s0508m), or records sharing a name (the
            // Sāratthadīpanī). Checked once the reader's book div is known: before the first position report a book
            // with divs sees every volume (vin02t's Aṭṭhakathā is all four), and the menu narrows when it arrives.
            // [review, 2026-12-19]
            foreach (var book in Books.Inst)
                foreach (var div in Divs.TryGetValue(book.FileName, out var d) ? d.Cast<string?>() : new string?[] { null })
                    foreach (var e in Links.For(book.FileName, div).Where(e => e.Targets.Count > 1 && e.Name is null))
                    {
                        var records = Books.Commentaries.Where(c => c.Texts.Concat(c.On).Any(t => e.Targets.Contains(t))).ToList();
                        var bases = e.Targets.Select(t => string.Join(" ", Books.Commentaries.Where(c => c.Texts.Contains(t))
                            .SelectMany(c => c.On).Select(o => o.ToString()).OrderBy(x => x))).Distinct().ToList();
                        var asBase = e.Targets.All(t => Books.Commentaries.Any(c => c.On.Contains(t)) && !Books.Commentaries.Any(c => c.Texts.Contains(t)));
                        Assert.True(asBase || bases.Count == 1, $"{book.FileName} {div}: {e.Label} merges {string.Join(", ", e.Targets)}");
                    }
        }

        // ---- Texts outside the canon's levels (the islands) ---------------------------------------------------

        [Fact]
        public void A_text_outside_the_canon_s_levels_is_shown_by_its_name_alone()
        {
            Assert.Equal(new[] { "Visuddhimagga-mah\u0101\u1E6D\u012Bk\u0101" }, Labels("e0101n.mul.xml"));
            Assert.Equal(new[] { "e0103n.att.xml", "e0104n.att.xml" }, Targets("e0102n.mul.xml", null, "Visuddhimagga-mah\u0101\u1E6D\u012Bk\u0101"));
            Assert.Equal(new[] { "Visuddhimagga" }, Labels("e0104n.att.xml"));
            Assert.Equal(new[] { "Mukhamattad\u012Bpan\u012B (Ny\u0101sa)" }, Labels("e0802n.nrf.xml"));
            Assert.Equal(new[] { "Kacc\u0101yana" }, Labels("e0815n.nrf.xml"));
            Assert.Equal(new[] { "Subodh\u0101la\u1E45k\u0101ra-\u1E6D\u012Bk\u0101" }, Labels("e0811n.nrf.xml"));
            Assert.Equal(new[] { "Vinay\u0101la\u1E45k\u0101ra-\u1E6D\u012Bk\u0101" }, Labels("vin05t.nrf.xml"));
            Assert.Equal(new[] { "Abhidhamm\u0101vat\u0101ra" }, Labels("abh08t.nrf.xml"));
        }

        [Fact]
        public void Each_work_in_a_file_of_several_is_linked_to_its_own_commentary()
        {
            Assert.Equal(new[] { "Vinayavinicchaya-\u1E6D\u012Bk\u0101" }, Labels("vin10t.nrf.xml", "vin10t_1"));
            Assert.Equal(new[] { "Uttaravinicchaya-\u1E6D\u012Bk\u0101" }, Labels("vin10t.nrf.xml", "vin10t_2"));
            Assert.Equal(new[] { "vin10t.nrf.xml#vin10t_2" }, Targets("vin11t.nrf.xml", "vin11t_2", "Uttaravinicchaya"));
            Assert.Equal(new[] { "Abhidhamm\u0101vat\u0101ra-pur\u0101\u1E47a\u1E6D\u012Bk\u0101" }, Labels("abh06t.nrf.xml", "abh06t_1"));
            Assert.Empty(Labels("abh06t.nrf.xml", "abh06t_2"));
            Assert.Equal(new[] { "Mohavicchedan\u012B" }, Labels("abh09t.nrf.xml", "abh09t_1"));
        }

        [Fact]
        public void Works_in_one_file_link_to_each_other_and_two_tikas_on_one_work_to_each_other()
        {
            Assert.Equal(new[] { "Khuddasikkh\u0101-pur\u0101\u1E47a\u1E6D\u012Bk\u0101", "Khuddasikkh\u0101-abhinava\u1E6D\u012Bk\u0101" }, Labels("vin13t.nrf.xml", "vin13t_1"));
            Assert.Equal(new[] { "Khuddasikkh\u0101", "Khuddasikkh\u0101-abhinava\u1E6D\u012Bk\u0101" }, Labels("vin13t.nrf.xml", "vin13t_2"));
            Assert.Equal(new[] { "M\u016Blasikkh\u0101-\u1E6D\u012Bk\u0101" }, Labels("vin13t.nrf.xml", "vin13t_4"));
            Assert.Equal(new[] { "vin13t.nrf.xml#vin13t_4" }, Targets("vin13t.nrf.xml", "vin13t_5", "M\u016Blasikkh\u0101"));
        }

        [Fact]
        public void The_Kankhavitarani_reaches_both_patimokkhas_and_its_two_tikas()
        {
            Assert.Equal(new[] { "Bhikkhup\u0101timokkha", "Bhikkhun\u012Bp\u0101timokkha", "Ka\u1E45kh\u0101vitara\u1E47\u012B-pur\u0101\u1E47a\u1E6D\u012Bk\u0101", "Ka\u1E45kh\u0101vitara\u1E47\u012B-abhinava\u1E6D\u012Bk\u0101" },
                Labels("vin04t.nrf.xml", "vin04t_3"));
            Assert.Equal(new[] { "Ka\u1E45kh\u0101vitara\u1E47\u012B-a\u1E6D\u1E6Dhakath\u0101", "Ka\u1E45kh\u0101vitara\u1E47\u012B-pur\u0101\u1E47a\u1E6D\u012Bk\u0101", "Ka\u1E45kh\u0101vitara\u1E47\u012B-abhinava\u1E6D\u012Bk\u0101" },
                Labels("vin04t.nrf.xml", "vin04t_1"));
            Assert.Equal(new[] { "Bhikkhup\u0101timokkha", "Bhikkhun\u012Bp\u0101timokkha", "Ka\u1E45kh\u0101vitara\u1E47\u012B-a\u1E6D\u1E6Dhakath\u0101", "Ka\u1E45kh\u0101vitara\u1E47\u012B-abhinava\u1E6D\u012Bk\u0101" },
                Labels("vin09t.nrf.xml", "vin09t_1"));
        }

        [Fact]
        public void The_Kankhavitarani_family_never_lands_by_paragraph_number()
        {
            // vin09t_2's only numbered paragraphs are its closing verses: ¶5 of a pātimokkha is not its ¶5.
            var abhinava = Links.For("vin04t.nrf.xml", "vin04t_1").Single(e => e.Label == "Ka\u1E45kh\u0101vitara\u1E47\u012B-abhinava\u1E6D\u012Bk\u0101");
            Assert.False(Links.ByNumber("vin04t.nrf.xml", "vin04t_1", abhinava));
            var patimokkha = Links.For("vin09t.nrf.xml", "vin09t_2").Single(e => e.Label == "Bhikkhup\u0101timokkha");
            Assert.False(Links.ByNumber("vin09t.nrf.xml", "vin09t_2", patimokkha));
            var tika = Links.For("vin10t.nrf.xml", "vin10t_1").Single();
            Assert.True(Links.ByNumber("vin10t.nrf.xml", "vin10t_1", tika));
            var attha = Links.For("s0201m.mul.xml", null).First();
            Assert.True(Links.ByNumber("s0201m.mul.xml", null, attha));
        }

        [Fact]
        public void Texts_whose_numbers_do_not_correspond_are_linked_without_paragraph_landings()
        {
            Assert.Equal(new[] { "Milinda\u1E6D\u012Bk\u0101" }, Labels("s0518m.nrf.xml"));
            Assert.Equal(new[] { "Milinda\u1E6D\u012Bk\u0101" }, Labels("s0518m.nrf.xml", "kn18"));
            Assert.Equal(new[] { "Abhidh\u0101nappad\u012Bpik\u0101-\u1E6D\u012Bk\u0101" }, Labels("e0809n.nrf.xml"));
            Assert.Equal(new[] { "Milindapa\u00F1ha" }, Labels("e1210n.nrf.xml"));
            Assert.Equal(new[] { "Paramatthad\u012Bpan\u012B (Sa\u1E45gahamah\u0101\u1E6D\u012Bk\u0101)" }, Labels("abh07t.nrf.xml"));
            var e = Links.For("e0301n.nrf.xml", null).Single(x => x.Label == "Abhidhammatthasa\u1E45gaha");
            Assert.False(Links.ByNumber("e0301n.nrf.xml", null, e));
            var d = Links.For("e0810n.nrf.xml", null).Single(x => x.Label == "Abhidh\u0101nappad\u012Bpik\u0101");
            Assert.True(Links.ByNumber("e0810n.nrf.xml", null, d));
        }

        [Fact]
        public void The_three_Moggallana_books_are_offered_to_each_other()
        {
            const string rules = "Moggall\u0101naby\u0101kara\u1E47a", pancika = "Moggall\u0101na Vuttivivara\u1E47apa\u00F1cik\u0101",
                tika = "Moggall\u0101napa\u00F1cik\u0101-\u1E6D\u012Bk\u0101";
            foreach (var div in new[] { null, "mog" })
            {
                Assert.Equal(new[] { pancika, tika }, Labels("e0801n.nrf.xml", div));
                Assert.Equal(new[] { rules, tika }, Labels("e1201n.nrf.xml", div));
                Assert.Equal(new[] { rules, pancika }, Labels("e0806n.nrf.xml", div));
            }
            // The list of rules that opens e0801n is not in the other two.
            Assert.Empty(Labels("e0801n.nrf.xml", "mogs"));
        }

        [Fact]
        public void Every_text_outside_the_canon_s_levels_has_a_name()
        {
            Assert.All(Books.Commentaries.Where(c => c.Level == LinkLevel.Other), c => Assert.False(string.IsNullOrWhiteSpace(c.Name)));
        }

        // ---- The corpus as installed -----------------------------------------------------------------------

        [CorpusFact]
        public void The_book_divs_the_tests_assume_are_the_corpus_s()
        {
            foreach (var (file, divs) in Divs)
            {
                var markers = BookMarkers.Build(File.ReadAllText(Path.Combine(InstalledCorpus.Directory, file), System.Text.Encoding.Unicode));
                Assert.Equal(divs, markers.BookDivs().ToArray());
            }
        }
    }
}
