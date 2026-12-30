using System;
using System.IO;
using System.Linq;
using CST;
using CST.Navigation;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Models
{
    /// <summary>
    /// Mapping a printed page number to a page of the scanned source PDF. (#540)
    ///
    /// CST4 used PageStart + (page - 1), which assumes the scan holds every printed page. It does not:
    /// blank pages were passed over, so from the first skip onward every page is off by one, and the
    /// error accumulates with each further skip. <see cref="Sources.Source.MissingPages"/> records the
    /// skipped printed pages per PDF.
    /// </summary>
    public class SourcePdfPageTests
    {
        private static Sources.Source Src(int pageStart, params int[] missing) =>
            new(Sources.SourceType.Burmese1957, pageStart, "x.pdf", missing);

        [Fact]
        public void WithNoMissingPages_IsTheOriginalLinearFormula()
        {
            var s = Src(19);
            Assert.Equal(19, s.PdfPageFor(1));
            Assert.Equal(87, s.PdfPageFor(69));
        }

        [Fact]
        public void PagesBeforeTheBlankAreUnaffected()
        {
            var s = Src(19, 68);
            Assert.Equal(19, s.PdfPageFor(1));
            Assert.Equal(85, s.PdfPageFor(67));   // last page before the blank
        }

        [Fact]
        public void PagesAfterTheBlankShiftBackByOne()
        {
            // s0402a: print page 68 is blank, so Tikanipāta at Myanmar 2.0069 is PDF 86, not 87.
            var s = Src(19, 68);
            Assert.Equal(86, s.PdfPageFor(69));
        }

        [Fact]
        public void SkipsAccumulate()
        {
            // The same book's second blank at 248 makes Catukkanipāta (Myanmar 2.0249) off by two.
            var s = Src(19, 68, 248);
            Assert.Equal(86, s.PdfPageFor(69));    // one blank passed
            Assert.Equal(265, s.PdfPageFor(249));  // two blanks passed
        }

        [Fact]
        public void TheBlankPageItselfResolvesToTheFollowingPage()
        {
            // Nothing was scanned for print page 68, so the honest answer is where 68 would have been —
            // which is the page that follows it. Landing there beats refusing to open the PDF.
            var s = Src(19, 68);
            Assert.Equal(86, s.PdfPageFor(68));
            Assert.Equal(86, s.PdfPageFor(69));
        }

        [Fact]
        public void NeverReturnsAPageBeforeTheStartOfThePdf()
        {
            Assert.Equal(1, Src(19).PdfPageFor(-50));
        }

        [Fact]
        public void MissingPagesDefaultsToEmptyNotNull()
        {
            var s = new Sources.Source(Sources.SourceType.Burmese1957, 5, "x.pdf");
            Assert.NotNull(s.MissingPages);
            Assert.Empty(s.MissingPages);
            Assert.Equal(5, s.PdfPageFor(1));
        }

        [Fact]
        public void EverySeededArrayIsAscendingDistinctAndPositive()
        {
            // PdfPageFor stops counting at the first entry >= the target, so an unsorted array would
            // silently undercount. This guards hand-edits made during QA.
            var books = new[]
            {
                "abh03a.att.xml", "abh03m10.mul.xml", "abh03m11.mul.xml", "abh03m4.mul.xml",
                "abh03t.tik.xml", "s0201m.mul.xml", "s0402a.att.xml", "s0403a.att.xml",
                "s0403t.tik.xml", "s0404a.att.xml", "s0404t.tik.xml", "s0508a2.att.xml",
                "s0510m2.mul.xml", "s0511m.mul.xml", "s0512m.mul.xml", "s0514a2.att.xml",
                "s0514a3.att.xml", "vin02t.tik.xml",
            };
            var seen = 0;
            foreach (var book in books)
            {
                foreach (Sources.SourceType t in System.Enum.GetValues<Sources.SourceType>())
                {
                    var s = Sources.Inst.GetSource(book, t);
                    if (s is null || s.MissingPages.Length == 0) continue;
                    seen++;
                    Assert.All(s.MissingPages, p => Assert.True(p > 0, $"{book}/{t}: page {p}"));
                    Assert.Equal(s.MissingPages.OrderBy(p => p).ToArray(), s.MissingPages);
                    Assert.Equal(s.MissingPages.Distinct().Count(), s.MissingPages.Length);
                }
            }
            Assert.Equal(15, seen);
        }

        // Every row of these editions first went in with a placeholder start page of 1, and no scan in them starts there (#1255).
        [Theory]
        [InlineData(Sources.SourceType.Burmese2014, 61)]
        [InlineData(Sources.SourceType.Burmese2024, 40)]
        public void NewEditions_HaveNoPlaceholderStartPages(Sources.SourceType edition, int atLeast)
        {
            int seen = 0;
            foreach (var book in Books.Inst)
            {
                if (Sources.Inst.GetSource(book.FileName, edition) is not { } source) continue;
                foreach (var s in source.Volumes.Values.OfType<Sources.Source>().Append(source))
                {
                    seen++;
                    Assert.True(s.PageStart > 1, $"{book.FileName}: {s.Path} starts at {s.PageStart}");
                }
            }
            Assert.True(seen >= atLeast, $"only {seen} rows");
        }

        // 2024-2025 pages whose text layer matches the book's text on that page (#1255).
        [Theory]
        [InlineData("s0201a.att.xml", 1, 16)]
        [InlineData("s0514a1.att.xml", 114, 118)]
        [InlineData("s0519a.att.xml", 1, 183)]
        [InlineData("vin05t.nrf.xml", 1, 5)]
        [InlineData("e0102n.mul.xml", 1, 7)]
        public void Edition2024_OpensThePageWithThatText(string book, int print, int pdf) =>
            Assert.Equal(pdf, Sources.Inst.GetSource(book, Sources.SourceType.Burmese2024)!.PdfPageFor(print));

        // 2014-2016 pages in the ten PDFs repaired on 2026-12-23, which have a placeholder for every page the scan lacks (#1255).
        [Theory]
        [InlineData("s0302m.mul.xml", 472, 509)]
        [InlineData("s0402m3.mul.xml", 580, 582)]
        [InlineData("s0501m.mul.xml", 11, 35)]
        [InlineData("s0505m.mul.xml", 454, 478)]
        [InlineData("s0509m.mul.xml", 433, 449)]
        [InlineData("s0512m.mul.xml", 420, 436)]
        [InlineData("s0518m.nrf.xml", 3, 4)]
        [InlineData("s0518m.nrf.xml", 39, 40)]
        [InlineData("s0518m.nrf.xml", 100, 101)]
        [InlineData("s0518m.nrf.xml", 408, 409)]
        [InlineData("abh02m.mul.xml", 452, 462)]
        [InlineData("abh02m.mul.xml", 453, 463)]
        [InlineData("abh03m4.mul.xml", 265, 277)]
        [InlineData("abh03m10.mul.xml", 636, 646)]
        [InlineData("abh03m11.mul.xml", 230, 234)]
        [InlineData("abh03m11.mul.xml", 442, 446)]
        public void Edition2014_RepairedCopiesOpenThePageAskedFor(string book, int print, int pdf)
        {
            var s = Sources.Inst.GetSource(book, Sources.SourceType.Burmese2014);
            Assert.NotNull(s);
            Assert.Equal(pdf, s!.PdfPageFor(print));
        }

        [Fact]
        public void PagesTheScanHoldsTwice_PushLaterPagesBack()
        {
            // The 1957 abh03m8 scan runs 93, 94, 95, 94, 95, 96: two extra pages after print page 95.
            var s = new Sources.Source(Sources.SourceType.Burmese1957, 28, "x.pdf", extraPagesAfter: new[] { 95, 95 });
            Assert.Equal(28 + 92, s.PdfPageFor(93));
            Assert.Equal(28 + 93, s.PdfPageFor(94));   // the first copy
            Assert.Equal(28 + 94, s.PdfPageFor(95));   // the first copy
            Assert.Equal(28 + 97, s.PdfPageFor(96));   // after both repeats
            Assert.Empty(new Sources.Source(Sources.SourceType.Burmese1957, 1, "x.pdf").ExtraPagesAfter);
        }

        [Fact]
        public void MissingAndExtraPagesCombine()
        {
            var s = new Sources.Source(Sources.SourceType.Burmese1957, 10, "x.pdf", new[] { 20 }, extraPagesAfter: new[] { 30 });
            Assert.Equal(10 + 18, s.PdfPageFor(19));
            Assert.Equal(10 + 19, s.PdfPageFor(21));   // one skipped
            Assert.Equal(10 + 30, s.PdfPageFor(31));   // one skipped, one extra: they cancel
        }

        [Fact]
        public void Abh03m8_1957_AccountsForItsRepeatedPages()
        {
            var s = Sources.Inst.GetSource("abh03m8.mul.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(new[] { 95, 95 }, s.ExtraPagesAfter);
            Assert.Empty(Sources.Inst.GetSource("abh03m8.mul.xml", Sources.SourceType.Burmese2010)!.ExtraPagesAfter);
        }

        [Fact]
        public void Vin13t_1957_SwappedPagesOpenWhereTheyAre()
        {
            // The scan runs 44, 45, 48, 47, 49 at PDF 58-62 (print 46 absent).
            var s = Sources.Inst.GetSource("vin13t.nrf.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(59, s.PdfPageFor(45));
            Assert.Equal(61, s.PdfPageFor(47));
            Assert.Equal(60, s.PdfPageFor(48));
            Assert.Equal(62, s.PdfPageFor(49));
        }

        [Fact]
        public void Vin13t_1957_DropsTheBlankBeforeEachUnnumberedTitlePage()
        {
            // Print 58 and 442 are blank and not scanned; the title pages after them (59 at PDF 71,
            // 443 at PDF 455) carry no folio but are there.
            var s = Sources.Inst.GetSource("vin13t.nrf.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(70, s.PdfPageFor(57));
            Assert.Equal(71, s.PdfPageFor(59));
            Assert.Equal(72, s.PdfPageFor(60));
            Assert.Equal(454, s.PdfPageFor(441));
            Assert.Equal(455, s.PdfPageFor(443));
            Assert.Equal(456, s.PdfPageFor(444));
        }

        [Fact]
        public void Vin09t_1957_ScanLacksPrint416To417()
        {
            // PDF 432 is print 415 and PDF 433 is print 418; 118 and 450 are missing too.
            var s = Sources.Inst.GetSource("vin09t.nrf.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(new[] { 118, 416, 417, 450 }, s.MissingPages);
            Assert.Equal(432, s.PdfPageFor(415));
            Assert.Equal(433, s.PdfPageFor(418));
            Assert.Equal(465, s.PdfPageFor(451));
        }

        [Fact]
        public void S0519a_1957_ScanLacksPrint236To237()
        {
            // The Netti-aṭṭhakathā numbers from 1 at PDF 181; PDF 415 is print 235 and PDF 416 is print 238.
            var s = Sources.Inst.GetSource("s0519a.att.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(new[] { 236, 237 }, s.MissingPages);
            Assert.Equal(236, s.PdfPageFor(56));
            Assert.Equal(415, s.PdfPageFor(235));
            Assert.Equal(416, s.PdfPageFor(238));
        }

        [Fact]
        public void Vin02a2_1957_IsInThePacityadiVolume()
        {
            // The Mahāvagga-aṭṭhakathā follows the Pācittiya-aṭṭhakathā in one volume and one page run:
            // PDF 241 is print 231 (end of vin02a1), PDF 242 the Mahāvagga title page (233), PDF 243 is 234.
            var a1 = Sources.Inst.GetSource("vin02a1.att.xml", Sources.SourceType.Burmese1957)!;
            var a2 = Sources.Inst.GetSource("vin02a2.att.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(a1.Path, a2.Path);
            Assert.Equal(242, a2.PdfPageFor(233));
            Assert.Equal(243, a2.PdfPageFor(234));
            Assert.Equal(446, a2.PdfPageFor(437));
        }

        [Fact]
        public void S0513a4_1957_RepeatsPrint230To231()
        {
            // Read by eye: PDF 236-237 are print 230-231, PDF 238-239 the same leaf again, PDF 240 is 232.
            var s = Sources.Inst.GetSource("s0513a4.att.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(new[] { 231, 231 }, s.ExtraPagesAfter);
            Assert.Equal(128, s.PdfPageFor(122));
            Assert.Equal(237, s.PdfPageFor(231));
            Assert.Equal(240, s.PdfPageFor(232));
        }

        [Fact]
        public void S0504m_1957_LandsOnThePagesTheScanActuallyHas()
        {
            // Checked by hand: print 219 is PDF 241, the repeat begins with print 120 at PDF 242,
            // print 220 is PDF 341, and the run is right up to print 274.
            var s = Sources.Inst.GetSource("s0504m.mul.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(241, s.PdfPageFor(219));
            Assert.Equal(341, s.PdfPageFor(220));
            Assert.Equal(395, s.PdfPageFor(274));
            Assert.Equal(396, s.PdfPageFor(275));   // labelled "279" in the scan

            // print 276-278 are not in the scan, so the Suttanipāta opens on the next PDF page
            var sn = Sources.Inst.GetSource("s0505m.mul.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(397, sn.PdfPageFor(279));
        }

        [Fact]
        public void MissingPagesPropagateToSiblingBooksSharingOnePdf()
        {
            // A missing page belongs to the PDF, not the book. Where several books share one scan and
            // one continuous page sequence, a gap found in the book that CONTAINS it shifts every
            // sibling that follows it — but the gap is only visible in that one book's XML, so the
            // seeding pass missed the siblings. In the 1957 Apadāna-2 scan, s0510m2 lacks print 186, 214
            // and 215; its siblings' PageStart (13, against 16) absorbs all three, so every book in the
            // PDF lands on the same PDF page for the same print page.
            var apa = Sources.Inst.GetSource("s0510m2.mul.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(new[] { 186, 214, 215 }, apa.MissingPages);
            foreach (var book in new[] { "s0511m.mul.xml", "s0512m.mul.xml" })
            {
                var s = Sources.Inst.GetSource(book, Sources.SourceType.Burmese1957);
                Assert.NotNull(s);
                Assert.Empty(s!.MissingPages);
                Assert.Equal(apa.PdfPageFor(300), s.PdfPageFor(300));
            }

            // The 2010 scan has print 186: PDF 255-261 hold print 237-243 (read by eye), which leaves no
            // page lost before them, so none of the three 2010 books lists it.
            foreach (var book in new[] { "s0510m2.mul.xml", "s0511m.mul.xml", "s0512m.mul.xml" })
                Assert.Empty(Sources.Inst.GetSource(book, Sources.SourceType.Burmese2010)!.MissingPages);

            // s0404a continues s0403a's sequence in the same PDF, so it carries that book's blanks too.
            var an = Sources.Inst.GetSource("s0404a.att.xml", Sources.SourceType.Burmese1957);
            Assert.Equal(new[] { 86, 144, 192, 256, 286, 342 }, an!.MissingPages);

            // The counter-case: s0404t's PageStart (18, against s0403t's 19) ALREADY absorbs the blank
            // at 148. Adding it would double-count and land a page early. Pinned so it stays empty.
            var tik = Sources.Inst.GetSource("s0404t.tik.xml", Sources.SourceType.Burmese1957);
            Assert.Equal(new[] { 266 }, tik!.MissingPages);
            Assert.Equal(18, tik.PageStart);
        }

        [Fact]
        public void TheSeedForAnAtthakathaMatchesTheGapsInItsPageMarkers()
        {
            // The seed came from holes in the XML's Myanmar page-break markers. Pinned so that a future
            // QA correction is a deliberate edit rather than an accident.
            var s = Sources.Inst.GetSource("s0402a.att.xml", Sources.SourceType.Burmese1957);
            Assert.NotNull(s);
            Assert.Equal(new[] { 68, 248 }, s!.MissingPages);
            Assert.Equal(19, s.PageStart);
        }

        [Fact]
        public void TheSihalaBooksAreMappedByTheirOtherPages()
        {
            // They have no Myanmar page markers, only ed="O", so a Myanmar mapping left their PDF button
            // greyed out for good. (#1100)
            foreach (var book in new[] { "e1203n.nrf.xml", "e1205n.nrf.xml", "e1209n.nrf.xml" })
            {
                var s = Sources.Inst.GetSource(book, Sources.SourceType.BurmeseAnya);
                Assert.NotNull(s);
                Assert.Equal(PageEdition.Other, s!.PageEdition);
            }
            Assert.Equal(PageEdition.Myanmar,
                Sources.Inst.GetSource("s0101m.mul.xml", Sources.SourceType.Burmese1957)!.PageEdition);
        }

        [Fact]
        public void TheMoggallanaPancikaOpensThePrintItWasTranscribedFrom()
        {
            // Its text runs from print 33 to print 416. (#1269)
            var s = Sources.Inst.GetSource("e1201n.nrf.xml", Sources.SourceType.BurmeseAnya)!;
            Assert.Equal(PageEdition.Myanmar, s.PageEdition);
            Assert.Equal(48, s.PdfPageFor(33));
            Assert.Equal(431, s.PdfPageFor(416));
        }

        [Fact]
        public void EveryMappedBookCarriesThePageMarkersItsSourceCountsIn()
        {
            // A source counting in a numbering the book lacks, while the book has other page markers, is almost
            // certainly mapped to the wrong numbering (#1100: the Sīhaḷa books count in ed="O"). A book with no
            // page markers at all is fine: View Source opens its PDF at the start page (#1179; e0814n until its
            // markers are added). Reads the installed corpus; nothing to check without one.
            var dir = Environment.GetEnvironmentVariable("CST_XML_DIR")
                      ?? Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "", "Library/Application Support/CSTReader/xml");
            if (!Directory.Exists(dir))
                return;

            int checkedSources = 0;
            var lacking = new System.Collections.Generic.List<string>();
            foreach (var file in Directory.GetFiles(dir, "*.xml").OrderBy(f => f, StringComparer.Ordinal))
            {
                var name = Path.GetFileName(file);
                var types = Sources.Inst.GetAvailableSources(name);
                if (types.Count == 0)
                    continue;
                var editions = BookMarkers.Build(File.ReadAllText(file)).Editions();
                if (editions.Count == 0)
                    continue;
                foreach (var t in types)
                {
                    var edition = Sources.Inst.GetSource(name, t)!.PageEdition;
                    checkedSources++;
                    if (!editions.Contains(edition))
                        lacking.Add($"{name} {t}: no {edition} pages");
                }
            }
            Assert.Empty(lacking);
            Assert.True(checkedSources > 0);
        }

        [Theory]
        // Read by eye (2026-11-28): in the Vuttodaya / Abhidhānappadīpikā / Subodhālaṅkāra scan, the XML's markers for
        // these two books are 52 below the print pages, at the same breaks; the markers are kept. (fsnow, 2026-11-28)
        [InlineData("e0808n.nrf.xml", 192, 250)]
        [InlineData("e0808n.nrf.xml", 193, 251)]
        [InlineData("e0808n.nrf.xml", 201, 259)]
        [InlineData("e0811n.nrf.xml", 156, 214)]
        [InlineData("e0811n.nrf.xml", 157, 215)]
        [InlineData("e0811n.nrf.xml", 189, 247)]
        public void MarkersBelowThePrintPages_OpenTheirPage(string book, int marker, int pdf)
        {
            var s = Sources.Inst.GetSource(book, Sources.SourceType.BurmeseAnya)!;
            Assert.Equal(pdf, s.ForVersion("k9xBQOYvUMDjuKy8egBBCIgF2Yc=").PdfPageFor(marker));
        }
    }
}
