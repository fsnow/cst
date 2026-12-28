using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CST.Avalonia.Services.Tools;
using CST.Navigation;
using CST.Search;
using Serilog;

namespace CST.Avalonia.Services.LocalApi
{
    internal enum SourceOutcome
    {
        Presented,
        ConsentDenied,
        UnknownBook,
        InvalidRequest,
        NotPresented
    }

    /// <summary>
    /// Opens a book's source PDF in the reader for the local API: <c>POST /v1/source</c> and the MCP
    /// <c>open_source</c> tool share it (#1188). [fsnow, 2026-12-05] "I would like to open by PDF page or book
    /// page. The book ID (e.g. s0101m) should be one way to specify the book."
    ///
    /// <para>A book page becomes a PDF page the same way View Source does it: the pane maps the printed page
    /// through the mapping for the version of the PDF on disk (#540, #1136). What this adds is checking the page
    /// first, so a caller is refused rather than shown the wrong page.</para>
    /// </summary>
    internal sealed class SourceService
    {
        private readonly ISourcePresenter _presenter;
        private readonly Func<bool> _isRemoteControlAllowed;
        private readonly string? _xmlBooksDirectory;
        private readonly ILogger _logger = Log.ForContext<SourceService>();

        public SourceService(ISourcePresenter presenter, Func<bool> isRemoteControlAllowed, string? xmlBooksDirectory)
        {
            _presenter = presenter;
            _isRemoteControlAllowed = isRemoteControlAllowed;
            _xmlBooksDirectory = xmlBooksDirectory;
        }

        public async Task<(SourceOutcome Outcome, SourceResponse Response)> OpenAsync(
            SourceRequest req, CancellationToken ct = default)
        {
            var bookId = req.BookId ?? string.Empty;
            SourceResponse Failed(string error) => new(false, error, bookId);

            if (!_isRemoteControlAllowed())
                return (SourceOutcome.ConsentDenied, Failed(NavigateService.ConsentDeniedMessage));

            if (req.Zoom is { } zoom && !(zoom >= MinZoom && zoom <= MaxZoom))
                return (SourceOutcome.InvalidRequest,
                    Failed($"'zoom' is a percentage from {MinZoom} to {MaxZoom} (got {zoom})."));
            if (req.Left is { } left && !(Math.Abs(left) <= MaxLeft))
                return (SourceOutcome.InvalidRequest, Failed($"'left' is a position from the windows listing (got {left})."));
            if (req.Left != null && req.Zoom == null)
                return (SourceOutcome.InvalidRequest, Failed("'left' needs 'zoom': send both, as the windows listing gives them."));
            if (req.Pdf is not null)
                return await OpenByPathAsync(req, ct);
            if (string.IsNullOrWhiteSpace(req.BookId))
                return (SourceOutcome.InvalidRequest, Failed("Give 'bookId', or 'pdf' for a PDF named by its path."));

            var book = BookIds.Find(req.BookId);
            if (book == null)
                return (SourceOutcome.UnknownBook,
                    Failed($"Unknown book '{req.BookId}'. Use the books tool to get valid book ids."));
            bookId = book.FileName;

            var available = Sources.Inst.GetAvailableSources(book.FileName);
            if (available.Count == 0)
                return (SourceOutcome.InvalidRequest, Failed($"'{book.FileName}' has no source PDF."));

            Sources.SourceType sourceType;
            if (string.IsNullOrWhiteSpace(req.Source))
                sourceType = available[0];
            else if (ParseSource(req.Source) is not { } parsed)
                return (SourceOutcome.InvalidRequest,
                    Failed($"Unknown source '{req.Source}'. Use one of: " +
                           string.Join(", ", Sources.AllSourceTypes.Select(Label)) + "."));
            else if (!available.Contains(parsed))
                return (SourceOutcome.InvalidRequest,
                    Failed($"'{book.FileName}' has no {Label(parsed)} source PDF. It has: " +
                           string.Join(", ", available.Select(Label)) + "."));
            else
                sourceType = parsed;

            var source = Sources.Inst.GetSource(book.FileName, sourceType)!;
            // The PDF opened: the book's, or its volume's once the page names one (#546).
            var pdf = source;
            var booksInPdf = Sources.Inst.BooksWithPdf(pdf.Path);
            SourceResponse Refused(string error) =>
                new(false, error, bookId, Label(sourceType), pdf.Path, booksInPdf);

            if (req.Page is not null && req.PdfPage is not null)
                return (SourceOutcome.InvalidRequest, Refused("Give 'page' or 'pdfPage', not both."));
            if (req.PdfPage is not null && !string.IsNullOrWhiteSpace(req.Text))
                return (SourceOutcome.InvalidRequest, Refused("'text' goes with 'page', not 'pdfPage'."));
            if (req.PdfPage is < 1)
                return (SourceOutcome.InvalidRequest, Refused($"'pdfPage' must be 1 or more (got {req.PdfPage})."));

            int printPage = 1;
            int? volume = null;
            string? division = null;
            bool noScan = false;
            string? bookPage = null;
            string? note = null;
            if (req.PdfPage is null)
            {
                var pages = await ReadPagesAsync(book.FileName, source.PageEdition, ct);
                var resolved = ResolvePage(req.Page, source.PageEdition, pages,
                    v => source.ForVolume(v) != null, req.Text, textMapped: source.Divisions.ContainsKey);
                noScan = resolved.Error is null && source.ForPage(resolved.Volume, resolved.Division) is null;
                if (resolved.Error is { } error)
                    return (SourceOutcome.InvalidRequest, Refused(error));
                printPage = resolved.PrintPage;
                volume = resolved.Volume;
                division = resolved.Division;
                bookPage = resolved.BookPage;
                note = resolved.Note;
                if (noScan)
                {
                    // The pane opens on a placeholder page, as View Source does (#546). There is no PDF to name.
                    string what = division != null && source.Divisions.ContainsKey(division)
                        ? $"text {division}" : $"{source.PageEdition} volume {volume}";
                    note = Combine(note, $"No scan of {what} has been found, so the pane shows a placeholder page.");
                    booksInPdf = Array.Empty<string>();
                }
                else if (source.ForPage(volume, division) is { } volumePdf && !ReferenceEquals(volumePdf, source))
                {
                    pdf = volumePdf;
                    booksInPdf = Sources.Inst.BooksWithPdf(pdf.Path);
                }
            }
            else if (source.Volumes.Count > 0)
                note = $"'pdfPage' opens the book's first PDF. To open a later volume's PDF at a PDF page, give its " +
                       "path as 'pdf'.";

            var result = await _presenter.OpenAsync(book.FileName, sourceType, volume, division, printPage, req.PdfPage,
                null, WindowIdOf(req), req.Zoom, req.Left, ct);
            if (!result.Presented)
                return (result.BadRequest ? SourceOutcome.InvalidRequest : SourceOutcome.NotPresented,
                    Refused(result.Error ?? "The PDF was not opened."));

            note = Combine(note, result.Note);
            if (noScan)
            {
                _logger.Information("open_source: {Book} {Source} volume {Volume}: placeholder, no scan",
                    book.FileName, sourceType, volume);
                return (SourceOutcome.Presented,
                    new SourceResponse(true, null, bookId, Label(sourceType), null, booksInPdf, null, bookPage, note,
                        result.WindowId, division));
            }
            if (result.Overtaken)
                note = Combine(note, OvertakenNote);
            else if (!result.LoadFinished)
                note = Combine(note, "The PDF is still downloading; the pane opens at the page when it arrives, " +
                                     "so 'pdfPage' is not known yet.");
            else if (result.PdfPage is null)
                note = Combine(note, "The PDF pane opened, but the PDF could not be loaded; the pane says why.");
            else if (result.PrintPageMissing)
                // From the mapping for the version on disk, which only the pane knows. (#1188 review)
                note = Combine(note, $"Print page {printPage} is missing from this scan, so the PDF opens at " +
                                     "the page after it.");
            else if (req.PdfPage is int asked && result.PageCount is int count && asked > count)
                note = Combine(note, $"The PDF has {count} pages, so page {asked} is past its end.");

            _logger.Information("open_source: {Book} {Source} page {Page} / PDF page {PdfPage}",
                book.FileName, sourceType, bookPage ?? "-", result.PdfPage);
            return (SourceOutcome.Presented,
                new SourceResponse(true, null, bookId, Label(sourceType), pdf.Path, booksInPdf,
                    result.PdfPage, bookPage, note, result.WindowId, division));
        }

        /// <summary>
        /// The open book and PDF tabs, with the ids <c>navigate</c> and <c>open_source</c> take as windowId, so a
        /// caller can drive tabs the user opened, such as a side-by-side layout (#1190). [fsnow, 2026-12-05] "This
        /// would also allow me to set up a side by side layout and you could independently navigate within the two
        /// windows." Gated like the tools that move tabs, since it reports what the user has open.
        /// </summary>
        public async Task<(SourceOutcome Outcome, WindowsResponse Response)> ListWindowsAsync(CancellationToken ct = default)
        {
            if (!_isRemoteControlAllowed())
                return (SourceOutcome.ConsentDenied, new WindowsResponse(null, NavigateService.ConsentDeniedMessage));
            var windows = await _presenter.ListWindowsAsync(ct);
            return windows is null
                ? (SourceOutcome.NotPresented, new WindowsResponse(null, "CST Reader has no reader window to list."))
                : (SourceOutcome.Presented, new WindowsResponse(windows));
        }

        /// <summary>
        /// Open a PDF named by its SharePoint path (#1188), mapped to a book or not. [fsnow, 2026-12-05] "I would
        /// like it to also take a SharePoint path". It opens at a PDF page only: a book page needs a book's mapping.
        /// </summary>
        private async Task<(SourceOutcome, SourceResponse)> OpenByPathAsync(SourceRequest req, CancellationToken ct)
        {
            SourceResponse Failed(string error) => new(false, error, string.Empty, Pdf: req.Pdf);

            if (req.BookId is not null || req.Source is not null || req.Page is not null)
                return (SourceOutcome.InvalidRequest, Failed(
                    "'pdf' names the PDF by itself: give it with 'pdfPage', 'windowId', 'zoom' and 'left' only, not with 'bookId', 'source' or 'page'."));
            if (NormalizePath(req.Pdf!) is not { } path)
                return (SourceOutcome.InvalidRequest, Failed(
                    $"'{req.Pdf}' is not a PDF path in the source library. Give the path below _Source with '/' " +
                    "between folders, as the 'pdf' field of a response for a book gives it."));
            if (req.PdfPage is < 1)
                return (SourceOutcome.InvalidRequest, Failed($"'pdfPage' must be 1 or more (got {req.PdfPage})."));

            // A mapped PDF typed in another case is the same file to SharePoint; use the mapping's spelling.
            path = Sources.Inst.MappedPdfPath(path) ?? path;
            var booksInPdf = Sources.Inst.BooksWithPdf(path);
            // The caller's page as given: the pane opens a path at page 1 when there is none, and counts the PDF's
            // pages only when a page was asked for.
            var result = await _presenter.OpenAsync(string.Empty, Sources.SourceType.BurmeseAnya, null, null, 1,
                req.PdfPage, path, WindowIdOf(req), req.Zoom, req.Left, ct);
            if (!result.Presented)
                return (result.BadRequest ? SourceOutcome.InvalidRequest : SourceOutcome.NotPresented,
                    new SourceResponse(false, result.Error ?? "The PDF was not opened.", string.Empty, null, path, booksInPdf));

            string? note = Combine(result.Note, booksInPdf.Count == 0 ? "No book is mapped to this PDF in Sources.cs." : null);
            if (result.Overtaken)
                note = Combine(note, OvertakenNote);
            else if (!result.LoadFinished)
                note = Combine(note, "The PDF is still loading: being downloaded, or being looked up on SharePoint, " +
                                     "and a path no PDF has ends as a failed download. 'pdfPage' is not known yet.");
            else if (result.PdfPage is null)
                note = Combine(note, "The PDF pane opened, but the PDF could not be downloaded - most often because " +
                                     "no PDF has that path.");
            else if (result.PageCount is int count && req.PdfPage is int askedPage && askedPage > count)
                note = Combine(note, $"The PDF has {count} pages, so page {req.PdfPage} is past its end.");

            _logger.Information("open_source: PDF {Path} page {PdfPage}", path, result.PdfPage);
            return (SourceOutcome.Presented,
                new SourceResponse(true, null, string.Empty, null, path, booksInPdf, result.PdfPage, null, note,
                    result.WindowId));
        }

        /// <summary>
        /// A SharePoint path as Sources.cs spells them: '/' between folders, no leading '/' or '_Source/', NFC. Null
        /// for anything that is not a relative path to a .pdf inside the library. The cache stores a PDF at
        /// <c>Path.Combine(cacheFolder, path)</c>, so a rooted path or a '..' would write outside the cache.
        /// </summary>
        internal static string? NormalizePath(string text)
        {
            var path = text.Trim().Normalize(System.Text.NormalizationForm.FormC);
            // '\\' and ':' could leave the cache folder or end Graph's "root:/...:" segment; the rest are characters
            // OneDrive does not allow in a name, which would only fail at SharePoint.
            if (path.IndexOfAny(new[] { '\\', ':', '\0', '"', '*', '<', '>', '?', '|' }) >= 0)
                return null;
            path = path.TrimStart('/');
            if (path.StartsWith("_Source/", StringComparison.OrdinalIgnoreCase))
                path = path["_Source/".Length..];
            if (path.Length == 0 || Path.IsPathRooted(path)
                || !path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                return null;
            foreach (var segment in path.Split('/'))
                // A name ending in a dot or a space is not allowed by OneDrive, and Windows drops those when it
                // resolves a path, so ".. " could act as "..".
                if (segment.Trim().Length == 0 || segment == "." || segment == ".."
                    || segment.EndsWith('.') || segment.EndsWith(' ') || segment.StartsWith(' '))
                    return null;
            return path;
        }

        private const string OvertakenNote =
            "A later request to the same window replaced this one before its PDF loaded. (#1190)";

        // The PDF viewer's own limits. (#1261)
        private const int MinZoom = 25, MaxZoom = 500;
        private const double MaxLeft = 100_000;

        private static string? WindowIdOf(SourceRequest req) =>
            string.IsNullOrWhiteSpace(req.WindowId) ? null : req.WindowId.Trim();

        /// <summary>The source names the API takes: each edition's short name, in any case.</summary>
        internal static Sources.SourceType? ParseSource(string text) => Sources.FindSourceType(text);

        internal static string Label(Sources.SourceType type) => Sources.GetSourceLabel(type).ToLowerInvariant();

        private static string? Combine(string? a, string? b) => a is null ? b : b is null ? a : a + " " + b;

        private static readonly Regex PageRx = new(@"^([VMPTOvmpto])?(?:(\d+)\.)?(\d+)$", RegexOptions.Compiled);

        internal readonly record struct ResolvedPage(int? Volume, int PrintPage, string? BookPage, string? Note,
            string? Error, string? Division = null);

        /// <summary>
        /// Check a requested book page against the book's page breaks in the numbering the PDF counts in, and
        /// return the volume, text and printed page to open. <paramref name="pages"/> is the book's page breaks in
        /// that numbering in document order, each with the id of the book div it is in, or null when the book could
        /// not be read.
        ///
        /// <para><b>A doubtful page still opens, with a note; only a page that can't be read is refused.</b>
        /// [fsnow, 2026-12-05] "We are adding this feature so that you can prompt me to look at a PDF page as we
        /// fix the last of the Sources.cs mapping issues." The pages a mapping gets wrong are the ones being
        /// looked at, so the API opens the PDF page the reader's View Source would open and says why it may be
        /// wrong.</para>
        ///
        /// <para><b>The volume picks the PDF.</b> Where the numbering starts over at a new volume, each volume has
        /// its own mapping (#546), so a page is found by volume and number. A page given without a volume opens in
        /// the first volume that has it, with a note when another volume has it too.</para>
        ///
        /// <para><b>The text picks the mapping within a volume.</b> Where the numbering starts over inside one volume
        /// (abh02t, abh06t, abh09t, which hold several texts each, #1205), each text is a book div, and
        /// <paramref name="text"/> names the one to look in. A page given without one opens in the first text that
        /// has it, with a note naming the others. A text listed in Sources.cs (<paramref name="textMapped"/>) opens
        /// through its entry. A page after a restart in a text that is not listed opens where it falls by number
        /// alone, with a note that it is probably the wrong page: abh06t's later texts, until they are measured.</para>
        /// </summary>
        internal static ResolvedPage ResolvePage(string? page, PageEdition edition,
            IReadOnlyList<(int Volume, int Number, string? Div)>? pages, Func<int, bool>? hasScan = null,
            string? text = null, Func<string, bool>? textMapped = null)
        {
            char letter = Letter(edition);
            text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();

            if (text != null && pages is { Count: > 0 } && !pages.Any(p => p.Div == text))
            {
                var texts = pages.Select(p => p.Div).OfType<string>().Distinct().ToList();
                return Error(texts.Count == 0
                    ? $"The book is not divided into texts, so it has no text '{text}'."
                    : $"The book has no text '{text}'. Its texts: {string.Join(", ", texts)}.");
            }
            // The page breaks of the text asked for, or of the whole book.
            var scoped = text == null ? pages : pages?.Where(p => p.Div == text).ToList();

            if (string.IsNullOrWhiteSpace(page))
            {
                // The book's (or text's) start: its first page, or print page 1 when it has no page breaks to say
                // otherwise.
                if (scoped is null)
                    return new ResolvedPage(null, 1, null,
                        "The book's text could not be read, so the PDF opens at print page 1.", null, text);
                if (scoped.Count == 0)
                    return new ResolvedPage(null, 1, null,
                        $"The book has no {edition} page breaks, so the PDF opens at its start page.", null, text);
                return new ResolvedPage(scoped[0].Volume, scoped[0].Number,
                    Spell(letter, scoped[0].Volume, scoped[0].Number), null, null, scoped[0].Div);
            }

            var m = PageRx.Match(page.Trim());
            if (!m.Success)
                return Error($"'{page}' is not a page. Write '120', '2.0120' or '{letter}2.0120'.");
            if (m.Groups[1].Success && char.ToUpperInvariant(m.Groups[1].Value[0]) != letter)
                return Error($"This PDF counts in {edition} pages ('{letter}'), not '{char.ToUpperInvariant(m.Groups[1].Value[0])}'.");
            if (!int.TryParse(m.Groups[3].Value, out int number) || number < 1)
                return Error($"'{page}' is not a page number this book can have.");
            int? volume = m.Groups[2].Success && int.TryParse(m.Groups[2].Value, out int v) ? v : null;

            if (scoped is null)
                return new ResolvedPage(volume, number, null,
                    "The page was not checked (the book's text could not be read).", null, text);
            if (scoped.Count == 0)
                return new ResolvedPage(volume, number, null,
                    $"The book has no {edition} page breaks, so the page was not checked against it.", null, text);

            var volumes = scoped.Select(p => p.Volume).Distinct().ToList();
            if (volume is int missingVol && !volumes.Contains(missingVol))
                return new ResolvedPage(null, number, null,
                    $"The book has no {edition} volume {missingVol} (its volumes: {string.Join(", ", volumes)}); the " +
                    $"PDF opens where page {number} falls by number alone.", null, text);

            // Indexes into the whole book's breaks, so a restart is found where it is even when one text is asked for.
            var matches = Enumerable.Range(0, pages!.Count)
                .Where(i => pages[i].Number == number && (volume is null || pages[i].Volume == volume)
                            && (text is null || pages[i].Div == text))
                .ToList();
            if (matches.Count > 0)
            {
                var hit = pages[matches[0]];
                string spelled = Spell(letter, hit.Volume, hit.Number);
                string? note = null;
                // Only volumes that have a scan are worth suggesting (e1007n's part 2 has none).
                var otherVolumes = matches.Select(i => pages[i].Volume).Distinct()
                    .Where(x => x != hit.Volume && (hasScan is null || hasScan(x))).ToList();
                if (otherVolumes.Count > 0)
                    note = $"Page {number} is in more than one {edition} volume; the PDF opens at {spelled}, the first. " +
                           "For another, give its volume: " +
                           string.Join(", ", otherVolumes.Select(x => $"'{Spell(letter, x, number)}'")) + ".";

                // A restart inside the hit's volume (#1205): where the numbering first goes backwards.
                int restartAt = int.MaxValue, maxSeen = 0;
                for (int i = 0; i < pages.Count; i++)
                {
                    if (pages[i].Volume != hit.Volume) continue;
                    if (pages[i].Number < maxSeen) { restartAt = i; break; }
                    maxSeen = pages[i].Number;
                }
                if (matches[0] >= restartAt && !(hit.Div != null && textMapped?.Invoke(hit.Div) == true))
                    return new ResolvedPage(hit.Volume, number, null, Combine(note,
                        $"{spelled} comes after the point where the book's {edition} page numbering starts over within " +
                        "its volume, which is not mapped to its PDF yet. The PDF opens where the page falls by number " +
                        "alone, as View Source does, so it is probably the wrong page."), null, hit.Div);

                // The same page again later in the volume: in another text, or after a restart in this one.
                var again = matches.Skip(1).Where(i => pages[i].Volume == hit.Volume).ToList();
                var otherTexts = again.Select(i => pages[i].Div).OfType<string>().Where(d => d != hit.Div)
                    .Distinct().ToList();
                if (otherTexts.Count > 0)
                    note = Combine(note, $"Page {number} is in more than one text of this book; this opens the one " +
                        $"in {hit.Div ?? "the book's start"}. For another, give its text: " +
                        string.Join(", ", otherTexts.Select(d => $"'{d}'")) + ".");
                else if (again.Count > 0)
                    note = Combine(note, $"The book's {edition} page numbering starts over within volume {hit.Volume}, " +
                        $"and page {number} occurs again later. The PDF opens where the first one falls; the later one " +
                        "is not mapped to its PDF yet.");
                return new ResolvedPage(hit.Volume, number, spelled, note, null, hit.Div);
            }

            var scope = volume is int given ? scoped.Where(p => p.Volume == given).ToList() : scoped.ToList();
            int first = scope.Min(p => p.Number), last = scope.Max(p => p.Number);
            string where = (volume is int gv ? $" in volume {gv}" : "") + (text != null ? $" of text {text}" : "");
            if (number < first || number > last)
                return new ResolvedPage(volume, number, null,
                    $"The book's {edition} pages{where} run from {first} to {last}, so page {number} is outside the " +
                    (text != null ? "text" : "book") + "; the PDF opens where it falls by number.", null, text);
            return new ResolvedPage(volume, number, null,
                $"No page break in the book marks {edition} page {number}{where}" +
                " (often a blank page); the PDF opens where that page falls.", null, text);

            static ResolvedPage Error(string message) => new(null, 0, null, null, message);
            static string Spell(char l, int vol, int num) => $"{l}{vol}.{num:D4}";
        }

        private static char Letter(PageEdition edition) => edition switch
        {
            PageEdition.Vri => 'V',
            PageEdition.Myanmar => 'M',
            PageEdition.Pts => 'P',
            PageEdition.Thai => 'T',
            _ => 'O'
        };

        private async Task<IReadOnlyList<(int Volume, int Number, string? Div)>?> ReadPagesAsync(
            string bookFileName, PageEdition edition, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(_xmlBooksDirectory))
                return null;
            try
            {
                var markers = (await BookTextCache.GetAsync(Path.Combine(_xmlBooksDirectory!, bookFileName), ct)).Markers;
                return markers.PagesWithDivisions(edition);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _logger.Warning(ex, "open_source: could not read the page breaks of {Book}", bookFileName);
                return null;
            }
        }
    }
}
