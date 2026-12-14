using System.Collections.Generic;
using System.Linq;
using CST;
using Xunit;

namespace CST.Avalonia.Tests.Models
{
    /// <summary>
    /// The repaired source PDFs (#1136): each has a placeholder page for every print page its scan lacks,
    /// its pages in print order, and drops pages scanned twice. A repaired file's hash gets its own mapping,
    /// the latest; the original and every earlier version with the same pages keep the addSource mapping.
    /// </summary>
    public class SourceRepairedPdfTests
    {
        private static Sources.Source Repaired(string book, Sources.SourceType type) =>
            Sources.Inst.GetSource(book, type)!.Latest;

        [Theory]
        // Read by eye in the repaired copies (2026-11-26): the real page after each placeholder or
        // dropped repeat, and the pages around the reordered vin13t leaf.
        [InlineData("vin02m3.mul.xml", 284, 294)]
        [InlineData("s0510m2.mul.xml", 216, 231)]
        [InlineData("s0502m.mul.xml", 13, 37)]    // Dhammapada opening, after the placeholder for the blank 12
        [InlineData("s0504m.mul.xml", 195, 219)]  // Itivuttaka opening, after the placeholder for the blank 194
        [InlineData("s0505m.mul.xml", 279, 303)]   // Suttanipāta opening, after placeholders for 276-278
        [InlineData("s0504m.mul.xml", 219, 243)]   // the last page before the dropped 99-page repeat
        [InlineData("s0504m.mul.xml", 220, 244)]   // the first page after it
        [InlineData("s0515m.mul.xml", 216, 220)]
        [InlineData("s0519m.mul.xml", 158, 164)]
        [InlineData("s0301m.mul.xml", 156, 193)]
        [InlineData("abh03m11.mul.xml", 63, 68)]
        [InlineData("s0402a.att.xml", 249, 267)]
        [InlineData("s0513a3.att.xml", 407, 416)]
        [InlineData("s0513a3.att.xml", 408, 417)]
        [InlineData("s0513a3.att.xml", 517, 526)]
        [InlineData("s0513a4.att.xml", 232, 238)]
        [InlineData("s0519a.att.xml", 238, 418)]
        [InlineData("vin13t.nrf.xml", 47, 61)]
        [InlineData("vin13t.nrf.xml", 48, 62)]
        [InlineData("vin13t.nrf.xml", 59, 73)]
        [InlineData("vin13t.nrf.xml", 443, 457)]
        [InlineData("abh05t.nrf.xml", 35, 322)]
        [InlineData("vin05t.nrf.xml", 111, 116)]   // the last page before the dropped second copy of 102-111
        [InlineData("vin05t.nrf.xml", 112, 117)]   // the first page after it
        [InlineData("vin05t.nrf.xml", 213, 218)]
        [InlineData("vin09t.nrf.xml", 418, 436)]   // after placeholders for 416-417, which the scan lacks
        [InlineData("vin09t.nrf.xml", 451, 469)]
        // Read by eye (2026-11-30): the scan lacks the leaves 214-215 and 374-375; 419 is the last text page.
        [InlineData("s0517m.mul.xml", 213, 222)]
        [InlineData("s0517m.mul.xml", 214, 223)]   // placeholder
        [InlineData("s0517m.mul.xml", 216, 225)]
        [InlineData("s0517m.mul.xml", 373, 382)]
        [InlineData("s0517m.mul.xml", 376, 385)]
        [InlineData("s0517m.mul.xml", 419, 428)]
        // Read by eye (2026-12-05): the opening page of the last nipāta, after the placeholder for the blank
        // page before it (306, 394, 514), which the Aṅguttara scans lack.
        [InlineData("s0402m3.mul.xml", 307, 338)]
        [InlineData("s0403m3.mul.xml", 395, 413)]
        [InlineData("s0404m4.mul.xml", 515, 537)]
        // Read by eye (2026-12-05): the Vimānavatthu volume lacks the blank 126 and 376; the opening pages after them.
        [InlineData("s0507m.mul.xml", 127, 143)]
        [InlineData("s0508m.mul.xml", 375, 391)]
        [InlineData("s0509m.mul.xml", 377, 393)]
        // Read by eye (2026-12-05): Paṭṭhāna-2 drops the second copy of print 94-95.
        [InlineData("abh03m8.mul.xml", 95, 122)]
        [InlineData("abh03m8.mul.xml", 96, 123)]
        // Read by eye (2026-12-05): the Pācityādi volume lacks the blank 232; 233 is vin02a2's title page.
        [InlineData("vin02a2.att.xml", 233, 243)]
        [InlineData("vin02a2.att.xml", 437, 447)]
        // Read by eye (2026-12-05): the Majjhima-Upari ṭīkā lacks the blank 210 between s0202t and s0203t.
        [InlineData("s0203t.tik.xml", 211, 219)]
        // Read by eye (2026-12-05): Saṃyuttaṭīkā 2 lacks the blank 280 and 392 between books.
        [InlineData("s0304t.tik.xml", 281, 316)]
        [InlineData("s0305t.tik.xml", 393, 428)]
        // Read by eye (2026-12-06): the Kaṅkhāvitaraṇī volume lacks the blank 82 before the Kaṅkhāvitaraṇī.
        [InlineData("vin04t.nrf.xml", 81, 99)]
        [InlineData("vin04t.nrf.xml", 83, 101)]
        [InlineData("vin04t.nrf.xml", 357, 375)]
        [InlineData("s0302a.att.xml", 227, 244)]
        [InlineData("s0303a.att.xml", 229, 246)]
        [InlineData("s0303a.att.xml", 324, 341)]
        public void Repaired1957Pdf_OpensThePrintPage(string book, int print, int pdf) =>
            Assert.Equal(pdf, Repaired(book, Sources.SourceType.Burmese1957).PdfPageFor(print));

        [Theory]
        // Read by eye in the repaired 2010 copies (2026-11-26): the real page after each placeholder,
        // and the page after the dropped repeat in Paṭṭhāna-5.
        [InlineData("s0203m.mul.xml", 204, 214)]
        [InlineData("s0504m.mul.xml", 246, 274)]
        [InlineData("s0506m.mul.xml", 122, 142)]
        [InlineData("abh01m.mul.xml", 140, 162)]
        [InlineData("abh03m7.mul.xml", 286, 320)]
        [InlineData("abh03m8.mul.xml", 380, 410)]
        [InlineData("abh03m11.mul.xml", 113, 123)]
        public void Repaired2010Pdf_OpensThePrintPage(string book, int print, int pdf) =>
            Assert.Equal(pdf, Repaired(book, Sources.SourceType.Burmese2010).PdfPageFor(print));

        [Theory]
        // Read by eye in the repaired Añña copies (2026-11-26): the real page after each placeholder
        // or dropped repeat.
        [InlineData("e0906n.nrf.xml", 28, 35)]
        [InlineData("e0201n.nrf.xml", 110, 221)]
        [InlineData("e0401n.nrf.xml", 86, 93)]
        [InlineData("e0401n.nrf.xml", 114, 121)]  // placeholder: the scan lacks 114-115
        [InlineData("e0401n.nrf.xml", 116, 123)]
        [InlineData("e0401n.nrf.xml", 324, 331)]  // the last text page
        [InlineData("e0602n.nrf.xml", 176, 179)]
        [InlineData("e0702n.nrf.xml", 162, 177)]
        [InlineData("e0702n.nrf.xml", 185, 200)]  // the scan's last text page, which breaks off mid-sentence
        [InlineData("e0702n.nrf.xml", 187, 202)]  // placeholder: the scan lacks 186-187
        [InlineData("e0806n.nrf.xml", 211, 214)]
        [InlineData("e0806n.nrf.xml", 212, 215)]  // after the dropped second shot of 211
        [InlineData("e0806n.nrf.xml", 286, 289)]  // the last page, with the closing verses
        [InlineData("e1003n.nrf.xml", 133, 135)]
        [InlineData("e1003n.nrf.xml", 134, 136)]  // placeholder: the scan lacks 134
        [InlineData("e1003n.nrf.xml", 135, 137)]
        [InlineData("e1003n.nrf.xml", 147, 149)]  // the last text page, with the colophon
        [InlineData("e0703n.nrf.xml", 216, 222)]
        [InlineData("e0703n.nrf.xml", 254, 260)]
        [InlineData("e0804n.nrf.xml", 269, 276)]
        [InlineData("e0804n.nrf.xml", 270, 277)]   // after the dropped second copy of 269
        [InlineData("e0804n.nrf.xml", 353, 360)]
        [InlineData("e0804n.nrf.xml", 375, 382)]
        [InlineData("e1007n.nrf.xml", 11, 20)]
        [InlineData("e1007n.nrf.xml", 12, 21)]    // after the dropped re-shots of 11, 10, 11
        [InlineData("e1007n.nrf.xml", 27, 36)]
        [InlineData("e1007n.nrf.xml", 103, 112)]
        [InlineData("e1007n.nrf.xml", 104, 113)]  // after the dropped second copy of 102-103
        [InlineData("e1008n.nrf.xml", 33, 38)]
        [InlineData("e1008n.nrf.xml", 34, 39)]    // after the dropped second shot of 36
        [InlineData("e1008n.nrf.xml", 57, 62)]
        [InlineData("e1008n.nrf.xml", 58, 63)]    // placeholder: the scan lacks 58
        [InlineData("e1008n.nrf.xml", 59, 64)]
        [InlineData("e1008n.nrf.xml", 81, 86)]    // the last text page
        public void RepairedAnyaPdf_OpensThePrintPage(string book, int print, int pdf) =>
            Assert.Equal(pdf, Repaired(book, Sources.SourceType.BurmeseAnya).PdfPageFor(print));

        private static IEnumerable<Sources.Source> AllMappedSources() =>
            Books.Inst.Select(b => b.FileName).SelectMany(f =>
                Sources.Inst.GetAvailableSources(f).Select(t => Sources.Inst.GetSource(f, t)!));

        [Fact]
        public void ARepairedPdfNeedsNoMissingPagesOrOverrides()
        {
            // A repaired copy has a placeholder for every page the scan lacks and its pages in print
            // order, with every repeat dropped, so a book on it maps by PageStart alone.
            var repaired = 0;
            // Each volume's own PDF too (#546).
            foreach (var s in AllMappedSources().SelectMany(s => s.AllPdfs).Where(s => s.Latest != s))
            {
                repaired++;
                // vin12t's split copy (#1167) only splits the spreads; it adds no placeholders, so its gaps remain.
                if (s.Path.EndsWith("/Pacityadiyojanapali-1-2.pdf"))
                    Assert.Equal(new[] { 408, 546 }, s.Latest.MissingPages);
                else
                    Assert.Empty(s.Latest.MissingPages);
                Assert.Empty(s.Latest.PageOverrides);
                Assert.Empty(s.Latest.ExtraPagesAfter);
            }
            Assert.Equal(94, repaired);   // 94 with abh02t's second text (#1205)
        }

        [Fact]
        public void TheOriginalScansKeepTheirMapping()
        {
            // vin13t: both SharePoint versions of the original have the same pages (the second, of
            // 2026-11-17, changed only metadata); the repaired file puts the scan's 48, 47 in print order.
            var s = Sources.Inst.GetSource("vin13t.nrf.xml", Sources.SourceType.Burmese1957)!;
            foreach (var original in new[] { "RwBmROq0lVfqIvdRIB8d2RPgdTg=", "Y/967oP2IctGHKHw51LVUEn8sfk=" })
            {
                Assert.Same(s, s.ForVersion(original));
                Assert.Equal(60, s.ForVersion(original).PdfPageFor(48));
            }
            Assert.Equal(62, s.ForVersion("8dpTHx/4GZ/UuovEyXg7OWOvrvk=").PdfPageFor(48));
            Assert.Equal(62, s.ForVersion(null).PdfPageFor(48));
        }

        [Fact]
        public void E0401n_OriginalScanLacksPrint114To115()
        {
            // Read by eye (2026-11-27): PDF 122 is print 113 and PDF 123 is print 116; PDF 331 is 324, the
            // last text page. Print 324 had mapped past the end of the PDF.
            var s = Sources.Inst.GetSource("e0401n.nrf.xml", Sources.SourceType.BurmeseAnya)!;
            var original = s.ForVersion("Hry8vsD4gboGIVKllmSqRgJ11RY=");
            Assert.Equal(122, original.PdfPageFor(113));
            Assert.Equal(123, original.PdfPageFor(116));
            Assert.Equal(331, original.PdfPageFor(324));
        }

        [Fact]
        public void E0904n_EveryVersionAllowsForTheBlankPrint188()
        {
            // Read by eye (2026-12-06): in the original, PDF 206 is print 187, closing the Ekakanipāta, and 207 is
            // 189, opening the Tikanipāta; 380 is 362, the last page. The repaired copy has a placeholder at 207.
            var s = Sources.Inst.GetSource("e0904n.nrf.xml", Sources.SourceType.BurmeseAnya)!;
            var original = s.ForVersion("tMHPdaPxosZuTrd+pt8Ve/q/r6E=");
            Assert.Equal(206, original.PdfPageFor(187));
            Assert.Equal(207, original.PdfPageFor(189));
            Assert.Equal(380, original.PdfPageFor(362));
            var repaired = s.ForVersion("yIk+AqcUKXRHXvRYHmC02UkojKk=");
            Assert.Same(s.Latest, repaired);
            Assert.Equal(207, repaired.PdfPageFor(188));   // placeholder
            Assert.Equal(208, repaired.PdfPageFor(189));
            Assert.Equal(381, repaired.PdfPageFor(362));
        }

        [Fact]
        public void S0303a_OriginalScanLacksPrint228()
        {
            // Read on screen (2026-12-07, fsnow) and by eye: in the original, PDF 244 is print 227, closing the
            // Nidānavagga-aṭṭhakathā, and 245 is the Khandhavagga-aṭṭhakathā's opening page (229). The blank 228 was not scanned.
            var s = Sources.Inst.GetSource("s0303a.att.xml", Sources.SourceType.Burmese1957)!;
            var original = s.ForVersion("WAITxVq9e9dcJiFuxNq/YQ/PZIs=");
            Assert.Same(s, original);
            Assert.Equal(245, original.PdfPageFor(229));
            Assert.Equal(340, original.PdfPageFor(324));
            Assert.Same(s.Latest, s.ForVersion("eIPdFRNsbtCUaMD62FwZiSJcoKE="));
            Assert.Equal(246, s.Latest.PdfPageFor(229));
        }

        [Fact]
        public void S0513a3_OriginalScanRepeatsPrint406To407()
        {
            // Read by eye (2026-12-07): in the original, PDF 415-416 are print 406-407, 417-418 the same leaf photographed
            // again, and 419 is 408. The repaired copy drops 417-418.
            var s = Sources.Inst.GetSource("s0513a3.att.xml", Sources.SourceType.Burmese1957)!;
            var original = s.ForVersion("xHn//SNhCcD1yIYTOACdz2SS4QY=");
            Assert.Same(s, original);
            Assert.Equal(416, original.PdfPageFor(407));
            Assert.Equal(419, original.PdfPageFor(408));
            Assert.Same(s.Latest, s.ForVersion("URN2KvB8wideZazNPDLC/DBNa5c="));
            Assert.Equal(417, s.Latest.PdfPageFor(408));
        }

        [Fact]
        public void Vin04t_OriginalScanLacksPrint82()
        {
            // Read by eye in the repaired copy (2026-12-06), which is the original with one page added after PDF 99:
            // in the original, PDF 19 is print 1, 99 is 81 (the end of the Bhikkhunīpātimokkha), 100 is 83 and 374
            // is 357, the last page.
            var s = Sources.Inst.GetSource("vin04t.nrf.xml", Sources.SourceType.Burmese1957)!;
            Assert.EndsWith("Kaṅkhāvitaraṇī-aṭṭhakathā.pdf", s.Path);
            var original = s.ForVersion("685TfCy+wz3XGxoc5TAtxEo1R/o=");
            Assert.Equal(19, original.PdfPageFor(1));
            Assert.Equal(99, original.PdfPageFor(81));
            Assert.Equal(100, original.PdfPageFor(83));
            Assert.Equal(374, original.PdfPageFor(357));
        }

        [Fact]
        public void E1007n_EveryVersionAllowsForTheMissingPrint5()
        {
            // Read by eye in the first repaired copy (2026-12-07, fsnow): PDF 10 is print 1, 12 is 3, 13 is 4, 14 is 6,
            // 17 is 9, 29 the placeholder for 21, 103 is 95, 205 is 197. The original's pages before its first
            // repeat (PDF 20) are the same; the rebuild has a placeholder for 5 at PDF 14.
            var s = Sources.Inst.GetSource("e1007n.nrf.xml", Sources.SourceType.BurmeseAnya)!;
            var firstRepair = s.ForVersion("1jgw5eeJxPGZlzLrY/lo5UjK0xo=");
            Assert.Equal(10, firstRepair.PdfPageFor(1));
            Assert.Equal(13, firstRepair.PdfPageFor(4));
            Assert.Equal(14, firstRepair.PdfPageFor(6));
            Assert.Equal(29, firstRepair.PdfPageFor(21));
            Assert.Equal(103, firstRepair.PdfPageFor(95));
            Assert.Equal(205, firstRepair.PdfPageFor(197));
            var original = s.ForVersion("LyVwC68Wq3AeHnx2dIliFNh8NUc=");
            Assert.Equal(10, original.PdfPageFor(1));
            Assert.Equal(13, original.PdfPageFor(4));
            Assert.Equal(14, original.PdfPageFor(6));
            var rebuild = s.ForVersion("Mxi2qBqMWpYskTMoYXlPvQooL+4=");
            Assert.Same(s.Latest, rebuild);
            Assert.Equal(14, rebuild.PdfPageFor(5));   // placeholder
            Assert.Equal(15, rebuild.PdfPageFor(6));
            Assert.Equal(206, rebuild.PdfPageFor(197));
        }

        [Fact]
        public void Vin01a_EveryVersionAllowsForTheMissingPrint258To259()
        {
            // Read by eye in the first repaired copy (2026-12-05): PDF 271 is print 257, 272 is 260, 312 is
            // 300, 357 is 345. The original has the two repeats after 135 as well; the rebuild has
            // placeholders for 258-259, so it runs as the original does.
            var s = Sources.Inst.GetSource("vin01a.att.xml", Sources.SourceType.Burmese1957)!;
            var firstRepair = s.ForVersion("5JtoIlHghSt/L1OdbP6fqYrADWs=");
            Assert.Equal(271, firstRepair.PdfPageFor(257));
            Assert.Equal(272, firstRepair.PdfPageFor(260));
            Assert.Equal(312, firstRepair.PdfPageFor(300));
            Assert.Equal(357, firstRepair.PdfPageFor(345));
            var original = s.ForVersion("VC5tqb7PX+RW+T2gNKQQ70TZ2UQ=");
            Assert.Equal(274, original.PdfPageFor(260));
            var rebuild = s.ForVersion("FInPDPrpxoRQzoKDTHqWeG/uL2Q=");
            Assert.Same(s.Latest, rebuild);
            Assert.Equal(272, rebuild.PdfPageFor(258));   // placeholder
            Assert.Equal(274, rebuild.PdfPageFor(260));
            Assert.Equal(359, rebuild.PdfPageFor(345));
        }

        [Fact]
        public void Vin05t_Print203IsTheScansLastPage()
        {
            // Read by eye (2026-11-27): the original scan's last page, PDF 484, after the back cover, is print
            // 203, continuing print 202 (PDF 217). The repaired copy puts it in print order, at PDF 208.
            var s = Sources.Inst.GetSource("vin05t.nrf.xml", Sources.SourceType.Burmese1957)!;
            var original = s.ForVersion("Sr8VouZuPBV0MTqzkNMuduM3iQk=");
            Assert.Equal(217, original.PdfPageFor(202));
            Assert.Equal(484, original.PdfPageFor(203));
            Assert.Equal(219, original.PdfPageFor(205));
            Assert.Equal(208, s.Latest.PdfPageFor(203));
            Assert.Equal(210, s.Latest.PdfPageFor(205));
        }

        [Theory]
        // Read by eye in the original scans (2026-11-30), from the end-page check: each book's last page and
        // the pages either side of the break the mapping now accounts for.
        [InlineData("s0517m.mul.xml", Sources.SourceType.Burmese1957, "8WX+EoGnli4XMxdGe2lk1H4URd8=", 213, 222)]
        [InlineData("s0517m.mul.xml", Sources.SourceType.Burmese1957, "8WX+EoGnli4XMxdGe2lk1H4URd8=", 216, 223)]
        [InlineData("s0517m.mul.xml", Sources.SourceType.Burmese1957, "8WX+EoGnli4XMxdGe2lk1H4URd8=", 373, 380)]
        [InlineData("s0517m.mul.xml", Sources.SourceType.Burmese1957, "8WX+EoGnli4XMxdGe2lk1H4URd8=", 376, 381)]
        [InlineData("s0517m.mul.xml", Sources.SourceType.Burmese1957, "8WX+EoGnli4XMxdGe2lk1H4URd8=", 419, 424)]
        [InlineData("e0806n.nrf.xml", Sources.SourceType.BurmeseAnya, "iayaVpuAY67Ss5khklv4I8LH1T8=", 211, 214)]
        [InlineData("e0806n.nrf.xml", Sources.SourceType.BurmeseAnya, "iayaVpuAY67Ss5khklv4I8LH1T8=", 212, 216)]
        [InlineData("e0806n.nrf.xml", Sources.SourceType.BurmeseAnya, "iayaVpuAY67Ss5khklv4I8LH1T8=", 286, 290)]
        [InlineData("e1003n.nrf.xml", Sources.SourceType.BurmeseAnya, "7IseusqIc8xkm/IYREu4UNhUIU0=", 133, 135)]
        [InlineData("e1003n.nrf.xml", Sources.SourceType.BurmeseAnya, "7IseusqIc8xkm/IYREu4UNhUIU0=", 135, 136)]
        [InlineData("e1003n.nrf.xml", Sources.SourceType.BurmeseAnya, "7IseusqIc8xkm/IYREu4UNhUIU0=", 147, 148)]
        [InlineData("e0702n.nrf.xml", Sources.SourceType.BurmeseAnya, "m+5v4AG4s4WbEQEpPQ/ggwDpaT8=", 185, 202)]
        public void OriginalScan_OpensThePrintPage(string book, Sources.SourceType type, string hash, int print, int pdf) =>
            Assert.Equal(pdf, Sources.Inst.GetSource(book, type)!.ForVersion(hash).PdfPageFor(print));

        [Fact]
        public void E1008n_TheRepairedFileReplacesTheOldScan()
        {
            // The repaired file is built from a different, better scan but goes up at the same path. The old
            // scan keeps its addSource mapping; the better scan's own hash was never at that path, so it gets the latest.
            var s = Sources.Inst.GetSource("e1008n.nrf.xml", Sources.SourceType.BurmeseAnya)!;
            Assert.Same(s, s.ForVersion("3aalkvanTXDnTKpCnfW8T+AZffo="));
            Assert.Equal(5, s.PageStart);
            Assert.Same(s.Latest, s.ForVersion("XKHEG/MaMiKyQ6M0OARe9i2K950="));
            Assert.Equal(63, s.Latest.PdfPageFor(58));
        }

        [Fact]
        public void SiblingBooksOnARepairedPdfShareOneStartPage()
        {
            // Books that continue one page run in one volume no longer absorb each other's gaps.
            foreach (var group in new[]
            {
                new[] { "s0501m.mul.xml", "s0502m.mul.xml", "s0503m.mul.xml", "s0504m.mul.xml", "s0505m.mul.xml" },
                new[] { "s0510m2.mul.xml", "s0511m.mul.xml", "s0512m.mul.xml" },
                new[] { "s0519m.mul.xml", "s0520m.nrf.xml" },
                new[] { "s0301m.mul.xml", "s0302m.mul.xml" },
                new[] { "s0403a.att.xml", "s0404a.att.xml" },
                new[] { "s0302a.att.xml", "s0303a.att.xml" },
                new[] { "s0403t.tik.xml", "s0404t.tik.xml" },
            })
            {
                var starts = group.Select(b => Repaired(b, Sources.SourceType.Burmese1957).PageStart).Distinct();
                Assert.Single(starts);
            }
        }
    }
}
