using System.Collections.Generic;

namespace CST.Avalonia.Services.LocalApi;

/// <summary>
/// Body of <c>POST /v1/source</c> and the arguments of the MCP <c>open_source</c> tool (#1188): open a book's
/// source PDF in the reader at a book page or a PDF page. [fsnow, 2026-12-05] "I would like to open by PDF page or
/// book page. The book ID (e.g. s0101m) should be one way to specify the book."
/// </summary>
/// <param name="BookId">The book's file name or the part left of its first dot ("s0101m"); the same key as
/// navigate's.</param>
/// <param name="Source">"1957", "1960", "2010", "2014", "2024", "vri" or "pdf"; null for the book's first source, in the order of its Sources menu.</param>
/// <param name="Page">A book page in the numbering the PDF counts in: "120", "2.0120" or "M2.0120".</param>
/// <param name="PdfPage">A PDF page, used as given. At most one of <paramref name="Page"/> and this.</param>
/// <param name="Text">With <paramref name="Page"/>: the text of the book to find the page in, by the id of its book
/// div ("abh2a"), for a book whose texts each number their pages from 1 (#1205). The response names the text a page
/// was found in.</param>
/// <param name="Pdf">A PDF named by its SharePoint path within the source library, as the response's
/// <see cref="SourceResponse.Pdf"/> gives it; instead of <paramref name="BookId"/>, and opened at
/// <paramref name="PdfPage"/> or page 1. The PDF need not be mapped to any book. [fsnow, 2026-12-05] "I would like
/// it to also take a SharePoint path"</param>
/// <param name="WindowId">A PDF tab from an earlier response or the windows listing, to load this into instead of a
/// new tab; it keeps its id. [fsnow, 2026-12-05] "Is it possible to send back a window ID to the caller, then have
/// the caller send back that window ID, optionally, to navigate to a new book or page in the same window"</param>
/// <param name="Zoom">The PDF's zoom as a percentage. Without it a tab named by <paramref name="WindowId"/> keeps its
/// own, and a new tab has the viewer's. [fsnow, 2026-12-23] "once I set a zoom level on a book when I am making
/// corrections, I will want that zoom level again" (#1261)</param>
/// <param name="Left">Where to show the PDF page horizontally, as <see cref="WindowInfo.Left"/> gives it, instead of
/// centring it. It needs a zoom. [fsnow, 2026-12-28] "have the API caller pass
/// the last zoom level and horizontal position for the same book" (#1261)</param>
public sealed record SourceRequest(
    string? BookId,
    string? Source = null,
    string? Page = null,
    int? PdfPage = null,
    string? Pdf = null,
    string? WindowId = null,
    string? Text = null,
    double? Zoom = null,
    double? Left = null);

/// <summary>
/// Result of opening a source PDF. <paramref name="Presented"/> is false, with <paramref name="Error"/>, whenever
/// no PDF pane was opened.
/// </summary>
/// <param name="BookId">The canonical file name, once the book is known; otherwise what was sent.</param>
/// <param name="Pdf">The PDF's path in the source library.</param>
/// <param name="BooksInPdf">Every book mapped to the same PDF; more than one when the PDF is shared.</param>
/// <param name="PdfPage">The PDF page opened; null while the PDF is still downloading.</param>
/// <param name="BookPage">The book page the PDF page was worked out from, as edition letter, volume and page
/// ("M2.0120"); null for a raw PDF page, or when no page break in the book names the page.</param>
/// <param name="Text">The id of the book div the page is in ("abh2a"), or null outside one (#1205).</param>
public sealed record SourceResponse(
    bool Presented,
    string? Error,
    string BookId,
    string? Source = null,
    string? Pdf = null,
    IReadOnlyList<string>? BooksInPdf = null,
    int? PdfPage = null,
    string? BookPage = null,
    string? Note = null,
    string? WindowId = null,
    string? Text = null);

/// <summary>
/// One open tab, as the <c>windows</c> listing gives it (#1190): its id to pass back as <c>windowId</c>, and what it
/// shows. <paramref name="Kind"/> is "book" or "pdf". <paramref name="Front"/> is whether it is the tab showing in its
/// pane; <paramref name="Floating"/> whether that pane is in a floating window. <paramref name="Zoom"/> is a
/// percentage: a PDF's own, or the one all books in that script share; null when a PDF's is not known yet (#1261).
/// <paramref name="Left"/> is how far a PDF page is scrolled sideways, in pixels of the page at 100%, negative when there
/// is space to its left, and <paramref name="VisiblePage"/> the PDF page it was read on: the one showing now, where
/// <paramref name="PdfPage"/> is the one last asked for. Both null for a book, or when not known.
/// </summary>
public sealed record WindowInfo(
    string WindowId,
    string Kind,
    string Title,
    bool Front,
    bool Floating,
    string? BookId = null,
    string? Pdf = null,
    int? PdfPage = null,
    double? Zoom = null,
    double? Left = null,
    int? VisiblePage = null);

/// <summary>Result of the <c>windows</c> listing. <paramref name="Windows"/> is null, with
/// <paramref name="Error"/>, when the reader could not be listed.</summary>
public sealed record WindowsResponse(IReadOnlyList<WindowInfo>? Windows, string? Error = null);
