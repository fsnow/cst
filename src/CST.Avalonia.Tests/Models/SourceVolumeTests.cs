using System;
using System.Linq;
using CST;
using Xunit;

namespace CST.Avalonia.Tests.Models
{
    /// <summary>
    /// Books whose Myanmar page numbers start over in each volume have a PDF and mapping per volume, picked by the
    /// page's volume ("2.0120" is volume 2 page 120). A volume with no entry uses the book's own mapping; a volume
    /// with no scan has none, and View Source opens a placeholder page there. (#546)
    /// </summary>
    public class SourceVolumeTests
    {
        private static Sources.Source Book() => new(Sources.SourceType.Burmese1957, 15, "vol1.pdf");

        [Fact]
        public void A_page_without_a_volume_or_in_an_unlisted_volume_gets_the_books_mapping()
        {
            var book = Book();
            book.AddVolume(2, new Sources.Source(Sources.SourceType.Burmese1957, 6, "vol2.pdf"));
            Assert.Same(book, book.ForVolume(null));
            Assert.Same(book, book.ForVolume(1));
            Assert.Same(book, book.ForVolume(0));
        }

        [Fact]
        public void A_listed_volume_gets_its_own_PDF_and_mapping()
        {
            var book = Book();
            var vol2 = new Sources.Source(Sources.SourceType.Burmese1957, 6, "vol2.pdf", new[] { 66 });
            book.AddVolume(2, vol2);
            Assert.Same(vol2, book.ForVolume(2));
            Assert.Equal("vol2.pdf", book.ForVolume(2)!.Path);
            Assert.Equal(6 + 99 - 1, book.ForVolume(2)!.PdfPageFor(100));
            Assert.Equal(new[] { "vol1.pdf", "vol2.pdf" }, book.AllPdfs.Select(s => s.Path));
        }

        [Fact]
        public void A_volume_without_a_scan_has_no_mapping()
        {
            var book = Book();
            book.AddVolume(2, null);
            Assert.Null(book.ForVolume(2));
            Assert.Single(book.AllPdfs);
        }

        [Fact]
        public void Two_mappings_for_one_volume_are_an_error()
        {
            var book = Book();
            book.AddVolume(2, null);
            Assert.Throws<InvalidOperationException>(() => book.AddVolume(2, Book()));
        }

        private static Sources.Source Volume(string book, int volume, Sources.SourceType type = Sources.SourceType.Burmese1957) =>
            Sources.Inst.GetSource(book, type)!.ForVolume(volume)!;

        // [observed] Start and last pages measured on screen with the maintainer, 2026-12-13: the PDF page of
        // print 1 and of the book's last page in the volume, with the pages the scan lacks.
        [Theory]
        [InlineData("vin01a.att.xml", 2, "Pārājikakaṇḍa-aṭṭhakathā-2.pdf", 6, 312, 317)]
        [InlineData("s0201a.att.xml", 2, "Mūlapaṇṇāsa-aṭṭhakathā -2.pdf", 4, 320, 323)]
        [InlineData("s0201t.tik.xml", 2, "Mūlapaṇṇāsa-ṭīkā-2.pdf", 6, 324, 329)]
        [InlineData("s0502a.att.xml", 2, "Dhammapada-aṭṭhakathā-2.pdf", 13, 456, 468)]
        [InlineData("s0505a.att.xml", 2, "Suttanipāta-aṭṭhakathā - 2.pdf", 6, 324, 329)]
        [InlineData("s0510a.att.xml", 2, "Apadāna-aṭṭhakathā-2.pdf", 13, 303, 315)]
        [InlineData("s0513a4.att.xml", 5, "Jātaka-aṭṭhakathā-5.pdf", 5, 113, 115)]
        [InlineData("s0517a.att.xml", 2, "Paṭisambhidāmagga-aṭṭhakathā-2.pdf", 7, 323, 327)]
        [InlineData("vin07t.nrf.xml", 2, "Vimativinodanī-ṭīkā-2.pdf", 18, 322, 336)]
        [InlineData("vin11t.nrf.xml", 2, "Vinayavinicchaya Tika Part 2.pdf", 9, 530, 538)]
        [InlineData("abh08t.nrf.xml", 2, "Abhidhammavatara Abhinava Tika-2.pdf", 6, 378, 383)]
        public void The_1957_volumes_open_where_they_were_measured(string book, int volume, string pdf, int start,
            int lastPrint, int lastPdf)
        {
            var v = Volume(book, volume);
            Assert.EndsWith("/" + pdf, v.Path);
            Assert.Equal(start, v.PdfPageFor(1));
            Assert.Equal(lastPdf, v.PdfPageFor(lastPrint));
        }

        [Theory]
        [InlineData("e0902n.nrf.xml", "2. Majjhimanikāya (Pu-Vi)_Vol 2.pdf", 13, 143, 155)]
        [InlineData("e0902n.nrf.xml", "2. Majjhimanikāya (Pu-Vi)_Vol 2.pdf", 13, 145, 156)]
        [InlineData("e0903n.nrf.xml", "3. Saṃyuttanikāya (Pu-Vi)_Vol 2.pdf", 24, 317, 340)]
        [InlineData("e0904n.nrf.xml", "4. Aṅguttaranikāya (Pu-Vi)_Vol 2.pdf", 9, 35, 43)]
        [InlineData("e0904n.nrf.xml", "4. Aṅguttaranikāya (Pu-Vi)_Vol 2.pdf", 9, 138, 142)]
        [InlineData("e0904n.nrf.xml", "4. Aṅguttaranikāya (Pu-Vi)_Vol 2.pdf", 9, 275, 279)]
        [InlineData("e0905n.nrf.xml", "5. Vinayapiṭaka (Pu-Vi)_Vol 2.pdf", 19, 282, 300)]
        public void The_Sangayana_volumes_open_where_they_were_measured(string book, string pdf, int start,
            int print, int pdfPage)
        {
            var v = Volume(book, 2, Sources.SourceType.BurmeseAnya);
            Assert.EndsWith("/" + pdf, v.Path);
            Assert.Equal(start, v.PdfPageFor(1));
            Assert.Equal(pdfPage, v.PdfPageFor(print));
        }

        // e0813n holds both volumes of the Bālāvatāra (VipassanaTech/tipitaka-xml#3413), each with its own PDF.
        [Fact]
        public void The_Balavatara_opens_each_volumes_own_scan()
        {
            var book = Sources.Inst.GetSource("e0813n.nrf.xml", Sources.SourceType.BurmeseAnya)!;
            Assert.Same(book, book.ForVolume(1));
            Assert.EndsWith("/14a. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-1).pdf", book.Path);
            Assert.Equal(160, book.PdfPageFor(1));
            Assert.Equal(415, book.PdfPageFor(256));
            var vol2 = book.ForVolume(2)!;
            Assert.EndsWith("/14b. Bālāvatāra gaṇṭhipadatthavinicchayasāra (Vol-2).pdf", vol2.Path);
            Assert.Equal(33, vol2.ForVersion("bBhySsq+hAHOfRbOymAlCr7yKPE=").PdfPageFor(1));
            Assert.Equal(33, vol2.Latest.PdfPageFor(1));
        }

        [Fact]
        public void Each_volume_keeps_the_pages_its_scan_lacks()
        {
            Assert.Equal(new[] { 76, 77 }, Volume("s0513a4.att.xml", 5).MissingPages);
            Assert.Equal(new[] { 90, 91 }, Volume("s0517a.att.xml", 2).MissingPages);
            Assert.Equal(new[] { 66, 82, 270 }, Volume("vin07t.nrf.xml", 2).MissingPages);
            Assert.Equal(new[] { 144 }, Volume("e0902n.nrf.xml", 2, Sources.SourceType.BurmeseAnya).MissingPages);
            Assert.Equal(new[] { 36, 37, 136, 137 }, Volume("e0904n.nrf.xml", 2, Sources.SourceType.BurmeseAnya).MissingPages);
        }

        // [observed] Repaired copies built 2026-12-13 with placeholders in the gaps; print 1 does not move.
        [Theory]
        [InlineData("s0513a4.att.xml", 5, "r8SQYHu0zMVrBYdTgZWvsIpFo5w=", "ZuEK6c72G7PQ4v3c7lVVQGK4XsM=", 113, 115, 117)]
        [InlineData("s0517a.att.xml", 2, "5UAL9wz5KEYHbAGYSnqg58PAzuc=", "h7mUuoUgYcdUtCYGuHHbEgSJNNU=", 323, 327, 329)]
        [InlineData("s0517a.att.xml", 2, "5UAL9wz5KEYHbAGYSnqg58PAzuc=", "NWYENH4ylTvJgz1j43fqKuqsbuI=", 323, 327, 329)]
        [InlineData("vin07t.nrf.xml", 2, "8cRar8An2c2428Me63y0ykY6XZE=", "7UqmyPPp5l8YD8RCkYRcloZWy98=", 322, 336, 339)]
        public void A_repaired_volume_PDF_has_its_own_mapping(string book, int volume, string original, string repaired,
            int print, int originalPdf, int repairedPdf)
        {
            var v = Volume(book, volume);
            Assert.Equal(originalPdf, v.ForVersion(original).PdfPageFor(print));
            Assert.Equal(repairedPdf, v.ForVersion(repaired).PdfPageFor(print));
            Assert.Equal(v.PdfPageFor(1), v.ForVersion(repaired).PdfPageFor(1));
        }

        [Theory]
        [InlineData("e0902n.nrf.xml", "K/8vhEs4CZ3RceR+4r3Sr5qgeyU=", "InYBTdB36+cKnaAmYcmwP+KQxVU=", 145, 156, 157)]
        [InlineData("e0904n.nrf.xml", "Sk3+31thOEj02sBCTDBxs489590=", "QC8p4z6BcIlASSnhYTxYhm/FCcw=", 138, 142, 146)]
        public void A_repaired_Sangayana_volume_has_its_own_mapping(string book, string original, string repaired,
            int print, int originalPdf, int repairedPdf)
        {
            var v = Volume(book, 2, Sources.SourceType.BurmeseAnya);
            Assert.Equal(originalPdf, v.ForVersion(original).PdfPageFor(print));
            Assert.Equal(repairedPdf, v.ForVersion(repaired).PdfPageFor(print));
        }

        [Fact]
        public void The_split_Vinayalankara_volume_2_counts_one_printed_page_per_PDF_page()
        {
            // [observed] egret-cst, 2026-12-13: on the split copy every folio read fits print = PDF - 11.
            var v = Volume("vin08t.nrf.xml", 2);
            Assert.Equal(6, v.ForVersion("GxjwE4+pLej0tF9yKqCKGqKBJDI=").PdfPageFor(1));
            Assert.Equal(12, v.ForVersion("IoC48HLEn/VIX/lGXDuNWHQh5Nc=").PdfPageFor(1));
            Assert.Equal(445, v.ForVersion("IoC48HLEn/VIX/lGXDuNWHQh5Nc=").PdfPageFor(434));
        }

        // [observed] egret-cst, 2026-12-14: split copies of the last four two-page scans (#1167).
        [Theory]
        [InlineData("vin08t.nrf.xml", "6ypvPvopxAvmpi5DhNe0rqD/I4c=", 4, "74TyBRFMgakRf6dZE0kQNpv91pk=", 7)]
        [InlineData("vin12t.nrf.xml", "tVT47LilktY/UrgqGmjISdt3GD4=", 12, "LpAWPeBo26IIBxJtVpLxFud59cY=", 49)]
        [InlineData("abh06t.nrf.xml", "siTuduhn/+cRuzlhbIo+o1wHx+g=", 7, "aaUK7dwc8gBaXa34l4K0T9+inQQ=", 13)]
        [InlineData("abh07t.nrf.xml", "dSTfpiHAXHXdk6YqjwqTDB7gr00=", 11, "uIYQWGI7EEe50iU6s783Brg1sQ4=", 21)]
        public void A_split_two_page_scan_has_its_own_start_page(string book, string original, int originalStart,
            string split, int splitStart)
        {
            var s = Sources.Inst.GetSource(book, Sources.SourceType.Burmese1957)!;
            Assert.Equal(originalStart, s.ForVersion(original).PdfPageFor(1));
            Assert.Equal(splitStart, s.ForVersion(split).PdfPageFor(1));
            Assert.Equal(splitStart + 99, s.ForVersion(split).PdfPageFor(100));
        }

        [Fact]
        public void The_book_after_the_repaired_Jataka_5_gaps_moves_two_pages()
        {
            var s0514a1 = Sources.Inst.GetSource("s0514a1.att.xml", Sources.SourceType.Burmese1957)!;
            Assert.Equal(116, s0514a1.ForVersion("r8SQYHu0zMVrBYdTgZWvsIpFo5w=").PdfPageFor(114));
            Assert.Equal(118, s0514a1.ForVersion("ZuEK6c72G7PQ4v3c7lVVQGK4XsM=").PdfPageFor(114));
        }

        [Fact]
        public void A_volume_that_continues_the_numbering_stays_in_the_books_PDF()
        {
            // abh08t: volume 0 runs 1-138 and volume 1 139-360, both in the first PDF; volume 2 starts over.
            var book = Sources.Inst.GetSource("abh08t.nrf.xml", Sources.SourceType.Burmese1957)!;
            Assert.Same(book, book.ForVolume(0));
            Assert.Same(book, book.ForVolume(1));
            Assert.NotSame(book, book.ForVolume(2));
        }

        [Fact]
        public void The_Suurassatiniiti_has_no_scan_of_part_2()
        {
            // No scan of part 2 has been found (2026-12-13).
            var book = Sources.Inst.GetSource("e1007n.nrf.xml", Sources.SourceType.BurmeseAnya)!;
            Assert.Same(book, book.ForVolume(1));
            Assert.Null(book.ForVolume(2));
        }

        [Fact]
        public void A_volume_PDF_lists_the_books_mapped_to_it()
        {
            var jataka5 = Volume("s0513a4.att.xml", 5).Path;
            Assert.Equal(new[] { "s0513a4.att.xml", "s0514a1.att.xml" }, Sources.Inst.BooksWithPdf(jataka5));
            var vin01a2 = Volume("vin01a.att.xml", 2).Path;
            Assert.Equal(new[] { "vin01a.att.xml" }, Sources.Inst.BooksWithPdf(vin01a2));
            Assert.Equal(vin01a2, Sources.Inst.MappedPdfPath(vin01a2.ToUpperInvariant()));
        }

        [Fact]
        public void Every_volume_mapping_is_well_formed()
        {
            int volumes = 0;
            foreach (var book in Books.Inst)
                foreach (var type in Sources.Inst.GetAvailableSources(book.FileName))
                    foreach (var (number, v) in Sources.Inst.GetSource(book.FileName, type)!.Volumes)
                    {
                        volumes++;
                        if (v == null) continue;
                        Assert.Empty(v.Volumes);
                        Assert.Equal(type, v.SourceType);
                        Assert.Equal(v.MissingPages.OrderBy(p => p).Distinct().ToArray(), v.MissingPages);
                        Assert.True(v.PageStart >= 1, $"{book.FileName} volume {number}");
                    }
            Assert.Equal(25, volumes);   // 18 with e0813n volume 1 (no scan), and 7 in the 2024-2025 edition (#1255)
        }
    }
}
