using System.Collections.Generic;

namespace CST.Avalonia.Services.LocalApi;

/// <summary>
/// Body of <c>POST /v1/source</c> and the arguments of the MCP <c>open_source</c> tool (#1188): open a book's
/// source PDF in the reader at a book page or a PDF page. [fsnow, 2026-12-05] "I would like to open by PDF page or
/// book page. The book ID (e.g. s0101m) should be one way to specify the book."
/// </summary>
/// <param name="BookId">The book's file name or the part left of its first dot ("s0101m"); the same key as
/// navigate's.</param>
/// <param name="Source">"1957", "2010", "vri" or "pdf"; null for the book's first source in toolbar order.</param>
/// <param name="Page">A book page in the numbering the PDF counts in: "120", "2.0120" or "M2.0120".</param>
/// <param name="PdfPage">A PDF page, used as given. At most one of <paramref name="Page"/> and this.</param>
/// <param name="Pdf">A PDF named by its SharePoint path within the source library, as the response's
/// <see cref="SourceResponse.Pdf"/> gives it; instead of <paramref name="BookId"/>, and opened at
/// <paramref name="PdfPage"/> or page 1. The PDF need not be mapped to any book. [fsnow, 2026-12-05] "I would like
/// it to also take a SharePoint path"</param>
public sealed record SourceRequest(
    string? BookId,
    string? Source = null,
    string? Page = null,
    int? PdfPage = null,
    string? Pdf = null);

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
public sealed record SourceResponse(
    bool Presented,
    string? Error,
    string BookId,
    string? Source = null,
    string? Pdf = null,
    IReadOnlyList<string>? BooksInPdf = null,
    int? PdfPage = null,
    string? BookPage = null,
    string? Note = null);
