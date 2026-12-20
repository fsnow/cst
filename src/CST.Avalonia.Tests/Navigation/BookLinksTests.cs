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
            Assert.Empty(Labels("e0815n.nrf.xml"));
            Assert.Empty(Labels("s0518m.mul.xml"));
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

        // ---- The corpus as installed -----------------------------------------------------------------------

        [CorpusFact]
        public void The_book_divs_the_tests_assume_are_the_corpus_s()
        {
            foreach (var (file, divs) in Divs)
            {
                var markers = BookMarkers.Build(File.ReadAllText(Path.Combine(InstalledCorpus.Directory, file), System.Text.Encoding.Unicode));
                Assert.Equal(divs, markers.DistinctBookCodes().ToArray());
            }
        }
    }
}
