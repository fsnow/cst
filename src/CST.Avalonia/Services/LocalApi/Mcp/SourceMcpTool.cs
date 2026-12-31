using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Server;

namespace CST.Avalonia.Services.LocalApi.Mcp
{
    /// <summary>
    /// MCP <c>open_source</c> tool: open a book's source PDF in the reader. It shares <see cref="SourceService"/>
    /// with <c>POST /v1/source</c>, and the remote-control consent gate with <c>navigate</c>. (#1188)
    /// </summary>
    [McpServerToolType]
    internal sealed class SourceMcpTool
    {
        [McpServerTool(Name = "open_source")]
        [Description("Show the USER a book's source PDF (the scan of the printed edition) in the CST Reader window, "
            + "at a book page or a PDF page. Like 'navigate' it changes what the person in front of the app sees, "
            + "and it needs the same remote-control permission in Settings. Several books often share one PDF; "
            + "'booksInPdf' lists them. Always check 'presented', and read 'note': 'pdfPage' is null while the PDF "
            + "is still downloading. The scans have no text layer, so nothing can be searched or read in them.")]
        public static async Task<SourceResponse> OpenSourceAsync(
            SourceService service,
            [Description("Book id (or give 'pdf' instead): the file name, e.g. 's0101m.mul.xml', or the part before its first dot, e.g. 's0101m'.")]
            string? bookId = null,
            [Description("Which source PDF: '1957', '1960', '2010', '2014', '2024', 'vri' or 'pdf' (the single PDF of a non-canonical text; "
                + "the Visuddhimagga books have '1957' or '1960' instead). '2014' and '2024' are editions printed over several "
                + "years, so the tab title may show another year. "
                + "Omit for the book's first one.")]
            string? source = null,
            [Description("A book page in the numbering the PDF counts in (Myanmar for almost every book): '120', "
                + "'2.0120' (volume 2) or 'M2.0120'. Omit both this and pdfPage to open the book's first page.")]
            string? page = null,
            [Description("A PDF page, used as given. Give this or 'page', not both.")]
            int? pdfPage = null,
            [Description("Instead of a book: a PDF named by its path in the source library, as the 'pdf' field of a "
                + "response gives it, e.g. to see a PDF no book is mapped to yet. Not with 'bookId', 'source' or 'page'.")]
            string? pdf = null,
            [Description("A PDF tab's windowId, from an earlier response or the 'windows' tool, to load this into "
                + "instead of opening a new tab. The tab keeps its windowId.")]
            string? windowId = null,
            [Description("With 'page', in a book that holds several texts each numbered from page 1 (abh02t, abh06t, "
                + "abh09t): the text to find the page in, by the id of its book div, e.g. 'abh2a'. Omit for the first "
                + "text that has the page; 'note' names the others and 'text' says which one opened.")]
            string? text = null,
            [Description("The PDF's zoom as a percentage, 25 to 500. Omit it to keep the zoom the user has set in the "
                + "tab named by windowId; a new tab gets the viewer's own.")]
            double? zoom = null,
            [Description("The horizontal position, as the windows tool gives it in 'left'. Send it with 'zoom' to show a book's PDF as "
                + "the user last had it. Omit it to centre the page.")]
            double? left = null,
            CancellationToken cancellationToken = default)
        {
            var (_, response) = await service.OpenAsync(
                new SourceRequest(bookId, source, page, pdfPage, pdf, windowId, text, zoom, left), cancellationToken);
            return response;
        }

        [McpServerTool(Name = "windows")]
        [Description("List the book and PDF tabs open in the CST Reader window, with the windowId that 'navigate' "
            + "and 'open_source' take to move that same tab: for example the two panes of a side-by-side layout "
            + "the user set up. 'front' is whether a tab is the one showing in its pane, 'zoom' its zoom in percent, 'left' a PDF's horizontal position and 'visiblePage' the page showing now. Needs the same "
            + "remote-control permission as 'navigate'.")]
        public static async Task<WindowsResponse> WindowsAsync(SourceService service,
            CancellationToken cancellationToken = default)
        {
            var (_, response) = await service.ListWindowsAsync(cancellationToken);
            return response;
        }
    }
}
