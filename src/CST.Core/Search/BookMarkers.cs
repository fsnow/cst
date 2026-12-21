using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CST.Navigation;

namespace CST.Search
{
    /// <summary>
    /// A position index of a book's citation markers — page breaks (per edition) and numbered paragraphs —
    /// keyed by character position in the decoded XML (the same coordinate the search offsets use). Built
    /// once per book; answers "what page/paragraph is in effect at this hit position?" in a few binary
    /// searches. Reports current position only; it is not the navigation anchor catalog.
    /// </summary>
    public sealed class BookMarkers
    {
        private static readonly Regex TagRx = new(@"<[^>]*>", RegexOptions.Compiled);
        private static readonly Regex AttrRx = new("(\\w+)\\s*=\\s*\"([^\"]*)\"", RegexOptions.Compiled);

        // Ascending-by-position lists. A paragraph spans First..Last inclusive; the two are equal for the
        // ordinary single-numbered case, which is 97% of the corpus. (#446)
        //
        // DivIds is the id of every enclosing <div> that has one, outermost first, so the last entry is the
        // section the paragraph is in. A printed paragraph number repeats within a book wherever the print
        // restarts its numbering per section, and the section is what tells the repeats apart. (#447)
        //
        // Raw is the verbatim @n ("16-26"): the HTML anchor is "para" + that exact string, so a ranged paragraph's
        // anchor can only be built from it, never from the parsed numbers.
        private readonly List<(int Pos, int First, int Last, string Raw, string? BookCode, string[] DivIds)> _paras = new();

        // Every div with an id: the ids enclosing it, itself last, outermost first; and its own heading, the text
        // of the first <head> directly inside it (notes left out), where it has one. Go To uses them to widen a
        // paragraph lookup outward from the section being read and to name the sections it offers. (#447)
        private readonly Dictionary<string, string[]> _divChains = new(StringComparer.Ordinal);
        private readonly Dictionary<string, string> _headings = new(StringComparer.Ordinal);
        private readonly List<string> _divOrder = new();
        // The outermost book divs, in document order, whether or not they hold a numbered paragraph.
        private readonly List<string> _bookDivs = new();
        // Raw is the VERBATIM @n ("1.0023"). The HTML anchor is ed + that exact string and the reader looks it
        // up case/character-exactly, so the raw spelling — not the parsed ints — is what can be navigated to.
        // Div is the id of the book div the break is in (null outside one): a book holding several texts may number
        // each from page 1, and the div is what tells their pages apart (#1205).
        private readonly Dictionary<PageEdition, List<(int Pos, int Volume, int Number, string Raw, string? Div)>> _pages = new();
        // Every <p rend="chapter">, in document order: where it starts, its text (notes left out) and the book div it
        // is in. In a book without divs it is the only record of where a chapter starts (#174).
        private readonly List<ChapterHeading> _chapters = new();

        /// <summary>
        /// Every <c>&lt;div&gt;</c>'s span, in document order, all nesting levels. A div is a structural
        /// boundary, and so the limit a reading window must not expand past: context drawn from the next
        /// section is not this passage's context, however close it sits in the file.
        ///
        /// <para><b>Assume nothing about the markup beyond this.</b> Divs may be absent, present, or nested
        /// to any depth; their <c>type</c> may be any of a growing set; and coverage across the corpus is
        /// partial and actively being extended. So nothing here reads a type, counts a level, or treats
        /// either "there is a div" or "there is none" as the normal case. The only property relied on is the
        /// one that will still hold when the markup is finished: <b>a div boundary separates one section from
        /// another, so a reading window must not cross it.</b></para>
        /// </summary>
        private readonly List<(int Start, int End)> _divs = new();

        private int _length;

        private BookMarkers() { }

        /// <summary>Scan a decoded book XML string and index its page/paragraph markers.</summary>
        public static BookMarkers Build(string xml)
        {
            var m = new BookMarkers();
            m._length = xml.Length;
            var divStack = new List<(bool IsBook, string? Id, int Start)>();
            // The div whose own heading is being read, and where the heading's text starts.
            string? headDiv = null;
            int headStart = 0;
            // A <p rend="chapter"> being read: where it starts and where its text starts.
            int chapterAt = -1, chapterText = 0;

            foreach (Match tag in TagRx.Matches(xml))
            {
                var (closing, name, attrs) = Parse(tag.Value);
                switch (name)
                {
                    case "div":
                        if (closing)
                        {
                            if (divStack.Count > 0)
                            {
                                // Record the span as the div closes, so nesting needs no second pass.
                                m._divs.Add((divStack[^1].Start, tag.Index + tag.Value.Length));
                                divStack.RemoveAt(divStack.Count - 1);
                            }
                        }
                        else if (!tag.Value.EndsWith("/>"))
                        {
                            divStack.Add((attrs.TryGetValue("type", out var t) && t == "book",
                                          attrs.TryGetValue("id", out var id) ? id : null,
                                          tag.Index));
                            if (id != null && !m._divChains.ContainsKey(id))
                            {
                                m._divChains[id] = DivIds(divStack);
                                m._divOrder.Add(id);
                                if (CurrentBook(divStack) == id) m._bookDivs.Add(id);
                            }
                        }
                        break;

                    case "head":
                        if (!closing)
                        {
                            // The head directly inside the innermost div, and only that div's first.
                            if (headDiv is null && !tag.Value.EndsWith("/>") && divStack.Count > 0
                                && divStack[^1].Id is string owner && !m._headings.ContainsKey(owner))
                            {
                                headDiv = owner;
                                headStart = tag.Index + tag.Value.Length;
                            }
                        }
                        else if (headDiv != null)
                        {
                            var text = HeadingText(xml.Substring(headStart, tag.Index - headStart));
                            if (text.Length > 0) m._headings[headDiv] = text;
                            headDiv = null;
                        }
                        break;

                    case "pb":
                        if (!closing && attrs.TryGetValue("ed", out var ed) && attrs.TryGetValue("n", out var pn)
                            && Edition(ed) is PageEdition edition && SplitVolPage(pn, out int vol, out int num))
                        {
                            if (!m._pages.TryGetValue(edition, out var list))
                                m._pages[edition] = list = new();
                            list.Add((tag.Index, vol, num, pn, NearestBook(divStack)));
                        }
                        break;

                    case "p":
                        if (closing)
                        {
                            if (chapterAt >= 0)
                            {
                                var text = HeadingText(xml.Substring(chapterText, tag.Index - chapterText));
                                m._chapters.Add(new ChapterHeading(chapterAt, text, NearestBook(divStack)));
                                chapterAt = -1;
                            }
                            break;
                        }
                        if (attrs.TryGetValue("n", out var nStr)
                            && TryParseParagraphSpan(nStr, out int first, out int last))
                            m._paras.Add((tag.Index, first, last, nStr, CurrentBook(divStack), DivIds(divStack)));
                        if (attrs.TryGetValue("rend", out var rend) && rend == "chapter" && !tag.Value.EndsWith("/>"))
                        {
                            chapterAt = tag.Index;
                            chapterText = tag.Index + tag.Value.Length;
                        }
                        break;
                }
            }

            // An unclosed div (truncated or malformed file) still bounds everything after it, which is the
            // safe direction: it can only make a window smaller, never let it cross into another section.
            foreach (var open in divStack)
                m._divs.Add((open.Start, xml.Length));

            m._divs.Sort((a, b) => a.Start.CompareTo(b.Start));

            // A book with neither paragraph numbers nor page breaks has nothing else to place a position by.
            // (#1193)
            if (m._paras.Count == 0 && m._pages.Count == 0)
                m.Verses = GeneratedVerses.Build(xml);
            return m;
        }

        /// <summary>
        /// The app's verse numbering, for a book with neither paragraph numbers nor page breaks; null for every
        /// other book, and for one with nothing to number. [observed, 2026-12-06] Two corpus books have it:
        /// e0608n and e0701n. See <see cref="GeneratedVerses"/>. (#1193)
        /// </summary>
        public GeneratedVerses? Verses { get; private set; }

        /// <summary>
        /// The span of the INNERMOST <c>&lt;div&gt;</c> containing <paramref name="pos"/>, or the whole
        /// document when there is none.
        ///
        /// <para><b>Innermost, because that is the tightest unit the reader is inside.</b> What that unit is
        /// called varies by book and the rule does not care: whichever it is, stopping there stops at the edge
        /// of the text the passage belongs to. Innermost can only make a window smaller, which is the safe
        /// direction to be wrong in.</para>
        ///
        /// <para><b>The whole document is the right answer when there is no enclosing div</b>, not a refusal.
        /// A book whose structure is not marked up yet must behave as one undivided section rather than lose
        /// its context, and it must start behaving as a divided one the moment its markup lands — with no
        /// change here.</para>
        /// </summary>
        public (int Start, int End) EnclosingDivRange(int pos)
        {
            var start = 0;
            var end = _length;

            // A position AT the end of the document is inside the last div, not outside every div. Without
            // this the containment test below (pos < divEnd) fails for every span, the whole document comes
            // back as the section, and an expansion from there crosses every boundary in the book.
            if (pos >= _length) pos = _length - 1;
            if (pos < 0) return (0, end);

            // Innermost wins: later-starting divs are nested inside earlier ones, so the last container found
            // scanning forward is the tightest.
            foreach (var (divStart, divEnd) in _divs)
            {
                if (divStart > pos) break;
                if (pos < divEnd && divStart >= start)
                {
                    start = divStart;
                    end = divEnd;
                }
            }

            return (start, end);
        }

        /// <summary>
        /// The character position of a numbered paragraph, or -1. <paramref name="qualifier"/> is the id of any
        /// div enclosing it: a Multi volume's sub-book code ("an5"), or a section ("kn1_2"). Where several
        /// paragraphs match, this answers with the first; <see cref="FindParagraph"/> lists them all.
        ///
        /// <para>Matches a number ANYWHERE in a paragraph's span, not just its label. Paragraph 20 of
        /// <c>vin02t.tik.xml</c> is inside the block labelled <c>16-26</c>; before #446 this returned -1 for
        /// every such N, so addressing into the 3,618 ranged paragraphs failed outright rather than landing
        /// slightly off.</para>
        /// </summary>
        public int PositionOfParagraph(int number, string? qualifier = null)
        {
            var matches = FindParagraph(number, qualifier);
            return matches.Count == 0 ? -1 : matches[0].Position;
        }

        /// <summary>
        /// Every paragraph that a number, optionally qualified by an enclosing div's id, could mean, in document
        /// order. One match is a unique reference; more than one is an ambiguous one, and the caller should
        /// offer the candidates rather than take the first. (#447)
        ///
        /// <para><b>Any enclosing div qualifies, not only the innermost.</b> The anchor the reader stores is
        /// <c>para{n}_{deepest div}</c>, because that depends only on where the paragraph sits. A caller citing
        /// a paragraph may name a shallower div, or none, wherever that is enough to pick out one paragraph:
        /// [fsnow, 2026-11-21] accepted "emit the deepest, accept any level that's unique". The qualifier is
        /// matched case-insensitively; <see cref="ParagraphMatch.SectionId"/> carries the document's own
        /// casing, which is what an anchor must use.</para>
        /// </summary>
        public IReadOnlyList<ParagraphMatch> FindParagraph(int number, string? qualifier = null)
        {
            var exact = new List<ParagraphMatch>();
            var ranged = new List<ParagraphMatch>();
            // AN EXACTLY-NUMBERED PARAGRAPH WINS OVER A RANGE THAT MERELY COVERS THE NUMBER, and the two do
            // collide: in 36 corpus files a ranged paragraph spans numbers that also exist in their own
            // right — abh03a.att.xml has 1,445 such overlaps, where "7-10" precedes standalone 7, 8, 9 and
            // 10. Taking the first positional match would hand every one of them to the range, which is a
            // worse answer than the -1 this used to return, because it is confidently wrong rather than
            // absent. The range is the fallback, for numbers that exist ONLY inside one. (#446)
            foreach (var match in AllParagraphs(number, qualifier))
                (match.Exact ? exact : ranged).Add(match);
            return exact.Count > 0 ? exact : ranged;
        }

        /// <summary>
        /// The position of the <paramref name="n"/>th numbered paragraph (from 1) at or after <paramref name="from"/>,
        /// counting each <c>&lt;p n=…&gt;</c> once whatever its number says; -1 when there are fewer. For a text whose
        /// numbers do not address one place, where a link goes by order instead (<see cref="Books.LinkByOrder"/>, #174).
        /// </summary>
        public int NthParagraphFrom(int from, int n)
        {
            if (n < 1) return -1;
            int i = UpperBound(_paras.Count, k => _paras[k].Pos < from) + n - 1;
            return i < _paras.Count ? _paras[i].Pos : -1;
        }

        /// <summary>The number of numbered paragraphs at or after <paramref name="from"/>.</summary>
        public int ParagraphCountFrom(int from) => _paras.Count - UpperBound(_paras.Count, k => _paras[k].Pos < from);

        /// <summary>
        /// The paragraph numbered nearest below <paramref name="number"/> (its last number below it), inside the div
        /// <paramref name="qualifier"/> or the whole file; the first in document order among equals. Null when there is
        /// none. Where a commentary has no paragraph with the reader's number, its discussion of that passage most
        /// likely begins at the one before. [fsnow, 2026-12-19] chose "Nearest ¶ before". (#174)
        /// </summary>
        public ParagraphMatch? ParagraphBefore(int number, string? qualifier = null, bool lastAmongEquals = false)
        {
            (int Last, int Pos, string Raw, string? BookCode, string[] DivIds)? best = null;
            foreach (var p in _paras)
            {
                if (p.Last >= number || !Qualifies(p.DivIds, qualifier)) continue;
                if (best is null || p.Last > best.Value.Last || (lastAmongEquals && p.Last == best.Value.Last))
                    best = (p.Last, p.Pos, p.Raw, p.BookCode, p.DivIds);
            }
            if (best is not { } b) return null;
            return new ParagraphMatch(b.Pos, b.BookCode, b.DivIds.Length > 0 ? b.DivIds[^1] : null)
                { RawNumber = b.Raw, DivIds = b.DivIds, Exact = true };
        }

        /// <summary>
        /// Every paragraph holding the number, exactly or inside a range, in document order; <see cref="ParagraphMatch.Exact"/>
        /// tells which. Unlike <see cref="FindParagraph"/>, an exact number in one section does not hide a range that
        /// holds it in another: Go To offers every section that holds the number, preferring the exact one only within
        /// a section. [fsnow, 2026-12-19] answered "yes" to "Should a section that holds the number only inside a range
        /// be offered as a candidate?" (#447)
        /// </summary>
        public IReadOnlyList<ParagraphMatch> AllParagraphs(int number, string? qualifier = null)
        {
            var all = new List<ParagraphMatch>();
            foreach (var p in _paras)
            {
                if (number < p.First || number > p.Last || !Qualifies(p.DivIds, qualifier)) continue;
                all.Add(new ParagraphMatch(p.Pos, p.BookCode, p.DivIds.Length > 0 ? p.DivIds[^1] : null)
                    { RawNumber = p.Raw, DivIds = p.DivIds, Exact = p.First == number && p.Last == number });
            }
            return all;
        }

        /// <summary>
        /// Every numbered paragraph starting at or after <paramref name="from"/> and before <paramref name="to"/>, in
        /// document order. (#174)
        /// </summary>
        public IReadOnlyList<ParagraphMatch> ParagraphsBetween(int from, int to)
        {
            var all = new List<ParagraphMatch>();
            for (int i = UpperBound(_paras.Count, k => _paras[k].Pos < from); i < _paras.Count && _paras[i].Pos < to; i++)
            {
                var p = _paras[i];
                all.Add(new ParagraphMatch(p.Pos, p.BookCode, p.DivIds.Length > 0 ? p.DivIds[^1] : null)
                    { RawNumber = p.Raw, DivIds = p.DivIds, Exact = p.First == p.Last, First = p.First, Last = p.Last });
            }
            return all;
        }

        private static bool Qualifies(string[] divIds, string? qualifier)
        {
            if (qualifier is null) return true;
            foreach (var id in divIds)
                if (string.Equals(id, qualifier, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>The paragraph number (and Multi-book sub-code) and per-edition pages in effect at <paramref name="pos"/>.</summary>
        public (int? Number, string? BookCode, IReadOnlyList<SnippetPageRef> Pages) RefsAt(int pos)
        {
            int? number = null; string? code = null;
            var pi = UpperBound(_paras.Count, i => _paras[i].Pos <= pos) - 1;
            // The span's FIRST number is what a ranged paragraph is cited by. Reporting the range itself is
            // a change to this method's contract and belongs with the model work in #444; what #446 fixes is
            // that a ranged paragraph used to be skipped entirely, so this answered with the last paragraph
            // BEFORE it — a different paragraph, reported with no hint of approximation.
            if (pi >= 0) { number = _paras[pi].First; code = _paras[pi].BookCode; }

            var pages = new List<SnippetPageRef>();
            foreach (var (edition, list) in _pages)
            {
                var idx = UpperBound(list.Count, i => list[i].Pos <= pos) - 1;
                if (idx >= 0) pages.Add(new SnippetPageRef(edition, list[idx].Volume, list[idx].Number));
            }
            pages.Sort((a, b) => a.Edition.CompareTo(b.Edition));
            return (number, code, pages);
        }

        /// <summary>
        /// Whether the paragraph numbering runs straight through from <paramref name="start"/> to
        /// <paramref name="end"/>: every entry in document order carrying the same book code as the one
        /// before it and a number above it. (#914)
        ///
        /// <para><b>Why positional and not numeric.</b> Paragraph numbers restart per section in 95 non-Multi
        /// books, and per sub-book in Multi books, so a window can open at the end of one section and close
        /// in the next having passed through that section's own low numbers. Compare only the endpoints and
        /// 55 to 57 looks like an ordinary range; walking the entries between them is what shows it is not.
        /// The reversed case (289 down to 3) at least reads as wrong. This one does not.</para>
        ///
        /// <para>A span covering one paragraph, or none, runs contiguously by definition — there is no seam
        /// for it to cross.</para>
        /// </summary>
        /// <param name="start">Inclusive.</param>
        /// <param name="end">Inclusive: an entry opening exactly at <paramref name="end"/> is part of the span.</param>
        public bool ParagraphsRunContiguously(int start, int end)
        {
            if (end < start) (start, end) = (end, start);

            // The entry in effect AT start, not the first one after it: a window usually opens mid-paragraph,
            // and the paragraph it opens inside is the one its citation names.
            int i = UpperBound(_paras.Count, k => _paras[k].Pos <= start) - 1;
            if (i < 0) i = 0;

            for (int k = i + 1; k < _paras.Count && _paras[k].Pos <= end; k++)
            {
                var prev = _paras[k - 1];
                var cur = _paras[k];

                if (!string.Equals(prev.BookCode, cur.BookCode, StringComparison.Ordinal)) return false;

                // Against the previous entry's LAST, so a ranged paragraph ("16-26") followed by 27 still
                // reads as ascending rather than as a jump backwards. (#444 is the model work; this only has
                // to not be fooled by the shape.)
                if (cur.First <= prev.Last) return false;
            }

            return true;
        }

        /// <summary>
        /// Every page a span covers, per edition, in reading order within each edition. (#561)
        ///
        /// <para><b>Why a span needs its own method.</b> <see cref="RefsAt"/> answers for a POINT, which is the
        /// right shape for a search hit but not for a window: a window that crosses a page break sits on two
        /// printed pages, and reporting only the one in effect at its start makes the citation disagree with
        /// the citation <c>/v1/occurrences</c> gives for a hit inside the same window. Two endpoints, one
        /// piece of text, two different pages, and nothing in either response saying so.</para>
        ///
        /// <para><b>What a caller may rely on.</b> Within an edition, the pages are in reading order, and
        /// where that edition has a page break at or before <paramref name="start"/> its first entry is the
        /// page in effect there — the same answer <see cref="RefsAt"/> gives. Any break opening inside the
        /// span follows it.</para>
        ///
        /// <para><b>What a caller may NOT rely on: that <c>[0]</c> is the page the passage starts on.</b> An
        /// edition with no break at or before <paramref name="start"/> — because the window opens before that
        /// edition's first page break, which happens at the head of a book — contributes only the breaks
        /// falling inside the span, and edition order then decides which of them lands first. So in
        /// <c>aaaa&lt;pb ed="M" n="1.1"/&gt;bbbb&lt;pb ed="V" n="2.7"/&gt;cccc</c>, a window from <c>bbbb</c>
        /// reports <c>[Vri 2.7, Myanmar 1.1]</c> where <see cref="RefsAt"/> reported <c>[Myanmar 1.1]</c>:
        /// the entry that moved to the front names a page the window's OPENING text is not on. Read the whole
        /// list, or filter to the edition you mean. (fable review)</para>
        /// </summary>
        /// <param name="start">Inclusive.</param>
        /// <param name="end">Exclusive. A span of zero or negative length reports the start page only.</param>
        public IReadOnlyList<SnippetPageRef> PagesAcross(int start, int end)
        {
            var pages = new List<SnippetPageRef>();

            foreach (var (edition, list) in _pages)
            {
                // The page in effect at the start, exactly as RefsAt would report it.
                var idx = UpperBound(list.Count, i => list[i].Pos <= start) - 1;
                if (idx >= 0) pages.Add(new SnippetPageRef(edition, list[idx].Volume, list[idx].Number));

                // Then every break that opens inside the span. The scan starts at idx (0 when there was no
                // preceding break) and the `continue` below drops anything at or before `start`, so the page
                // added above is never added twice. A break exactly AT `end` belongs to the NEXT window,
                // since `end` is exclusive — otherwise consecutive windows both claim it.
                for (int i = System.Math.Max(idx, 0); i < list.Count; i++)
                {
                    if (list[i].Pos <= start) continue;
                    if (list[i].Pos >= end) break;
                    pages.Add(new SnippetPageRef(edition, list[i].Volume, list[i].Number));
                }
            }

            // Grouped by edition, ascending, and each edition's pages in the order they appear. A stable sort
            // keeps that within-edition order rather than re-sorting by page number, which would misreport a
            // book whose numbering restarts (#546's twelve).
            pages = pages.OrderBy(p => p.Edition).ToList();
            return pages;
        }

        /// <summary>
        /// Look up a page break by its parsed coordinates and return the VERBATIM <c>@n</c> that the document
        /// actually carries (e.g. "1.0023"). Callers must navigate with this spelling rather than one they
        /// composed: the HTML anchor is <c>ed + @n</c> matched exactly, so "V1.23" and "V1.0023" address the
        /// same page but only one of them resolves. (#187)
        /// </summary>
        public bool TryGetPageAnchor(PageEdition edition, int volume, int number, out string rawN) =>
            TryGetPageAnchor(edition, volume, number, null, out rawN);

        /// <summary>
        /// As above, in the text whose book div is <paramref name="division"/>; null matches a break anywhere. A
        /// book that holds several texts may number each from page 1, so the same page can be in more than one
        /// (#1215).
        /// </summary>
        public bool TryGetPageAnchor(PageEdition edition, int volume, int number, string? division, out string rawN)
        {
            if (_pages.TryGetValue(edition, out var list))
                foreach (var p in list)
                    if (p.Volume == volume && p.Number == number && (division is null || p.Div == division))
                    { rawN = p.Raw; return true; }
            rawN = string.Empty;
            return false;
        }

        /// <summary>The book divs, in document order, of the texts that hold this page: more than one where the
        /// texts of a book each number their pages from 1. A break outside any book div is not counted. (#1215)</summary>
        public IReadOnlyList<string> DivisionsWithPage(PageEdition edition, int volume, int number) =>
            _pages.TryGetValue(edition, out var list)
                ? list.Where(p => p.Volume == volume && p.Number == number && p.Div is not null)
                    .Select(p => p.Div!).Distinct().ToList()
                : new List<string>();

        /// <summary>
        /// Whether the book carries any numbered paragraph (<c>&lt;p n=…&gt;</c>) at all. 15 of the 220 corpus
        /// books carry none [observed, 2026-12-06; e0815n, added 2026-12-18, has them]; for them a paragraph number is not a position that is
        /// still to come, it is one that does not exist. (#1193)
        /// </summary>
        public bool HasParagraphs => _paras.Count > 0;

        /// <summary>
        /// The character position of a page break, or -1. <paramref name="volume"/> null matches the page
        /// number in any volume, but only where exactly one break carries it: a number that repeats across
        /// volumes is ambiguous, and the first match would be a confident wrong answer. Where a volume is given
        /// and the same (volume, page) still occurs twice — a book whose numbering restarts (#546) — the first
        /// is returned. (#1193)
        /// </summary>
        public int PositionOfPage(PageEdition edition, int number, int? volume = null)
        {
            if (!_pages.TryGetValue(edition, out var list)) return -1;

            int found = -1;
            foreach (var p in list)
            {
                if (p.Number != number) continue;
                if (volume is int v)
                {
                    if (p.Volume == v) return p.Pos;
                    continue;
                }
                if (found >= 0) return -1;   // the number repeats across volumes: ambiguous
                found = p.Pos;
            }
            return found;
        }

        /// <summary>The (volume, page) of every page break in one edition, in document order. Empty when the book
        /// has none in that edition.</summary>
        public IReadOnlyList<(int Volume, int Number)> Pages(PageEdition edition) =>
            _pages.TryGetValue(edition, out var list)
                ? list.Select(p => (p.Volume, p.Number)).ToList()
                : new List<(int, int)>();

        /// <summary>As <see cref="Pages"/>, with the id of the book div each break is in, or null outside one: the
        /// text it belongs to, in a book whose texts each number their pages from 1 (#1205).</summary>
        public IReadOnlyList<(int Volume, int Number, string? Div)> PagesWithDivisions(PageEdition edition) =>
            _pages.TryGetValue(edition, out var list)
                ? list.Select(p => (p.Volume, p.Number, p.Div)).ToList()
                : new List<(int, int, string?)>();

        /// <summary>
        /// The page editions this book carries, in a stable order. Not every text was printed in every edition —
        /// the VRI set is 140 volumes and many texts were never published outside Myanmar — so this reports what
        /// is actually present rather than what a caller hoped for. (#187)
        /// </summary>
        public IReadOnlyList<PageEdition> Editions()
        {
            var eds = new List<PageEdition>(_pages.Keys);
            eds.Sort();
            return eds;
        }

        /// <summary>The distinct ids of the outermost book divs this book's paragraphs sit in, in first-appearance
        /// order: a Multi volume's sub-books, or the works of a file that holds several. Empty for a book with no book
        /// divs.</summary>
        public IReadOnlyList<string> DistinctBookCodes()
        {
            var codes = new List<string>();
            foreach (var p in _paras)
                if (p.BookCode is { } code && !codes.Contains(code)) codes.Add(code);
            return codes;
        }

        /// <summary>The ids of the outermost book divs, in document order: unlike <see cref="DistinctBookCodes"/>,
        /// also those that hold no numbered paragraph (the Kaṅkhāvitaraṇī-aṭṭhakathā, vin04t_3). Which work a reader is
        /// in, and what the Links menu offers there, follow from these. (#174)</summary>
        public IReadOnlyList<string> BookDivs() => _bookDivs;

        /// <summary>
        /// The inclusive paragraph span a <c>&lt;p&gt;</c>'s <c>@n</c> denotes. (#446)
        ///
        /// <para><b>Why this is not <c>int.TryParse</c>.</b> 3,618 paragraphs across 87 of the 217 corpus
        /// files carry a non-integer <c>@n</c>. They used to fail the parse and be dropped from the index
        /// silently, which did not produce a missing citation — it produced a WRONG one, because the lookup
        /// then answered with the last paragraph it had indexed, the one before the block.</para>
        ///
        /// <para><b>One rule covers every form found in the corpus.</b> Split on the hyphen, expand each part
        /// against the one before it, then take first-to-last as the span:</para>
        ///
        /// <list type="table">
        /// <item><term><c>21</c></term><description>21..21 — the ordinary case, 97% of paragraphs</description></item>
        /// <item><term><c>16-26</c></term><description>16..26 — a full range (2,094 of them)</description></item>
        /// <item><term><c>196-7</c></term><description>196..197 — the tail is ABBREVIATED, sharing the leading
        /// digits of its predecessor, so this is not 196..7 (1,518 of them)</description></item>
        /// <item><term><c>266-7-8</c></term><description>266..268 — the same abbreviation applied twice; the
        /// next numbered paragraph in vin11t is 269, which is what confirms the reading</description></item>
        /// <item><term><c>292-3-6</c></term><description>292..296 — likewise, followed by 297 in s0105t</description></item>
        /// </list>
        ///
        /// <para><b>The corpus also holds two genuine typos</b> — <c>179-</c> in e0812n and a bare <c>-</c> in
        /// e1207n. The trailing-hyphen form keeps its leading number, since 179 is a real paragraph and
        /// discarding it would reintroduce exactly the bug this fixes. A value with no digits at all has
        /// nothing to report and is skipped, as before.</para>
        /// </summary>
        internal static bool TryParseParagraphSpan(string? n, out int first, out int last)
        {
            first = last = 0;
            if (string.IsNullOrWhiteSpace(n)) return false;

            string? previous = null;
            bool any = false;

            foreach (var raw in n.Split('-'))
            {
                var part = raw.Trim();
                if (part.Length == 0) continue;              // "179-" and the bare "-"

                // Non-numeric anywhere means this is not a paragraph number we understand. Stop rather than
                // guess: a half-read value is indistinguishable from a correct one downstream.
                bool digits = true;
                foreach (var c in part) if (c < '0' || c > '9') { digits = false; break; }
                if (!digits) break;

                var expanded = Expand(previous, part);
                if (!int.TryParse(expanded, out var value)) break;

                if (!any) { first = value; any = true; }
                last = value;                                // the span runs from the FIRST written number
                previous = expanded;                         // to the LAST, not min to max
            }

            // A span that runs BACKWARDS is a typo, not a range. abh05t.nrf.xml has n="706-608" sitting
            // between 703-705 and 709-710, so the intent is plainly 706-708 and the 6 is a slip. Swapping
            // the ends would manufacture a 99-paragraph block out of a digit error, and that block would
            // then shadow every real paragraph from 608 to 705. Keeping only the opening number cites the
            // paragraph correctly and claims nothing about an extent we cannot know. (#446)
            if (any && last < first) last = first;
            return any;
        }

        /// <summary>
        /// Expand an abbreviated continuation against the part before it: <c>292</c> then <c>3</c> is 293,
        /// not 3. A part at least as long as its predecessor is already complete and stands as written, which
        /// is what keeps <c>16-26</c> a range from 16 to 26 rather than 16 to 16.
        /// </summary>
        private static string Expand(string? previous, string part) =>
            previous is null || part.Length >= previous.Length
                ? part
                : previous.Substring(0, previous.Length - part.Length) + part;

        // Largest index+1 whose predicate holds over an ascending-sorted list (i.e. count of leading trues).
        private static int UpperBound(int count, System.Func<int, bool> leadingTrue)
        {
            int lo = 0, hi = count;
            while (lo < hi) { int mid = (lo + hi) / 2; if (leadingTrue(mid)) lo = mid + 1; else hi = mid; }
            return lo;
        }

        /// <summary>
        /// The ids of the divs enclosing the div <paramref name="divId"/>, itself last, outermost first; empty when no
        /// div has that id. Exact match: an id is the document's own spelling. (#447)
        /// </summary>
        public IReadOnlyList<string> EnclosingDivs(string divId) =>
            _divChains.TryGetValue(divId, out var chain) ? chain : Array.Empty<string>();

        /// <summary>Every <c>&lt;p rend="chapter"&gt;</c> heading, in document order. (#174)</summary>
        public IReadOnlyList<ChapterHeading> ChapterHeadings() => _chapters;

        /// <summary>
        /// The character position of the page break (<paramref name="volume"/>, <paramref name="number"/>) in the
        /// text whose book div is <paramref name="division"/> (null: anywhere), the first where it repeats; -1 where
        /// there is none. (#174)
        /// </summary>
        public int PositionOfPageIn(PageEdition edition, int volume, int number, string? division)
        {
            if (_pages.TryGetValue(edition, out var list))
                foreach (var p in list)
                    if (p.Volume == volume && p.Number == number && (division is null || p.Div == division))
                        return p.Pos;
            return -1;
        }

        /// <summary>The ids of the divs directly inside the div <paramref name="divId"/>, in document order. (#174)</summary>
        public IReadOnlyList<string> ChildDivs(string divId)
        {
            var children = new List<string>();
            foreach (var id in _divOrder)
            {
                var chain = _divChains[id];
                if (chain.Length >= 2 && chain[^2] == divId) children.Add(id);
            }
            return children;
        }

        /// <summary>The div's own heading as written (Devanagari), or null where it has none. (#447)</summary>
        public string? HeadingOf(string divId) => _headings.TryGetValue(divId, out var h) ? h : null;

        private static readonly Regex NoteRx = new(@"<note\b[^>]*>.*?</note>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex SpaceRx = new(@"\s+", RegexOptions.Compiled);

        // A heading's text: notes dropped, as the chapter list drops them, then the remaining tags, then the spacing.
        private static string HeadingText(string inner) =>
            SpaceRx.Replace(TagRx.Replace(NoteRx.Replace(inner, ""), ""), " ").Trim();

        private static string[] DivIds(List<(bool IsBook, string? Id, int Start)> stack)
        {
            var ids = new List<string>(stack.Count);
            foreach (var d in stack) if (d.Id != null) ids.Add(d.Id);
            return ids.ToArray();
        }

        private static string? CurrentBook(List<(bool IsBook, string? Id, int Start)> stack)
        {
            foreach (var d in stack) if (d.IsBook && d.Id != null) return d.Id;  // outermost book div
            return null;
        }

        // The innermost book div with an id: the text a page break is in, as tipitaka.xsl names it on the page
        // anchor (ancestor::div[@type='book'][1]), so the reader and the local API name the same text. (#1205)
        private static string? NearestBook(List<(bool IsBook, string? Id, int Start)> stack)
        {
            for (int i = stack.Count - 1; i >= 0; i--)
                if (stack[i].IsBook && stack[i].Id != null) return stack[i].Id;
            return null;
        }

        private static (bool Closing, string Name, Dictionary<string, string> Attrs) Parse(string tag)
        {
            int i = 1;
            bool closing = i < tag.Length && tag[i] == '/';
            if (closing) i++;
            int start = i;
            while (i < tag.Length && (char.IsLetterOrDigit(tag[i]) || tag[i] == ':')) i++;
            string name = tag.Substring(start, i - start);
            var attrs = new Dictionary<string, string>();
            if (!closing)
                foreach (Match a in AttrRx.Matches(tag)) attrs[a.Groups[1].Value] = a.Groups[2].Value;
            return (closing, name, attrs);
        }

        private static PageEdition? Edition(string ed) => ed switch
        {
            "V" => PageEdition.Vri,
            "M" => PageEdition.Myanmar,
            "P" => PageEdition.Pts,
            "T" => PageEdition.Thai,
            "O" => PageEdition.Other,
            _ => null
        };

        private static bool SplitVolPage(string n, out int volume, out int number)
        {
            volume = 0; number = 0;
            int dot = n.IndexOf('.');
            if (dot >= 0)
                return int.TryParse(n.Substring(0, dot), out volume) && int.TryParse(n.Substring(dot + 1), out number);
            return int.TryParse(n, out number);
        }
    }

    /// <summary>A <c>&lt;p rend="chapter"&gt;</c>: where it starts, its text, and the book div it is in (null outside
    /// one). (#174)</summary>
    public sealed record ChapterHeading(int Position, string Text, string? Book);

    /// <summary>
    /// One paragraph a number could mean. <see cref="SectionId"/> is its innermost enclosing div's id (null when
    /// no div with an id encloses it), so <c>para{n}_{SectionId}</c> is the anchor that addresses exactly this
    /// paragraph. <see cref="BookCode"/> is the outermost book div's id, as before. (#447)
    /// </summary>
    public sealed record ParagraphMatch(int Position, string? BookCode, string? SectionId)
    {
        /// <summary>The paragraph's @n as written ("5", or "16-26" for a ranged one): what its anchors are built from.</summary>
        public string RawNumber { get; init; } = "";

        /// <summary>The ids of every div enclosing it, outermost first; the last is <see cref="SectionId"/>.</summary>
        public IReadOnlyList<string> DivIds { get; init; } = Array.Empty<string>();

        /// <summary>True when the paragraph is numbered exactly so; false when the number is inside its range.</summary>
        public bool Exact { get; init; } = true;

        /// <summary>The first and last numbers it holds ("16-26": 16 and 26); set by <see cref="BookMarkers.ParagraphsBetween"/>
        /// only.</summary>
        public int First { get; init; }
        public int Last { get; init; }

        /// <summary>The anchor that addresses exactly this paragraph: <c>para{n}_{section}</c>, or <c>para{n}</c>
        /// outside every div with an id. (#447)</summary>
        public string Anchor => SectionId is null ? $"para{RawNumber}" : $"para{RawNumber}_{SectionId}";
    }
}
