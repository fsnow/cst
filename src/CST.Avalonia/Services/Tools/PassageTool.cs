using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CST;
using CST.Conversion;
using CST.Navigation;
using CST.Search;
using CST.Tools;

namespace CST.Avalonia.Services.Tools
{
    /// <summary>
    /// <see cref="IPassageTool"/> — reads a bounded, paged reading window of a book's text (AI_INTEGRATION.md
    /// surface C). Resolves a paragraph reference (the ref an occurrence reports), a page reference or a page
    /// cursor to a start position, reads the book XML, and runs <see cref="TeiPassageReader"/>. Headless; needs
    /// the XML dir. Chapter and raw-anchor references are not resolved (they return an empty window).
    ///
    /// <para><b>A page reference reads from that page.</b> The Assistant uses one wherever the reader cannot
    /// report a positive paragraph number, which in practice means the books with no paragraph numbers. The
    /// window opens at the start of the paragraph the page break falls in, or of its sentence where
    /// the paragraph is long (<see cref="TeiPassageReader.PageWindowStart"/>), so it does not open mid-sentence,
    /// and then runs for the ordinary budget. Where the window has no paragraph number it is cited by the range
    /// of pages it covers. (#1193)</para>
    ///
    /// <para><b>A verse reference reads from that verse</b>, in a book with neither paragraph numbers nor page
    /// breaks, numbered by the app (<see cref="GeneratedVerses"/>). It opens at the verse's first line and runs
    /// for the ordinary budget, and any window of such a book that has no paragraph number is cited by the
    /// verses it covers. (#1193)</para>
    /// </summary>
    public sealed class PassageTool : IPassageTool
    {
        private readonly ISettingsService _settings;

        public PassageTool(ISettingsService settings) => _settings = settings;

        // Upper bound on a single passage read — a client asking for MaxChars:2_000_000_000 shouldn't pin a
        // 4 GB substring off a corpus file. (#305)
        private const int MaxPassageChars = 20_000;

        /// <summary>True only for a bookId that is an exact catalog file name — the confinement check that keeps
        /// a client-supplied bookId from escaping the corpus directory. (#301)</summary>
        internal static bool IsCatalogBook(string? bookId) =>
            !string.IsNullOrEmpty(bookId) &&
            Books.Inst.Any(b => string.Equals(b.FileName, bookId, StringComparison.OrdinalIgnoreCase));

        /// <summary>
        /// Where the reader's selection sits in the raw XML, or null when there is none or it cannot be
        /// placed. Bounded to the paragraph the reader's own anchor reports.
        /// </summary>
        /// <remarks>
        /// Converted to the corpus script before matching. The selection arrives in Latin — every downstream
        /// lookup wants it that way — but the XML is Devanagari, and script conversion is not
        /// length-preserving, so there is no offset arithmetic that could relate the two. Converting the
        /// short needle is exact and cheap; converting the haystack would be neither.
        /// </remarks>
        private static (int Start, int End)? LocateSelection(
            string xml, int startPos, BookMarkers markers, string? selectionLatin, int? end = null)
        {
            if (string.IsNullOrWhiteSpace(selectionLatin)) return null;

            string needle;
            try
            {
                needle = ScriptConverter.Convert(selectionLatin, Script.Latin, Script.Devanagari);
            }
            catch (Exception)
            {
                // A selection that will not convert is not a reason to fail the whole request: fall back to
                // the paragraph window, which is what every caller got before selections were considered.
                return null;
            }

            // The paragraph the anchor named, bounded by its section so the search cannot wander.
            var (_, sectionEnd) = markers.EnclosingDivRange(startPos);
            return TeiPassageReader.LocateSelection(
                xml, startPos, end is int e ? Math.Min(e, sectionEnd) : sectionEnd, needle);
        }

        /// <summary>
        /// The end of the paragraph starting at <paramref name="from"/> — its own closing tag, or the end of
        /// its section. Used as the stand-in span when a selection could not be located, so the window is
        /// still section-bounded rather than free-running.
        /// </summary>
        private static int ParagraphEnd(string xml, int from, BookMarkers markers)
        {
            var sectionEnd = markers.EnclosingDivRange(from).End;
            var close = xml.IndexOf("</p>", from, StringComparison.Ordinal);
            return close < 0 || close > sectionEnd ? sectionEnd : close;
        }

        public async Task<PassageResult> FetchPassageAsync(PassageRequest request, CancellationToken ct = default)
        {
            var dir = _settings.Settings?.XmlBooksDirectory;
            // Confine file access to catalog books: NEVER Path.Combine an unvalidated bookId — an absolute path
            // makes Combine discard `dir`, and `..` escapes the corpus dir (path traversal / arbitrary read). (#301)
            if (string.IsNullOrEmpty(dir) || !IsCatalogBook(request.BookId))
                return Empty(request, "unknown book");
            var path = Path.Combine(dir, request.BookId);
            if (!File.Exists(path))
                return Empty(request, "book not available");

            // Read + parse via the shared bounded cache so paging one book doesn't re-read + re-parse it. (#308 A3-6)
            var (xml, markers) = await BookTextCache.GetAsync(path, ct).ConfigureAwait(false);

            int startPos = request.Cursor ?? ResolveStart(request.Reference, markers);
            if (startPos < 0) return Empty(request, "reference not found");
            startPos = Math.Clamp(startPos, 0, xml.Length);

            var budget = Math.Clamp(request.MaxChars, 1, MaxPassageChars);

            // The verse a verse reference names, for the end of its stand-in span below. (#1193)
            var verse = request.Cursor is null && request.Reference is NavigationReference.Verse v
                ? markers.Verses?.Find(v.Number, v.ChapterNumber)
                : null;

            // A page reference opens at the paragraph (or, where that is far back, the sentence) its page break
            // falls in: the breaks sit one word into a paragraph, so a window from the break itself would open
            // mid-sentence. Kept inside the section, like every other window. (#1193)
            var page = request.Cursor is null ? request.Reference as NavigationReference.Page : null;
            int? pageStart = null;
            if (page is not null)
                pageStart = Math.Max(
                    TeiPassageReader.PageWindowStart(xml, startPos), markers.EnclosingDivRange(startPos).Start);

            // With a selection, the window is built AROUND it instead of from the paragraph's start, so the
            // words the reader highlighted are always inside the context sent to explain them. (#649)
            //
            // The search is bounded to the referenced paragraph, which is where the reader's own anchor says
            // the selection is. That bound is load-bearing rather than an optimisation: this canon is
            // pericope-built and formulaic passages repeat verbatim across books, so an unbounded search
            // could centre the window on a different occurrence entirely and caption it confidently.
            //
            // For a page, three searches in turn, the first to find it winning (#1193):
            //  1. From the break, over the text the window would show. The Assistant's page is the last break at or
            //     above the top of the view, or above the selection (ReaderState, TopOfView), so this is the text on
            //     screen.
            //  2. From where the window opens, over the same text: a selection in the lead-in above the break, or
            //     one spanning it. Second, because the lead-in is usually above the viewport, and a copy of the
            //     words there must not beat the copy the reader is looking at.
            //  3. From the break to the end of the section, as for a paragraph: text further down the screen than
            //     the window reaches.
            (int Start, int End)? selectionSpan;
            if (pageStart is int opening && !string.IsNullOrWhiteSpace(request.SelectionText))
            {
                var shown = TeiPassageReader.ReadWindow(xml, opening, budget, false, Script.Devanagari, markers);
                int shownEnd = shown.NextCursor ?? xml.Length;
                selectionSpan = LocateSelection(xml, startPos, markers, request.SelectionText, shownEnd)
                    ?? LocateSelection(xml, opening, markers, request.SelectionText, shownEnd)
                    ?? LocateSelection(xml, startPos, markers, request.SelectionText);
            }
            else if (request.Cursor is null && request.Reference is NavigationReference.Verse
                     && markers.Verses is { } numbering && !string.IsNullOrWhiteSpace(request.SelectionText))
            {
                // A verse book (#1193), where the bound above does not exist: neither book has a <div>, so the
                // section is the whole book, and e0608n's verses nearly all end with the same half-line. So
                // narrowest first, the first to find it winning:
                //  1. The verse itself. The Assistant asks by the SELECTION's verse where the reader could place
                //     it (ReaderState.PassageReference), so this is where the words are.
                //  2. From the verse over the text the window would show: the verse is the one at the top of the
                //     screen, and the selection is further down it.
                //  3. From the verse before, over the same text: a verse half above the top of the screen.
                //  4. The rest of the book, forward and then before.
                var shown = TeiPassageReader.ReadWindow(xml, startPos, budget, false, Script.Devanagari, markers);
                int shownEnd = shown.NextCursor ?? xml.Length;
                int index = verse is null ? -1 : numbering.Units.ToList().IndexOf(verse);
                int above = index > 0 ? numbering.Units[index - 1].Start : 0;
                selectionSpan = (verse is null ? null : LocateSelection(xml, verse.Start, markers, request.SelectionText, verse.End))
                    ?? LocateSelection(xml, startPos, markers, request.SelectionText, shownEnd)
                    ?? LocateSelection(xml, above, markers, request.SelectionText, shownEnd)
                    ?? LocateSelection(xml, startPos, markers, request.SelectionText)
                    ?? LocateSelection(xml, 0, markers, request.SelectionText, above);
            }
            else
            {
                selectionSpan = LocateSelection(xml, startPos, markers, request.SelectionText);
            }

            if (!string.IsNullOrWhiteSpace(request.SelectionText))
            {
                Serilog.Log.Information(
                    "Passage: reference resolved to {StartPos}; selection {Located} in the XML",
                    startPos, selectionSpan is null ? "NOT located" : $"located at {selectionSpan.Value.Start}");
            }

            // When a selection was supplied but could not be located, the window is still built the
            // selection way -- around the referenced PARAGRAPH's own span. Falling back to ReadWindow was
            // wrong in a way that only showed up on this path: it walks with no section bound at all, so a
            // request whose selection opened a sutta grew backwards into the previous one. Not crossing a
            // <div> is a property of the context, not a reward for having found the selection.
            //
            // For a page reference the stand-in span is the whole paragraph the page break falls in, from where
            // the page window opens. (#1193)
            var fallbackSpan = selectionSpan
                ?? (string.IsNullOrWhiteSpace(request.SelectionText)
                    ? null
                    : pageStart is int from
                        ? (from, Math.Min(TeiPassageReader.EnclosingParagraphEnd(xml, startPos),
                            markers.EnclosingDivRange(startPos).End))
                        // A verse's span is all of its lines, not only the first. (#1193)
                        : verse is not null
                            ? (startPos, Math.Min(verse.End, markers.EnclosingDivRange(startPos).End))
                            : (startPos, ParagraphEnd(xml, startPos, markers)));

            var w = fallbackSpan is { } span
                ? TeiPassageReader.ReadWindowAroundSelection(
                    xml, span.Start, span.End, budget,
                    request.IncludeFootnotes, request.OutputScript, markers,
                    structuredNotes: request.StructuredNotes)
                // A cursor points AT a hit (mid-sentence); snap the window start back to the enclosing
                // sentence so the hit is read with its governing clause. A paragraph reference already
                // starts clean - no snap.
                : TeiPassageReader.ReadWindow(
                    // A page window then runs on for the ordinary budget, like any window, ending at a sentence
                    // boundary. It is not stopped at the next page break: in e0901n-e0907n a break marks each
                    // short printed line, and the text below the Assistant's page is what is on screen. (#1193)
                    xml, pageStart ?? startPos, budget,
                    request.IncludeFootnotes, request.OutputScript, markers,
                    snapStartToSentence: request.Cursor.HasValue,
                    structuredNotes: request.StructuredNotes);

            return new PassageResult(
                BookId: request.BookId,
                // By page where the reader asked by page and the window does not open inside a numbered
                // paragraph: without this, every such window would be cited as "start of book", or by a paragraph
                // hundreds of pages back, wherever in the book it was. (#1193, #1194)
                //
                // In a book numbered by the app, by the verses the window covers, however it was asked for: by
                // verse, by cursor, or from the start. Only such a book has Verses, so no other book's citation
                // changes. (#1193)
                NormalizedReference: page is not null
                    ? DescribeAtPage(xml, markers, page, w)
                    : w.ParagraphNumber is null && markers.Verses?.Describe(w.ReadStart, w.ReadEnd) is { } verses
                        ? verses
                        : Describe(
                            w.ParagraphNumber, w.ParagraphBookCode, w.EndParagraphNumber,
                            w.EndParagraphBookCode, w.ParagraphsContiguous),
                Text: w.Text,
                Pages: w.Pages,
                ParagraphNumber: w.ParagraphNumber,
                ParagraphBookCode: w.ParagraphBookCode,
                PrevCursor: w.PrevCursor,
                NextCursor: w.NextCursor,
                NoteCount: w.NoteCount,
                Notes: w.Notes,
                EndParagraphNumber: w.EndParagraphNumber,
                EndParagraphBookCode: w.EndParagraphBookCode,
                SelectionTruncated: w.SelectionTruncated,
                ParagraphsContiguous: w.ParagraphsContiguous);
        }

        private static int ResolveStart(NavigationReference? reference, BookMarkers markers) => reference switch
        {
            null => 0,
            NavigationReference.WholeBook => 0,
            NavigationReference.Paragraph p => markers.PositionOfParagraph(p.Number, p.BookCode),
            NavigationReference.Page p => PositionOf(markers, p),
            // Number 0 is before the first verse: the headings and any unnumbered opening stanza, so from the
            // start of the book. (#1193)
            NavigationReference.Verse { Number: 0 } when markers.Verses is not null => 0,
            NavigationReference.Verse v => markers.Verses?.Find(v.Number, v.ChapterNumber)?.Start ?? -1,
            _ => -1   // Chapter / RawAnchor: not resolved
        };

        /// <summary>
        /// Where a page's break is: in the text the page names, where it names one, because each text of abh02t,
        /// abh06t and abh09t numbers its pages from 1 and the bare number is the first text's (#1229). -1 where there
        /// is none.
        /// </summary>
        internal static int PositionOf(BookMarkers markers, NavigationReference.Page page) =>
            page.Division is { } div && page.Volume is int volume
                ? markers.PositionOfPageIn(page.Edition, volume, page.Number, div)
                : markers.PositionOfPage(page.Edition, page.Number, page.Volume);

        /// <summary>
        /// The citation for a window read by page, in one of three forms, by where the window opens. [fsnow,
        /// 2026-12-21] accepted these ("Yes"), having asked: "if we include a paragraph number that is above the
        /// viewport can we indicate that?" (#1194)
        /// <list type="bullet">
        /// <item>Inside a numbered paragraph: that paragraph, as every paragraph window is cited
        /// (<see cref="Describe"/>). The verses under a hangnum number (a <c>&lt;p rend="hangnum"&gt;</c> holding only
        /// "1.", its verses following as unnumbered paragraphs) count as inside it: [fsnow, 2026-12-21] chose "Inside
        /// ¶N" for them. [observed] 47% of the corpus's numbered paragraphs are hangnum. Only the unbroken run of
        /// verse paragraphs (<c>rend="gatha…"</c>) directly after the number: the prose that follows it in the
        /// commentaries is often the next story (s0513a1, s0502a), and keeps the literal form.</item>
        /// <item>In unnumbered text after a numbered paragraph of the same section: the page, then "after paragraph
        /// N". It claims nothing about how far back paragraph N is, only that it is the last number before this
        /// text. A printed range is named by its last number.</item>
        /// <item>Before any numbered paragraph of its section: the page alone, with the text it is in where the
        /// page names one, since the texts of abh02t, abh06t and abh09t each number their pages from 1. A number
        /// from an earlier section would mislead.</item>
        /// </list>
        /// <para><b>The page is the one on screen</b>, the page asked for: [fsnow, 2026-12-21] chose "The page on
        /// screen" over the range the window covers, which nearly always began a page early (the window opens at the
        /// start of the paragraph the break falls in) and at a text's first page named the previous text's last.
        /// The pages the window covers are still in <c>Pages</c>. A book with no paragraph numbers keeps the range
        /// it has been cited by since #1193.</para>
        /// The section is the innermost div enclosing the window's start (<c>BookMarkers.EnclosingDivRange</c>).
        /// </summary>
        internal static string DescribeAtPage(string xml, BookMarkers markers, NavigationReference.Page page, PassageWindow w)
        {
            var whole = Describe(w.ParagraphNumber, w.ParagraphBookCode, w.EndParagraphNumber,
                w.EndParagraphBookCode, w.ParagraphsContiguous);

            // Numbered as the markers number it: a paragraph whose n they do not read is not cited by it anywhere.
            int open = TeiPassageReader.ParagraphOpenAt(xml, w.ReadStart);
            if (open >= 0 && markers.ParagraphsBetween(open, open + 1).Count > 0) return whole;

            if (!markers.HasParagraphs) return DescribePages(page.Edition, w.Pages);

            var onScreen = $"{EditionLabel(page.Edition)} page " +
                           (page.Volume is int v && v > 0 ? $"{v}.{page.Number}" : $"{page.Number}");
            var before = markers.ParagraphsBetween(markers.EnclosingDivRange(w.ReadStart).Start, w.ReadStart);
            if (before.Count == 0)
                return page.Division is { } text ? $"{onScreen} ({text})" : onScreen;

            var last = before[^1];
            return IsHangnum(xml, last.Position) && InVersesAfter(xml, last.Position, open)
                ? whole
                : $"{onScreen}, after {Name(last.Last, last.BookCode)}";
        }

        private static readonly System.Text.RegularExpressions.Regex ParagraphTag =
            new(@"<p[\s>][^>]*>", System.Text.RegularExpressions.RegexOptions.Compiled);

        // Whether the <p> opening at `open` is in the unbroken run of verse paragraphs that follows the <p> at `number`.
        private static bool InVersesAfter(string xml, int number, int open)
        {
            if (open <= number) return false;
            for (var m = ParagraphTag.Match(xml, number + 1); m.Success && m.Index <= open; m = m.NextMatch())
                if (m.Value.IndexOf("rend=\"gatha", StringComparison.Ordinal) < 0) return false;
            return true;
        }

        // Whether the <p> opening at pos is a hangnum: the number alone, its verses following as unnumbered paragraphs.
        private static bool IsHangnum(string xml, int pos)
        {
            int close = xml.IndexOf('>', pos);
            return close > pos && xml.AsSpan(pos, close - pos).IndexOf("rend=\"hangnum\"".AsSpan(), StringComparison.Ordinal) >= 0;
        }

        /// <summary>
        /// The pages of <paramref name="edition"/> it covers, "Myanmar
        /// page 23", or "Myanmar pages 1.23-1.24" where the edition has volumes. A window usually crosses page
        /// breaks, and naming only the first page would understate it, the same reason <see cref="Describe"/>
        /// names paragraph ranges. (#1193)
        ///
        /// <para><b>A range only where the pages run straight through</b>, the rule <see cref="Describe"/> follows
        /// for paragraphs (#914): a range is a claim about everything between its ends. [observed, 2026-12-06]
        /// Not every page-placed book's breaks are consecutive: e0907n is a book of extracts, each carrying its
        /// source's page, so one window at 1.26 holds 27 of the 123 pages its ends would name, and e0902n and
        /// e0904n have gaps too. Where the window's breaks skip a number or change volume, both ends are named
        /// and the citation says it is not a continuous range.</para>
        ///
        /// <para><paramref name="pages"/> is every break the window covers, in document order
        /// (<c>BookMarkers.PagesAcross</c>), so a gap in the numbers is a gap in the text's pagination.</para>
        /// </summary>
        internal static string DescribePages(PageEdition edition, IReadOnlyList<SnippetPageRef> pages)
        {
            var mine = pages.Where(p => p.Edition == edition).ToList();
            var label = EditionLabel(edition);
            if (mine.Count == 0) return $"{label} page unknown";

            static string Number(SnippetPageRef p) => p.Volume > 0 ? $"{p.Volume}.{p.Number}" : $"{p.Number}";
            if (mine.Count == 1) return $"{label} page {Number(mine[0])}";

            bool contiguous = true;
            for (int i = 1; i < mine.Count; i++)
                if (mine[i].Volume != mine[i - 1].Volume || mine[i].Number != mine[i - 1].Number + 1)
                    contiguous = false;

            return contiguous
                ? $"{label} pages {Number(mine[0])}-{Number(mine[^1])}"
                : $"{label} page {Number(mine[0])} through {label} page {Number(mine[^1])}, not a continuous range";
        }

        // The status bar's names for the editions (PageNumbering), which is what the reader sees beside the page.
        private static string EditionLabel(PageEdition edition) => edition switch
        {
            PageEdition.Vri => "VRI",
            PageEdition.Myanmar => "Myanmar",
            PageEdition.Pts => "PTS",
            PageEdition.Thai => "Thai",
            _ => "Other",
        };

        /// <summary>
        /// A human-readable reference for the window — a RANGE when it spans more than one paragraph.
        ///
        /// <para>The window is budgeted in rendered characters and is structurally blind, so on a verse text a
        /// modest budget covers many paragraphs: 2,400 characters of Dhammapada is ~30 verses across several
        /// chapters. Naming only the first would understate that badly, and this string is what surface B
        /// renders beside a generated answer as the app's own attestation of scope. (#602)</para>
        ///
        /// <para>A range ONLY where the numbering runs straight through — <paramref name="contiguous"/>, which
        /// the window answers positionally. Where it does not, both ends are named with their own book codes
        /// and the string says outright that it is not a range, because the alternative is a citation that
        /// reads perfectly and names text the window does not hold. (#914)</para>
        /// </summary>
        internal static string Describe(int? number, string? bookCode, int? endNumber = null,
            string? endBookCode = null, bool contiguous = true)
        {
            if (number is null) return "start of book";

            if (endNumber is not int last) return Name(number.Value, bookCode);

            // A range is a claim about everything between its ends. It is only true where the numbering runs
            // straight through: paragraph numbers restart per section, so a window can open at 55 near the
            // end of one and close at 57 in the next, having passed through that section's own 1, 2, 3. The
            // reversed case ("paragraphs 289-3") reads as wrong on sight; this one does not, which is why it
            // is the one worth spelling out. (#914)
            //
            // Tested BEFORE the two numbers are compared. They can be equal across a break — paragraph
            // numbering restarts per sub-book, so a Multi-book window can open at para N of one and close at
            // para N of the next — and collapsing that to one end would drop the far sub-book's code and the
            // break along with it, which is the very failure this method was rewritten to stop. (ultrareview)
            if (!contiguous)
                return $"{Name(number.Value, bookCode)} through {Name(last, endBookCode)}, not a continuous range";

            if (last == number) return Name(number.Value, bookCode);

            var range = $"paragraphs {number}-{last}";
            return bookCode is null ? range : $"{range} ({bookCode})";
        }

        // One end of a citation: the number, and the sub-book it belongs to where there is one. Each end
        // carries its OWN code, because the ends can sit in different sub-books of a Multi book and labelling
        // the whole span with the start's code was its own small lie.
        private static string Name(int number, string? bookCode) =>
            bookCode is null ? $"paragraph {number}" : $"paragraph {number} ({bookCode})";

        private static PassageResult Empty(PassageRequest request, string note) =>
            new(request.BookId, note, "", Array.Empty<SnippetPageRef>(), null, null, null, null, 0,
                Array.Empty<CST.Search.ApparatusNote>());
    }
}
