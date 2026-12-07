using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CST.Avalonia.Models;
using CST.Avalonia.Services;
using CST.Avalonia.Services.Tools;
using CST.Conversion;
using CST.Navigation;
using CST.Tools;
using Moq;
using Xunit;

namespace CST.Avalonia.Tests.Tools
{
    /// <summary>
    /// End-to-end tests for the passage tool: resolve a paragraph reference to a start position in a temp
    /// UTF-16 book, read a bounded window, report citation refs + cursors. Script.Devanagari (identity).
    /// </summary>
    public class PassageToolTests
    {
        private static ISettingsService Settings(string dir)
        {
            var m = new Mock<ISettingsService>();
            m.SetupGet(s => s.Settings).Returns(new Settings { XmlBooksDirectory = dir });
            return m.Object;
        }

        private const string Xml =
            "<body><div id=\"dn1\" type=\"book\">" +
            "<pb ed=\"V\" n=\"1.0001\"/>" +
            "<p rend=\"bodytext\" n=\"5\">alpha bravo\u0964 charlie delta\u0964 echo foxtrot\u0964</p>" +
            "</div></body>";

        [Fact]
        public async Task FetchPassage_by_paragraph_returns_window_with_refs()
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                const string book = "s0101m.mul.xml";
                await File.WriteAllTextAsync(Path.Combine(dir, book), Xml, Encoding.Unicode);

                var tool = new PassageTool(Settings(dir));
                var r = await tool.FetchPassageAsync(new PassageRequest(
                    book, new NavigationReference.Paragraph(5), MaxChars: 15, OutputScript: Script.Devanagari));

                Assert.Contains("alpha", r.Text);
                Assert.Equal(5, r.ParagraphNumber);
                Assert.Equal("dn1", r.ParagraphBookCode);
                Assert.Equal("paragraph 5 (dn1)", r.NormalizedReference);
                Assert.Contains(r.Pages, p => p.Edition == PageEdition.Vri && p.Volume == 1 && p.Number == 1);
                Assert.NotNull(r.NextCursor);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        // A book with no paragraph numbers, as 15 corpus books are (#1193): only page breaks place the text.
        private const string PageOnlyXml =
            "<body><p rend=\"centre\">title।</p>" +
            "<pb ed=\"M\" n=\"0.0001\"/><p rend=\"bodytext\">alpha bravo। charlie delta।</p>" +
            "<pb ed=\"M\" n=\"0.0002\"/><p rend=\"bodytext\">echo foxtrot। golf hotel।</p>" +
            "<pb ed=\"M\" n=\"0.0003\"/><p rend=\"bodytext\">india juliet।</p>" +
            "</body>";

        private static async Task<PassageResult> FetchFromPageOnlyBook(PassageRequest request)
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-page-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                await File.WriteAllTextAsync(Path.Combine(dir, request.BookId), PageOnlyXml, Encoding.Unicode);
                return await new PassageTool(Settings(dir)).FetchPassageAsync(request);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Fact]
        public async Task FetchPassage_by_page_reads_that_page_and_stops_at_its_end()
        {
            // #1193: the Assistant asks for the page on screen. A window running on into the next page would
            // describe text the reader may not be looking at, however much budget is left.
            var r = await FetchFromPageOnlyBook(new PassageRequest(
                "e0901n.nrf.xml", new NavigationReference.Page(PageEdition.Myanmar, 2, 0),
                MaxChars: 2400, OutputScript: Script.Devanagari));

            Assert.Contains("echo", r.Text);
            Assert.Contains("hotel", r.Text);
            Assert.DoesNotContain("delta", r.Text);
            Assert.DoesNotContain("india", r.Text);
            Assert.Null(r.ParagraphNumber);
            Assert.Equal("Myanmar page 2", r.NormalizedReference);
            Assert.Equal(new[] { new CST.Search.SnippetPageRef(PageEdition.Myanmar, 0, 2) }, r.Pages);
        }

        [Fact]
        public async Task FetchPassage_by_a_page_the_book_does_not_have_finds_nothing()
        {
            var r = await FetchFromPageOnlyBook(new PassageRequest(
                "e0901n.nrf.xml", new NavigationReference.Page(PageEdition.Myanmar, 99, 0)));

            Assert.Equal("", r.Text);
            Assert.Equal("reference not found", r.NormalizedReference);
        }

        [Fact]
        public async Task A_paragraph_window_keeps_its_paragraph_citation()
        {
            // Citing by page is for page references only: a paragraph book's window is unchanged.
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                const string book = "s0101m.mul.xml";
                await File.WriteAllTextAsync(Path.Combine(dir, book), Xml, Encoding.Unicode);
                var r = await new PassageTool(Settings(dir)).FetchPassageAsync(new PassageRequest(
                    book, new NavigationReference.Paragraph(5), MaxChars: 2400, OutputScript: Script.Devanagari));

                Assert.Equal("paragraph 5 (dn1)", r.NormalizedReference);
                Assert.Contains("foxtrot", r.Text);
            }
            finally
            {
                Directory.Delete(dir, recursive: true);
            }
        }

        [Theory]
        [InlineData(0, 23, 0, 23, "Myanmar page 23")]
        [InlineData(2, 105, 2, 106, "Myanmar pages 2.105-2.106")]
        public void Page_citations_name_the_pages_the_window_covers(
            int volume, int number, int endVolume, int endNumber, string expected)
        {
            var pages = new[]
            {
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, volume, number),
                new CST.Search.SnippetPageRef(PageEdition.Vri, 1, 9),   // another edition: not cited
                new CST.Search.SnippetPageRef(PageEdition.Myanmar, endVolume, endNumber),
            }.Distinct().ToArray();

            Assert.Equal(expected, PassageTool.DescribePages(PageEdition.Myanmar, pages));
        }

        [Fact]
        public async Task FetchPassage_missing_book_returns_empty()
        {
            var tool = new PassageTool(Settings("/nonexistent"));
            var r = await tool.FetchPassageAsync(new PassageRequest("x.xml", new NavigationReference.WholeBook()));

            Assert.Equal("", r.Text);
            Assert.Null(r.NextCursor);
        }

        [Fact]
        public async Task FetchPassage_rejects_a_bookId_outside_the_catalog_no_arbitrary_read()
        {
            // #301: a bookId that isn't an exact catalog file name must never be opened — an ABSOLUTE path makes
            // Path.Combine discard the corpus dir, so without the catalog guard this would read an arbitrary file.
            var dir = Path.Combine(Path.GetTempPath(), "cst-pass-trav-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            var secret = Path.Combine(Path.GetTempPath(), "cst-secret-" + Guid.NewGuid().ToString("N") + ".txt");
            await File.WriteAllTextAsync(secret, "SECRETDATA", Encoding.Unicode);
            try
            {
                var tool = new PassageTool(Settings(dir));

                var abs = await tool.FetchPassageAsync(new PassageRequest(secret, new NavigationReference.WholeBook()));
                Assert.Equal("unknown book", abs.NormalizedReference);
                Assert.Equal("", abs.Text);                    // file never read
                Assert.DoesNotContain("SECRET", abs.Text);

                var rel = await tool.FetchPassageAsync(new PassageRequest("../../etc/hosts", new NavigationReference.WholeBook()));
                Assert.Equal("unknown book", rel.NormalizedReference);
            }
            finally
            {
                try { File.Delete(secret); } catch { }
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
