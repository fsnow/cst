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
        [InlineData("e0813n.nrf.xml", 117, 149)]
        [InlineData("e1007n.nrf.xml", 11, 19)]
        [InlineData("e1007n.nrf.xml", 12, 20)]    // after the dropped re-shots of 11, 10, 11
        [InlineData("e1007n.nrf.xml", 27, 35)]
        [InlineData("e1007n.nrf.xml", 103, 111)]
        [InlineData("e1007n.nrf.xml", 104, 112)]  // after the dropped second copy of 102-103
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
            foreach (var s in AllMappedSources().Where(s => s.Latest != s))
            {
                repaired++;
                Assert.Empty(s.Latest.MissingPages);
                Assert.Empty(s.Latest.PageOverrides);
                Assert.Empty(s.Latest.ExtraPagesAfter);
            }
            Assert.Equal(68, repaired);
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
                new[] { "s0403t.tik.xml", "s0404t.tik.xml" },
            })
            {
                var starts = group.Select(b => Repaired(b, Sources.SourceType.Burmese1957).PageStart).Distinct();
                Assert.Single(starts);
            }
        }
    }
}
