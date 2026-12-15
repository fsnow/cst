using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CST.Avalonia.Models;
using CST.Avalonia.Search;
using CST.Conversion;
using CST.Search;
using CST.Tools;

namespace CST.Avalonia.Services.Tools
{
    /// <summary>
    /// <see cref="ISearchTool"/> over the app's <see cref="ISearchService"/> (AI_INTEGRATION.md surface C).
    /// Maps the transport-agnostic tool request/response to/from the internal search models and projects IPE
    /// terms to the requested output script. <see cref="GetOccurrencesAsync"/> adds "search results in
    /// context" — snippets + citation refs — by reading the book XML and running the snippet engine. Headless —
    /// <see cref="ISearchService"/> is reference-counted and thread-safe (SRCH-6/11), safe from an HTTP handler.
    /// </summary>
    public sealed class SearchTool : ISearchTool
    {
        private readonly ISearchService _search;
        private readonly ISettingsService _settings;

        public SearchTool(ISearchService search, ISettingsService settings)
        {
            _search = search;
            _settings = settings;
        }

        // Caps on client-supplied sizes/paging: bound per-request work so an agent fan-out can't self-DoS the
        // in-process thread pool the UI shares (or blow memory). (#305)
        private const int MaxPageSize = 1000;
        private const int MaxTake = 500;
        private const int MaxSnippetChars = 20_000;

        public async Task<SearchToolResult> SearchAsync(SearchToolRequest request, CancellationToken ct = default)
        {
            var query = new SearchQuery
            {
                QueryText = request.Query ?? string.Empty,
                Mode = MapMode(request.Mode),
                PageSize = Math.Clamp(request.MaxTerms, 1, MaxPageSize),
                Skip = request.Skip,
                // No per-book breakdown requested => let the engine take counts straight from the index (no
                // postings) when the search is also unfiltered.
                CountsOnly = !request.IncludeBooks,
                ProximityDistance = request.ProximityDistance,
                Filter = MapFilter(request.Filter)
                // IsPhrase / IsMultiWord are derived by SearchService from the query text.
            };

            var result = await _search.SearchAsync(query, ct).ConfigureAwait(false);

            var terms = result.Terms.Select(t => new SearchTermResult(
                // A multi-word/phrase match's Term is the internal "~"-joined combo key; render it space-joined
                // so it reads naturally AND round-trips straight into occurrences. Single terms are unaffected
                // (no "~"). (Desktop MCP friction report)
                Term: string.Join(" ", (t.Term ?? string.Empty).Split('~')
                    .Select(w => ScriptConverter.Convert(w, Script.Ipe, request.OutputScript))),
                TotalCount: t.TotalCount,
                // Per-book breakdown is opt-in (it's the payload weight); bookCount is always cheap to include.
                Books: request.IncludeBooks
                    // In book-tree order, like the desktop Search pane; the index hands them back in document order.
                    ? t.Occurrences.OrderBy(o => o.Book?.DisplayOrder ?? int.MaxValue).Select(o => new BookHitSummary(
                        BookId: o.Book?.FileName ?? string.Empty,
                        // Nav paths are stored Devanagari; romanize to the requested script like everything else. (#186 cold test)
                        BookName: ScriptConverter.Convert(o.Book?.LongNavPath ?? string.Empty, Script.Devanagari, request.OutputScript),
                        Count: o.Count)).ToList()
                    // null (not []) when not requested, so "not asked for" is unambiguous vs an empty result.
                    : null,
                // Counts-only path sets BookCount from the index (Occurrences empty); the postings path leaves
                // BookCount 0, so fall back to the per-book count it computed.
                BookCount: t.BookCount > 0 ? t.BookCount : t.Occurrences.Count)).ToList();

            // Guard the silent-empty footgun: '*'/'?' are literal outside Wildcard mode, so an Exact query
            // containing them matches no term and returns [] with no hint. Surface it in the note. (#186 cold test)
            var q = request.Query ?? string.Empty;
            string? modeNote = request.Mode == SearchToolMode.Exact && (q.Contains('*') || q.Contains('?'))
                ? "Query contains wildcard characters ('*'/'?') but mode is Exact, so they were matched literally "
                  + "(and match no term). Set mode:\"Wildcard\" to expand them."
                : null;

            return new SearchToolResult(
                Terms: terms,
                // Page-scoped counts, named "returned*" so they aren't mistaken for corpus-wide totals
                // (per-term TotalCount/BookCount ARE corpus-wide). (Desktop MCP friction report)
                ReturnedTermCount: result.TotalTermCount,
                ReturnedOccurrenceCount: result.TotalOccurrenceCount,
                // The counts-only fast path (IncludeBooks=false) doesn't enumerate books, so its distinct-book
                // union is 0 — report null instead of a misleading 0. (Desktop MCP friction report)
                ReturnedBookCount: request.IncludeBooks ? result.TotalBookCount : (int?)null,
                // `truncated` means ONLY that the pattern overflowed the expansion cap (narrow it) — a normal
                // large result is `hasMore:true, truncated:false` (page it). Don't leak the UI's page-cap
                // "refine your search" message as the note; only the genuine cap message.
                Truncated: result.ExpansionCapped,
                HasMore: result.HasMore,
                Note: modeNote ?? (result.ExpansionCapped ? result.TruncationMessage : null));
        }

        public async Task<IReadOnlyList<string>> CompleteTermsAsync(
            string prefix, int limit = 50, Script outputScript = Script.Latin, CancellationToken ct = default)
        {
            var terms = await _search.GetAllTermsAsync(prefix ?? string.Empty, limit, ct).ConfigureAwait(false);
            // GetAllTermsAsync returns terms in the app's *current display* script; re-project to the
            // requested output script (auto-detecting the input) so the tool is independent of app state.
            return terms.Select(t => ScriptConverter.Convert(t, Script.Unknown, outputScript)).ToList();
        }

        private static readonly OccurrenceResult EmptyOccurrences = new(Array.Empty<Occurrence>(), 0, 0, 0, false);

        public async Task<OccurrenceResult> GetOccurrencesAsync(
            OccurrenceRequest request, CancellationToken ct = default)
        {
            var dir = _settings.Settings?.XmlBooksDirectory;
            if (string.IsNullOrEmpty(dir)) return EmptyOccurrences;
            // Confine file access to catalog books before any Path.Combine — don't rely on the position lookup
            // downstream to reject a traversal/abs-path bookId (defense-in-depth with the HTTP BookExists gate). (#301)
            if (!PassageTool.IsCatalogBook(request.BookId)) return EmptyOccurrences;
            var path = Path.Combine(dir, request.BookId);
            if (!File.Exists(path)) return EmptyOccurrences;

            // Route to the EXPANDING path (GetMultiWordPositionsAsync) for anything that needs term expansion or
            // co-occurrence: a phrase, 2+ units, OR a single Wildcard/Regex word — which must be EXPANDED, not
            // looked up literally (a literal `avijj*` lookup matches no index term and silently returns []). Only
            // a single EXACT word takes the fast literal single-term path. (AI_INTEGRATION.md §6.1)
            var mode = MapMode(request.Mode);
            var units = MultiWordSearch.ParseUnits(request.Term ?? string.Empty);
            bool multiUnit = units.Count > 1 || (units.Count == 1 && units[0].IsPhrase);

            List<List<SnippetMark>> perOccurrence;
            if (multiUnit || mode != SearchMode.Exact)
            {
                var hits = await _search.GetMultiWordPositionsAsync(
                    request.BookId, request.Term ?? string.Empty, mode, request.ProximityDistance, ct).ConfigureAwait(false);
                perOccurrence = hits
                    .Select(h => h.Select(tp => new SnippetMark(tp.StartOffset, tp.EndOffset, tp.IsFirstTerm)).ToList())
                    .OrderBy(AnchorStart)
                    .ToList();
            }
            else
            {
                var positions = await _search.GetTermPositionsAsync(request.BookId, request.Term ?? string.Empty, ct).ConfigureAwait(false);
                perOccurrence = positions
                    .OrderBy(p => p.StartOffset)
                    .Select(p => new List<SnippetMark> { new SnippetMark(p.StartOffset, p.EndOffset, true) })
                    .ToList();
            }
            if (perOccurrence.Count == 0) return EmptyOccurrences;

            // Char offsets index the decoded (BOM-stripped) UTF-16 text; read + parse via the shared bounded
            // cache so paging one book doesn't re-read + re-parse it each call. (#308 A3-6)
            var (xml, markers) = await BookTextCache.GetAsync(path, ct).ConfigureAwait(false);
            int minChars = Math.Clamp(request.MinChars ?? 60, 1, MaxSnippetChars);
            var opts = new SnippetOptions(
                OutputScript: request.OutputScript,
                IncludeFootnotes: request.IncludeFootnotes,
                MinChars: minChars,
                MaxChars: Math.Clamp(request.MaxChars ?? 320, minChars, MaxSnippetChars),   // bounded; MaxChars >= MinChars
                StructuredNotes: request.StructuredNotes);

            string rawBookName = Books.Inst
                .FirstOrDefault(b => string.Equals(b.FileName, request.BookId, StringComparison.OrdinalIgnoreCase))
                ?.LongNavPath ?? request.BookId;
            // Nav paths are stored Devanagari; romanize to the requested script. (#186 cold test)
            string bookName = ScriptConverter.Convert(rawBookName, Script.Devanagari, request.OutputScript);

            // Merge hits that share an enclosing sentence into ONE snippet with multiple highlights, so N
            // co-located hits aren't N byte-identical snippets. Paging + total are over the merged groups.
            // (Desktop MCP friction report — the snippet de-dup / token win.)
            var groups = TeiSnippetExtractor.GroupCoLocated(xml, perOccurrence);

            int skip = Math.Max(0, request.Skip);
            int take = Math.Clamp(request.Take, 0, MaxTake);
            var occurrences = new List<Occurrence>();
            foreach (var marks in groups.Skip(skip).Take(take))
            {
                ct.ThrowIfCancellationRequested();
                var s = TeiSnippetExtractor.Extract(xml, marks, markers, opts);
                occurrences.Add(new Occurrence(
                    BookId: request.BookId,
                    BookName: bookName,
                    Snippet: s.Snippet,
                    HitStart: s.HitStart,
                    HitLength: s.HitLength,
                    Refs: new OccurrenceRefs(s.ParagraphNumber, s.ParagraphBookCode, s.Pages),
                    IncludedFootnotes: s.IncludedFootnotes,
                    // The anchor's char offset — a unique locator to read the exact passage via /v1/passage
                    // (paragraph numbers repeat within a book). (#186 cold test)
                    Cursor: AnchorStart(marks),
                    Highlights: s.Highlights
                        .Select(h => new OccurrenceHighlight(h.Start, h.Length, h.IsAnchor)).ToList(),
                    NoteCount: s.NoteCount,
                    Notes: s.Notes));
            }
            // Envelope (like search): book-scoped totals + hasMore, so an agent paging occurrences isn't blind.
            // Total is the MERGED record count (what you actually page over); InstanceTotal is the raw pre-merge
            // hit count — for a single term it ties out to search's per-book count, so `Total < InstanceTotal`
            // reads as "folded co-located hits", not "dropped hits". (Desktop MCP friction report, finding #1.)
            return new OccurrenceResult(
                Occurrences: occurrences,
                ReturnedCount: occurrences.Count,
                Total: groups.Count,
                InstanceTotal: perOccurrence.Count,
                HasMore: skip + occurrences.Count < groups.Count);

            static int AnchorStart(IReadOnlyList<SnippetMark> m)
            {
                var a = m.FirstOrDefault(x => x.IsAnchor);
                return a?.Start ?? (m.Count > 0 ? m[0].Start : 0);
            }
        }

        private static SearchMode MapMode(SearchToolMode mode) => mode switch
        {
            SearchToolMode.Exact => SearchMode.Exact,
            SearchToolMode.Wildcard => SearchMode.Wildcard,
            SearchToolMode.Regex => SearchMode.Regex,
            _ => SearchMode.Exact
        };

        private static BookFilter MapFilter(ToolBookFilter? f)
        {
            if (f == null) return new BookFilter();
            // All-false across every group + 'other' would make SearchService produce a zero-book BitArray
            // ("exclude all if no filters") — a footgun for an agent trying to CLEAR the filter, which then gets
            // no results. Treat all-false as no constraint (the whole corpus), matching the intent. (#307 A2-10)
            if (!f.Vinaya && !f.Sutta && !f.Abhidhamma && !f.Mula && !f.Atthakatha && !f.Tika && !f.Other)
                return new BookFilter();   // all-true default = whole corpus (hits the unfiltered fast path)
            return new BookFilter
            {
                IncludeVinaya = f.Vinaya,
                IncludeSutta = f.Sutta,
                IncludeAbhidhamma = f.Abhidhamma,
                IncludeMula = f.Mula,
                IncludeAttha = f.Atthakatha,
                IncludeTika = f.Tika,
                IncludeOther = f.Other
            };
        }
    }
}
