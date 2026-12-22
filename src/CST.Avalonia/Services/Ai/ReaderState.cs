using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using CST.Avalonia.Services;
using CST.Avalonia.Services.Tools;
using CST.Avalonia.ViewModels;
using CST.Conversion;
using CST.Navigation;
using CST.Search;
using Microsoft.Extensions.Logging;

namespace CST.Avalonia.Services.Ai;

/// <summary>Why the reader could not say — unambiguously — what the user is looking at.</summary>
public enum ReaderStateProblem
{
    /// <summary>No book is open in any tab of any window.</summary>
    NoBookOpen,

    /// <summary>
    /// Books are open, but none is the front tab of a book window — its source PDF or the Welcome tab is in front,
    /// or the book sits in a second split. (#1137)
    ///
    /// <para>Separate from <see cref="NoBookOpen"/> because the Assistant answers a question with no book open
    /// without a passage, and doing that here would tell the model, and the reader, that no book is open while one
    /// is.</para>
    /// </summary>
    NoBookInFront,

    /// <summary>
    /// A book is open but its position is not known YET: the book's XML has not been read, or the view's anchor
    /// cache has not been built, so the page readout (or, in a book with no page breaks, the paragraph or verse
    /// readout) still reads <c>"*"</c>. Transient: it clears once the cache is built.
    ///
    /// <para><b>Only for a position that is still to come.</b> A book with no paragraph numbers used to land here
    /// on every request, and since its paragraph readout never changes, the refusal never cleared (#1193). Any
    /// readout that is not a positive paragraph number now reports the page instead
    /// (<see cref="ReaderState.Page"/>), and a book with neither paragraph numbers nor page breaks reports the
    /// verse the app numbers it by (<see cref="ReaderState.Verse"/>).</para>
    /// </summary>
    PositionUnknown,

    /// <summary>
    /// The book has nothing a position can be given by: no paragraph numbers, no page breaks, and no verse or
    /// prose paragraph the app could number. Not transient, so not <see cref="PositionUnknown"/>, which promises
    /// that trying again will work; a book like this would otherwise be refused as "still settling" for good,
    /// which is how #1193 began. [observed, 2026-12-06] No installed book is like this: e0608n and e0701n, the
    /// two with neither paragraph numbers nor page breaks, are numbered by verse
    /// (<c>CST.Search.GeneratedVerses</c>), and a corpus test checks every book.
    /// </summary>
    NoPositionMarkers,

    /// <summary>
    /// The book is a Multi volume, where a paragraph number needs its sub-book to be unambiguous, and the reader
    /// cannot say which section the paragraph is in: no div with an id encloses it. See
    /// <see cref="ReaderStateService"/> for why this refuses rather than guesses.
    /// </summary>
    AmbiguousInMultiBook,

    /// <summary>More than one book window could be the one in use, and none can be shown to be.</summary>
    AmbiguousBookWindow,
}

/// <summary>What the user is looking at: the book, where in it, and what (if anything) they have selected.</summary>
/// <param name="BookId">The open book's file name — what the bundler and the passage tool key on.</param>
/// <param name="Paragraph">The paragraph the viewport is on. Null where the reader reports no positive
/// paragraph number, and <paramref name="Page"/> or <paramref name="Verse"/> is the position instead. Exactly
/// one of the three is set; read <see cref="Position"/> rather than any of them. (#1193)</param>
/// <param name="SelectionText">The user's selection, already through <c>SelectionPipeline.Normalize</c> —
/// Latin, composed, whitespace-collapsed. Null means <i>nothing was selected</i>.</param>
/// <param name="SelectionUnavailable">The selection could not be read at all — the WebView was not ready, the
/// read timed out, or the book was reloaded while it ran. <b>Not the same as a null
/// <paramref name="SelectionText"/></b>: conflating them is what makes a dropped selection look to the user
/// like "the AI ignored my selection". (#581)</param>
/// <param name="SelectionParagraph">
/// The paragraph the SELECTION sits in, resolved from its own position in the document — not from
/// <paramref name="Paragraph"/>, which is derived from scroll.
///
/// <para>The distinction is the whole of #649. The passage window used to be built around the scroll
/// position, so a selection near the bottom of the viewport landed outside the window meant to explain it,
/// and the app reported that as a caveat instead of as the defect it was. Null when there is no selection,
/// or when the anchor cache could not place it — the caller then falls back to
/// <paramref name="Paragraph"/>.</para>
/// </param>
/// <param name="ReadingPosition">
/// Where the reader was standing, as #434's two-anchor token — the position an Assistant turn stores so it can
/// later be taken back to it. (#849)
///
/// <para><b>[fsnow]</b>: <i>"The Assistant's memory should carry the same scroll context saved elsewhere: two
/// anchors and a fraction between them."</i> So this is the app's own persisted representation, not a second
/// one — and it is not redundant with the citation a turn also stores: the citation is where the answer
/// points, this is where the reader was.</para>
///
/// <para><b>[observed] Read from the book view model's rolling capture, not from the WebView.</b>
/// <c>BookDisplayViewModel.LastPositionToken</c> is refreshed from the view's ~200 ms status tick and is
/// already what <c>CstDockFactory</c> persists per book window at shutdown. Reading it is a field access on
/// the UI thread; asking the WebView for a fresh token is a JS round trip that shares a lock with the status
/// pipeline and can time out. <b>The fidelity trade is up to one tick of staleness</b> — the reader could have
/// scrolled in the last fifth of a second — which is smaller than the trade a live round trip makes by
/// occasionally returning nothing at all.</para>
///
/// <para>Null before the anchor cache has built - or, for a restored book, its restored anchor until then -
/// which is the same case the store already documents as "not captured": a turn is worth keeping without
/// one.</para>
///
/// <para>Independent of whether the position is a paragraph or a page: the token is built from whatever anchors
/// the page carries, and page breaks are anchors. (#1193)</para>
/// </param>
/// <param name="Page">
/// The page the viewport is on, in the book's own page edition (Myanmar where it has one), with the text it is in
/// (<see cref="NavigationReference.Page.Division"/>), where the reader reports no positive paragraph number or the
/// page break is the nearer anchor to the top of the view (<see cref="TopOfView"/>). Null
/// whenever <paramref name="Paragraph"/> is set. (#1193, #1194, #1229)
///
/// <para>[observed, 2026-12-06] 15 of the 218 corpus books have no <c>&lt;p n=…&gt;</c>; 13 of them carry page
/// breaks (ten Myanmar, three ed="O"). The page is cited as printed, rather than numbering the paragraphs by
/// position, because a synthesized number would be cited and appear nowhere in the text.</para>
/// </param>
/// <param name="Verse">
/// In a book with neither paragraph numbers nor page breaks, the verse the viewport is on, as the app numbers
/// it (<c>CST.Search.GeneratedVerses</c>). Null whenever <paramref name="Paragraph"/> or
/// <paramref name="Page"/> is set. (#1193)
///
/// <para>[fsnow, 2026-12-06]: <i>"verse numbers generated in the app"</i>. [observed] Two corpus books have
/// neither marker, e0608n and e0701n. e0608n's numbers are the ones it prints; e0701n's are counted, and its
/// citations say so.</para>
/// </param>
/// <param name="SelectionVerse">In a book the app numbers by verse, the verse the SELECTION starts in, from its
/// own position in the document, as <paramref name="SelectionParagraph"/> is for a paragraph book. Null when
/// there is no selection, in every other book, and when the read could not place it. (#1193)</param>
/// <param name="Section">
/// The section <paramref name="Paragraph"/> is in: its deepest enclosing div's id ("kn1_2", "an5_3"), or null
/// when no div with an id encloses it. A printed paragraph number repeats within a book wherever the print
/// restarts its numbering per section, so the number is only a reference together with this. (#447 step 2)
/// </param>
/// <param name="SelectionSection">The section <paramref name="SelectionParagraph"/> is in, read from the
/// selection's own anchor; null when there is no selection paragraph or no enclosing div with an id.</param>
/// <param name="SelectionPage">The page the SELECTION starts on, with its text, where that page break is nearer the
/// selection than its paragraph anchor or there is no paragraph anchor: the selection's counterpart of
/// <paramref name="Page"/>. Null whenever <paramref name="SelectionParagraph"/> is set. (#1194)</param>
public sealed record ReaderState(
    string BookId,
    int? Paragraph,
    string? SelectionText,
    bool SelectionUnavailable = false,
    int? SelectionParagraph = null,
    Models.ReadingPositionToken? ReadingPosition = null,
    NavigationReference.Page? Page = null,
    NavigationReference.Verse? Verse = null,
    NavigationReference.Verse? SelectionVerse = null,
    string? Section = null,
    string? SelectionSection = null,
    NavigationReference.Page? SelectionPage = null)
{
    /// <summary>Where the viewport is, as a reference the passage tool resolves: the paragraph, or the page where
    /// that is the nearer anchor or there is no positive paragraph number, or the verse in a book with neither.
    /// (#1193, #1194)</summary>
    public NavigationReference Position =>
        Paragraph is int paragraph
            ? new NavigationReference.Paragraph(paragraph, Section)
            : (NavigationReference?)Page ?? Verse
              ?? throw new InvalidOperationException("A reader state carries a paragraph, a page or a verse.");

    /// <summary>
    /// The reference a passage should be built from: the SELECTION's paragraph when there is one, otherwise
    /// <see cref="Position"/>. Building the window around the viewport is what let a selection near the bottom
    /// of the screen fall outside the window meant to explain it. (#649)
    ///
    /// <para>A book placed by its page has no selection paragraph either, so it always gets its page; the
    /// passage tool then builds the window around the selection, searching from where the page window opens (the
    /// start of the paragraph the page break falls in, <c>TeiPassageReader.PageWindowStart</c>), not from the
    /// break. (#1193)</para>
    ///
    /// <para>In a book the app numbers by verse, the SELECTION's verse, for the same reason and more: e0608n's
    /// verses nearly all end with the same half-line, so a search from the verse at the top of the screen found
    /// the first copy of a refrain rather than the one selected. (#1193)</para>
    ///
    /// <para>A paragraph travels with its own section: the selection's number with the selection's section, the
    /// scroll's with the scroll's, never mixed. The scroll's section names where the viewport is, and pairing it
    /// with the selection's number could point at a paragraph in neither place. (#447 step 2)</para>
    /// </summary>
    public NavigationReference PassageReference =>
        SelectionParagraph is int selected ? new NavigationReference.Paragraph(selected, SelectionSection)
        : (NavigationReference?)SelectionPage ?? SelectionVerse ?? Position;

    /// <summary>The position for a log line: "paragraph 12", "Myanmar page 0.3" or "verse 2.14".</summary>
    internal string DescribePosition() =>
        Paragraph is int p ? (Section is { } s ? $"paragraph {p} ({s})" : $"paragraph {p}")
        : Page is { } pg ? $"{pg.Edition} page {pg.Volume}.{pg.Number}" + (pg.Division is { } d ? $" ({d})" : "")
        : Verse is { } v ? (v.ChapterNumber > 0 ? $"verse {v.ChapterNumber}.{v.Number}" : $"verse {v.Number}")
        : "(none)";
}

/// <summary>
/// Whether the caller can say which book window the reader means. (#938)
///
/// <para><b>The two consumers differ, and only one of them is blind.</b> The Assistant panel is driven by a
/// person clicking in this app, so the app knows which book they were last in. An HTTP or MCP caller is an
/// outside agent with no such history — for it, several open book windows genuinely are ambiguous.</para>
///
/// <para>Applying the blind caller's rule to the sighted one is #938: with a book floated beside a docked
/// one, the Assistant refused every question, having never asked the question it could have answered.</para>
/// </summary>
public enum ReaderFocusSignal
{
    /// <summary>
    /// The caller is the reader, in this app. Resolve to <b>the last book they were in</b> — [fsnow]'s rule.
    ///
    /// <para>The last <i>book</i>, not the last window: reaching the Assistant means clicking into the main
    /// window, so "last window focused" would answer with the main window's book while the reader meant the
    /// floated one they had just selected in.</para>
    /// </summary>
    LastFocusedBook,

    /// <summary>
    /// The caller is outside the app and carries no focus history. More than one active book window is an
    /// honest <see cref="ReaderStateProblem.AmbiguousBookWindow"/>.
    /// </summary>
    None,
}

/// <summary>Success or a named refusal. Never a partial answer.</summary>
public readonly record struct ReaderStateResult(ReaderState? State, ReaderStateProblem? Problem)
{
    public static ReaderStateResult Ok(ReaderState state) => new(state, null);
    public static ReaderStateResult Fail(ReaderStateProblem problem) => new(null, problem);
}

/// <summary>Reads what the reader is currently showing. See <see cref="ReaderStateService"/>.</summary>
public interface IReaderStateService
{
    /// <summary>
    /// Safe to call from any thread — marshals to the UI thread itself, as the presentation service does.
    /// Returns a failure RESULT rather than throwing for every expected condition.
    ///
    /// <para><b>Requires a running Avalonia dispatcher</b>, which the app always has (the local API only runs
    /// while the app does). In a headless process nothing pumps it and the call would simply not complete, so
    /// tests should substitute this interface rather than exercise the live implementation.</para>
    /// </summary>
    /// <param name="focus">
    /// What the caller knows about which window the reader means (#938). Defaulted to
    /// <see cref="ReaderFocusSignal.None"/> so a caller has to SAY it can resolve — the failure being fixed
    /// was an interactive caller silently inheriting an external agent's blindness, and a default that
    /// resolves would hide the same mistake in the other direction.
    /// </param>
    Task<ReaderStateResult> GetCurrentAsync(
        ReaderFocusSignal focus = ReaderFocusSignal.None, CancellationToken ct = default);
}

/// <summary>
/// Reads what the reader is currently showing.
///
/// <para>The read-side counterpart to <see cref="Presentation.IPresentationService"/>, which can drive the
/// reader but cannot report on it. Surface B needs the opposite direction: the app must be able to say what the
/// user is looking at before it can ask a model about it. (#593)</para>
///
/// <para><b>Every uncertainty is a refusal, never a guess.</b> The charter is that a preview must never describe
/// a passage the user is not looking at, so anything this cannot establish unambiguously becomes a named
/// problem. Three are load-bearing:</para>
/// <list type="bullet">
/// <item><b>Unknown position.</b> <c>AiContextRequest.Reference</c> is nullable and a null reference reads from
/// the BOOK START, so falling through would answer confidently about the wrong passage, with an app-rendered
/// citation vouching for it. "Unknown" means not known yet; a missing or non-positive paragraph number is not that, and
/// reports its page instead — see <see cref="ResolvePosition"/>. (#1193)</item>
/// <item><b>Multi volumes without a section.</b> Paragraph numbering restarts per sub-book, so a bare number is
/// ambiguous — and <c>BookMarkers.PositionOfParagraph(n, null)</c> returns the FIRST match across all of them
/// rather than reporting the ambiguity. The reader reports the section a paragraph is in, which lies inside its
/// sub-book (#447 step 2, #596), so this refuses only when there is no section to report. A plausible wrong
/// answer is not an option.</item>
/// <item><b>Which window.</b> A floated book can be the one being read, so the main dock alone is not the
/// answer.</item>
/// </list>
/// </summary>
public sealed class ReaderStateService : IReaderStateService
{
    private readonly ILogger<ReaderStateService> _logger;

    public ReaderStateService(ILogger<ReaderStateService> logger) => _logger = logger;

    public async Task<ReaderStateResult> GetCurrentAsync(
        ReaderFocusSignal focus = ReaderFocusSignal.None, CancellationToken ct = default)
    {
        // ONE resolution of the active document. An earlier version read the book and then re-resolved it to
        // fetch the selection, which let a tab switch during the selection round-trip (up to two seconds) attribute
        // one book's selection to another book's paragraph.
        var (result, document) = await Dispatcher.UIThread.InvokeAsync(() => ReadActiveBook(focus));
        if (result.State is null || document is null) return result;

        ct.ThrowIfCancellationRequested();

        var (selection, unavailable, selectionParagraph, selectionVerse, selectionSection, selectionPages) =
            await ReadSelectionAsync(document, ct);

        // The selection is placed as the scroll position is, by the nearer of its paragraph anchor and its page
        // anchor: the one later in the document before it. (#1194)
        (selectionParagraph, var selectionPage) =
            PlaceSelection(selection, document.Editions, selectionPages, selectionParagraph);

        // Logged at Information because the difference between these two numbers is the whole of #649: the
        // scroll paragraph is where the viewport is, the selection paragraph is where the reader pointed, and
        // a context built from the first is the defect. If they differ and the window still follows the
        // scroll, the anchor is not arriving.
        _logger.LogInformation(
            "Reader state: scroll position {ScrollPosition}, selection paragraph {SelectionPara} ({SelectionSection}), " +
            "selection page {SelectionPage}, selection verse {SelectionVerse}, selection {Length} char(s), " +
            "unavailable {Unavailable}",
            result.State.DescribePosition(), selectionParagraph?.ToString() ?? "(none)", selectionSection ?? "-",
            selectionPage is { } spg ? $"{spg.Edition} {spg.Volume}.{spg.Number}{(spg.Division is { } sd ? " (" + sd + ")" : "")}" : "(none)",
            selectionVerse is { } sv ? $"{sv.ChapterNumber}.{sv.Number}" : "(none)",
            selection?.Length ?? 0, unavailable);

        var state = result.State with
        {
            SelectionText = selection,
            SelectionUnavailable = unavailable,
            SelectionParagraph = selectionParagraph,
            SelectionSection = selectionParagraph is null ? null : selectionSection,
            SelectionPage = selectionPage,
            // Only for a selection: with nothing selected the window follows the scroll position.
            SelectionVerse = string.IsNullOrEmpty(selection) ? null : selectionVerse,
        };

        // The scroll position had a section, but the paragraph a turn actually uses may be the selection's, and
        // that may not. In a Multi volume a bare number is the first match across every sub-book, so the same
        // refusal applies to it as to the scroll position. (#447 step 2)
        if (document.Book.BookType == BookType.Multi
            && state.PassageReference is NavigationReference.Paragraph { BookCode: null })
        {
            _logger.LogDebug("Reader state: {Book} is a Multi volume and the selection's paragraph has no section",
                document.Book.FileName);
            return ReaderStateResult.Fail(ReaderStateProblem.AmbiguousInMultiBook);
        }

        return ReaderStateResult.Ok(state);
    }

    /// <summary>
    /// The last book the reader was in, from the app's own interaction history. (#938)
    ///
    /// <para><b>The last BOOK, not the last window.</b> Reaching the Assistant means clicking into the main
    /// window, so a window-level answer would name the main window's book while the reader meant the floated
    /// one they had just selected in. Walking a history of dockables and keeping only the books skips the
    /// panel they clicked to ask the question.</para>
    ///
    /// <para><b>Selecting text is what puts a book at the head of this list.</b> Selecting requires clicking
    /// into the book's WebView, which raises the CEF focus callback that feeds the tracker
    /// (<c>BookDisplayView.OnBrowserGotFocus</c>) — the feed that exists because Avalonia focus goes blind
    /// inside CEF (#621). So the book whose selection the reader means is already at the front, which is why
    /// this resolves the reported case without consulting selections at all. Selections carry no timestamp
    /// and cannot be compared; the act of making one can be.</para>
    ///
    /// <para><b>Only among the candidates.</b> The history is app-wide and outlives tabs, so an entry may be
    /// a book that is no longer any window's active document. Intersecting with the live set keeps this from
    /// resurrecting one.</para>
    /// </summary>
    private static BookDisplayViewModel? LastFocusedBook(IReadOnlyList<BookDisplayViewModel> candidates)
    {
        var recent = App.TryGetService<ActiveDocumentTracker>()?.Recent;
        if (recent is null) return null;

        foreach (var dockable in recent)
        {
            if (dockable is BookDisplayViewModel book && candidates.Contains(book))
                return book;
        }

        return null;
    }

    private (ReaderStateResult Result, BookDisplayViewModel? Document) ReadActiveBook(
        ReaderFocusSignal focus)
    {
        // The dock factory is not in DI — it belongs to the main window's layout, the same lookup the
        // presentation service and the search panel use.
        if ((App.MainWindow?.DataContext as LayoutViewModel)?.Factory is not CstDockFactory factory)
        {
            _logger.LogDebug("Reader state requested but no reader layout is available");
            return (ReaderStateResult.Fail(ReaderStateProblem.NoBookOpen), null);
        }

        var candidates = factory.ActiveBookDocuments.ToList();
        if (candidates.Count == 0)
        {
            return (ReaderStateResult.Fail(
                factory.AnyBookOpen ? ReaderStateProblem.NoBookInFront : ReaderStateProblem.NoBookOpen), null);
        }

        // Several active book windows - a docked book and a floated one. Whether that is ambiguous depends
        // entirely on who is asking (#938).
        //
        // Resolved here rather than returned early on purpose: the chosen book still has to pass the Multi
        // volume and position checks below. Answering about a floated book with an unknown paragraph would
        // trade one wrong answer for another.
        BookDisplayViewModel document;
        if (candidates.Count == 1)
        {
            document = candidates[0];
        }
        else if (focus == ReaderFocusSignal.LastFocusedBook && LastFocusedBook(candidates) is { } chosen)
        {
            _logger.LogDebug(
                "Reader state: {Count} active book windows, resolved to the last one focused ({Book})",
                candidates.Count, chosen.Book.FileName);
            document = chosen;
        }
        else
        {
            // No history to go on, or a caller that never had any. Refuse rather than pick: an outside agent
            // has no click to remember, and the charter here is that a preview must never describe a passage
            // the user is not looking at.
            _logger.LogDebug("Reader state is ambiguous: {Count} active book windows", candidates.Count);
            return (ReaderStateResult.Fail(ReaderStateProblem.AmbiguousBookWindow), null);
        }

        // The nearer of the anchors at the top of the view (#1194); the readouts until the page has reported them, and in
        // a book placed by verse.
        var (paragraph, page, verse, problem, section) = Locate(
            document.TopOfView, document.CurrentParagraph, document.CurrentSection, document.Editions,
            document.PageFor, document.CurrentVerse, document.HasPositionMarkers, document.DivisionFor);
        if (problem is { } refused)
        {
            _logger.LogDebug(
                "Reader state: {Book} is open but its position cannot be given ({Problem}): paragraph '{Paragraph}', " +
                "verse '{Verse}', has paragraph numbers {HasParagraphs}, editions {Editions}",
                document.Book.FileName, refused, document.CurrentParagraph, document.CurrentVerse,
                document.HasParagraphNumbers?.ToString() ?? "(not read yet)",
                document.Editions is { } eds ? string.Join(",", eds) : "(not read yet)");
            return (ReaderStateResult.Fail(refused), null);
        }

        // Checked after the position, so a Multi volume still waiting for its readout is refused as transient, not
        // as this. A paragraph number with its section is a reference; a bare one is the first match across every
        // sub-book. A page has no such problem. (#447 step 2)
        if (document.Book.BookType == BookType.Multi && paragraph is not null && section is null)
        {
            _logger.LogDebug(
                "Reader state: {Book} is a Multi volume and the reader reports no section; a bare paragraph number is ambiguous",
                document.Book.FileName);
            return (ReaderStateResult.Fail(ReaderStateProblem.AmbiguousInMultiBook), null);
        }

        return (ReaderStateResult.Ok(new ReaderState(
                    document.Book.FileName,
                    paragraph,
                    SelectionText: null,
                    // The rolling #434 token the view pushes here every status tick — the same value the dock
                    // factory persists per book window. Taken on this thread rather than by a fresh WebView
                    // round trip: see the note on the parameter. (#849)
                    ReadingPosition: document.LastPositionToken,
                    Page: page,
                    Verse: verse,
                    Section: paragraph is null ? null : section)),
                document);
    }

    /// <summary>
    /// The edition a page-only position is given in: Myanmar where the book has it, as the source PDFs mostly
    /// count in it, otherwise the first the book carries. Null when it carries none. (#1193)
    /// </summary>
    internal static PageEdition? PageEditionFor(IReadOnlyList<PageEdition>? editions)
    {
        if (editions is not { Count: > 0 }) return null;
        return editions.Contains(PageEdition.Myanmar) ? PageEdition.Myanmar : editions[0];
    }

    /// <summary>
    /// Where the reader is: the nearer of the anchors at the top of the view (<see cref="TopOfView"/>, #1194), with
    /// the paragraph's own section; where the page has not reported them, or in a book placed by verse, the readouts
    /// (<see cref="ResolvePosition"/>) and the section readout.
    /// </summary>
    internal static (int? Paragraph, NavigationReference.Page? Page, NavigationReference.Verse? Verse,
        ReaderStateProblem? Problem, string? Section) Locate(
        TopOfView? top, string? currentParagraph, string? currentSection, IReadOnlyList<PageEdition>? editions,
        Func<PageEdition, string?> pageFor, string? currentVerse = null, bool? hasPositionMarkers = null,
        Func<PageEdition, string?>? divisionFor = null)
    {
        var nearest = hasPositionMarkers == false ? null : top?.Nearest(PageEditionFor(editions));
        if (nearest is NavigationReference.Paragraph near)
            return (near.Number, null, null, null, near.BookCode);
        if (nearest is NavigationReference.Page onPage)
            return (null, onPage, null, null, null);
        var (paragraph, page, verse, problem) = ResolvePosition(
            currentParagraph, editions, pageFor, currentVerse, hasPositionMarkers, divisionFor);
        return (paragraph, page, verse, problem, currentSection);
    }

    /// <summary>
    /// Where a selection is: by the nearer of its paragraph anchor and its page anchor in the book's page edition,
    /// the later of the two before it in the document (<see cref="WebViewSelectionReader.SelectionPage"/>), as the
    /// scroll position is placed. Returns the paragraph, or null and the page. Only for a selection. (#1194)
    /// </summary>
    internal static (int? Paragraph, NavigationReference.Page? Page) PlaceSelection(
        string? selection, IReadOnlyList<PageEdition>? editions,
        IReadOnlyDictionary<PageEdition, WebViewSelectionReader.SelectionPage>? pages, int? paragraph)
    {
        if (!string.IsNullOrEmpty(selection) && PageEditionFor(editions) is PageEdition edition
            && pages is not null && pages.TryGetValue(edition, out var onPage)
            && (paragraph is null || onPage.AfterParagraph))
            return (null, onPage.Page);
        return (paragraph, null);
    }

    /// <summary>
    /// Where the reader is, from what the book view model reports: a paragraph, a page, or a named refusal.
    /// Pure, so the rules are tested without a running reader. (#1193)
    ///
    /// <list type="bullet">
    /// <item>A positive paragraph number is the position, exactly as before #1193. (Since #1194 these readouts are
    /// the fallback: the reader is placed by <see cref="TopOfView"/> once the page has reported it.)</item>
    /// <item>Otherwise, in ANY book, the page in <see cref="PageEditionFor"/>'s edition. Waiting for a
    /// paragraph that never comes is what left the Assistant refusing for good: a book with no paragraph
    /// numbers reads <c>"*"</c> forever. Applied to every book rather than only those, because it cannot
    /// misplace one: a positive paragraph number always wins, and a paragraph book reaches this only on a
    /// readout that is not a number yet, where its window still carries and is cited by its paragraph.</item>
    /// <item>A page readout still <c>"*"</c> is <see cref="ReaderStateProblem.PositionUnknown"/>, the transient
    /// case: the anchor cache is not built yet.</item>
    /// <item>A book with no page editions: the verse readout where there is one, which only a book with
    /// neither paragraph numbers nor page breaks reports (<c>CST.Search.GeneratedVerses</c>). Otherwise
    /// <see cref="ReaderStateProblem.PositionUnknown"/>: its paragraph or verse has not arrived yet, or the XML
    /// has not been read.</item>
    /// <item>A book with nothing to place it by at all (<paramref name="hasPositionMarkers"/> false):
    /// <see cref="ReaderStateProblem.NoPositionMarkers"/>, not the transient refusal. No installed book is
    /// like this; the case is kept so a future one is refused honestly.</item>
    /// </list>
    /// </summary>
    /// <param name="currentParagraph">The view model's paragraph readout; <c>"*"</c> means none.</param>
    /// <param name="pageFor">The view model's page readout for an edition, as the status bar shows it:
    /// <c>"23"</c> (volume 0) or <c>"1.23"</c> (volume 1, page 23); <c>"*"</c> means none yet.</param>
    /// <param name="currentVerse">The view model's verse readout, <c>"312"</c> or <c>"2.14"</c> (chapter 2,
    /// verse 14). <c>"*"</c> in every book the app does not number, and in one it does until its cache is
    /// built. <c>"0"</c> above the first verse, which places the reader before it, at the start of the
    /// book.</param>
    /// <param name="hasPositionMarkers">Whether the book has paragraph numbers, page breaks or numbered
    /// verses (<c>BookDisplayViewModel.HasPositionMarkers</c>); null until its XML has been read.</param>
    /// <param name="divisionFor">The book div the current page of an edition is in
    /// (<c>BookDisplayViewModel.DivisionFor</c>), which the page carries so it is looked up in that text. (#1229)</param>
    internal static (int? Paragraph, NavigationReference.Page? Page, NavigationReference.Verse? Verse,
        ReaderStateProblem? Problem) ResolvePosition(
        string? currentParagraph, IReadOnlyList<PageEdition>? editions,
        Func<PageEdition, string?> pageFor, string? currentVerse = null, bool? hasPositionMarkers = null,
        Func<PageEdition, string?>? divisionFor = null)
    {
        if (hasPositionMarkers == false)
            return (null, null, null, ReaderStateProblem.NoPositionMarkers);

        var edition = PageEditionFor(editions);
        NavigationReference.Page? page = edition is PageEdition e && TryParsePage(pageFor(e), out var volume, out var number)
            ? new NavigationReference.Page(e, number, volume, divisionFor?.Invoke(e))
            : null;

        if (int.TryParse(currentParagraph, out var paragraph) && paragraph > 0)
            return (paragraph, null, null, null);

        if (edition is not null)
            return page is not null
                ? (null, page, null, null)
                : (null, null, null, ReaderStateProblem.PositionUnknown);

        return GeneratedVerses.TryParseLabel(currentVerse, out var chapter, out var verse)
            ? (null, null, new NavigationReference.Verse(verse, chapter), null)
            : (null, null, null, ReaderStateProblem.PositionUnknown);
    }

    /// <summary>The status bar's page form — <c>"23"</c> or <c>"1.23"</c> — as a volume and a page.</summary>
    internal static bool TryParsePage(string? page, out int volume, out int number)
    {
        volume = 0;
        number = 0;
        if (string.IsNullOrEmpty(page) || page == "*") return false;

        var dot = page.IndexOf('.');
        if (dot < 0) return int.TryParse(page, out number) && number > 0;

        return int.TryParse(page[..dot], out volume) && volume >= 0
            && int.TryParse(page[(dot + 1)..], out number) && number > 0;
    }

    /// <summary>
    /// Ask the WebView for the selection and put it through <see cref="SelectionPipeline"/>.
    ///
    /// <para><b>The read distinguishes two failures and so does this.</b>
    /// <c>GetWebViewSelectionWithParagraphAsync</c> returns an empty string when the user genuinely selected
    /// nothing, and <c>null</c> when it could not find out — the browser was not initialised, the script failed
    /// or timed out, or the book was reloaded during the read; the view logs which. Collapsing both to "no
    /// selection" is what produces the report "the AI ignored my selection", so the distinction is carried
    /// upward. (#581, #827)</para>
    ///
    /// <para><b>Conversion happens here because the display script is only known here</b>, and it is not a
    /// refinement: hand the bundler Devanagari and every lookup misses and every window match fails, which makes
    /// the two grammatical presets Latin-readers-only — the opposite of the user who prompted surface B.</para>
    ///
    /// <para>Run on the UI thread: the read checks, after its answer arrives, that the browser and its document
    /// are the ones it started on, and those are UI-thread state.</para>
    /// </summary>
    private static async Task<(string? Text, bool Unavailable, int? Paragraph, NavigationReference.Verse? Verse,
        string? Section, IReadOnlyDictionary<PageEdition, WebViewSelectionReader.SelectionPage>? Pages)> ReadSelectionAsync(
        BookDisplayViewModel document, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var (raw, paragraph, verseLabel, section, pages) = await Dispatcher.UIThread.InvokeAsync(async () =>
        {
            var control = document.BookDisplayControl;
            return control is null
                ? ((string?)null, (int?)null, (string?)null, (string?)null,
                    (IReadOnlyDictionary<PageEdition, WebViewSelectionReader.SelectionPage>?)null)
                : await control.GetWebViewSelectionWithParagraphAsync();
        });
        ct.ThrowIfCancellationRequested();

        // null = could not read it; "" = read it, and there was nothing to read.
        if (raw is null) return (null, true, null, null, null, null);

        var verse = GeneratedVerses.TryParseLabel(verseLabel, out var chapter, out var number)
            ? new NavigationReference.Verse(number, chapter)
            : null;
        return (SelectionPipeline.Normalize(raw, document.BookScript), false, paragraph, verse, section, pages);
    }
}
