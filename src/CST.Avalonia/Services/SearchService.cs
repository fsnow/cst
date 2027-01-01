using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CST.Avalonia.Models;
using CST.Avalonia.Search;
using CST.Conversion;
using CST.Lucene;
using Lucene.Net.Documents;
using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Store;
using Lucene.Net.Util;
using Microsoft.Extensions.Logging;

namespace CST.Avalonia.Services;

public class SearchService : ISearchService
{
    private readonly ILogger<SearchService> _logger;
    private readonly IIndexingService _indexingService;
    private readonly IScriptService _scriptService;
    private readonly ISettingsService _settingsService;
    private DirectoryReader? _indexReader;
    private DateTime? _readerCommitStamp;   // the commit _indexReader was opened on (#1052)
    private FSDirectory? _directory;
    private string? _directoryPath;
    private const int SearchCacheMaxEntries = 50;
    private readonly BoundedCache<string, SearchResult> _searchCache = new(SearchCacheMaxEntries);
    private readonly object _readerLock = new();

    public SearchService(
        ILogger<SearchService> logger,
        IIndexingService indexingService,
        IScriptService scriptService,
        ISettingsService settingsService)
    {
        _logger = logger;
        _indexingService = indexingService;
        _scriptService = scriptService;
        _settingsService = settingsService;
        _indexingService.IndexResetting += OnIndexResetting;
    }

    // A rebuild from scratch is about to delete the index files. Let go of them now: on Windows an open reader's
    // files cannot be deleted, the rebuild then fails writing over them, and searches fail until a restart.
    // IndexReaderFreshness (#1052) still reopens the reader afterwards; this makes the deletion possible at all.
    // (#1054)
    private void OnIndexResetting(object? sender, EventArgs e)
    {
        ReleaseReader();
        _logger.LogInformation("Released the index reader for a rebuild from scratch");
    }

    // Drop our OWNER ref rather than force-Dispose: an in-flight search holds its own ref, keeps reading, and
    // closes the reader when it DecRefs. The FSDirectory is left with the reader it backs - disposing it under
    // an in-flight search is the race #313 A4-16 removed - and the next AcquireReader opens a fresh one.
    private void ReleaseReader()
    {
        lock (_readerLock)
        {
            _indexReader?.DecRef();
            _indexReader = null;
            _readerCommitStamp = null;
            _directory = null;
            _directoryPath = null;
            _searchCache.Clear();
        }
    }

    // Returns a reference-counted DirectoryReader; the caller MUST release it with DecRef() in a
    // finally. Reference counting (Lucene IncRef/DecRef) lets a mid-session re-index open a fresh
    // reader without disposing one an in-flight search is still enumerating (which threw
    // AlreadyClosedException) - the old reader closes only once its last in-flight search DecRefs. (SRCH-2)
    internal DirectoryReader AcquireReader()
    {
        lock (_readerLock)
        {
            if (_indexReader == null || _directory == null || IndexReaderFreshness.IsStale(_indexReader, _directory, _readerCommitStamp))
            {
                var indexPath = _settingsService.Settings.IndexDirectory;
                if (string.IsNullOrEmpty(indexPath))
                {
                    throw new InvalidOperationException("Index directory not configured");
                }

                // Reuse a single FSDirectory across reader refreshes; only (re)open it when missing
                // or the configured index path changes. Opening (and never disposing) a new
                // directory on every refresh leaked native handles for the life of the session.
                if (_directory == null || _directoryPath != indexPath)
                {
                    _directory?.Dispose();
                    _directory = FSDirectory.Open(indexPath);
                    _directoryPath = indexPath;
                }

                var newReader = DirectoryReader.Open(_directory);
                _indexReader?.DecRef();   // release our owner ref; closes once in-flight searches DecRef too
                _indexReader = newReader;
                _readerCommitStamp = IndexReaderFreshness.CommitStamp(newReader, _directory);   // (#1052)
                _logger.LogInformation("Opened index reader with {DocCount} documents", _indexReader.NumDocs);

                // The index changed: drop cached search results so we never serve stale hits.
                _searchCache.Clear();
            }
            _indexReader.IncRef();   // hand out a counted reference; caller DecRefs in a finally
            return _indexReader;
        }
    }

    public async Task<SearchResult> SearchAsync(SearchQuery query, CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        DirectoryReader? reader = null;
        try
        {
            _logger.LogInformation("Searching for: {Query} with mode {Mode}", query.QueryText, query.Mode);

            // Refresh the reader first so a mid-session re-index clears stale cache entries
            // (the cache is cleared inside AcquireReader when the reader is reopened)
            // before we consult the cache below.
            reader = AcquireReader();

            // Check cache
            var cacheKey = GenerateCacheKey(query);
            if (_searchCache.TryGet(cacheKey, out var cachedResult) && cachedResult != null)
            {
                _logger.LogDebug("Returning cached result for query: {Query}", query.QueryText);
                return cachedResult;
            }

            var books = Books.Inst;

            // Build (once per reader generation) the per-reader DocId map, and keep the global Book.DocId synced.
            var docMap = EnsureDocIds(reader, books);

            // Convert search text to IPE (strip pasted zero-width joiners first, or they'd survive into
            // the IPE term and match no index term — SRCH-3).
            var ipeTerm = Any2Ipe.Convert(MultiWordSearch.StripJoiners(query.QueryText));
            ipeTerm = MultiWordSearch.StripIgnored(ipeTerm, query.Mode).Replace("  ", " ").Trim();

            // Parse into units, honoring quoted phrases (do NOT pre-strip the straight quotes). A unit is a
            // single word or a quoted phrase; within a phrase => adjacency, between units => the
            // proximity window. Richer than CST4's single whole-query phrase flag.
            var units = MultiWordSearch.ParseUnits(ipeTerm);

            // Diagnostic/UI flags retained for downstream consumers.
            query.IsPhrase = units.Any(u => u.IsPhrase);
            query.IsMultiWord = units.Count > 1 || (units.Count == 1 && units[0].IsPhrase);

            SearchResult result;
            if (units.Count == 0)
            {
                result = new SearchResult();
            }
            else if (units.Count == 1 && !units[0].IsPhrase)
            {
                result = await SearchSingleTermAsync(reader, units[0].Words[0], query, books, docMap, cancellationToken);
            }
            else
            {
                result = await SearchMultiWordAsync(reader, units, query, books, docMap, cancellationToken);
            }

            stopwatch.Stop();
            result.SearchDuration = stopwatch.Elapsed;

            // Cache the result (bounded; FIFO eviction) — but ONLY if the reader we searched is still the live
            // one. A concurrent re-index reopen calls _searchCache.Clear() inside AcquireReader; Setting an
            // old-reader result after that Clear would serve stale hits until FIFO eviction. (#311 A4-5)
            lock (_readerLock)
            {
                if (ReferenceEquals(reader, _indexReader))
                    _searchCache.Set(cacheKey, result);
            }

            _logger.LogInformation("Search completed in {Duration}ms with {TermCount} terms, {OccurrenceCount} occurrences",
                stopwatch.ElapsedMilliseconds, result.TotalTermCount, result.TotalOccurrenceCount);

            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Search failed for query: {Query}", query.QueryText);
            throw;
        }
        finally
        {
            reader?.DecRef();   // release the counted reference (SRCH-2)
        }
    }

    private async Task<SearchResult> SearchSingleTermAsync(
        DirectoryReader reader,
        string ipeTerm,
        SearchQuery query,
        Books books,
        ReaderDocMap docMap,
        CancellationToken cancellationToken)
    {
        var result = new SearchResult();
        var bookBits = CalculateBookBits(query.Filter, books);

        // Create term matcher based on mode
        ITermMatcher termMatcher = query.Mode switch
        {
            SearchMode.Wildcard => new WildcardTermMatcher(ipeTerm),
            SearchMode.Regex => new RegexTermMatcher(ipeTerm),
            _ => new ExactTermMatcher(ipeTerm)
        };
        
        _logger.LogInformation("Using {Mode} matcher for IPE term: '{IpeTerm}'", query.Mode, ipeTerm);

        // Apply the page budget (Skip + PageSize). FAST PATH: when no book filter is applied and the caller
        // wants counts only (no per-book breakdown), take each term's total-count and book-count straight from
        // the index (TotalTermFreq/DocFreq) and NEVER read postings. Otherwise walk the filter survivors,
        // computing per-book occurrences. (SRCH-12: apply the budget to filter survivors, not raw matches.)
        //
        // ...but DocFreq/TotalTermFreq COUNT deleted-but-unmerged docs (verified: Lucene 4.8, see
        // LuceneDeletionStatsTests), so after an incremental re-index the fast path would over-count a book's
        // terms until the next merge. When the reader HasDeletions, fall back to the postings path, which filters
        // liveDocs and is correct. (#311 A4-6)
        var conversionStopwatch = Stopwatch.StartNew();
        List<MatchingTerm> selectedTerms;
        int totalOccurrences;
        bool hasMore;
        if (query.CountsOnly && IsUnfiltered(query.Filter) && !reader.HasDeletions)
        {
            (selectedTerms, totalOccurrences, hasMore) = SelectTermsCountsOnly(
                GetMatchingTermStats(reader, termMatcher, cancellationToken),
                query.Skip, query.PageSize, ConvertToDisplayScript, cancellationToken);
        }
        else
        {
            (selectedTerms, totalOccurrences, hasMore) = await SelectTermsWithinBudgetAsync(
                GetMatchingTerms(reader, termMatcher, cancellationToken),
                query.Skip, query.PageSize,
                term => GetTermOccurrencesAsync(reader, term, bookBits, books, docMap, cancellationToken),
                ConvertToDisplayScript, cancellationToken);
        }
        conversionStopwatch.Stop();

        result.Terms.AddRange(selectedTerms);
        result.TotalOccurrenceCount += totalOccurrences;
        result.HasMore = hasMore;
        // Keep the UI's "showing the first N" message for the first page (Skip == 0); the API pages via HasMore.
        if (hasMore && query.Skip == 0)
        {
            result.ResultsTruncated = true;
            result.TruncationMessage = $"Showing the first {query.PageSize:N0} matching words \u2014 refine your search to narrow the results.";
        }
        _logger.LogInformation("Script conversion completed in {Elapsed}ms for {Count} terms",
            conversionStopwatch.ElapsedMilliseconds, result.Terms.Count);

        result.TotalTermCount = result.Terms.Count;
        result.TotalBookCount = result.Terms.SelectMany(t => t.Occurrences).Select(o => o.Book).Distinct().Count();

        return result;
    }

    /// <summary>
    /// From an ordered list of index terms that matched the query, build up to <paramref name="pageSize"/>
    /// <see cref="MatchingTerm"/>s that actually occur in the selected books, preserving order. Terms with
    /// no occurrences in the selected books do NOT consume the page budget, so a narrow book filter can't
    /// drop legitimate terms past the page size (SRCH-12). Returns the built terms, their total occurrence
    /// count, and whether a filter-surviving term was left off the page.
    /// </summary>
    internal static async Task<(List<MatchingTerm> terms, int totalOccurrences, bool hasMore)> SelectTermsWithinBudgetAsync(
        IEnumerable<string> matchingTerms,
        int skip,
        int pageSize,
        Func<string, Task<List<BookOccurrence>>> getOccurrences,
        Func<string, string> toDisplay,
        CancellationToken cancellationToken)
    {
        var terms = new List<MatchingTerm>();
        int totalOccurrences = 0;
        int survivorsSeen = 0;   // filter-surviving terms seen so far - drives both skip and the hasMore (N+1) test

        foreach (var term in matchingTerms)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var occurrences = await getOccurrences(term).ConfigureAwait(false);
            if (occurrences.Count == 0)
                continue; // not in the selected books - doesn't survive the filter, doesn't count toward the page

            survivorsSeen++;
            if (survivorsSeen <= skip)
                continue; // before the requested page

            if (terms.Count >= pageSize)
                return (terms, totalOccurrences, true); // a filter-surviving term exists AFTER the page -> hasMore

            var totalCount = occurrences.Sum(o => o.Count);
            terms.Add(new MatchingTerm
            {
                Term = term,
                DisplayTerm = toDisplay(term),
                Occurrences = occurrences,
                TotalCount = totalCount
            });
            totalOccurrences += totalCount;
        }

        return (terms, totalOccurrences, false);
    }

    /// <summary>
    /// Multi-word / phrase search over a sequence of units. Within a phrase unit the words must be
    /// adjacent (query order); between units the matched occurrences must fall within a proximity
    /// window (all-within-a-window, measured between unit anchors). Produces MatchingTerm results
    /// with two-color highlighting data (first unit = blue, the rest = green). See
    /// <see cref="MultiWordSearch"/> for the pure matching logic and its unit tests.
    /// </summary>
    private async Task<SearchResult> SearchMultiWordAsync(
        DirectoryReader reader,
        List<SearchUnit> units,
        SearchQuery query,
        Books books,
        ReaderDocMap docMap,
        CancellationToken cancellationToken)
    {
        _logger.LogInformation("Multi-word search: {UnitCount} units, IsPhrase={IsPhrase}, Distance={Distance}",
            units.Count, query.IsPhrase, query.ProximityDistance);

        var result = new SearchResult();
        var bookBits = CalculateBookBits(query.Filter, books);
        var liveDocs = MultiFields.GetLiveDocs(reader);

        // Step 1: expand wildcards for every word slot of every unit.
        // expandedUnits[u][slot] = concrete index words for that slot.
        var expandedUnits = new List<List<string>[]>(units.Count);
        int truncatedTermCount = 0;
        foreach (var unit in units)
        {
            var slots = new List<string>[unit.Words.Count];
            for (int s = 0; s < unit.Words.Count; s++)
            {
                var w = unit.Words[s];
                if (query.Mode == SearchMode.Wildcard && (w.Contains("*") || w.Contains("?")))
                {
                    slots[s] = ExpandWildcard(w, reader, out var wasTruncated, cancellationToken);
                    if (wasTruncated) truncatedTermCount++;
                }
                else if (query.Mode == SearchMode.Regex)
                {
                    // Each unit of a multi-word regex must be expanded to its matching terms, just like the
                    // single-term path uses RegexTermMatcher. Previously regex units fell through to the
                    // literal branch below and matched nothing. (#60)
                    slots[s] = ExpandRegex(w, reader, out var wasTruncated, cancellationToken);
                    if (wasTruncated) truncatedTermCount++;
                }
                else
                {
                    slots[s] = new List<string> { w };
                }
            }
            expandedUnits.Add(slots);
            cancellationToken.ThrowIfCancellationRequested();
        }
        if (truncatedTermCount > 0)
        {
            result.ResultsTruncated = true;
            result.ExpansionCapped = true;   // genuine overflow of the expansion limit: "narrow the pattern"
            result.TruncationMessage = $"{truncatedTermCount} wildcard word(s) matched more than {WildcardExpansionLimit:N0} forms and were truncated — some results may be missing. Use more specific wildcards for complete results.";
        }

        // Steps 2-3: gather positions for every expanded term in a SINGLE pass per term, bucketed
        // by book, then run the matcher per candidate book. This is O(total postings) rather than
        // O(books x terms) dictionary seeks - the difference between ~1s and ~60s for common stems.
        // slotPositionsByBook[unit][slot]: docId -> positions of any expansion of that slot in that book.
        var slotPositionsByBook = new List<Dictionary<int, List<TermPosition>>[]>(expandedUnits.Count);
        var sw = Stopwatch.StartNew();
        foreach (var slots in expandedUnits)
        {
            var perSlot = new Dictionary<int, List<TermPosition>>[slots.Length];
            for (int s = 0; s < slots.Length; s++)
            {
                var byDoc = new Dictionary<int, List<TermPosition>>();
                foreach (var term in slots[s])
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var termBytes = new BytesRef(Encoding.UTF8.GetBytes(term));
                    var dape = MultiFields.GetTermPositionsEnum(reader, liveDocs, "text", termBytes);
                    if (dape == null)
                        continue;

                    int docId;
                    while ((docId = dape.NextDoc()) != DocIdSetIterator.NO_MORE_DOCS)
                    {
                        int freq = dape.Freq;
                        List<TermPosition>? list = null;
                        for (int i = 0; i < freq; i++)
                        {
                            int pos = dape.NextPosition();
                            int startOffset = dape.StartOffset;
                            int endOffset = dape.EndOffset;
                            // Offsets are exclusive (endOffset = one past the token's last source char),
                            // so valid tokens — including single-source-char ones like "ca" = च — have
                            // endOffset > startOffset. Drop only empty/corrupt spans.
                            if (startOffset < 0 || endOffset <= startOffset)
                                continue;

                            if (list == null && !byDoc.TryGetValue(docId, out list))
                            {
                                list = new List<TermPosition>();
                                byDoc[docId] = list;
                            }
                            list!.Add(new TermPosition
                            {
                                Position = pos,
                                StartOffset = startOffset,
                                EndOffset = endOffset,
                                Word = term
                            });
                        }
                    }
                }
                perSlot[s] = byDoc;
            }
            slotPositionsByBook.Add(perSlot);
        }
        _logger.LogInformation("Multi-word: gathered positions for all expanded terms in {Elapsed}ms", sw.ElapsedMilliseconds);

        // Candidate books = present in EVERY slot of EVERY unit, and in the active filter.
        HashSet<int>? candidateBooks = null;
        foreach (var perSlot in slotPositionsByBook)
        {
            foreach (var byDoc in perSlot)
            {
                if (candidateBooks == null)
                    candidateBooks = new HashSet<int>(byDoc.Keys);
                else
                    candidateBooks.IntersectWith(byDoc.Keys);
                if (candidateBooks.Count == 0) break;
            }
            if (candidateBooks != null && candidateBooks.Count == 0) break;
        }
        candidateBooks ??= new HashSet<int>();
        candidateBooks.RemoveWhere(docId =>
        {
            var b = docMap.BookOf(docId);
            return b == null || !bookBits[b.Index];
        });

        _logger.LogInformation("Found {BookCount} candidate books containing all terms", candidateBooks.Count);

        // Per candidate book, resolve unit occurrences and combine into hits.
        var combos = new Dictionary<string, MatchingTerm>(); // key: word0~word1~...
        sw.Restart();

        foreach (var docId in candidateBooks)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var book = docMap.BookOf(docId);
            if (book == null)
                continue;

            var unitOccurrences = new List<List<UnitOccurrence>>(slotPositionsByBook.Count);
            bool anyEmpty = false;
            foreach (var perSlot in slotPositionsByBook)
            {
                var wordSlots = new List<TermPosition>[perSlot.Length];
                for (int s = 0; s < perSlot.Length; s++)
                {
                    if (!perSlot[s].TryGetValue(docId, out var list))
                    {
                        anyEmpty = true;
                        break;
                    }
                    list.Sort();
                    wordSlots[s] = list;
                }
                if (anyEmpty) break;

                var occs = MultiWordSearch.FindUnitOccurrences(wordSlots);
                if (occs.Count == 0) { anyEmpty = true; break; }
                unitOccurrences.Add(occs);
            }
            if (anyEmpty)
                continue;

            var hits = MultiWordSearch.FindHits(unitOccurrences, query.ProximityDistance);

            foreach (var hit in hits)
            {
                var ordered = hit.OrderBy(tp => tp.Position).ToList();
                string key = string.Join("~", ordered.Select(tp => tp.Word));

                if (!combos.TryGetValue(key, out var mt))
                {
                    mt = new MatchingTerm
                    {
                        Term = key,
                        DisplayTerm = string.Join(" ", ordered.Select(tp => ConvertToDisplayScript(tp.Word ?? string.Empty))),
                        Occurrences = new List<BookOccurrence>()
                    };
                    combos[key] = mt;
                }

                var occ = mt.Occurrences.FirstOrDefault(o => o.Book == book);
                if (occ == null)
                {
                    occ = new BookOccurrence { Book = book, Count = 0, Positions = new List<TermPosition>() };
                    mt.Occurrences.Add(occ);
                }

                // Positions ONLY feed the UI's two-color highlighting. The counts-only path (the API when books
                // aren't requested — SearchTool sets CountsOnly) never reads them, so skip accumulating them: for a
                // broad multi-word query (e.g. `bhikkhu* dhamma*`) this avoids materializing — and then the
                // BoundedCache PINNING — millions of TermPositions the caller discards. Count is tracked
                // independently, so counts are unaffected. (#312 A4-8 pt2)
                if (!query.CountsOnly)
                    occ.Positions.AddRange(hit);
                occ.Count++;
                mt.TotalCount++;
            }
        }
        _logger.LogInformation("Multi-word: matched {BookCount} candidate books in {Elapsed}ms", candidateBooks.Count, sw.ElapsedMilliseconds);

        // De-duplicate highlight positions per occurrence (a word can be shared by overlapping hits); prefer the
        // first-term marking. Then sort for highlighting. Skipped on the counts-only path (positions are empty).
        if (!query.CountsOnly)
            foreach (var mt in combos.Values)
            {
                foreach (var occ in mt.Occurrences)
                    occ.Positions = HighlightPositions.Dedupe(occ.Positions);
            }

        // Step 4: convert results. Order matching combinations alphabetically by their IPE words (word-by-word),
        // matching CST4 and the single-term path (the '~'-joined key sorts word0, then word1, ...), then apply the
        // SAME page budget (Skip + PageSize) the single-term path honors. The multi-word path previously IGNORED
        // paging: Skip>0 returned the full set again and HasMore was never set, and every combo's TermPositions
        // stayed in the cached result. Both callers already pass PageSize (UI 500, API MaxTerms); honor it. (#312 A4-8)
        var allTerms = combos.Values.OrderBy(t => t.Term, StringComparer.Ordinal).ToList();
        int skip = Math.Max(0, query.Skip);
        int pageSize = query.PageSize > 0 ? query.PageSize : allTerms.Count;
        result.Terms = allTerms.Skip(skip).Take(pageSize).ToList();
        result.HasMore = skip + result.Terms.Count < allTerms.Count;
        // Keep the UI's "showing the first N" message for the first page — but don't clobber a wildcard-expansion
        // truncation message (that one is the more urgent "narrow the pattern").
        if (result.HasMore && skip == 0 && !result.ResultsTruncated)
        {
            result.ResultsTruncated = true;
            result.TruncationMessage = $"Showing the first {pageSize:N0} matching words — refine your search to narrow the results.";
        }
        result.TotalTermCount = result.Terms.Count;
        result.TotalOccurrenceCount = result.Terms.Sum(t => t.TotalCount);
        result.TotalBookCount = result.Terms.SelectMany(t => t.Occurrences).Select(o => o.Book).Distinct().Count();

        _logger.LogInformation("Multi-word search found {ComboCount} unique word combinations (page of {Total}), {OccurrenceCount} occurrences on page",
            allTerms.Count, result.TotalTermCount, result.TotalOccurrenceCount);

        return result;
    }

    private async Task<List<BookOccurrence>> GetTermOccurrencesAsync(
        DirectoryReader reader,
        string term,
        BitArray bookBits,
        Books books,
        ReaderDocMap docMap,
        CancellationToken cancellationToken)
    {
        var occurrences = new List<BookOccurrence>();
        var liveDocs = MultiFields.GetLiveDocs(reader);
        var termBytes = new BytesRef(Encoding.UTF8.GetBytes(term));
        
        var dape = MultiFields.GetTermPositionsEnum(reader, liveDocs, "text", termBytes);
        if (dape == null) return occurrences;

        int lastDocId = -1;
        int docId = dape.NextDoc();

        while (docId != DocIdSetIterator.NO_MORE_DOCS)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // Handle duplicate document IDs (as noted in test file)
            if (docId == lastDocId)
            {
                docId = dape.NextDoc();
                continue;
            }
            lastDocId = docId;

            CST.Book? book = null;
            try
            {
                book = docMap.BookOf(docId);
            }
            catch (KeyNotFoundException)
            {
                // DocId not in dictionary - skip this document
                _logger.LogDebug("DocId {DocId} not found in books dictionary", docId);
                docId = dape.NextDoc();
                continue;
            }
            
            if (book == null || !bookBits[book.Index])
            {
                docId = dape.NextDoc();
                continue;
            }

            // Get positions for highlighting
            var positions = new List<TermPosition>();
            int count = dape.Freq;
            
            for (int i = 0; i < count; i++)
            {
                int pos = dape.NextPosition();
                int startOffset = dape.StartOffset;
                int endOffset = dape.EndOffset;
                
                if (startOffset >= 0 && endOffset > startOffset)
                {
                    positions.Add(new TermPosition
                    {
                        Position = pos,
                        StartOffset = startOffset,
                        EndOffset = endOffset,
                        IsFirstTerm = true,  // Single-term search: all positions are "first term"
                        Word = term
                    });
                }
            }

            var occurrence = new BookOccurrence
            {
                Book = book,
                Count = count,
                Positions = positions
            };

            occurrences.Add(occurrence);
            docId = dape.NextDoc();
        }

        return occurrences;
    }

    // Lazily yield every index term matching the pattern, in index (IPE-ordinal) order. LAZY so that paging
    // over a very broad pattern (e.g. a `.*` regex matching ~500k terms) stops enumerating as soon as the page
    // is filled, instead of materializing the whole match set. There is NO term cap here — the page budget
    // (Skip + PageSize) bounds the result and the agent pages via HasMore. (The 5,000-form
    // WildcardExpansionLimit is a separate UI-latency bound on multi-word slot expansion, not on this path.)
    private static IEnumerable<string> GetMatchingTerms(
        DirectoryReader reader,
        ITermMatcher matcher,
        CancellationToken cancellationToken)
    {
        var terms = MultiFields.GetFields(reader)?.GetTerms("text");
        if (terms == null) yield break;

        var termsEnum = terms.GetEnumerator();
        while (termsEnum.MoveNext())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var term = termsEnum.Term.Utf8ToString();
            if (matcher.Matches(term))
                yield return term;
        }
    }

    // Term identity plus its cheap index statistics (no postings read): DocFreq = number of books the term
    // occurs in, TotalTermFreq = its total occurrences across the corpus.
    private readonly record struct TermStat(string Term, int DocFreq, long TotalTermFreq);

    // Like GetMatchingTerms, but also yields each term's DocFreq/TotalTermFreq - both available straight off the
    // terms enumerator, without touching postings. Backs the counts-only fast path.
    private static IEnumerable<TermStat> GetMatchingTermStats(
        DirectoryReader reader,
        ITermMatcher matcher,
        CancellationToken cancellationToken)
    {
        var terms = MultiFields.GetFields(reader)?.GetTerms("text");
        if (terms == null) yield break;

        var termsEnum = terms.GetEnumerator();
        while (termsEnum.MoveNext())
        {
            cancellationToken.ThrowIfCancellationRequested();
            var term = termsEnum.Term.Utf8ToString();
            if (matcher.Matches(term))
                yield return new TermStat(term, termsEnum.DocFreq, termsEnum.TotalTermFreq);
        }
    }

    // All books included => no restriction => the counts-only fast path is safe (every matching term survives).
    private static bool IsUnfiltered(BookFilter f) =>
        f.IncludeVinaya && f.IncludeSutta && f.IncludeAbhidhamma &&
        f.IncludeMula && f.IncludeAttha && f.IncludeTika && f.IncludeOther;

    // Counts-only page budget: page over matching terms using ONLY their index stats (no postings, no per-book
    // Occurrences). Mirrors SelectTermsWithinBudgetAsync's skip/hasMore (fetch-N+1) semantics; there is no
    // filter, so every matching term is a survivor.
    private static (List<MatchingTerm> terms, int totalOccurrences, bool hasMore) SelectTermsCountsOnly(
        IEnumerable<TermStat> stats,
        int skip,
        int pageSize,
        Func<string, string> toDisplay,
        CancellationToken cancellationToken)
    {
        var terms = new List<MatchingTerm>();
        long totalOccurrences = 0;
        int seen = 0;

        foreach (var s in stats)
        {
            cancellationToken.ThrowIfCancellationRequested();
            seen++;
            if (seen <= skip)
                continue;
            if (terms.Count >= pageSize)
                return (terms, (int)totalOccurrences, true);   // one more term exists after the page -> hasMore

            terms.Add(new MatchingTerm
            {
                Term = s.Term,
                DisplayTerm = toDisplay(s.Term),
                TotalCount = (int)s.TotalTermFreq,
                BookCount = s.DocFreq
                // Occurrences intentionally empty on the counts-only path.
            });
            totalOccurrences += s.TotalTermFreq;
        }

        return (terms, (int)totalOccurrences, false);
    }

    /// <summary>
    /// Expands a wildcard pattern (e.g., "bhikkhu*") to matching terms in the index.
    /// </summary>
    /// <param name="pattern">Wildcard pattern (* = any chars, ? = single char)</param>
    /// <param name="maxResults">Maximum number of terms to return (default 100)</param>
    /// <returns>List of matching IPE-encoded terms</returns>
    // Per-term wildcard expansion cap. High enough not to limit real Pali stems (which run to a
    // few hundred inflected/compound forms), low enough to refuse a runaway pattern like "*".
    // The matcher is position-based, not cartesian, so this bounds postings work, not E^N.
    private const int WildcardExpansionLimit = 5000;

    // Abort an expansion whose pattern repeatedly hits the 200ms backtracking-FALLBACK timeout (a NonBacktracking-
    // unsupported pattern — lookaround/backreference — wrapped around a catastrophic core). 25 × 200ms ≈ 5s hard
    // ceiling on wasted CPU before we give up, so a crafted multi-word regex can't pin a core for the whole
    // ~500K-term scan. NonBacktracking patterns never time out and never trip this. (#309 fallback residual)
    private const int MaxFallbackTimeouts = 25;

    // Uses the caller's own (ref-counted) reader, not the mutable _indexReader field, so a concurrent
    // reader refresh can't make a single multi-word search mix two index generations. (SRCH-2)
    private List<string> ExpandWildcard(string pattern, DirectoryReader reader, out bool truncated, CancellationToken ct, int maxResults = WildcardExpansionLimit)
    {
        truncated = false;

        // Convert wildcard to regex: "bhikkhu*" → "^bhikkhu.*$"
        var regexPattern = "^" + System.Text.RegularExpressions.Regex.Escape(pattern)
            .Replace("\\*", ".*")
            .Replace("\\?", ".") + "$";
        var regex = SafeRegex.Compile(regexPattern);   // linear-time engine — no catastrophic backtracking (#309)

        var fields = MultiFields.GetFields(reader);
        var terms = fields?.GetTerms("text");
        if (terms == null)
            return new List<string>();

        // The term dictionary is sorted, so seek straight to the literal prefix that precedes the
        // first wildcard char and stop once we leave that prefix range — instead of scanning all
        // ~500K terms from the start on every call. A leading-wildcard pattern has no prefix and
        // still requires a full scan.
        int firstWild = pattern.IndexOfAny(new[] { '*', '?' });
        var literalPrefix = firstWild < 0 ? pattern : pattern.Substring(0, firstWild);

        var termsEnum = terms.GetEnumerator();
        var results = new List<string>();
        int timeouts = 0;

        if (literalPrefix.Length > 0)
        {
            var status = termsEnum.SeekCeil(new BytesRef(Encoding.UTF8.GetBytes(literalPrefix)));
            if (status != TermsEnum.SeekStatus.END)
            {
                do
                {
                    ct.ThrowIfCancellationRequested();   // the scan can be ~500K terms — stay cancellable (#309 fallback)
                    var term = termsEnum.Term.Utf8ToString();
                    if (!term.StartsWith(literalPrefix, StringComparison.Ordinal))
                        break; // sorted: past the prefix range, nothing more can match
                    if (SafeRegex.IsMatch(regex, term, out bool to))
                    {
                        if (results.Count >= maxResults) { truncated = true; break; }
                        results.Add(term);
                    }
                    if (to && ++timeouts >= MaxFallbackTimeouts) { truncated = true; break; }
                } while (termsEnum.MoveNext());
            }
        }
        else
        {
            while (termsEnum.MoveNext())
            {
                ct.ThrowIfCancellationRequested();
                var term = termsEnum.Term.Utf8ToString();
                if (SafeRegex.IsMatch(regex, term, out bool to))
                {
                    if (results.Count >= maxResults) { truncated = true; break; }
                    results.Add(term);
                }
                if (to && ++timeouts >= MaxFallbackTimeouts) { truncated = true; break; }
            }
        }

        if (truncated)
            _logger.LogWarning("Wildcard '{Pattern}' matched more than {Max} terms; truncated. Use a more specific pattern for complete results.", pattern, maxResults);
        else
            _logger.LogDebug("Expanded wildcard '{Pattern}' to {Count} terms", pattern, results.Count);

        return results;
    }

    // Expand a Regex unit to the index terms it matches, for the multi-word path (mirrors how the
    // single-term path uses RegexTermMatcher). The pattern is already IPE-encoded and matched UNANCHORED
    // (a term that *contains* a match), exactly like RegexTermMatcher. If the pattern is start-anchored
    // (^lit...), seek to its literal prefix to avoid scanning all ~500K terms; otherwise full-scan. An
    // invalid pattern throws RegexParseException, surfaced upstream as the quiet "Invalid regex pattern"
    // hint (#59). (#60)
    private List<string> ExpandRegex(string pattern, DirectoryReader reader, out bool truncated, CancellationToken ct, int maxResults = WildcardExpansionLimit)
    {
        truncated = false;

        var regex = SafeRegex.Compile(pattern);   // linear-time engine — no catastrophic backtracking (#309)

        var fields = MultiFields.GetFields(reader);
        var terms = fields?.GetTerms("text");
        if (terms == null)
            return new List<string>();

        // A start-anchored pattern can only match terms beginning with its literal prefix, so seek there.
        // An unanchored pattern matches substrings anywhere and must be full-scanned.
        var literalPrefix = StartAnchoredLiteralPrefix(pattern);

        var termsEnum = terms.GetEnumerator();
        var results = new List<string>();
        int timeouts = 0;

        if (literalPrefix.Length > 0)
        {
            var status = termsEnum.SeekCeil(new BytesRef(Encoding.UTF8.GetBytes(literalPrefix)));
            if (status != TermsEnum.SeekStatus.END)
            {
                do
                {
                    ct.ThrowIfCancellationRequested();   // ~500K-term scan — stay cancellable (#309 fallback)
                    var term = termsEnum.Term.Utf8ToString();
                    if (!term.StartsWith(literalPrefix, StringComparison.Ordinal))
                        break; // sorted: past the prefix range, nothing more can match
                    if (SafeRegex.IsMatch(regex, term, out bool to))
                    {
                        if (results.Count >= maxResults) { truncated = true; break; }
                        results.Add(term);
                    }
                    if (to && ++timeouts >= MaxFallbackTimeouts) { truncated = true; break; }
                } while (termsEnum.MoveNext());
            }
        }
        else
        {
            while (termsEnum.MoveNext())
            {
                ct.ThrowIfCancellationRequested();
                var term = termsEnum.Term.Utf8ToString();
                if (SafeRegex.IsMatch(regex, term, out bool to))
                {
                    if (results.Count >= maxResults) { truncated = true; break; }
                    results.Add(term);
                }
                if (to && ++timeouts >= MaxFallbackTimeouts) { truncated = true; break; }
            }
        }

        if (truncated)
            _logger.LogWarning("Regex '{Pattern}' matched more than {Max} terms; truncated. Use a more specific pattern for complete results.", pattern, maxResults);
        else
            _logger.LogDebug("Expanded regex '{Pattern}' to {Count} terms", pattern, results.Count);

        return results;
    }

    // The literal prefix of a start-anchored regex: the letters after the leading '^' that every match must start
    // with. Returns "" (=> full scan) if there are none, or if an alternative outside a group need not start there.
    private static string StartAnchoredLiteralPrefix(string pattern)
    {
        // A comment can stand between a letter and its quantifier, and can hold a parenthesis.
        if (pattern.Length < 2 || pattern[0] != '^' || pattern.Contains("(?#") || HasTopLevelAlternative(pattern))
            return string.Empty;
        const string meta = "\\.*+?()[]{}|^$";
        int end = 1;
        while (end < pattern.Length && meta.IndexOf(pattern[end]) < 0) end++;
        // The letter before one of these may be absent: ^ab?c also matches "ac". (#1281)
        if (end > 1 && end < pattern.Length && pattern[end] is '?' or '*' or '{') end--;
        return pattern.Substring(1, Math.Max(0, end - 1));
    }

    // Whether the pattern may have a '|' outside a group, as in ^a|b. Escapes and character classes can hold a
    // parenthesis that is not a group's, so with either of them any '|' counts.
    private static bool HasTopLevelAlternative(string pattern)
    {
        if (pattern.IndexOf('|') < 0) return false;
        if (pattern.IndexOfAny(new[] { '\\', '[' }) >= 0) return true;
        int depth = 0;
        foreach (char c in pattern)
        {
            if (c == '(') depth++;
            else if (c == ')') depth--;
            else if (c == '|' && depth == 0) return true;
        }
        return false;
    }

    public async Task<List<string>> GetAllTermsAsync(string prefix = "", int limit = 100, CancellationToken cancellationToken = default)
    {
        DirectoryReader? reader = null;
        try
        {
            reader = AcquireReader();
            var allTerms = new List<string>();
            var fields = MultiFields.GetFields(reader);
            var terms = fields?.GetTerms("text");   // GetFields returns null on an empty index (#313 A4-14)

            if (terms == null) return allTerms;
            
            var termsEnum = terms.GetEnumerator();
            var ipePrefix = string.IsNullOrEmpty(prefix) ? "" : MultiWordSearch.StripIgnored(Any2Ipe.Convert(prefix), SearchMode.Exact);

            while (termsEnum.MoveNext() && allTerms.Count < limit)
            {
                cancellationToken.ThrowIfCancellationRequested();
                
                var term = termsEnum.Term.Utf8ToString();
                if (string.IsNullOrEmpty(ipePrefix) || term.StartsWith(ipePrefix))
                {
                    allTerms.Add(ConvertToDisplayScript(term));
                }
            }

            return allTerms;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get all terms with prefix: {Prefix}", prefix);
            throw;
        }
        finally
        {
            reader?.DecRef();   // release the counted reference (SRCH-2)
        }
    }

    public async Task<SearchResult> GetNextPageAsync(string continuationToken, CancellationToken cancellationToken = default)
    {
        // TODO: Implement pagination using continuation token
        throw new NotImplementedException("Pagination not yet implemented");
    }

    public async Task<List<TermPosition>> GetTermPositionsAsync(string bookFileName, string term, CancellationToken cancellationToken = default)
    {
        DirectoryReader? reader = null;
        try
        {
            reader = AcquireReader();
            // Resolve the book's docId for THIS reader generation via the per-reader map — not the global
            // Book.DocId, which a concurrent re-index could have re-synced to another generation, targeting a
            // stale/deleted doc. An unknown bookId maps to -1 (empty), never a throw. (#311 A4-3/A4-4, #186)
            var docMap = EnsureDocIds(reader, Books.Inst);
            int docId = docMap.DocIdOf(bookFileName);
            if (docId < 0)
            {
                return new List<TermPosition>();
            }

            // term is a display-script term (e.g. the romanized Latin term from a prior search); convert it
            // to IPE for the index lookup. Any2Ipe auto-detects the input script. Strip a pasted zero-width
            // joiner FIRST (Any2Ipe doesn't) — same normalization the expanding/multi-word paths apply — else an
            // exact term that `search` reported hits for can look up 0 occurrences here. (#308 A3-8)
            var ipeTerm = MultiWordSearch.StripIgnored(Any2Ipe.Convert(MultiWordSearch.StripJoiners(term)), SearchMode.Exact);
            var termBytes = new BytesRef(Encoding.UTF8.GetBytes(ipeTerm));
            var liveDocs = MultiFields.GetLiveDocs(reader);
            var dape = MultiFields.GetTermPositionsEnum(reader, liveDocs, "text", termBytes);
            
            if (dape == null) return new List<TermPosition>();

            var positions = new List<TermPosition>();
            
            while (dape.NextDoc() != DocIdSetIterator.NO_MORE_DOCS)
            {
                if (dape.DocID != docId) continue;
                
                int posCount = 0;
                while (posCount < dape.Freq)
                {
                    int pos = dape.NextPosition();
                    int startOffset = dape.StartOffset;
                    int endOffset = dape.EndOffset;

                    positions.Add(new TermPosition
                    {
                        Position = pos,
                        StartOffset = startOffset,
                        EndOffset = endOffset
                    });

                    posCount++;
                }
                break;
            }

            return positions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get term positions for book: {Book}, term: {Term}", bookFileName, term);
            throw;
        }
        finally
        {
            reader?.DecRef();   // release the counted reference (SRCH-2)
        }
    }

    /// <summary>
    /// Book-scoped multi-word / proximity hits — the book-scoped sibling of <see cref="GetTermPositionsAsync"/>
    /// for reading a multi-word search in context (AI_INTEGRATION.md §6.1). Reuses the pure matcher
    /// (<see cref="MultiWordSearch"/>) over positions gathered for one book only.
    /// </summary>
    public Task<List<List<TermPosition>>> GetMultiWordPositionsAsync(
        string bookFileName, string query, SearchMode mode, int proximityDistance, CancellationToken cancellationToken = default)
    {
        var empty = new List<List<TermPosition>>();
        DirectoryReader? reader = null;
        try
        {
            reader = AcquireReader();
            // Per-reader docId (not the cross-generation-racy global Book.DocId). (#311 A4-3/A4-4)
            var docMap = EnsureDocIds(reader, Books.Inst);
            int docId = docMap.DocIdOf(bookFileName);
            if (docId < 0) return Task.FromResult(empty);
            var liveDocs = MultiFields.GetLiveDocs(reader);

            // Same query normalization as SearchAsync: strip pasted joiners, curly quotes and hyphens, collapse spaces.
            var ipe = MultiWordSearch.StripIgnored(Any2Ipe.Convert(MultiWordSearch.StripJoiners(query ?? string.Empty)), mode);
            ipe = ipe.Replace("  ", " ").Trim();
            var units = MultiWordSearch.ParseUnits(ipe);
            if (units.Count == 0) return Task.FromResult(empty);

            var unitOccurrences = new List<List<UnitOccurrence>>(units.Count);
            foreach (var unit in units)
            {
                var wordSlots = new List<TermPosition>[unit.Words.Count];
                for (int s = 0; s < unit.Words.Count; s++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    var w = unit.Words[s];
                    List<string> expansions =
                        mode == SearchMode.Wildcard && (w.Contains('*') || w.Contains('?')) ? ExpandWildcard(w, reader, out _, cancellationToken)
                        : mode == SearchMode.Regex ? ExpandRegex(w, reader, out _, cancellationToken)
                        : new List<string> { w };

                    var positions = new List<TermPosition>();
                    foreach (var term in expansions)
                    {
                        var dape = MultiFields.GetTermPositionsEnum(reader, liveDocs, "text",
                            new BytesRef(Encoding.UTF8.GetBytes(term)));
                        if (dape == null || dape.Advance(docId) != docId) continue;
                        int freq = dape.Freq;
                        for (int i = 0; i < freq; i++)
                        {
                            int pos = dape.NextPosition();
                            int so = dape.StartOffset, eo = dape.EndOffset;
                            if (so < 0 || eo <= so) continue;
                            positions.Add(new TermPosition { Position = pos, StartOffset = so, EndOffset = eo, Word = term });
                        }
                    }
                    if (positions.Count == 0) return Task.FromResult(empty); // a slot unmatched in this book -> no hits
                    positions.Sort();
                    wordSlots[s] = positions;
                }
                var occs = MultiWordSearch.FindUnitOccurrences(wordSlots);
                if (occs.Count == 0) return Task.FromResult(empty);
                unitOccurrences.Add(occs);
            }

            return Task.FromResult(MultiWordSearch.FindHits(unitOccurrences, proximityDistance));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to get multi-word positions for book: {Book}, query: {Query}", bookFileName, query);
            throw;
        }
        finally
        {
            reader?.DecRef();
        }
    }

    private BitArray CalculateBookBits(BookFilter filter, Books books)
    {
        int bookCount = books.Count;
        BitArray? bookBits = null;
        BitArray? clBits = null;
        BitArray? pitBits = null;
        bool clSelected = false;
        bool pitSelected = false;

        // Handle text class filters (Mula, Attha, Tika)
        if (filter.IncludeMula || filter.IncludeAttha || filter.IncludeTika)
        {
            clBits = new BitArray(bookCount);
            if (filter.IncludeMula)
                clBits = clBits.Or(books.MulaBits);
            if (filter.IncludeAttha)
                clBits = clBits.Or(books.AtthaBits);
            if (filter.IncludeTika)
                clBits = clBits.Or(books.TikaBits);
            clSelected = true;
        }

        // Handle Pitaka filters (Vinaya, Sutta, Abhidhamma)
        if (filter.IncludeVinaya || filter.IncludeSutta || filter.IncludeAbhidhamma)
        {
            pitBits = new BitArray(bookCount);
            if (filter.IncludeVinaya)
                pitBits = pitBits.Or(books.VinayaBits);
            if (filter.IncludeSutta)
                pitBits = pitBits.Or(books.SuttaBits);
            if (filter.IncludeAbhidhamma)
                pitBits = pitBits.Or(books.AbhiBits);
            pitSelected = true;
        }

        // Combine filters
        if (clSelected && pitSelected && clBits != null && pitBits != null)
            bookBits = clBits.And(pitBits);
        else if (clSelected && clBits != null)
            bookBits = clBits;
        else if (pitSelected && pitBits != null)
            bookBits = pitBits;
        else
            bookBits = new BitArray(bookCount, false); // Exclude all if no filters

        // Add other texts if selected
        if (filter.IncludeOther && bookBits != null)
            bookBits = bookBits.Or(books.OtherBits);

        return bookBits ?? new BitArray(bookCount, false); // Return empty if somehow null
    }

    // Per-reader immutable DocId maps. DocIds are per-reader-GENERATION, but Books.Inst's Book.DocId is a single
    // mutable last-writer-wins global — so a search on reader R1 could resolve R1's docIds through R2's map after
    // a concurrent re-index re-synced the global, attributing occurrences to the wrong book (or dropping them).
    // SearchService's own docId<->Book resolution goes through this per-reader map instead; the global Book.DocId
    // is still synced, because EXTERNAL consumers read it (the book display's Lucene offset lookup). Cached by
    // reader identity in a ConditionalWeakTable (built once per generation; AcquireReader hands out the same
    // instance until it reopens). (#311 A4-3; CORE-1)
    private readonly ConditionalWeakTable<DirectoryReader, ReaderDocMap> _readerDocMaps = new();

    private ReaderDocMap EnsureDocIds(DirectoryReader reader, Books books) =>
        _readerDocMaps.GetValue(reader, r => BuildDocMap(r, books));

    private static ReaderDocMap BuildDocMap(DirectoryReader reader, Books books)
    {
        var bookByFile = new Dictionary<string, CST.Book>(StringComparer.OrdinalIgnoreCase);
        foreach (var b in books) bookByFile[b.FileName] = b;

        var byDocId = new Dictionary<int, CST.Book>();
        var docIdByFile = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < reader.MaxDoc; i++)
        {
            var fileName = reader.Document(i).Get("file");
            if (string.IsNullOrEmpty(fileName) || !bookByFile.TryGetValue(fileName, out var book))
                continue;   // skip an unknown file rather than let Books.SetDocId's indexer throw (#186 cold test)
            books.SetDocId(fileName, i);   // keep the global Book.DocId fresh for external (UI) consumers
            byDocId[i] = book;
            docIdByFile[fileName] = i;
        }
        return new ReaderDocMap(byDocId, docIdByFile);
    }

    private string ConvertToDisplayScript(string ipeTerm)
    {
        _logger.LogDebug("Converting term to display script: {IpeTerm}", ipeTerm);
        var currentScript = _scriptService.CurrentScript;
        return ScriptConverter.Convert(ipeTerm, Script.Ipe, currentScript);
    }

    private string GenerateCacheKey(SearchQuery query)
    {
        var sb = new StringBuilder();
        sb.Append(query.QueryText);
        sb.Append('|');
        sb.Append(query.Mode);
        sb.Append('|');
        // Proximity distance affects multi-word results, so it must be part of the key —
        // otherwise changing the Word Distance and re-running returns the stale cached result.
        sb.Append(query.ProximityDistance);
        sb.Append('|');
        // The page window and the counts-only projection change the result, so they are part of its identity -
        // otherwise paging (Skip += PageSize) would keep returning the cached FIRST page under the same key.
        sb.Append(query.Skip);
        sb.Append('/');
        sb.Append(query.PageSize);
        sb.Append('/');
        sb.Append(query.CountsOnly);
        sb.Append('|');
        sb.Append(query.Filter.IncludeVinaya);
        sb.Append(query.Filter.IncludeSutta);
        sb.Append(query.Filter.IncludeAbhidhamma);
        sb.Append(query.Filter.IncludeMula);
        sb.Append(query.Filter.IncludeAttha);
        sb.Append(query.Filter.IncludeTika);
        sb.Append(query.Filter.IncludeOther);
        sb.Append('|');
        // The cached SearchResult bakes its DisplayTerms in the script current at build time, so the
        // display script is part of the result's identity: without it, changing script and re-running
        // the same query returns the previous script's display terms. (SRCH-5)
        sb.Append(_scriptService.CurrentScript);
        return sb.ToString();
    }

    public void Dispose()
    {
        _indexingService.IndexResetting -= OnIndexResetting;
        ReleaseReader();
    }
}

// An immutable docId<->Book map for ONE reader generation, so SearchService never resolves a docId through a
// different generation's mapping under a concurrent re-index. (#311 A4-3)
internal sealed class ReaderDocMap
{
    private readonly Dictionary<int, CST.Book> _byDocId;
    private readonly Dictionary<string, int> _docIdByFile;

    public ReaderDocMap(Dictionary<int, CST.Book> byDocId, Dictionary<string, int> docIdByFile)
    {
        _byDocId = byDocId;
        _docIdByFile = docIdByFile;
    }

    public CST.Book? BookOf(int docId) => _byDocId.TryGetValue(docId, out var b) ? b : null;

    public int DocIdOf(string? fileName) =>
        fileName != null && _docIdByFile.TryGetValue(fileName, out var id) ? id : -1;
}

// Term matching interfaces and implementations
internal interface ITermMatcher
{
    bool Matches(string term);
}

internal class ExactTermMatcher : ITermMatcher
{
    private readonly string _target;
    
    public ExactTermMatcher(string target)
    {
        _target = target;
    }
    
    public bool Matches(string term) => term == _target;
}

/// <summary>
/// Builds and runs regexes safely against the ~500K-term index. A client-supplied <c>mode:Regex</c> pattern
/// (and, belt-and-braces, wildcard-derived patterns) is compiled with <see cref="RegexOptions.NonBacktracking"/>
/// — the linear-time engine that CANNOT catastrophically backtrack, so <c>(a+)+b</c> against a 50-char Pāli
/// compound stays O(n) instead of ~2^40 steps pinning a core (which no CancellationToken can interrupt). Patterns
/// using constructs NonBacktracking rejects (backreferences, lookarounds, atomic groups) fall back to the
/// backtracking engine but with a per-match timeout, so a single term still can't hang. A genuine syntax error
/// throws <c>RegexParseException</c> as before (surfaced upstream as the "Invalid regex pattern" hint). (#309 A4-1)
/// </summary>
internal static class SafeRegex
{
    // Per-term match ceiling for the backtracking FALLBACK only (NonBacktracking needs no timeout — it's linear).
    private static readonly System.TimeSpan MatchTimeout = System.TimeSpan.FromMilliseconds(200);

    public static System.Text.RegularExpressions.Regex Compile(string pattern)
    {
        try
        {
            return new System.Text.RegularExpressions.Regex(
                pattern, System.Text.RegularExpressions.RegexOptions.NonBacktracking);
        }
        catch (System.NotSupportedException)
        {
            // Backreference / lookaround / atomic group: unsupported by the linear engine. Use the backtracking
            // engine but bound each match with a timeout so a crafted pattern still can't pin a core.
            return new System.Text.RegularExpressions.Regex(
                pattern, System.Text.RegularExpressions.RegexOptions.Compiled, MatchTimeout);
        }
    }

    /// <summary>IsMatch that treats a fallback-timeout as "no match" (skip that term) instead of letting the
    /// exception abort the whole scan — one pathological term shouldn't kill the search. <paramref name="timedOut"/>
    /// reports whether the (backtracking-fallback) match hit its per-term timeout, so a caller scanning many terms
    /// can abort a pattern that repeatedly times out. NonBacktracking never times out (no MatchTimeout set).</summary>
    public static bool IsMatch(System.Text.RegularExpressions.Regex regex, string input, out bool timedOut)
    {
        timedOut = false;
        try { return regex.IsMatch(input); }
        catch (System.Text.RegularExpressions.RegexMatchTimeoutException) { timedOut = true; return false; }
    }

    public static bool IsMatch(System.Text.RegularExpressions.Regex regex, string input) => IsMatch(regex, input, out _);
}

internal class WildcardTermMatcher : ITermMatcher
{
    private readonly System.Text.RegularExpressions.Regex _regex;

    public WildcardTermMatcher(string pattern)
    {
        // Convert the wildcard pattern to a regex and compile it once. Matches() is called for
        // every term in the index, so using the static Regex.IsMatch(term, pattern) per call
        // (which re-evaluates the pattern each time) was needless overhead.
        var regexPattern = "^" + System.Text.RegularExpressions.Regex.Escape(pattern)
            .Replace("\\*", ".*")
            .Replace("\\?", ".") + "$";
        // NonBacktracking (via SafeRegex): Matches() runs against every term; the wildcard-derived pattern is
        // simple, but keep it on the linear engine belt-and-braces. (#309 A4-1)
        _regex = SafeRegex.Compile(regexPattern);
    }

    public bool Matches(string term) => SafeRegex.IsMatch(_regex, term);
}

internal class RegexTermMatcher : ITermMatcher
{
    private readonly System.Text.RegularExpressions.Regex _regex;

    public RegexTermMatcher(string pattern)
    {
        // SafeRegex: NonBacktracking (linear time) so a client regex can't catastrophically backtrack while
        // Matches() runs against every term in the index. (#309 A4-1)
        _regex = SafeRegex.Compile(pattern);
    }

    public bool Matches(string term) => SafeRegex.IsMatch(_regex, term);
}