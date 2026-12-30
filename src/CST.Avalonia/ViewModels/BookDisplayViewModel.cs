using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Reactive;
using System.Reactive.Disposables;
using System.Reactive.Disposables.Fluent;
using System.Reactive.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Xsl;
using Avalonia.Threading;
using ReactiveUI;
using CST;
using CST.Conversion;
using CST.Navigation;
using CST.Search;
using CST.Avalonia.Services;
using CST.Avalonia.Models;
using CST.Avalonia.Constants;
using CST.Avalonia.Views;
using CST.Avalonia.ViewModels.Dock;
using Serilog;
using Lucene.Net.Index;
using Lucene.Net.Search;
using Lucene.Net.Util;
using Microsoft.Extensions.DependencyInjection;

namespace CST.Avalonia.ViewModels
{
    public class BookDisplayViewModel : ReactiveDocument, IDisposable, IScriptFontedDocument
    {
        /// <summary>Whether this book still has to take the keyboard when first on screen - true from opening until it
        /// has (or a session restore said it should not). Lives here, not on the view, so a view rebuilt by a float or
        /// dock - which reloads the page - does not take it again. See BookDisplayView.TryTakeKeyboard.</summary>
        internal bool KeyboardPending { get; set; } = true;

        // Reactive subscriptions owned by this VM; disposed when the tab is permanently closed
        // (or replaced during float/unfloat) to release the FontService subscription that would
        // otherwise root this VM on a singleton for the life of the session.
        private readonly CompositeDisposable _disposables = new();
        private bool _disposed;

        private readonly ChapterListsService? _chapterListsService;
        private readonly ISettingsService? _settingsService;
        private readonly IFontService? _fontService;
        // #225: a global "Pali Script" change re-scripts every open book (CST4 parity). Resolved from the
        // service locator (this VM is constructed directly, not via DI); handler unsubscribed in Dispose.
        private readonly IScriptService? _scriptService;
        private Action<Script>? _globalScriptChangedHandler;
        private BookFileWatcher? _bookFileWatcher;
        private Action<string>? _bookFileChangedHandler;
        // #618: the toolbar zoom control's state. Resolved from the service locator like _scriptService
        // above, and disposed in Dispose — it holds a subscription on the singleton zoom service.
        private readonly BookZoomReadout? _zoomReadout;
        private readonly Book _book;
        private readonly List<string>? _searchTerms;
        private readonly List<TermPosition>? _searchPositions;  // NEW: Store positions with IsFirstTerm flags
        private readonly string? _initialAnchor;
        private BookWork? _currentWork;
        private readonly ReadingPositionToken? _initialPositionToken; // #434 cross-run restore token (preferred over _initialAnchor)
        private readonly int? _initialCurrentHitIndex; // saved search hit to restore (null = fresh open)
        private readonly int? _docId;

        // Logger instance for BookDisplayViewModel
        private readonly ILogger _logger;
        
        // Event for requesting new book to be opened (will be handled by SimpleTabbedWindow)
        public event Action<Book, string?>? OpenBookRequested;

        public event Action<int>? NavigateToHighlightRequested;
        public event Action<string>? NavigateToChapterRequested;

        // Event for requesting Go To dialog (will be handled by SimpleTabbedWindow)
        public event Action? OpenGoToDialogRequested;

        // Event for requesting PDF source display (will be handled by SimpleTabbedWindow)
        /// <summary>A source PDF to open: the book, the edition, and the printed page (not the PDF page).</summary>
        /// <summary>Book file, source, volume (null when the page has none) and printed page to open. (#546)</summary>
        public event Action<string, Sources.SourceType, int?, string?, int>? OpenPdfRequested;

        // Protected methods to invoke events (allows external classes to trigger events)
        internal void InvokeOpenGoToDialog()
        {
            var subscriberCount = OpenGoToDialogRequested?.GetInvocationList()?.Length ?? 0;
            Log.Information("InvokeOpenGoToDialog called for book: {BookFile}, Subscribers: {Count}",
                Book.FileName, subscriberCount);
            OpenGoToDialogRequested?.Invoke();
        }
        internal void InvokeNavigateToChapter(string anchor) => NavigateToChapterRequested?.Invoke(anchor);

        private Script _bookScript;
        private bool _isLoading;
        private string _pageStatusText = "";
        private string _bookInfoText = "";
        private string _hitStatusText = "";
        private IReadOnlyList<StatusField> _statusFields = Array.Empty<StatusField>();
        
        // Page reference properties (from CST4 FormBookDisplay.cs)
        private string _vriPage = "*";
        private string _myanmarPage = "*";
        private string _ptsPage = "*";
        private string _thaiPage = "*";
        private string _otherPage = "*";
        private string _currentParagraph = "*";

        // Which page-numbering systems this book actually carries (#457, #541). Null until the book's XML
        // has been read - deliberately distinct from an empty list, which means "read, and it carries none".
        // See PageNumbering.Has for why unknown is treated as available rather than as absent.
        private IReadOnlyList<PageEdition>? _editions;

        // Whether the book carries any numbered paragraph, read from the same markers as _editions and at the same
        // time. Null until then. (#1193)
        private bool? _hasParagraphNumbers;

        // The app's verse numbering, for a book with neither paragraph numbers nor page breaks; null for every
        // other book, and until the XML has been read. (#1193)
        private GeneratedVerses? _verses;
        private string _currentVerse = "*";

        private int _currentHitIndex;
        private int _totalHits;
        private bool _hasSearchHighlights;
        private bool _hasChapters;
        private bool _hasLinkedBooks;
        private DivTag? _selectedChapter;
        private string _htmlContent = "";
        private bool _isWebViewAvailable = true; // Start optimistically to avoid fallback flash
        private bool _updatingChapterFromScroll = false;
        private bool _isInitializing = true;
        private readonly CstDockFactory? _dockFactory; // Factory for float/unfloat operations
        /// <summary>
        /// Guards the three restoration-intent fields below. (R8-5)
        ///
        /// <para><c>UpdateLastCapturedAnchor</c> runs on the CEF thread (via <c>OnTitleChanged</c>) while the
        /// <c>TakePending*</c> consumers run on the UI thread. Reference assignment is atomic and the current
        /// UI-post orderings make a lost restore unlikely — the pending intent is consumed before any
        /// changed-anchor report can clear it — but nothing ENFORCED that, so BOOK-7's take-vs-clear race was
        /// prevented by timing rather than by construction. The critical sections are field reads and writes
        /// only, so this cannot change single-threaded behaviour.</para>
        /// </summary>
        private readonly object _anchorGate = new();

        private string? _lastCapturedAnchor = null; // Cached anchor for scroll position restoration (persists across float/unfloat)
        private string? _pendingAnchorNavigation = null; // Anchor to navigate to when View becomes available
        private ReadingPositionToken? _pendingPositionToken = null; // #434 reading-position token to restore when the View becomes available (preferred over the coarse string anchor)
        private int? _pendingHitNavigation = null; // Search hit to scroll to when View becomes available

        public BookDisplayViewModel(Book book, List<string>? searchTerms = null, string? initialAnchor = null, ChapterListsService? chapterListsService = null, ISettingsService? settingsService = null, IFontService? fontService = null, int? docId = null, List<TermPosition>? searchPositions = null, string? windowId = null, CstDockFactory? dockFactory = null, int? initialCurrentHitIndex = null, Script? initialBookScript = null, ReadingPositionToken? initialPositionToken = null)
        {
            _logger = Log.ForContext<BookDisplayViewModel>();
            _chapterListsService = chapterListsService;
            _settingsService = settingsService;
            _fontService = fontService;
            _dockFactory = dockFactory;
            _book = book;
            _searchTerms = searchTerms;
            _searchPositions = searchPositions;  // NEW: Store positions for two-color highlighting
            _initialAnchor = initialAnchor;
            // A file holding several works is titled by the work being read (#1065): the one it opens at, else
            // its first, until the page reports where the reader is. A restored tab that is never brought forward
            // reports nothing, so its saved position (#434) is tried before the anchor, whose bare paragraph
            // name may not name a work.
            _currentWork = book.WorkAt(initialPositionToken?.Above) ?? book.WorkAt(initialPositionToken?.Below)
                ?? book.WorkAtOrFirst(initialAnchor);
            _initialPositionToken = initialPositionToken;
            // Until the reader looks at this book, its restored position IS where they are. The last-captured
            // pair is filled only by the view's scroll tracking, which runs while the book is on screen, so a
            // restored tab the reader never brought forward saved null at quit and lost its place: [fsnow],
            // testing beta 8: "What about the DN1 issue ?" - [observed] a restored tab he had not brought forward,
            // which reopened at dn1_1 earlier that day and later had no saved position.
            _lastCapturedAnchor = initialAnchor;
            _lastPositionToken = initialPositionToken;
            _initialCurrentHitIndex = initialCurrentHitIndex;
            _docId = docId;
            // Seed the per-tab script to the target the factory will use, so its post-construction
            // "BookScript = target" is a value-equal no-op instead of firing the .Skip(1) reload — which
            // ran the whole XML→convert→XSLT pipeline a second time on every non-Devanagari open. The old
            // code seeded from a throwaway `new ScriptService()` (always Devanagari). (BOOK-3)
            _bookScript = initialBookScript ?? Script.Devanagari;

            // Each book tab has its own id - two copies of one book are two tabs - kept across launches: a restore
            // passes the saved one, so the tab selected at quit is found again. Ids must be unique among open
            // documents (CstDockFactory.OpenBook falls back to a fresh one on a clash). [observed] ControlRecycling
            // does NOT key on this id - it keys by the view-model object - so uniqueness here is about the dock and
            // state lookups, not about which browser a tab gets.
            if (windowId != null)
            {
                Id = windowId;  // Use restored ID from saved state
            }
            else
            {
                var bookGuid = Guid.NewGuid();
                Id = $"Book_{book.Index}_{book.FileName}_{bookGuid:N}";
            }
            Title = DisplayTitle;  // Initialize with book display name
            CanClose = true;    // Books can be closed
            CanFloat = true;    // Books can float to separate windows
            CanPin = false;     // Disable pinning

            // Debug search terms and positions
            if (searchTerms != null && searchTerms.Any())
            {
                Log.Information("[BookDisplay] Created with {Count} search terms: [{Terms}]",
                    searchTerms.Count, string.Join(", ", searchTerms));
                if (searchPositions != null && searchPositions.Any())
                {
                    Log.Information("[BookDisplay] Created with {Count} search positions (with IsFirstTerm flags)",
                        searchPositions.Count);
                    foreach (var pos in searchPositions.Take(5))
                    {
                        Log.Information("[BookDisplay]   Position: {Pos}, StartOffset: {Start}, EndOffset: {End}, IsFirstTerm: {IsFirst}, Word: {Word}",
                            pos.Position, pos.StartOffset, pos.EndOffset, pos.IsFirstTerm, pos.Word ?? "null");
                    }
                }
            }
            else
            {
                Log.Debug("[BookDisplay] Created with no search terms");
            }
            
            // Initialize collections - exclude Unknown and IPE from UI dropdown
            AvailableScripts = new ObservableCollection<Script>(
                Enum.GetValues<Script>().Where(s => s != Script.Unknown && s != Script.Ipe));
            Chapters = new ObservableCollection<DivTag>();
            
            // Initialize properties. TotalHits/HasSearchHighlights start at 0/false and are set from the
            // ACTUAL highlight-application result (ApplyHighlighting) or restored state — not the search
            // *term* count. Seeding from term count meant a failed highlight (no term vectors / index
            // mismatch) left the toolbar showing e.g. "1 of 3" with zero highlights and dead nav. (BOOK-9)
            _totalHits = 0;
            _hasSearchHighlights = false;
            _bookInfoText = GetBookInfoDisplayName(book);
            
            // Hit-navigation commands: First/Previous enabled only when not at the
            // first hit; Next/Last only when not at the last hit. Avalonia disables
            // the bound buttons automatically when CanExecute is false.
            var canGoBack = this.WhenAnyValue(
                x => x.HasSearchHighlights, x => x.CurrentHitIndex, x => x.TotalHits,
                (has, idx, total) => has && total > 0 && idx > 1);
            var canGoForward = this.WhenAnyValue(
                x => x.HasSearchHighlights, x => x.CurrentHitIndex, x => x.TotalHits,
                (has, idx, total) => has && total > 0 && idx < total);
            // First/Last also take the reader back to a SINGLE hit they have scrolled away from - Previous/Next
            // stay disabled, since one hit has neither. [fsnow], testing beta 8: "if only one hit and the user has
            // navigated away, one of the buttons should be enabled and will take you back to the hit". A book now
            // reopens where the reader was rather than at its hit (#1032), so this is the way back to it.
            var canReturnToSingleHit = this.WhenAnyValue(
                x => x.HasSearchHighlights, x => x.TotalHits, x => x.IsCurrentHitOnScreen,
                (has, total, onScreen) => CanReturnToSingleHit(has, total, onScreen));
            var canGoToFirst = canGoBack.CombineLatest(canReturnToSingleHit, (a, b) => a || b);
            var canGoToLast = canGoForward.CombineLatest(canReturnToSingleHit, (a, b) => a || b);
            FirstHitCommand = ReactiveCommand.Create(NavigateToFirstHit, canGoToFirst);
            PreviousHitCommand = ReactiveCommand.Create(NavigateToPreviousHit, canGoBack);
            NextHitCommand = ReactiveCommand.Create(NavigateToNextHit, canGoForward);
            LastHitCommand = ReactiveCommand.Create(NavigateToLastHit, canGoToLast);
            
            // WebView edit commands
            CopyCommand = ReactiveCommand.Create(ExecuteCopy);
            SelectAllCommand = ReactiveCommand.Create(ExecuteSelectAll);

            // View Source PDF commands — disabled until the current page resolves in the numbering the
            // book's PDFs count in (the status bar shows "*" until then, and the target PDF page is derived
            // from it). Clicking before that was a silent no-op; gating canExecute makes ReactiveCommand grey
            // the buttons out and re-enable them automatically once the page is known. (#54) That numbering
            // is Myanmar except for the Sīhaḷa books, which have only ed="O" pages; gating on Myanmar
            // left their button greyed out for good. (#1100) A book with no page markers at all opens its PDF
            // at the start page once the book has been read (#1179), so Editions is watched too.
            var canShowSource = this.WhenAnyValue(x => x.MyanmarPage, x => x.OtherPage, x => x.Editions, (_, _, _) => true)
                .Select(_ => SourcePagesKnown(Sources.Inst.GetAvailableSources(_book.FileName)));
            ShowSourceCommand = ReactiveCommand.Create<Sources.SourceType>(ShowSource, canShowSource);

            // The Sources menu lists what this book actually has (empty → no Sources button). (#1214)
            foreach (var st in Sources.Inst.GetAvailableSources(_book.FileName))
                AvailableSources.Add(new SourceButton(st, ShowSourceCommand));

            // Subscribe to script changes - reload from source like CST4 does
            this.WhenAnyValue(x => x.BookScript)
                .Skip(1) // Skip initial value
                .Subscribe(async script =>
                {
                    // Guard the whole async-void body: an exception here (e.g. a script change
                    // racing tab teardown) would otherwise be an unhandled crash, not a logged error.
                    try
                    {
                        _logger.Debug("Script changed - reloading from source files: {Script}", script.ToString());

                        // Update font properties when script changes
                        this.RaisePropertyChanged(nameof(CurrentScriptFontFamily));
                        this.RaisePropertyChanged(nameof(CurrentScriptFontSize));

                        // The information panel's nav path is script-converted too (#628), and is raised
                        // HERE rather than after the reload: it reads only _bookScript, which is already
                        // updated by the time this subscription runs, so it has no reason to wait on the
                        // WebView. Below the await it would be stranded whenever the JS round-trip is slow
                        // — and permanently if it throws, since the whole body shares one catch — leaving an
                        // open flyout showing the OLD script's text in the NEW script's font. (fable review)
                        this.RaisePropertyChanged(nameof(BookNavPath));

                        // Capture the exact reading position (#434 token) BEFORE the reload, while the current
                        // script's DOM is still rendered. The token interpolates between the anchors bracketing
                        // the viewport top, so restore lands on the same reading position rather than a page
                        // marker's top edge (the pre-#434 GetCurrentPageAnchor -> ScrollToPageAnchor drift).
                        ReadingPositionToken? savedToken = null;
                        if (BookDisplayControl != null)
                        {
                            savedToken = await BookDisplayControl.GetCurrentPositionTokenAsync();
                            // A tab never brought forward has no live position (its anchor cache never built);
                            // its last known one - the restored position, until the reader moves - stands in.
                            savedToken ??= _lastPositionToken;
                            if (savedToken != null)
                                _logger.Debug("Captured reading-position token: above={Above} below={Below} frac={Frac}", savedToken.Above, savedToken.Below, savedToken.Fraction);
                            else
                                _logger.Warning("No reading-position token available, won't restore position");
                        }

                        // Ensure property updates happen on UI thread
                        await Dispatcher.UIThread.InvokeAsync(() =>
                        {
                            // Update book info text with new script
                            BookInfoText = GetBookInfoDisplayName(_book);
                            this.RaisePropertyChanged(nameof(StatusTitle));
                            // Notify that DisplayTitle has changed (for tab updates)
                            this.RaisePropertyChanged(nameof(DisplayTitle));

                            // Preserve the current selected chapter
                            var currentSelectedChapter = SelectedChapter;

                            // Update all chapters to use the new script
                            foreach (var chapter in Chapters)
                            {
                                chapter.BookScript = script;
                            }

                            // Force the chapters dropdown to refresh its display
                            var temp = Chapters.ToList();
                            Chapters.Clear();
                            foreach (var chapter in temp)
                            {
                                Chapters.Add(chapter);
                            }

                            // Restore the selected chapter
                            if (currentSelectedChapter != null)
                            {
                                var matchingChapter = Chapters.FirstOrDefault(c => c.Id == currentSelectedChapter.Id);
                                if (matchingChapter != null)
                                {
                                    _updatingChapterFromScroll = true;
                                    SelectedChapter = matchingChapter;
                                    _updatingChapterFromScroll = false;
                                }
                            }
                        });
                        // Queue the position restore BEFORE reloading: the View executes it from
                        // OnNavigationCompleted when the re-rendered document is actually ready, instead
                        // of a 1000ms delay-then-hope timer racing the load. (BOOK-7)
                        if (savedToken != null)
                        {
                            lock (_anchorGate) _pendingPositionToken = savedToken;
                            _logger.Debug("Queued reading-position token restore");
                        }
                        await LoadBookContentAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.Error(ex, "Error handling script change to {Script}", script.ToString());
                    }
                })
                .DisposeWith(_disposables);

            // Subscribe to font setting changes. Use a named handler (not an anonymous lambda) so
            // it can be unsubscribed in Dispose — otherwise the singleton FontService roots this
            // VM forever and every closed/floated book tab leaks.
            if (_fontService != null)
            {
                _fontService.FontSettingsChanged += OnFontSettingsChanged;
            }

            // #225: match CST4 — a global "Pali Script" change re-scripts every open book. ScriptService is a
            // singleton, so each open book subscribes to the same event; on change we set BookScript, which
            // drives the existing re-render pipeline above. Setting it is a value-equal no-op when this book is
            // already in the new script, so unchanged books don't reload. The per-book dropdown still overrides
            // afterward (until the next global change re-applies, as in CST4). Unsubscribed in Dispose.
            _scriptService = App.ServiceProvider?.GetService<IScriptService>();
            if (_scriptService != null)
            {
                _globalScriptChangedHandler = newScript =>
                    Dispatcher.UIThread.Post(() => BookScript = newScript);
                _scriptService.ScriptChanged += _globalScriptChangedHandler;
            }

            // #1239: reload when this book's XML file changes on disk - an edit by hand, by another session, or by
            // the updater. The watcher reports a file once it has settled; unsubscribed in Dispose.
            _bookFileWatcher = App.ServiceProvider?.GetService<BookFileWatcher>();
            if (_bookFileWatcher != null)
            {
                _bookFileChangedHandler = name =>
                {
                    if (string.Equals(name, _book.FileName, StringComparison.OrdinalIgnoreCase))
                        Dispatcher.UIThread.Post(async () => await ReloadFromFileAsync());
                };
                _bookFileWatcher.BookFileChanged += _bookFileChangedHandler;
                _bookFileWatcher.EnsureWatching();
            }

            // #618: the toolbar zoom readout. Subscribing here rather than reusing the View's subscription
            // because the toolbar is data-bound XAML whose DataContext is this VM, and a change made in
            // ANOTHER tab of the same script has to update this one's readout too.
            var zoomService = App.ServiceProvider?.GetService<IBookZoomService>();
            if (zoomService != null)
            {
                _zoomReadout = new BookZoomReadout(
                    zoomService,
                    () => BookScript,
                    // The service raises on whichever thread made the change — a keystroke is already on the
                    // UI thread, but the Settings dialog and a future agent call need not be.
                    () => Dispatcher.UIThread.Post(RaiseZoomReadoutChanged));
            }

            // A book can change script at runtime, and the readout must follow it to the NEW script's zoom.
            // Separate from the reload subscription above so a failure there cannot leave the readout
            // describing the script the book is no longer showing.
            this.WhenAnyValue(x => x.BookScript)
                .Skip(1)
                .Subscribe(_ => _zoomReadout?.ScriptChanged())
                .DisposeWith(_disposables);

            this.WhenAnyValue(x => x.SelectedChapter)
                .Where(chapter => chapter != null && !_isInitializing)
                .Subscribe(chapter => NavigateToChapter(chapter!))
                .DisposeWith(_disposables);
                
            // Initialize data on UI thread to prevent threading issues
            _ = Dispatcher.UIThread.InvokeAsync(InitializeAsync);
        }
        
        public ObservableCollection<Script> AvailableScripts { get; }
        public ObservableCollection<DivTag> Chapters { get; }
        
        public ReactiveCommand<Unit, Unit> FirstHitCommand { get; }
        public ReactiveCommand<Unit, Unit> PreviousHitCommand { get; }
        public ReactiveCommand<Unit, Unit> NextHitCommand { get; }
        public ReactiveCommand<Unit, Unit> LastHitCommand { get; }
        public ReactiveCommand<Unit, Unit> CopyCommand { get; }
        public ReactiveCommand<Unit, Unit> SelectAllCommand { get; }
        // View Source PDF: one command parameterised by source type. The toolbar's Sources button lists the
        // sources the book actually has (#1214): canonical Mūla → 1957 and 2010; Aṭṭhakathā/Ṭīkā → 1957 only
        // (2010 is Mūla-only); Anya (extra-canonical) → its one Myanmar print. (#418)
        public ReactiveCommand<Sources.SourceType, Unit> ShowSourceCommand { get; }

        /// <summary>The items of the toolbar's Sources menu, in display order (may be empty). (#1214)</summary>
        public ObservableCollection<SourceButton> AvailableSources { get; } = new();

        /// <summary>The items of the toolbar's Links menu (may be empty). (#1214)</summary>
        public ObservableCollection<LinkItem> LinkItems { get; } = new();

        /// <summary>One item of the Links menu: a linked text, its label, and the command that opens it (#174). It
        /// carries the command itself because a flyout's items do not sit in the toolbar's visual tree.</summary>
        public sealed class LinkItem
        {
            public string Label { get; }
            public LinkEntry Entry { get; }
            public System.Windows.Input.ICommand Command { get; }
            public LinkItem(LinkEntry entry, System.Windows.Input.ICommand command)
            {
                Label = entry.Label;
                Entry = entry;
                Command = command;
            }
        }

        /// <summary>Whether the book has any source PDF, and so a Sources button.</summary>
        public bool HasSources => AvailableSources.Count > 0;

        /// <summary>
        /// One item of the Sources menu. It carries the command itself because a flyout's items do not sit in
        /// the toolbar's visual tree, so a binding up to the view model from inside one finds nothing.
        /// </summary>
        public sealed class SourceButton
        {
            public Sources.SourceType SourceType { get; }
            public string Label { get; }
            public System.Windows.Input.ICommand? Command { get; }
            public SourceButton(Sources.SourceType sourceType, System.Windows.Input.ICommand? command = null)
            {
                SourceType = sourceType;
                Label = Sources.GetSourceMenuLabel(sourceType);
                Command = command;
            }
        }

        public Script BookScript
        {
            get => _bookScript;
            set => this.RaiseAndSetIfChanged(ref _bookScript, value);
        }

        // #224: per-book "Footnotes" (variant readings) and search-term highlight toggles. Default on
        // (notes shown / hits highlighted, as in CST4). The View observes these and applies them to the
        // WebView, re-applying after each reload. Persisted per book in application state.
        private bool _showFootnotes = true;
        public bool ShowFootnotes
        {
            get => _showFootnotes;
            set => this.RaiseAndSetIfChanged(ref _showFootnotes, value);
        }

        private bool _showSearchTerms = true;
        public bool ShowSearchTerms
        {
            get => _showSearchTerms;
            set => this.RaiseAndSetIfChanged(ref _showSearchTerms, value);
        }

        public bool IsLoading
        {
            get => _isLoading;
            set => this.RaiseAndSetIfChanged(ref _isLoading, value);
        }

        public string PageStatusText
        {
            get => _pageStatusText;
            set => this.RaiseAndSetIfChanged(ref _pageStatusText, value);
        }

        public string BookInfoText
        {
            get => _bookInfoText;
            set => this.RaiseAndSetIfChanged(ref _bookInfoText, value);
        }

        #region Book information panel (#628)

        // Requested for text-correction work: an error found while reading has to be reported against the
        // SOURCE FILE, and the reader was the one tool in that workflow that never showed which file it was
        // displaying — so the file name had to be looked up in another program every time.
        //
        // A panel rather than another status-bar field: the file name is the ask, but it is not the only
        // thing that identifies a book to someone filing a report, and the status bar is already carrying
        // five page-numbering systems (#541).

        /// <summary>
        /// The source XML file, e.g. <c>s0203m.mul.xml</c>. The one value in this panel that is not
        /// script-dependent — it names a file on disk, so it is deliberately never converted or localized.
        /// </summary>
        public string XmlFileName => _book.FileName;

        /// <summary>
        /// The page-numbering systems this book carries, from its <c>&lt;pb&gt;</c> markers (#457, #541).
        /// Null until the XML has been read; see <see cref="PageNumbering.Has"/> for how that is treated.
        /// </summary>
        public IReadOnlyList<PageEdition>? Editions => _editions;

        /// <summary>
        /// Whether the book carries any numbered paragraph (<c>&lt;p n=…&gt;</c>). Null until the XML has been read.
        /// False means <see cref="CurrentParagraph"/> will read <c>"*"</c> for good, not that it has yet to
        /// settle. The Assistant reads it to tell a book with nothing to place it by (no paragraph numbers and no
        /// page breaks) from one whose position has simply not arrived yet. (#1193)
        /// </summary>
        public bool? HasParagraphNumbers
        {
            get => _hasParagraphNumbers;
            internal set => _hasParagraphNumbers = value;
        }

        /// <summary>
        /// The verse at the top of the viewport, in a book with neither paragraph numbers nor page breaks, which
        /// the app numbers (<see cref="GeneratedVerses"/>): <c>"312"</c>, or <c>"2.14"</c> for chapter 2. Always
        /// <c>"*"</c> in every other book, and in such a book until the view's anchor cache is built;
        /// <see cref="GeneratedVerses.BeforeFirstLabel"/> above the first verse. The Assistant places the reader
        /// by it. (#1193)
        /// </summary>
        public string CurrentVerse
        {
            get => _currentVerse;
            internal set => this.RaiseAndSetIfChanged(ref _currentVerse, value);
        }

        /// <summary>
        /// Whether the book has anything a position can be given by: paragraph numbers, page breaks, or verses
        /// the app numbers. Null until the XML has been read. False is not transient: such a book's readouts are
        /// "*" for good, and the Assistant refuses it as having no position markers rather than as still
        /// settling, which is how #1193 began. [observed, 2026-12-06] No installed book is false. (#1193)
        /// </summary>
        public bool? HasPositionMarkers =>
            _hasParagraphNumbers is not bool paragraphs ? null
            : paragraphs || _editions is { Count: > 0 } || _verses is not null;

        /// <summary>The verse readout from the view's status tick: a verse label, or <c>"*"</c>. (#1193)</summary>
        public void UpdateCurrentVerse(string verse)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (verse == _currentVerse) return;
                CurrentVerse = verse;
                UpdatePageReferencesText();
            });
        }

        /// <summary>
        /// The book's page editions are known: called on the UI thread once the XML has been read (they are set
        /// off it, in GenerateHtmlContentAsync). Raising <see cref="Editions"/> re-checks View Source, which opens
        /// a book with no page markers at its PDF's start page once the book has been read. (#1179)
        /// </summary>
        internal void EditionsRead(IReadOnlyList<PageEdition>? editions)
        {
            _editions = editions;
            this.RaisePropertyChanged(nameof(Editions));
        }

        /// <summary>
        /// The book's place in the collection, converted to the script the book is being read in, with the
        /// separators spaced so a long path stays readable at panel width.
        /// </summary>
        public string BookNavPath => FormatNavPath(_book.LongNavPath, _bookScript);

        /// <summary>Vinaya, Sutta or Abhidhamma — the division the book belongs to.</summary>
        public string PitakaName => DescribePitaka(_book.Pitaka);

        /// <summary>Whether this is a root text, a commentary, or a sub-commentary.</summary>
        public string TextTypeName => DescribeCommentaryLevel(_book.Matn);

        /// <summary>
        /// The nav path in <paramref name="script"/>. Static and pure so the conversion and the spacing can
        /// be tested without a Book, a dock factory or a WebView.
        /// </summary>
        public static string FormatNavPath(string? longNavPath, Script script)
        {
            if (string.IsNullOrWhiteSpace(longNavPath)) return "";

            // The corpus stores nav paths in Devanagari whatever the reading script, exactly as the book
            // titles are stored.
            var path = script == Script.Devanagari
                ? longNavPath
                : ScriptConverter.Convert(longNavPath, Script.Devanagari, script, true);

            return path.Replace("/", " / ");
        }

        /// <summary>
        /// Pāli names rather than the English ones: these are the terms the texts and the people reporting
        /// errors in them use, and the reader has no English gloss for them anywhere else either.
        /// </summary>
        public static string DescribePitaka(Pitaka pitaka) => pitaka switch
        {
            Pitaka.Vinaya => "Vinaya",
            Pitaka.Sutta => "Sutta",
            Pitaka.Abhidhamma => "Abhidhamma",
            _ => "Other"
        };

        public static string DescribeCommentaryLevel(CommentaryLevel level) => level switch
        {
            CommentaryLevel.Mula => "Mūla (root text)",
            CommentaryLevel.Atthakatha => "Aṭṭhakathā (commentary)",
            CommentaryLevel.Tika => "Ṭīkā (sub-commentary)",
            _ => "Other"
        };

        #endregion

        public string HitStatusText
        {
            get => _hitStatusText;
            set => this.RaiseAndSetIfChanged(ref _hitStatusText, value);
        }

        /// <summary>The status bar's page and paragraph references. The bar shortens them to fit. (#1181)</summary>
        public IReadOnlyList<StatusField> StatusFields
        {
            get => _statusFields;
            private set => this.RaiseAndSetIfChanged(ref _statusFields, value);
        }

        public string VriPage
        {
            get => _vriPage;
            set => this.RaiseAndSetIfChanged(ref _vriPage, value);
        }

        public string MyanmarPage
        {
            get => _myanmarPage;
            set => this.RaiseAndSetIfChanged(ref _myanmarPage, value);
        }

        public string PtsPage
        {
            get => _ptsPage;
            set => this.RaiseAndSetIfChanged(ref _ptsPage, value);
        }

        public string ThaiPage
        {
            get => _thaiPage;
            set => this.RaiseAndSetIfChanged(ref _thaiPage, value);
        }

        public string OtherPage
        {
            get => _otherPage;
            set => this.RaiseAndSetIfChanged(ref _otherPage, value);
        }

        /// <summary>
        /// Gets the last captured anchor for scroll position restoration.
        /// Starts at the restored anchor (if any), then updated every 200ms by the scroll timer while the book is on
        /// screen; persists across float/unfloat.
        /// </summary>
        public string? LastCapturedAnchor { get { lock (_anchorGate) return _lastCapturedAnchor; } }

        // Latest rolling reading-position token, pushed from the View's status tick; persisted on shutdown for
        // cross-run restore (#434). Preferred over LastCapturedAnchor when present.
        private ReadingPositionToken? _lastPositionToken = null;
        public ReadingPositionToken? LastPositionToken => _lastPositionToken;
        public void UpdateLastPositionToken(ReadingPositionToken? token)
        {
            if (token != null) _lastPositionToken = token;
        }

        // The anchors at the top of the view, pushed from the View's status tick: what the Assistant places the reader
        // by (#1194). Null until the anchor cache is built.
        private volatile Services.Ai.TopOfView? _topOfView;
        internal Services.Ai.TopOfView? TopOfView => _topOfView;
        internal void UpdateTopOfView(Services.Ai.TopOfView top) => _topOfView = top;

        /// <summary>
        /// Updates the cached anchor for scroll position restoration.
        /// Called by BookDisplayView scroll timer every 200ms.
        /// Clears any pending anchor navigation when the user has actually scrolled.
        /// </summary>
        public void UpdateLastCapturedAnchor(string? anchor)
        {
            lock (_anchorGate)
            {
            var previous = _lastCapturedAnchor;
            _lastCapturedAnchor = anchor;

            // Clear pending navigation only when the anchor actually CHANGED (real user scrolling —
            // don't yank the view away from them). An idle 200ms tick reporting the same position
            // must NOT clear it: during a script-change reload the browser stays initialized and the
            // timer keeps ticking against the old document, and an unconditional clear here would
            // cancel the queued restore before the new document's OnNavigationCompleted could
            // execute it. (BOOK-7)
            if (previous != null && anchor != previous)
            {
                if (_pendingAnchorNavigation != null)
                {
                    _logger.Debug("Clearing pending anchor navigation {PendingAnchor} - user has scrolled to {CurrentAnchor}",
                        _pendingAnchorNavigation, anchor);
                    _pendingAnchorNavigation = null;
                }
                // Same yield-to-the-user rule for the #434 token: a real scroll on the still-live old document
                // cancels the queued position restore. (Fable PR-B review §4)
                if (_pendingPositionToken != null)
                {
                    _logger.Debug("Clearing pending reading-position token - user has scrolled to {CurrentAnchor}", anchor);
                    _pendingPositionToken = null;
                }
            }
            }
        }

        /// <summary>
        /// Take-and-clear accessors for the queued restoration intent, consumed by the View at the
        /// two moments the DOM is actually ready: OnNavigationCompleted (fresh load / reload) and
        /// reattach with a live browser (recycled tab). Consuming synchronously inside those callbacks
        /// also wins the race against the 200ms scroll-status tick, whose UpdateLastCapturedAnchor
        /// clears pending intent as "user scrolled". Replaces the delay-based OnViewAttached. (BOOK-7)
        /// </summary>
        /// <summary>
        /// Move this tab to an anchor from outside (the local API's windowId, #1190), through the same queue a
        /// restored tab uses: the View takes it at once if its browser is ready, otherwise when it next attaches
        /// or loads. Clears any queued reading position or hit, which would otherwise win over the anchor.
        /// Firing NavigateToChapterRequested instead lost the move on a tab that was not in front: reattaching
        /// restored the tab's last reading position over it.
        /// </summary>
        internal void QueueAnchorNavigation(string anchor)
        {
            lock (_anchorGate)
            {
                _pendingAnchorNavigation = anchor;
                _pendingPositionToken = null;
                _pendingHitNavigation = null;
            }
            AnchorNavigationQueued?.Invoke();
        }

        /// <summary>Whether an anchor is still queued: not yet taken by the View.</summary>
        internal bool HasPendingAnchorNavigation { get { lock (_anchorGate) return _pendingAnchorNavigation != null; } }

        /// <summary>Raised by <see cref="QueueAnchorNavigation"/>, for a View that is ready to act on it now.</summary>
        internal event Action? AnchorNavigationQueued;

        internal string? TakePendingAnchorNavigation()
        {
            lock (_anchorGate)
            {
                var anchor = _pendingAnchorNavigation;
                _pendingAnchorNavigation = null;
                return anchor;
            }
        }

        // Take (and clear) the queued #434 reading-position token. Preferred over the string anchor when both
        // are queued — it interpolates between two anchors, so it restores the exact reading position rather
        // than an anchor's top edge. (#434)
        internal ReadingPositionToken? TakePendingPositionToken()
        {
            lock (_anchorGate)
            {
                var token = _pendingPositionToken;
                _pendingPositionToken = null;
                return token;
            }
        }

        // Queue a reading-position token to restore when the View next becomes available. Used when a
        // cross-window drag rebuilds this book's View with a fresh browser (#458): the VM instance is
        // preserved, so seeding the pending token lands the fresh View where the user was reading. (#434)
        internal void QueuePositionRestore(ReadingPositionToken token)
        {
            lock (_anchorGate) _pendingPositionToken = token;
        }

        internal int? TakePendingHitNavigation()
        {
            var hit = _pendingHitNavigation;
            _pendingHitNavigation = null;
            return hit;
        }

        /// <summary>
        /// Captures the current scroll position immediately before shutdown.
        /// This ensures the very latest position is saved even if the user quit
        /// before the 200ms scroll timer fired.
        /// </summary>
        public async Task CaptureCurrentPositionAsync()
        {
            // Hoisted ONCE: ControlRecycling nulls BookDisplayControl (View.OnDataContextChanged) when a
            // drag rebuilds this book's view, and both captures below yield to the same UI-thread
            // dispatcher that delivers that change. The old shape re-read the property after each await,
            // threw NRE mid-capture, and left a fresh anchor beside a stale token. (#891)
            var control = BookDisplayControl;
            if (control == null) return;

            try
            {
                var (token, anchor) = await CaptureFinalPositionCoreAsync(
                    () => control.GetCurrentPositionTokenAsync(),
                    () => control.GetCurrentParagraphAnchorAsync(),
                    hasStoredToken: _lastPositionToken != null);

                if (token != null)
                {
                    _lastPositionToken = token;
                    _logger.Debug("Captured final reading-position token before shutdown");
                }
                if (anchor != null)
                {
                    _lastCapturedAnchor = anchor;
                    _logger.Information("Captured final position before shutdown: {Anchor}", anchor);
                }
                if (token == null && anchor == null)
                    _logger.Debug("Final position capture unavailable - keeping the last consistent anchor/token pair");
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Failed to capture final position before shutdown");
            }
        }

        /// <summary>
        /// Decides what the final pre-shutdown capture commits, given the two capture calls and whether a
        /// rolling #434 token is already stored. Policy over injected captures so it is unit-testable
        /// without a live WebView (InternalsVisibleTo CST.Avalonia.Tests). (#891)
        ///
        /// <para>
        /// The invariant: the stored anchor and token must describe the SAME moment, because restore
        /// PREFERS the token — a fresh anchor beside a staler token is silently ignored in the token's
        /// favour, which is exactly the "reopened a bit off" drift of #551/#537. Hence:
        /// </para>
        /// <list type="bullet">
        ///   <item>The token is captured FIRST. If teardown interrupts between the two calls, the partial
        ///     result is "fresh token + stale anchor" — the token wins on restore, so that is correct —
        ///     never the reverse.</item>
        ///   <item>If the token cannot be captured but one is already stored, the anchor is NOT captured
        ///     either: restore would ignore a fresh anchor anyway, and refreshing it would desynchronize
        ///     the pair. The stored pair is at most one 200ms status tick stale, both halves from the
        ///     same tick.</item>
        ///   <item>If NO token was ever captured (a book closed within its first tick), the anchor is all
        ///     restore has, so a fresh one is taken.</item>
        /// </list>
        /// A null in the result means "leave that field alone". The anchor is normalized: empty or the JS
        /// literal "null" count as no capture.
        /// </summary>
        internal static async Task<(ReadingPositionToken? Token, string? Anchor)> CaptureFinalPositionCoreAsync(
            Func<Task<ReadingPositionToken?>> captureToken,
            Func<Task<string?>> captureAnchor,
            bool hasStoredToken)
        {
            var token = await captureToken();
            if (token == null && hasStoredToken)
                return (null, null);

            var anchor = await captureAnchor();
            if (string.IsNullOrEmpty(anchor) || anchor == "null")
                anchor = null;
            return (token, anchor);
        }

        public string CurrentParagraph
        {
            get => _currentParagraph;
            set => this.RaiseAndSetIfChanged(ref _currentParagraph, value);
        }

        /// <summary>
        /// The section <see cref="CurrentParagraph"/> is in: the id of its deepest enclosing div ("kn1_2"), or null
        /// when no div with an id encloses it or the position is not known yet. A printed paragraph number repeats
        /// within a book wherever the print restarts its numbering per section, so the number alone does not say
        /// which paragraph the reader is on; the number and this section do. (#447 step 2)
        /// </summary>
        public string? CurrentSection
        {
            get => _currentSection;
            private set => this.RaiseAndSetIfChanged(ref _currentSection, value);
        }
        private string? _currentSection;

        // The ids of the book's outermost book divs, read with its markers: a Multi volume's sub-books, or the works
        // of a file that holds several, including any without numbered paragraphs (#174).
        private IReadOnlyList<string> _bookCodes = Array.Empty<string>();

        // The book's markers, from the last load; null until the first. Go To resolves a paragraph number with them
        // (#447). Replaced whole on each load, so a reader on another thread sees one load's markers or the next's.
        private volatile BookMarkers? _markers;
        internal BookMarkers? Markers => _markers;

        /// <summary>
        /// The book div <see cref="CurrentSection"/> is in ("an5" for "an5_3"): in a Multi volume, the sub-book whose
        /// paragraph numbers the reader is in (#596). Null when the section or the book's divs are unknown.
        /// </summary>
        internal string? CurrentBookDiv => BookDivOf(CurrentSection, _bookCodes);

        /// <summary>
        /// The book div a section is in: the one whose id is the section's or begins it, followed by "_", since every
        /// div id extends its parent's. Matched against the book's own ids, not cut at the first underscore: a book
        /// div's id can itself hold one ("vin09t_1"). The longest wins. (#447 step 2)
        /// </summary>
        internal static string? BookDivOf(string? section, IReadOnlyList<string> bookDivs)
        {
            if (string.IsNullOrEmpty(section)) return null;
            string? best = null;
            foreach (var id in bookDivs)
                if ((section == id || section.StartsWith(id + "_", StringComparison.Ordinal))
                    && (best is null || id.Length > best.Length))
                    best = id;
            return best;
        }
        
        // Store raw anchor name for position preservation
        public string CurrentVriAnchor { get; private set; } = "";

        public int CurrentHitIndex
        {
            get => _currentHitIndex;
            set => this.RaiseAndSetIfChanged(ref _currentHitIndex, value);
        }

        public int TotalHits
        {
            get => _totalHits;
            set => this.RaiseAndSetIfChanged(ref _totalHits, value);
        }

        public bool HasSearchHighlights
        {
            get => _hasSearchHighlights;
            set => this.RaiseAndSetIfChanged(ref _hasSearchHighlights, value);
        }

        public bool HasChapters
        {
            get => _hasChapters;
            set => this.RaiseAndSetIfChanged(ref _hasChapters, value);
        }

        public bool HasLinkedBooks
        {
            get => _hasLinkedBooks;
            set => this.RaiseAndSetIfChanged(ref _hasLinkedBooks, value);
        }

        public DivTag? SelectedChapter
        {
            get => _selectedChapter;
            set => this.RaiseAndSetIfChanged(ref _selectedChapter, value);
        }

        public string HtmlContent
        {
            get => _htmlContent;
            set => this.RaiseAndSetIfChanged(ref _htmlContent, value);
        }
        
        // Reference to the BookDisplayView control for scroll position management
        public BookDisplayView? BookDisplayControl { get; set; }

        public bool IsWebViewAvailable
        {
            get => _isWebViewAvailable;
            set => this.RaiseAndSetIfChanged(ref _isWebViewAvailable, value);
        }

        public Book Book => _book;
        public string DisplayTitle => GetBookDisplayName(_book);

        /// <summary>The book in the status bar where its path doesn't fit. (#1181)</summary>
        public string StatusTitle => _bookScript == Script.Devanagari
            ? _book.DistinctTitleOf(_currentWork)
            : ScriptConverter.Convert(_book.DistinctTitleOf(_currentWork), Script.Devanagari, _bookScript, true);

        /// <summary>The work the reader is in, for a file that holds several (#1065); null otherwise.</summary>
        public BookWork? CurrentWork => _currentWork;

        /// <summary>
        /// The page reports the div at the reading position: one whose start is in the top of the view, else the
        /// nearest above. In a file that holds several works, that div names the work, and the tab is retitled
        /// when it changes. A div before every work keeps the title.
        /// </summary>
        public void UpdateCurrentWork(string divId)
        {
            if (_book.WorkAt(divId) is not { } work || work == _currentWork)
                return;
            _currentWork = work;
            this.RaisePropertyChanged(nameof(DisplayTitle));
            this.RaisePropertyChanged(nameof(StatusTitle));
        }

        // Search data properties (for state restoration)
        public List<string>? SearchTerms => _searchTerms;
        public int? DocId => _docId;
        public List<TermPosition>? SearchPositions => _searchPositions;

        // Font properties for tab title, chapter dropdown, and status bar
        public string CurrentScriptFontFamily => _fontService?.GetScriptFontFamily(BookScript) ?? "Helvetica";
        public int CurrentScriptFontSize => _fontService?.GetScriptFontSize(BookScript) ?? 12;

        #region Book text zoom readout (#618)

        // The state itself lives in BookZoomReadout, where it can be tested without a Book or a browser.
        // These are the bindable face of it.

        /// <summary>"125%" — the entry box's text when it is not being typed into.</summary>
        public string ZoomDisplay => _zoomReadout?.Display ?? "100%";

        /// <summary>The book text's zoom as a percentage, for the local API's windows listing. (#1261)</summary>
        public double ZoomPercent => Math.Round((_zoomReadout?.Zoom ?? 1) * 100, 2);

        public bool CanZoomIn => _zoomReadout?.CanZoomIn ?? true;
        public bool CanZoomOut => _zoomReadout?.CanZoomOut ?? true;

        /// <summary>
        /// Re-reads everything the zoom control shows. Raised for a zoom change in THIS book's script
        /// (including one made in another tab) and when the book's own script changes.
        /// </summary>
        private void RaiseZoomReadoutChanged()
        {
            this.RaisePropertyChanged(nameof(ZoomDisplay));
            this.RaisePropertyChanged(nameof(CanZoomIn));
            this.RaisePropertyChanged(nameof(CanZoomOut));
        }

        #endregion

        private string GetBookDisplayName(Book book)
        {
            // Use the last part of the LongNavPath (which is in Devanagari) and convert to current script with capitalization
            string bookName = "";
            
            if (!string.IsNullOrEmpty(book.LongNavPath))
            {
                bookName = book.TitleOf(_currentWork);
                
                // Convert from Devanagari to current script with capitalization
                if (_bookScript != Script.Devanagari)
                {
                    bookName = ScriptConverter.Convert(bookName, Script.Devanagari, _bookScript, true);
                }
            }
            else if (!string.IsNullOrEmpty(book.FileName))
            {
                bookName = Path.GetFileNameWithoutExtension(book.FileName);
            }
            else
            {
                bookName = "Unknown Book";
            }
            
            return bookName;
        }
        
        private string GetBookInfoDisplayName(Book book)
        {
            // Use ShortNavPath for bottom bar display (more concise than LongNavPath)
            string bookName = "";
            
            if (!string.IsNullOrEmpty(book.ShortNavPath))
            {
                bookName = book.ShortNavPath;
                
                // Convert from Devanagari to current script with capitalization
                if (_bookScript != Script.Devanagari)
                {
                    bookName = ScriptConverter.Convert(bookName, Script.Devanagari, _bookScript, true);
                }
            }
            else if (!string.IsNullOrEmpty(book.LongNavPath))
            {
                // Fallback to LongNavPath if ShortNavPath is not available
                var parts = book.LongNavPath.Split('/');
                bookName = parts[parts.Length - 1];
                
                if (_bookScript != Script.Devanagari)
                {
                    bookName = ScriptConverter.Convert(bookName, Script.Devanagari, _bookScript, true);
                }
            }
            else if (!string.IsNullOrEmpty(book.FileName))
            {
                bookName = Path.GetFileNameWithoutExtension(book.FileName);
            }
            else
            {
                bookName = "Unknown Book";
            }
            
            return bookName;
        }

        private async Task InitializeAsync()
        {
            _logger.Debug("InitializeAsync starting: {FileName}", _book.FileName);
            
            // Ensure UI property updates happen on UI thread
            await Dispatcher.UIThread.InvokeAsync(() => IsLoading = true);
            
            try
            {
                _logger.Debug("Step 1: Checking WebView availability");
                // Check if WebView is available
                CheckWebViewAvailability();
                
                _logger.Debug("Step 2: Loading chapters");
                // Load chapters if available
                await LoadChaptersAsync();
                
                _logger.Debug("Step 3: Checking linked books");
                // Check for linked books (must run on UI thread due to ReactiveUI property updates)
                await RefreshLinkItemsAsync();
                
                _logger.Debug("Step 4: Queuing initial navigation intent");
                // Record the restoration intent BEFORE loading content: navigation can only complete
                // after the load begins, so OnNavigationCompleted — the one signal that knows the DOM
                // is actually ready — is guaranteed to see the intent and execute it. This replaces
                // three racing fixed-delay attempts (1000ms here, 500ms on attach, 300ms on nav
                // complete) that silently no-opped when the browser wasn't initialized yet, leaving
                // the book at the top on slow loads. (BOOK-7)
                //
                // A search-restored book has a saved hit index as well as a saved position. The exact reading
                // position (#434 token) wins: it is where the reader was, and they may have read on past the hit.
                // [fsnow], testing beta 8: "my position is not restoring correctly in book 185" ([observed] a book
                // opened from search results, saved well past its hit) - the hit used to win here,
                // and the position was never even queued. The hit index is still restored (below), for the
                // "N of M" counter and the current hit's highlight; BookDisplayView.ExecutePendingRestoration
                // marks it without scrolling. Over the coarse string ANCHOR the hit still wins (#36): the anchor
                // lands at the paragraph start and can leave the highlighted term off-screen.
                var plan = PlanInitialRestore(
                    hasPositionToken: _initialPositionToken != null,
                    hasAnchor: !string.IsNullOrEmpty(_initialAnchor),
                    hasSearchTerms: _searchTerms?.Any() == true,
                    hasSavedHit: _initialCurrentHitIndex.HasValue);
                if (plan.QueuePositionToken && _initialPositionToken is { } token)
                {
                    // #434 cross-run restore: prefer the exact reading-position token over the coarse anchor.
                    lock (_anchorGate) _pendingPositionToken = token;
                    _logger.Debug("Queued initial reading-position token restore (above={Above}, below={Below})",
                        token.Above, token.Below);
                }
                else if (plan.QueueAnchor)
                {
                    lock (_anchorGate) _pendingAnchorNavigation = _initialAnchor;
                    _logger.Debug("Queued initial anchor navigation: {Anchor}", _initialAnchor);
                }

                if (plan.SetUpSearch && _searchTerms != null)
                {
                    _logger.Debug("Setting up search navigation: {TermCount} terms", _searchTerms.Count);
                    await Dispatcher.UIThread.InvokeAsync(() =>
                    {
                        // Seed the live position directly from the saved hit — it CANNOT be resolved
                        // against TotalHits here, because highlights haven't been applied yet and
                        // TotalHits is still 0 (ResolveRestoreHitIndex(0) collapses any saved hit to 1,
                        // which made a "hit 10 of 13" session restore as "1 of 13"). The highlight
                        // pipeline validates/clamps this once the real total is known. (BOOK-7)
                        if (_initialCurrentHitIndex is int savedHit && savedHit >= 1)
                        {
                            CurrentHitIndex = savedHit;
                            _pendingHitNavigation = savedHit;
                            _logger.Debug("Queued hit navigation: {Hit}", savedHit);
                        }
                        UpdateHitStatusText();
                    });
                }

                _logger.Debug("Step 5: Loading book content");
                await LoadBookContentAsync();

                _logger.Debug("InitializeAsync completed successfully");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error in InitializeAsync");
                            }
            finally
            {
                await Dispatcher.UIThread.InvokeAsync(() => IsLoading = false);
            }
        }

        /// <summary>What a newly opened book restores, from what it was saved with. (#36, #434, #1032)</summary>
        /// <param name="hasPositionToken">A saved #434 reading position: always wins - it is where the reader was.</param>
        /// <param name="hasAnchor">A saved paragraph anchor: used only without a token, and only when there is no
        /// saved search hit (the hit is more exact than a paragraph start).</param>
        /// <param name="hasSearchTerms">Opened from search results.</param>
        /// <param name="hasSavedHit">A saved "current hit" index.</param>
        /// <returns><c>SetUpSearch</c> restores the hit counter and queues the hit; with a token queued as well,
        /// the view only marks that hit, without scrolling to it.</returns>
        internal static (bool QueuePositionToken, bool QueueAnchor, bool SetUpSearch) PlanInitialRestore(
            bool hasPositionToken, bool hasAnchor, bool hasSearchTerms, bool hasSavedHit)
        {
            bool restoreSearchHit = hasSearchTerms && hasSavedHit;
            bool queueAnchor = !hasPositionToken && hasAnchor && !restoreSearchHit;
            return (hasPositionToken, queueAnchor, hasSearchTerms && !queueAnchor);
        }

        private void CheckWebViewAvailability()
        {
            try
            {
                // Start optimistically with WebView enabled to avoid fallback flash
                _logger.Debug("WebView availability check - starting optimistically enabled");
                Dispatcher.UIThread.Post(() =>
                {
                    IsWebViewAvailable = true; // Start enabled, will be disabled if browser fails
                    PageStatusText = "Initializing browser...";
                });
            }
            catch (Exception ex)
            {
                Dispatcher.UIThread.Post(() =>
                {
                    IsWebViewAvailable = false;
                    PageStatusText = $"Using fallback text display: {ex.Message}";
                });
            }
        }
        
        public void SetWebViewAvailability(bool available, string statusMessage = "")
        {
            IsWebViewAvailable = available;
            if (!string.IsNullOrEmpty(statusMessage))
            {
                PageStatusText = statusMessage;
            }
        }

        public void CompleteInitialization()
        {
            _isInitializing = false;
            _logger.Debug("ViewModel initialization complete. Navigation enabled.");
        }

        /// <summary>
        /// Reloads the book from its XML file, keeping the reading position and the selected chapter (#1239). The
        /// same steps as a script change, without the script: capture the exact position while the old page is still
        /// rendered, rebuild the chapter list (its cache goes by the file's time and length) and the page, and
        /// restore the position when the new page is ready.
        /// </summary>
        internal async Task ReloadFromFileAsync()
        {
            if (_disposed) return;
            try
            {
                _logger.Information("{FileName} changed on disk - reloading", _book.FileName);

                ReadingPositionToken? savedToken = null;
                var control = BookDisplayControl;
                if (control != null)
                    savedToken = await control.GetCurrentPositionTokenAsync();
                savedToken ??= _lastPositionToken;

                // Queued at once, not after the chapter parse below: a move that comes in meanwhile (the reader
                // scrolling, or another session moving this tab through the local API, #1190) then clears it, as
                // it clears any queued restore. And never over a move already queued, which it would win over.
                if (savedToken != null)
                {
                    lock (_anchorGate)
                    {
                        if (_pendingAnchorNavigation == null && _pendingHitNavigation == null)
                            _pendingPositionToken ??= savedToken;
                    }
                }

                await ReloadChaptersKeepingSelectionAsync();
                await LoadBookContentAsync();
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error reloading {FileName} after it changed on disk", _book.FileName);
            }
        }

        private async Task ReloadChaptersKeepingSelectionAsync()
        {
            var chapters = await Task.Run(() =>
                (_chapterListsService?.GetChapterList(_book.Index) ?? new List<DivTag>())
                    .Select(c => new DivTag(c.Id, c.Heading, c.IndentLevel)).ToList());

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                var selectedId = SelectedChapter?.Id;
                // Replacing the list and the selection must not navigate: the position restore does that.
                _updatingChapterFromScroll = true;
                try
                {
                    Chapters.Clear();
                    foreach (var chapter in chapters)
                    {
                        chapter.BookScript = _bookScript;
                        Chapters.Add(chapter);
                    }
                    HasChapters = chapters.Count > 0;
                    SelectedChapter = Chapters.FirstOrDefault(c => c.Id == selectedId) ?? Chapters.FirstOrDefault();
                }
                finally
                {
                    _updatingChapterFromScroll = false;
                }
            });
        }

        private async Task LoadChaptersAsync()
        {
            // Load chapters from ChapterListsService
            var chapters = await Task.Run(() =>
            {
                if (_chapterListsService == null)
                    return new List<DivTag>();
                    
                var originalChapters = _chapterListsService.GetChapterList(_book.Index) ?? new List<DivTag>();
                
                // Create a deep copy of the chapter list to prevent mutating the global static cache.
                // This is the fix for the chapter list corruption bug.
                return originalChapters.Select(c => new DivTag(c.Id, c.Heading, c.IndentLevel)).ToList();
            });
            
            // Update UI properties on UI thread
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                Chapters.Clear();
                foreach (var chapter in chapters)
                {
                    // Set the script for proper display conversion
                    chapter.BookScript = _bookScript;
                    Chapters.Add(chapter);
                }
                HasChapters = chapters.Count > 0;
                
                // Set the first chapter as selected by default
                if (chapters.Count > 0 && SelectedChapter == null)
                {
                    SelectedChapter = Chapters.First();
                    _logger.Debug("Set default selected chapter: {ChapterId} - {ChapterHeading}", SelectedChapter.Id, SelectedChapter.Heading);
                }
                
                _logger.Debug("Loaded chapters: {ChapterCount} chapters for book {FileName}", chapters.Count, _book.FileName);
            });
        }

        // The book div the Links menu was last worked out for: the menu depends on it, since a text reached from
        // vin06t inside vin3 is the Pācittiya's, not the Pārājika's.
        private string? _linksBookDiv;
        private bool _linksRequested;
        // Counts refreshes, so that one overtaken by a later one (the reader crossed into another book div while the
        // files were being read) does not put its older menu up.
        private int _linksGeneration;

        /// <summary>
        /// The items of the toolbar's Links menu: every text this one is linked to, as <see cref="BookLinks"/> works them
        /// out from <see cref="Books.Commentaries"/> for the book div being read (#174). [fsnow, 2026-12-17] "let's make
        /// the same change for the Mula/Attha/Tika buttons. It will be called "Links". The same available/enabled links
        /// will be listed in the manu" (#1214)
        /// </summary>
        internal async Task RefreshLinkItemsAsync()
        {
            var bookDiv = CurrentBookDiv;
            // Recorded before the work, so the paragraph updates that arrive meanwhile do not start it again.
            _linksBookDiv = bookDiv;
            _linksRequested = true;
            var generation = System.Threading.Interlocked.Increment(ref _linksGeneration);
            var booksDir = GetBooksDirectory();
            IReadOnlyList<LinkEntry> entries;
            try
            {
                entries = await Task.Run(() => LinkedTexts.Links(booksDir).For(_book.FileName, bookDiv));
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Working out the Links menu for {FileName}", _book.FileName);
                entries = Array.Empty<LinkEntry>();
            }

            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (generation != System.Threading.Volatile.Read(ref _linksGeneration)) return;
                LinkItems.Clear();
                foreach (var entry in entries)
                {
                    var e = entry;
                    LinkItems.Add(new LinkItem(e, ReactiveCommand.CreateFromTask(() => OpenLinkAsync(e))));
                }
                HasLinkedBooks = LinkItems.Count > 0;
            });
        }

        // The reader moved into another book div: the menu may offer other texts there.
        private void RefreshLinkItemsIfBookDivChanged()
        {
            if (_linksRequested && CurrentBookDiv != _linksBookDiv)
                _ = RefreshLinkItemsAsync();
        }

        /// <summary>
        /// Opens a linked text where the reader is: the same section and paragraph when the target has them, as
        /// <see cref="LinkLanding"/> works out, choosing among the text's files the one that holds the paragraph. (#174)
        /// </summary>
        private async Task OpenLinkAsync(LinkEntry entry)
        {
            try
            {
                var booksDir = GetBooksDirectory();
                var number = LeadingNumber(CurrentParagraph);
                var section = CurrentSection;
                var bookDiv = CurrentBookDiv;
                var stale = bookDiv != _linksBookDiv;
                var own = _markers;
                var myanmarPage = MyanmarPage;
                var myanmarDiv = DivisionFor(PageEdition.Myanmar);
                var (target, anchor) = await Task.Run(() =>
                    LandingOf(booksDir, _book.FileName, entry, number, section, bookDiv, stale, own, myanmarPage, myanmarDiv));

                var book = Books.Inst.FirstOrDefault(b => b.FileName == target.File);
                if (book is null)
                {
                    _logger.Warning("Links: no book {File}", target.File);
                    return;
                }
                _logger.Information("Links: {Label} from {From} ¶{Para} ({Section}) opens {To} at {Anchor}",
                    entry.Label, _book.FileName, CurrentParagraph, section ?? "-", target, anchor ?? "(top)");
                OpenBookRequested?.Invoke(book, anchor);
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error opening linked text {Label}", entry.Label);
            }
        }

        /// <summary>
        /// Which text of <paramref name="entry"/> a link opens and where, for a reader of <paramref name="file"/> at ¶
        /// <paramref name="number"/> in <paramref name="section"/>. (#174, #1269)
        /// </summary>
        internal static (LinkText Target, string? Anchor) LandingOf(string? booksDir, string file, LinkEntry entry, int? number,
            string? section, string? bookDiv, bool stale, BookMarkers? own, string myanmarPage, string? myanmarDiv)
        {
            // The menu was built for another book div (the reader crossed into one and the refresh has not
            // finished): the same item, worked out for where the reader is now.
            var links = LinkedTexts.Links(booksDir);
            if (stale && links.For(file, bookDiv)
                    .FirstOrDefault(e => e.Level == entry.Level && e.Name == entry.Name) is { } current)
                entry = current;
            if (!links.ByNumber(file, bookDiv, entry)) number = null;
            var sections = section is null || own is null
                ? new List<string>()
                : own.EnclosingDivs(section).Reverse().ToList();
            if (section != null && sections.Count == 0) sections.Add(section);
            var targets = new List<(LinkText, BookMarkers)>();
            foreach (var t in entry.Targets)
                if (LinkedTexts.MarkersOf(booksDir, t.File) is { } m) targets.Add((t, m));
            if (targets.Count == 0) return (entry.Targets[0], entry.Targets[0].Div);
            if (sections.Count > 0
                && Books.LinkToEndOfSection.TryGetValue(new LinkText(file, sections[0]).ToString(), out var end))
                return LinkLanding.EndOf(targets, end);
            // A pair that goes by chapter (Books.LinkByChapter): the reader's text is the work they are in
            // (abh06t#abh06t_1; above the first paragraph, the work the current page is in) or the whole file
            // (vin08t).
            int? chapter = null;
            if (targets.Count == 1 && own is not null)
                foreach (var div in (bookDiv ?? myanmarDiv) is { } work ? new string?[] { work, null } : new string?[] { null })
                {
                    var mine = new LinkText(file, div).ToString();
                    if (!LinkLanding.GoesByChapter(mine, targets[0].Item1.ToString(), Books.LinkByChapter)) continue;
                    if (ReaderPosition(own, myanmarPage, myanmarDiv, number, bookDiv) is int pos)
                        chapter = LinkLanding.ChapterAt(own, pos, div);
                    break;
                }
            return LinkLanding.Land(targets, number, sections, Books.LinkByOrder, chapter);
        }

        /// <summary>
        /// Where the reader is in the book's XML, for a link that goes by chapter (#174): the current Myanmar page's
        /// break, or, where the current paragraph's number occurs, its copy nearest that break. The page alone would
        /// put a reader below a chapter heading on the page where the chapter starts in the chapter before; the number
        /// alone repeats in these books. Null when the page has not resolved.
        /// </summary>
        internal static int? ReaderPosition(BookMarkers markers, string myanmarPage, string? myanmarDiv, int? number, string? bookDiv)
        {
            if (!Services.Ai.ReaderStateService.TryParsePage(myanmarPage, out int volume, out int page)) return null;
            int pagePos = markers.PositionOfPageIn(PageEdition.Myanmar, volume, page, myanmarDiv);
            if (pagePos < 0) return null;
            if (number is not int n) return pagePos;
            var copies = markers.AllParagraphs(n, bookDiv);
            return copies.Count == 0 ? pagePos : copies.MinBy(c => Math.Abs(c.Position - pagePos))!.Position;
        }

        // The paragraph number a readout starts with ("548" of "548-9"), or null.
        private static int? LeadingNumber(string? paragraph)
        {
            if (string.IsNullOrEmpty(paragraph)) return null;
            var digits = new string(paragraph.TakeWhile(char.IsAsciiDigit).ToArray());
            return int.TryParse(digits, out int n) ? n : null;
        }

        // Counts renders, so that one overtaken by a later render does not put its older page on screen (#1239:
        // the file watcher makes back-to-back reloads routine).
        private int _renderGeneration;

        private async Task LoadBookContentAsync()
        {
            var generation = System.Threading.Interlocked.Increment(ref _renderGeneration);
            await Dispatcher.UIThread.InvokeAsync(() => IsLoading = true);

            // #613: the face this render is ATTEMPTING, recorded before it starts and left alone however it
            // ends. The completion check below compares against this rather than against what the render
            // managed to apply — a render that failed must not read as a stale one, or it would re-post
            // itself forever against a book that cannot render at all.
            _attemptedBookFontFamily = BookFontResolver.Resolve(_settingsService, _bookScript);
            _bookFontRenderInFlight = true;

            try
            {
                var htmlContent = await GenerateHtmlContentAsync();
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    if (generation != System.Threading.Volatile.Read(ref _renderGeneration))
                    {
                        _logger.Debug("Render {Generation} was overtaken by a later one - not shown", generation);
                        return;
                    }
                    HtmlContent = htmlContent;
                    PageStatusText = "Content loaded";
                    EditionsRead(_editions);
                    // Initialize page references text
                    UpdatePageReferencesText();
                });
            }
            finally
            {
                // Cleared in the finally, so EVERY exit releases it — the previous design cleared an
                // equivalent flag at each return site and missed two of them. (#613, #612 review)
                _bookFontRenderInFlight = false;
                await Dispatcher.UIThread.InvokeAsync(() => IsLoading = false);
                RerenderIfTheFaceMovedUnderneathThisRender();
            }
        }

        /// <summary>
        /// The correction that makes a face change safe to miss. (#613)
        ///
        /// <para>
        /// A font event that arrives while a render is in flight is deliberately ignored — it cannot tell
        /// whether the render already covers it. This runs when that render finishes and asks the only
        /// question that settles it: is what we just rendered still what the settings say? Because it is
        /// asked after the fact it needs no knowledge of how many changes happened in between, which is
        /// exactly what comparing two point-in-time strings could not do. The book that was reverted to its
        /// original face mid-render — the reported bug — is simply a render whose answer is "no".
        /// </para>
        ///
        /// <para>
        /// It converges: the re-render records its own attempt, so a settled face makes the next answer
        /// "yes" and the chain stops. A failing render also answers "yes", since attempted is what it tried.
        /// </para>
        /// </summary>
        private void RerenderIfTheFaceMovedUnderneathThisRender()
        {
            var current = BookFontResolver.Resolve(_settingsService, _bookScript);
            if (!CompletedRenderIsStale(current, _attemptedBookFontFamily)) return;

            _logger.Information(
                "Book face for {Script} moved during the render ({Attempted} -> {Current}) - regenerating",
                _bookScript, _attemptedBookFontFamily ?? "(none)", current);

            _pendingPositionToken ??= _lastPositionToken;
            Dispatcher.UIThread.Post(async () => await LoadBookContentAsync());
        }

        /// <summary>
        /// Whether a font-settings event should start a render. Pure so it can be tested without a view
        /// model; the ordering problem it used to get wrong is handled by
        /// <see cref="RerenderIfTheFaceMovedUnderneathThisRender"/>, not here. (#613)
        /// </summary>
        /// <param name="renderInFlight">
        /// When true this returns false and the event is dropped ON PURPOSE — the in-flight render's
        /// completion check is what will notice, and it can compare against a settled value where this
        /// cannot.
        /// </param>
        internal static bool FaceChangeNeedsRender(string currentFace, string? renderedFace, bool renderInFlight) =>
            !renderInFlight && !string.Equals(currentFace, renderedFace, StringComparison.Ordinal);

        /// <summary>
        /// Whether a finished render is out of date: the face it ATTEMPTED is no longer the face the
        /// settings resolve to. Compared against the attempt rather than the result so that a failed render
        /// is not perpetually stale. (#613)
        /// </summary>
        internal static bool CompletedRenderIsStale(string currentFace, string? attemptedFace) =>
            !string.Equals(currentFace, attemptedFace, StringComparison.Ordinal);

        private async Task<string> GenerateHtmlContentAsync()
        {
            return await Task.Run(() =>
            {
                try
                {
                    // Get the books directory
                    var booksDir = GetBooksDirectory();
                    if (booksDir == null)
                    {
                        _logger.Error("Cannot load book - no valid XML directory configured");
                        return "<html><body><h3>Error: No XML directory configured</h3><p>Please configure a valid XML directory in Settings.</p></body></html>";
                    }
                    
                    // Load XML content
                    var xmlPath = Path.Combine(booksDir, _book.FileName);
                    _logger.Debug("Loading XML from: {XmlPath}", xmlPath);
                    
                    if (!File.Exists(xmlPath))
                    {
                        _logger.Warning("XML file not found: {XmlPath}", xmlPath);
                        return "<html><body><h1>Book file not found</h1><p>File: " + xmlPath + "</p></body></html>";
                    }

                    // Read raw XML content as string first
                    // The corpus XML is UTF-16-LE, so decode with Unicode (the FF FE BOM would
                    // override this anyway, but a BOM-less file must not decode as mojibake).
                    _logger.Debug("Reading raw XML content as string");
                    string xmlContent = File.ReadAllText(xmlPath, System.Text.Encoding.Unicode);

                    // Which page-numbering systems this book carries (#457, #541). Built from the RAW xml,
                    // before search highlighting rewrites it - markers are a fact about the book, and must
                    // not vary with whether the reader arrived here from a search.
                    var markers = BookMarkers.Build(xmlContent);
                    _editions = markers.Editions();
                    _bookCodes = markers.BookDivs();
                    _markers = markers;
                    // A reload can change the book divs, and with them the Links menu.
                    Dispatcher.UIThread.Post(RefreshLinkItemsIfBookDivChanged);
                    // Verses before the paragraph flag: HasPositionMarkers reads all three, and is null until
                    // the flag is set.
                    _verses = markers.Verses;
                    _hasParagraphNumbers = markers.HasParagraphs;
                    _logger.Debug("Page editions for {FileName}: {Editions}; paragraph numbers: {HasParagraphs}; " +
                        "verses numbered by the app: {Verses}",
                        _book.FileName, string.Join(",", _editions), _hasParagraphNumbers,
                        _verses?.Units.Count.ToString() ?? "none");

                    // Apply search highlighting to raw XML string if needed
                    if (_searchTerms?.Any() == true)
                    {
                        _logger.Debug("Applying search highlighting to raw XML - {TermCount} terms", _searchTerms.Count);
                        xmlContent = ApplySearchHighlightingToRawXml(xmlContent);
                    }

                    var xmlDoc = new XmlDocument();
                    
                    // Load the (potentially highlighted) XML content
                    _logger.Debug("Parsing XML content into document");
                    xmlDoc.LoadXml(xmlContent);
                    _logger.Debug("XML loaded successfully - root element: {RootElement}", xmlDoc.DocumentElement?.Name);

                    // Apply script conversion if needed - use ConvertBook for proper XML handling
                    if (_bookScript != Script.Devanagari)
                    {
                        _logger.Debug("Converting script - Devanagari to {Script}", _bookScript);
                        var convertedXml = ScriptConverter.ConvertBook(xmlDoc.OuterXml, _bookScript);
                        xmlDoc.LoadXml(convertedXml);
                    }

                    // An anchor at each verse the app numbers, so the page script can report the verse on
                    // screen. After highlighting and conversion, neither of which adds or removes a <p>. (#1193)
                    if (_verses is { } verses)
                        AddVerseAnchors(xmlDoc, verses);

                    // Update chapter display script after script conversion
                    Dispatcher.UIThread.Post(() =>
                    {
                        foreach (var chapter in Chapters)
                        {
                            chapter.BookScript = _bookScript;
                        }
                    });

                    // Apply XSL transformation
                    var xslPath = GetXslPath();
                    _logger.Debug("Using XSL file: {XslPath}", xslPath);

                    if (xslPath == null || !File.Exists(xslPath))
                    {
                        _logger.Error("Book stylesheet not found: {XslPath}", xslPath ?? "(unresolved)");
                        return "<html><body><h1>Stylesheet not found</h1><p>The book stylesheet could not be " +
                               "located in the application bundle.</p></body></html>";
                    }

                    var xslTransform = new XslCompiledTransform();
                    xslTransform.Load(xslPath);

                    // #42: the face is injected rather than baked into a per-script stylesheet. One
                    // stylesheet now serves every script — they differed only in this one line.
                    //
                    // Taken from the value the caller recorded rather than resolved again here, so what was
                    // ATTEMPTED and what was APPLIED cannot disagree — resolving twice would let a settings
                    // change land between them and render a face the completion check then believes is
                    // current. The fallback is unreachable in practice: LoadBookContentAsync sets this
                    // immediately before calling, and it is the only caller. (#613)
                    var bookFont = _attemptedBookFontFamily
                                   ?? BookFontResolver.Resolve(_settingsService, _bookScript);
                    var xslArgs = new XsltArgumentList();
                    xslArgs.AddParam("bookFontFamily", "", bookFont);
                    xslArgs.AddParam("bookFontFace", "", BundledBookFonts.FontFaceRule(_bookScript));
                    _logger.Debug("Book font for {Script}: {Font}", _bookScript, bookFont);

                    using var stringWriter = new StringWriter();
                    xslTransform.Transform(xmlDoc, xslArgs, stringWriter);

                    // Recorded only once the transform has SUCCEEDED, so a failed render does not leave the
                    // view believing it already shows this face — which would stop the next font event from
                    // retrying it. Also covers a book opened after a face change: it starts out in sync
                    // rather than regenerating on its first font event. (fable review)
                    _appliedBookFontFamily = bookFont;
                    
                    var htmlContent = stringWriter.ToString();
                    _logger.Debug("Generated HTML content - length: {Length}", htmlContent.Length);
                    
                    return htmlContent;
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Error generating HTML content");
                                        return $"<html><body><h1>Error loading book</h1><p>{ex.Message}</p><pre>{ex.StackTrace}</pre></body></html>";
                }
            });
        }

        /// <summary>
        /// The element the stylesheet turns into a verse's HTML anchor, <c>&lt;a name="cstverse-…"/&gt;</c>.
        /// Added to the document the reader renders, never to the corpus file. (#1193)
        /// </summary>
        internal const string VerseAnchorElement = "cstverse";

        /// <summary>
        /// Put an empty <see cref="VerseAnchorElement"/> at the start of the first line of each verse the app
        /// numbers, carrying the verse's anchor name. The verse is found by the index of its opening
        /// <c>&lt;p&gt;</c> among the book's <c>&lt;p&gt;</c> elements, which neither search highlighting nor
        /// script conversion changes, so the positions in the raw XML the numbering was built from still name
        /// the right elements here. Nothing visible is added; the rendered text is unchanged. (#1193)
        /// </summary>
        internal static int AddVerseAnchors(XmlDocument xmlDoc, GeneratedVerses verses)
        {
            var paragraphs = xmlDoc.GetElementsByTagName("p");
            int added = 0;
            foreach (var unit in verses.Units)
            {
                if (unit.ParagraphIndex >= paragraphs.Count) break;
                var anchor = xmlDoc.CreateElement(VerseAnchorElement);
                anchor.SetAttribute("name", verses.AnchorName(unit));
                paragraphs[unit.ParagraphIndex]!.PrependChild(anchor);
                added++;
            }
            return added;
        }

        private string ApplySearchHighlightingToRawXml(string xmlContent)
        {
            Log.Debug("[BookDisplay] ApplyHighlighting called with {Count} search terms (IPE format)", _searchTerms?.Count ?? 0);
            if (_searchTerms != null && _searchTerms.Any())
            {
                Log.Debug("[BookDisplay] IPE Search terms: [{Terms}]", string.Join(", ", _searchTerms));
                Log.Debug("[BookDisplay] DocId: {DocId}, Book: {FileName}", _docId, _book.FileName);
                if (_searchPositions != null && _searchPositions.Any())
                {
                    Log.Information("[BookDisplay] Using {Count} pre-computed positions with IsFirstTerm flags for two-color highlighting",
                        _searchPositions.Count);
                }
            }

            if (_searchTerms == null || !_searchTerms.Any())
            {
                Log.Debug("[BookDisplay] Skipping highlighting - no search terms");
                return xmlContent;
            }

            // Highlighting runs entirely off pre-computed postings offsets (_searchPositions), which
            // every book-open path supplies (search result, state restore, float/unfloat). The former
            // term-vector fallback here was retired with #55 when term vectors were dropped from the
            // index; both paths read the same Lucene offset data, so the positions path is equivalent
            // (and richer: two-color phrase/proximity). With no positions there is nothing to highlight.
            if (_searchPositions != null && _searchPositions.Any())
            {
                return ApplyHighlightingFromPositions(xmlContent);
            }

            Log.Debug("[BookDisplay] No pre-computed positions - nothing to highlight");
            return xmlContent;
        }

        /// <summary>
        /// Whether <paramref name="pos"/> sits between a &lt; and its matching &gt; — i.e. inside a tag rather
        /// than in text. (R8-6)
        ///
        /// <para>Scans back to the nearest angle bracket of each kind: a "&lt;" nearer than any "&gt;" means the
        /// last thing opened has not closed, so this position is inside markup. Bounded in practice by the
        /// distance to the previous tag, which in TEI is short.</para>
        /// </summary>
        /// <summary>
        /// Whether a highlight may be spliced around <c>xml[start..end)</c>: neither end inside a tag, the span not
        /// starting ON a tag, and nothing in it but text and <c>&lt;hi&gt;</c> markup (which the &lt;hi&gt;-crossing
        /// cases downstream handle). A current index only ever gives such spans - its tokenizer blanks all other
        /// markup - so this refuses only drifted offsets from a stale one, whose splice would make the document
        /// malformed (R8-6). The span test also closes cases the endpoint test alone missed: an end just after a
        /// '&gt;', and a span crossing "&lt;/p&gt;...&lt;p&gt;". (review of #1033)
        /// </summary>
        internal static bool IsSpliceableSpan(string xml, int start, int end)
        {
            if (start < 0 || end < start || end > xml.Length) return false;
            if (IsInsideTag(xml, start) || IsInsideTag(xml, end)) return false;
            if (start < xml.Length && xml[start] == '<' && !xml.AsSpan(start).StartsWith("<hi")) return false;

            var text = HiMarkup.Replace(xml.Substring(start, end - start), "");
            return text.IndexOf('<') < 0 && text.IndexOf('>') < 0;
        }

        private static readonly System.Text.RegularExpressions.Regex HiMarkup =
            new("</?hi\\b[^>]*>", System.Text.RegularExpressions.RegexOptions.Compiled);

        internal static bool IsInsideTag(string xml, int pos)
        {
            if (pos <= 0 || pos > xml.Length) return false;

            // pos is a BOUNDARY - between xml[pos-1] and xml[pos] - so only what comes before it decides. Looking
            // at xml[pos] as well made a word that ends exactly where a tag begins ("सम</hi>": the end offset is
            // the '<' of "</hi>") read as inside markup, and its highlight was skipped while the hit counter
            // still counted it. [fsnow], testing beta 8: a book with 5 hits for "sama" that "won't navigate to
            // hit 5 with Next or Last".
            int before = pos - 1;
            int lastOpen = xml.LastIndexOf('<', before);
            if (lastOpen < 0) return false;

            int lastClose = xml.LastIndexOf('>', before);
            return lastOpen > lastClose;
        }

        /// <summary>
        /// Apply highlighting using pre-computed TermPosition objects with IsFirstTerm flags (for phrase/proximity search)
        /// </summary>
        private string ApplyHighlightingFromPositions(string xmlContent)
        {
            try
            {
                Log.Information("[BookDisplay] ApplyHighlightingFromPositions: Using {Count} pre-computed positions", _searchPositions!.Count);

                // Sort positions by offset in REVERSE order (back to front) to avoid invalidating offsets
                var sortedPositions = _searchPositions.OrderByDescending(p => p.StartOffset).ToList();

                var sb = new StringBuilder(xmlContent);
                var hitIndex = sortedPositions.Count;

                foreach (var position in sortedPositions)
                {
                    // Get the actual text at this offset
                    var startOffset = position.StartOffset;
                    var endOffset = position.EndOffset;

                    if (startOffset < 0 || endOffset < startOffset || endOffset > xmlContent.Length)
                    {
                        Log.Warning("[BookDisplay] Invalid offset range: {Start}-{End} (xml length: {Length})",
                            startOffset, endOffset, xmlContent.Length);
                        continue;
                    }

                    // In range is not the same as in TEXT. An offset from an index that is stale relative to
                    // the file on disk - the corpus updated after the last incremental pass - lands wherever
                    // the old byte count put it, and splicing <hi> into the middle of "<p n=331>" makes the
                    // whole document malformed. LoadXml then throws and the reader gets "Error loading book"
                    // for a book that opens fine without a search. Skipping the one highlight degrades
                    // honestly instead. (R8-6)
                    //
                    // Testing the ENDPOINTS, not the span: a highlight legitimately contains whole tags, and
                    // the <hi>-crossing cases below exist to handle exactly that.
                    if (!IsSpliceableSpan(xmlContent, startOffset, endOffset))
                    {
                        Log.Warning("[BookDisplay] Skipping a highlight whose offsets land inside markup: " +
                                    "{Start}-{End}. The search index is likely stale for this book (R8-6)",
                            startOffset, endOffset);
                        continue;
                    }

                    // NOTE: CST4 uses +1 for Lucene offsets (see Search.cs:595, 676)
                    var highlightedText = xmlContent.Substring(startOffset, endOffset - startOffset);

                    // Check for existing <hi> tags in the highlighted text (tag crossing detection from CST4)
                    bool hasHiOpen = highlightedText.Contains("<hi");
                    bool hasHiClose = highlightedText.Contains("</hi");

                    // Determine highlight style based on IsFirstTerm flag
                    var rendValue = position.IsFirstTerm ? "hit" : "context";
                    var hiBoldOpen = "<hi rend=\"bold\">";
                    var hiHitOpen = position.IsFirstTerm
                        ? $"<hi rend=\"hit\" id=\"hit{hitIndex}\">"
                        : $"<hi rend=\"context\">";
                    var hiClose = "</hi>";

                    // Build the highlighted text based on tag crossing cases (from CST4 Search.cs:605-626)
                    string finalText;
                    if ((hasHiOpen && hasHiClose) || (!hasHiOpen && !hasHiClose))
                    {
                        // Normal case: no tag crossing or both tags present
                        finalText = hiHitOpen + highlightedText + hiClose;
                    }
                    else if (hasHiOpen)
                    {
                        // Word contains opening <hi> tag - close and reopen properly
                        finalText = hiHitOpen + highlightedText + hiClose + hiClose + hiBoldOpen;
                    }
                    else // hasHiClose
                    {
                        // Word contains closing </hi> tag - close first, then apply highlight
                        finalText = hiClose + hiHitOpen + hiBoldOpen + highlightedText + hiClose;
                    }

                    // Replace the text at this offset with highlighted version
                    sb.Remove(startOffset, endOffset - startOffset);
                    sb.Insert(startOffset, finalText);

                    Log.Debug("[BookDisplay] Applied {RendValue} highlight #{HitNum} at offset {Start}-{End}: '{Text}' (IsFirstTerm={IsFirst}, Word={Word})",
                        rendValue, hitIndex, startOffset, endOffset, highlightedText, position.IsFirstTerm, position.Word ?? "null");

                    hitIndex--;
                }

                var highlightedXml = sb.ToString();
                Log.Information("[BookDisplay] Successfully applied {Count} two-color highlights from positions", _searchPositions.Count);

                // Update hit count and status (count only first terms for navigation)
                var totalHits = _searchPositions.Count(p => p.IsFirstTerm);
                Dispatcher.UIThread.Post(() =>
                {
                    TotalHits = totalHits;
                    HasSearchHighlights = totalHits > 0;
                    if (totalHits > 0)
                    {
                        // Restore the hit the user was on (or 1 for a fresh open) — but ONLY when
                        // there is no live position yet: this pipeline re-runs on every re-render
                        // (script change), and ResolveRestoreHitIndex returns the launch-time saved
                        // index, which would clobber the hit the user has since navigated to
                        // ("4 of 4" snapping back to the restored "3 of 4"). (BOOK-7 follow-up)
                        if (CurrentHitIndex < 1 || CurrentHitIndex > totalHits)
                            CurrentHitIndex = ResolveRestoreHitIndex(totalHits);
                        UpdateHitStatusText();
                    }
                });

                return highlightedXml;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[BookDisplay] Error applying highlighting from positions");
                _logger.Error(ex, "Failed to apply highlighting from positions");
                return xmlContent;
            }
        }

        private void CollectTextNodes(XmlNode? node, List<XmlNode> textNodes)
        {
            if (node == null) return;

            if (node.NodeType == XmlNodeType.Text)
            {
                // Skip text nodes that are already inside highlighting elements
                var parent = node.ParentNode;
                if (parent?.Name == "hi" && parent.Attributes?["rend"]?.Value == "hit")
                    return;

                textNodes.Add(node);
            }
            else if (node.HasChildNodes)
            {
                foreach (XmlNode child in node.ChildNodes)
                {
                    CollectTextNodes(child, textNodes);
                }
            }
        }

        private string? GetBooksDirectory()
        {
            // Use the XML directory from settings if available
            if (_settingsService?.Settings?.XmlBooksDirectory is string xmlDir && !string.IsNullOrEmpty(xmlDir))
            {
                // Validate that the directory exists and contains at least one book file
                if (Directory.Exists(xmlDir))
                {
                    // Check for the first book file (s0101m.mul.xml)
                    var testFile = Path.Combine(xmlDir, "s0101m.mul.xml");
                    if (File.Exists(testFile))
                    {
                        return xmlDir;
                    }
                    else
                    {
                        _logger.Warning("XML directory '{Directory}' does not contain expected book file s0101m.mul.xml", xmlDir);
                    }
                }
                else
                {
                    _logger.Warning("XML directory '{Directory}' does not exist", xmlDir);
                }
            }
            
            // No valid XML directory configured
            _logger.Warning("No valid XML directory configured in settings");
            return null;
        }

        /// <summary>
        /// The book stylesheet, read straight from the application bundle. (#42)
        ///
        /// <para>
        /// There is now ONE stylesheet rather than fourteen: they differed only in the font-family line,
        /// which is injected as a transform parameter instead.
        /// </para>
        ///
        /// <para>
        /// It is also no longer copied to a user-editable directory. That was CST4 heritage, and the two
        /// things people edited it for — the font face and the text size — are now a setting (#42) and
        /// per-script zoom (#572). Worse, the copy was written once on first run and never refreshed, so
        /// every existing install was still rendering with whatever stylesheets shipped the day it was
        /// first launched: #574's changes had reached nobody. The stale directory is removed by the beta 6
        /// data migration.
        /// </para>
        /// </summary>
        private string? GetXslPath()
        {
            var xslDir = BundledResourceLocator.Resolve("xsl");
            if (xslDir == null)
            {
                _logger.Error("XSL directory not found in the bundle or development tree");
                return null;
            }
            return Path.Combine(xslDir, "tipitaka.xsl");
        }

        // Returns the saved hit to restore, clamped to [1, totalHits]; falls back to 1
        // for a fresh open (no saved index).
        private int ResolveRestoreHitIndex(int totalHits)
            => ClampRestoreHitIndex(_initialCurrentHitIndex, totalHits);

        /// <summary>
        /// Resolves a saved hit index against the book's real hit count.
        ///
        /// An out-of-range saved index clamps DOWN to the last hit rather than collapsing to 1, so this
        /// agrees with the viewport, which does its own <c>Math.Min(savedHit, total)</c> in
        /// <c>BookDisplayView.OnBookContentLoaded</c>. The two used to disagree: the reader scrolled to the
        /// last hit while the counter read "1 of M", and stepping to the next hit then started from the
        /// wrong place. Reachable from any caller supplying an index it didn't derive from the current
        /// result set — restored state, and <c>POST /v1/navigate</c> with a hit beyond the match count
        /// (whose clamping is already documented in llms.txt). (#441)
        ///
        /// Pure and static so it is directly testable — constructing a BookDisplayViewModel needs live services.
        /// </summary>
        internal static int ClampRestoreHitIndex(int? savedHitIndex, int totalHits)
        {
            if (totalHits <= 0) return 1;
            if (savedHitIndex is int saved && saved >= 1)
                return Math.Min(saved, totalHits);
            return 1;
        }

        private bool _isCurrentHitOnScreen = true;

        /// <summary>Whether the current search hit is in the viewport, as the book's 200ms status tick reports it.
        /// Starts true, so nothing is enabled before the first report.</summary>
        public bool IsCurrentHitOnScreen
        {
            get => _isCurrentHitOnScreen;
            private set => this.RaiseAndSetIfChanged(ref _isCurrentHitOnScreen, value);
        }

        internal void SetCurrentHitOnScreen(bool onScreen) =>
            Dispatcher.UIThread.Post(() =>
            {
                IsCurrentHitOnScreen = onScreen;
                if (onScreen) HitJumpPending = false;
            });

        /// <summary>
        /// The reader just jumped to a hit and the status tick has not yet seen it on screen. The last captured
        /// position is from before the jump, so a tab switch in that moment must return to the hit, not to it.
        /// Cleared by the first report of the hit on screen. (review of #1032)
        /// </summary>
        internal bool HitJumpPending { get; private set; }

        /// <summary>First/Last are enabled for a single hit only while it is off screen. (#1032)</summary>
        internal static bool CanReturnToSingleHit(bool hasSearchHighlights, int totalHits, bool currentHitOnScreen) =>
            hasSearchHighlights && totalHits == 1 && !currentHitOnScreen;

        private void NavigateToFirstHit()
        {
            // Check if we have search highlights
            if (!HasSearchHighlights || TotalHits <= 0) return;
            
            Dispatcher.UIThread.Post(() =>
            {
                CurrentHitIndex = 1;
                UpdateHitStatusText();
                HitJumpPending = true;
                NavigateToHighlightRequested?.Invoke(CurrentHitIndex);
                PageStatusText = $"Navigated to first hit: hit_1";
            });
        }

        private void NavigateToPreviousHit()
        {
            // Check if we can navigate to previous hit
            if (CurrentHitIndex <= 1) return;
            
            Dispatcher.UIThread.Post(() =>
            {
                CurrentHitIndex--;
                UpdateHitStatusText();
                HitJumpPending = true;
                NavigateToHighlightRequested?.Invoke(CurrentHitIndex);
                PageStatusText = $"Navigated to hit: hit_{CurrentHitIndex}";
            });
        }

        private void NavigateToNextHit()
        {
            // Check if we can navigate to next hit
            if (CurrentHitIndex >= TotalHits) return;
            
            Dispatcher.UIThread.Post(() =>
            {
                CurrentHitIndex++;
                UpdateHitStatusText();
                _logger.Debug("NavigateToNextHit - index {Index}", CurrentHitIndex);
                HitJumpPending = true;
                NavigateToHighlightRequested?.Invoke(CurrentHitIndex);
                PageStatusText = $"Navigated to hit: hit_{CurrentHitIndex}";
            });
        }

        private void NavigateToLastHit()
        {
            // Check if we have search highlights
            if (!HasSearchHighlights || TotalHits <= 0) return;
            
            Dispatcher.UIThread.Post(() =>
            {
                CurrentHitIndex = TotalHits;
                UpdateHitStatusText();
                HitJumpPending = true;
                NavigateToHighlightRequested?.Invoke(CurrentHitIndex);
                PageStatusText = $"Navigated to last hit: hit_{TotalHits}";
            });
        }

        private void ExecuteCopy()
        {
            _logger.Debug("*** EXECUTE COPY COMMAND CALLED ***");
            // Signal the view to execute copy directly
            NavigateToHighlightRequested?.Invoke(-1); // Use -1 as a special signal for copy
        }

        private void ExecuteSelectAll()
        {
            _logger.Debug("*** EXECUTE SELECT ALL COMMAND CALLED ***");
            // Signal the view to execute select all directly
            NavigateToHighlightRequested?.Invoke(-2); // Use -2 as a special signal for select all
        }

        /// <summary>
        /// Show source PDF for the current book at the current Myanmar page.
        /// Downloads PDF from SharePoint and displays in a dockable tab.
        /// </summary>
        // Queue-intent entry point for View Source (keystroke / menu / JS paths). During a fast UI sequence
        // the target Myanmar page may not be resolved yet (MyanmarPage == "*"), which greys the ShowSource
        // commands (#54) — so a shortcut pressed in that window silently no-ops. Instead: fire immediately if
        // the page is known, else remember the request and fire it once MyanmarPage resolves. (The toolbar
        // buttons stay bound to the gated commands, so they still visibly grey out as before.)
        // Distinct editions requested while the page was unresolved (deduped, request order preserved), plus
        // the single wait-subscription that flushes them once MyanmarPage resolves. Both editions open if the
        // user pressed Cmd+E and Cmd+Shift+E before resolution.
        private readonly List<Sources.SourceType> _pendingSourceRequests = new();
        private IDisposable? _pendingSourceSubscription;

        // secondary=false → the book's first source (Cmd+E), in the order of Sources' editions table.
        // secondary=true  → its second source (Shift+Cmd+E), else a no-op. Others are in the Sources menu.
        public void RequestShowSource(bool secondary)
        {
            var sources = Sources.Inst.GetAvailableSources(_book.FileName);
            var index = secondary ? 1 : 0;
            if (index >= sources.Count)
            {
                _logger.Debug("View Source ({Which}) requested but the book has no such source",
                    secondary ? "secondary" : "primary");
                return;
            }
            var sourceType = sources[index];
            if (SourcePagesKnown(new[] { sourceType }))
            {
                ShowSource(sourceType);
                return;
            }

            // Not resolved yet: queue this edition (deduped) and arm one wait that flushes ALL pending once
            // the page lands, so requesting both editions before resolution opens both.
            if (!_pendingSourceRequests.Contains(sourceType))
                _pendingSourceRequests.Add(sourceType);

            if (_pendingSourceSubscription != null) return;   // already waiting; the list above will be flushed

            _pendingSourceSubscription = this.WhenAnyValue(x => x.MyanmarPage, x => x.OtherPage, x => x.Editions, (_, _, _) => true)
                .Where(_ => SourcePagesKnown(_pendingSourceRequests))
                .Take(1)   // auto-completes after the first resolved value
                .Subscribe(_ =>
                {
                    var pending = _pendingSourceRequests.ToList();
                    _pendingSourceRequests.Clear();
                    _pendingSourceSubscription?.Dispose();
                    _pendingSourceSubscription = null;
                    // MyanmarPage may be set off the UI thread; ShowSource mutates the dock layout. (BOOK-2)
                    Dispatcher.UIThread.Post(() =>
                    {
                        foreach (var t in pending) ShowSource(t);
                    });
                });
            _logger.Debug("View Source queued ({Source}) until its page resolves", sourceType);
        }

        // The status-bar page in an edition: the numbering a source's PDF counts in (Sources.Source.PageEdition,
        // #1100), and the position the Assistant falls back to before the page reports the anchors at the top of the
        // view (#1193, #1194).
        internal string PageFor(PageEdition edition) => edition switch
        {
            PageEdition.Vri => VriPage,
            PageEdition.Myanmar => MyanmarPage,
            PageEdition.Pts => PtsPage,
            PageEdition.Thai => ThaiPage,
            PageEdition.Other => OtherPage,
            _ => "*",
        };

        private static bool IsResolved(string page) => !string.IsNullOrEmpty(page) && page != "*";

        // The div of the text each edition's current page is in, in the tracker's order (VRI, Myanmar, PTS, Thai, other):
        // "" outside any book div. (#1205)
        private string[] _pageDivisions = { "", "", "", "", "" };

        /// <summary>
        /// The id of the book div that holds the current page in an edition, or null outside one. It tells apart texts
        /// in one book that each number their pages from 1, whose page markers are otherwise the same. (#1205)
        /// </summary>
        internal string? DivisionFor(PageEdition edition)
        {
            int i = edition switch
            {
                PageEdition.Vri => 0, PageEdition.Myanmar => 1, PageEdition.Pts => 2, PageEdition.Thai => 3,
                PageEdition.Other => 4, _ => -1,
            };
            return i >= 0 && _pageDivisions[i].Length > 0 ? _pageDivisions[i] : null;
        }

        // True when every one of these sources has a print page to open at. A volume with no scan has one too: its
        // tab shows a placeholder page (#546).
        private bool SourcePagesKnown(IEnumerable<Sources.SourceType> sourceTypes) =>
            sourceTypes.All(st =>
                Sources.Inst.GetSource(_book.FileName, st) is { } src
                && SourcePrintPage(PageFor(src.PageEdition), src.PageEdition, _editions) != null);

        /// <summary>
        /// The print page View Source opens a PDF at, or null if there is none yet: the current page in the
        /// numbering the PDF counts in ("123", or "3.10", volume 3 page 10, whose volume is <see cref="SourceVolume"/>).
        /// A book with no page markers at all opens at print page 1, the PDF's start page, rather than leaving
        /// the button greyed out for good: [fsnow, 2026-12-03] "View Source opens the PDF at its start page
        /// instead of greying out". Only once the book has been read (<paramref name="editions"/> not null);
        /// before that, an unresolved page means it has not resolved yet. A book with other markers but none in
        /// the PDF's numbering keeps the greyed button: that is a mapping in the wrong numbering (#1100), and
        /// opening page 1 would hide it. (#1179)
        /// </summary>
        internal static int? SourcePrintPage(string page, PageEdition edition, IReadOnlyList<PageEdition>? editions)
        {
            if (!IsResolved(page))
                return editions != null && editions.Count == 0 ? 1 : null;
            var number = page.Contains('.') ? page.Split('.')[1] : page;
            return int.TryParse(number, out int printPage) ? printPage : null;
        }

        /// <summary>
        /// The volume of a page, "3.10" → 3, or null when the page has no volume number or has not resolved. Books
        /// whose page numbers start over in each volume have a PDF and mapping for each volume (#546).
        /// </summary>
        internal static int? SourceVolume(string page)
        {
            if (!IsResolved(page) || !page.Contains('.'))
                return null;
            return int.TryParse(page.Split('.')[0], out int volume) ? volume : null;
        }

        private void ShowSource(Sources.SourceType sourceType)
        {
            var source = Sources.Inst.GetSource(_book.FileName, sourceType);
            if (source == null)
            {
                _logger.Warning("No {SourceType} source available for {BookFilename}", sourceType, _book.FileName);
                return;
            }

            // The current page in the numbering this PDF counts in: Myanmar for almost every book, ed="O"
            // for the Sīhaḷa books (#1100). Format is "123" (single volume) or "3.10" (volume.page).
            var page = PageFor(source.PageEdition);
            _logger.Information("ShowSource called - {Edition} page '{Page}', book: {Book}",
                source.PageEdition, page, _book.FileName);

            if (SourcePrintPage(page, source.PageEdition, _editions) is not int currentPage)
            {
                _logger.Warning("Cannot show source: {Edition} page not available or not parseable (current: {Page})",
                    source.PageEdition, page);
                return;  // Don't proceed with a default page: wait for the page to load
            }
            if (!IsResolved(page))
                _logger.Information("{Book} has no page markers; opening its source PDF at the start page (#1179)",
                    _book.FileName);
            // The volume picks the PDF (#546), and the text within it, for a book whose texts each number their pages
            // from 1 (#1205); a volume or text with no scan opens on a placeholder page.
            var volume = SourceVolume(page);
            var division = IsResolved(page) ? DivisionFor(source.PageEdition) : null;

            // The printed page goes to the PDF pane, which turns it into a PDF page once it knows which version
            // of the PDF it has: the mapping (#540) can differ between versions of a scan. (#1136)
            _logger.Information("Showing source PDF: {SourceType} for {BookFilename}, {Edition} page {Page} in {Division}",
                sourceType, _book.FileName, source.PageEdition, currentPage, division ?? "(no div)");

            // Request PDF window to be opened
            OpenPdfRequested?.Invoke(_book.FileName, sourceType, volume, division, currentPage);
        }

        private void UpdateHitStatusText()
        {
            if (TotalHits > 0)
            {
                HitStatusText = $"{CurrentHitIndex} of {TotalHits}";
            }
            else
            {
                HitStatusText = "";
            }
        }

        private void NavigateToChapter(DivTag chapter)
        {
            // Don't navigate if this change is coming from scroll position updates
            if (_updatingChapterFromScroll)
            {
                return;
            }
            
            _logger.Debug("Navigating to chapter: {ChapterId} - {ChapterHeading}", chapter.Id, chapter.Heading);
            
            // Navigate to the chapter anchor
            NavigateToChapterRequested?.Invoke(chapter.Id);
            
            PageStatusText = $"Chapter: {chapter.Heading.Trim()}";
        }

        // Page references functionality (ported from CST4 FormBookDisplay.cs line 387)
        public void CalculatePageStatus(int scrollTop)
        {
            // Port of CST4's CalculatePageStatus method
            // This will be called from JavaScript when scroll position changes
            Dispatcher.UIThread.Post(() =>
            {
                // For now, set placeholder values - will be updated when JavaScript bridge provides page anchors
                VriPage = "*";
                MyanmarPage = "*";
                PtsPage = "*";
                ThaiPage = "*";
                OtherPage = "*";
                
                UpdatePageReferencesText();
            });
        }
        
        private void UpdatePageReferencesText()
        {
            _logger.Debug("UpdatePageReferencesText called: {DisplayTitle}", DisplayTitle);
            
            // Only the systems this book actually carries (#541). The labels live in PageNumbering, which is
            // the seam localization (#26) replaces - not an interpolated string to go hunting for.
            var fields = PageNumbering.StatusFields(_editions, edition => edition switch
            {
                PageEdition.Vri => VriPage,
                PageEdition.Myanmar => MyanmarPage,
                PageEdition.Pts => PtsPage,
                PageEdition.Thai => ThaiPage,
                PageEdition.Other => OtherPage,
                _ => "*",
            }, CurrentParagraph,
            // Only a book the app numbers shows a verse field (#1193).
            // Above the first verse the readout is "before the first", and the bar shows the first verse.
            verse: _verses is null ? null
                : CurrentVerse == GeneratedVerses.BeforeFirstLabel && _verses.Units.Count > 0
                    ? _verses.Label(_verses.Units[0])
                    : CurrentVerse,
            passages: _verses is { AllVerse: false });
            if (fields.SequenceEqual(StatusFields)) return;
            var oldText = StatusBarFit.FullText(StatusFields);
            StatusFields = fields;
            
            _logger.Debug("StatusFields updated - {DisplayTitle}: '{OldText}' -> '{NewText}'", DisplayTitle, oldText, StatusBarFit.FullText(fields));
        }
        
        // Method to update page references from JavaScript bridge
        public void UpdatePageReferences(string vriPage, string myanmarPage, string ptsPage, string thaiPage, string otherPage,
            string? divisions = null)
        {
            _logger.Debug("UpdatePageReferences called - {DisplayTitle} - VRI: {VriPage}, Myanmar: {MyanmarPage}, PTS: {PtsPage}, Thai: {ThaiPage}, Other: {OtherPage}", DisplayTitle, vriPage, myanmarPage, ptsPage, thaiPage, otherPage);
            
            Dispatcher.UIThread.Post(() =>
            {
                _logger.Debug("UpdatePageReferences executing on UI thread: {DisplayTitle}", DisplayTitle);
                
                // Store the raw anchor name for position preservation
                CurrentVriAnchor = vriPage;
                
                var oldVri = VriPage;
                var oldMyanmar = MyanmarPage;
                var oldPts = PtsPage;
                var oldThai = ThaiPage;
                var oldOther = OtherPage;
                
                VriPage = ParsePage(vriPage);
                MyanmarPage = ParsePage(myanmarPage);
                PtsPage = ParsePage(ptsPage);
                ThaiPage = ParsePage(thaiPage);
                OtherPage = ParsePage(otherPage);
                _pageDivisions = ParseDivisions(divisions);
                
                _logger.Debug("Page values updated - {DisplayTitle} - VRI: {OldVri}->{VriPage}, Myanmar: {OldMyanmar}->{MyanmarPage}, PTS: {OldPts}->{PtsPage}, Thai: {OldThai}->{ThaiPage}, Other: {OldOther}->{OtherPage}", DisplayTitle, oldVri, VriPage, oldMyanmar, MyanmarPage, oldPts, PtsPage, oldThai, ThaiPage, oldOther, OtherPage);
                
                UpdatePageReferencesText();
                
                _logger.Debug("UpdatePageReferences completed: {DisplayTitle}", DisplayTitle);
            });
        }
        
        // Method to update current paragraph from JavaScript bridge
        /// <param name="section">The paragraph's deepest enclosing div's id, as the page reports it; "*" or empty when
        /// none encloses it. (#447 step 2)</param>
        public void UpdateCurrentParagraph(string paragraphAnchor, string? section = null)
        {
            _logger.Debug("UpdateCurrentParagraph called - {DisplayTitle} with: {ParagraphAnchor}", DisplayTitle, paragraphAnchor);
            
            Dispatcher.UIThread.Post(() =>
            {
                _logger.Debug("UpdateCurrentParagraph executing on UI thread: {DisplayTitle}", DisplayTitle);
                
                var oldParagraph = CurrentParagraph;
                
                // Store the raw paragraph anchor and parse it for display
                CurrentParagraph = ParseParagraph(paragraphAnchor);
                CurrentSection = string.IsNullOrEmpty(section) || section == "*" ? null : section;
                RefreshLinkItemsIfBookDivChanged();
                
                _logger.Debug("Paragraph updated - {DisplayTitle}: '{OldParagraph}' -> '{CurrentParagraph}'", DisplayTitle, oldParagraph, CurrentParagraph);
                
                UpdatePageReferencesText(); // Refresh the status bar
                
                _logger.Debug("UpdateCurrentParagraph completed: {DisplayTitle}", DisplayTitle);
            });
        }
        
        // Method to update current chapter from JavaScript bridge
        public void UpdateCurrentChapter(string chapterId)
        {
            Dispatcher.UIThread.Post(() =>
            {
                try
                {
                    // Use case-insensitive comparison for robustness against data source inconsistencies.
                    UpdateCurrentWork(chapterId);

                    var chapter = Chapters.FirstOrDefault(c => c.Id.Equals(chapterId, StringComparison.OrdinalIgnoreCase));

                    if (chapter != null && chapter != SelectedChapter)
                    {
                        _updatingChapterFromScroll = true;
                        SelectedChapter = chapter;
                        _logger.Debug("Updated selected chapter: {ChapterId} - {ChapterHeading}", chapter.Id, chapter.Heading);

                        // Post a subsequent, lower-priority action to reset the flag.
                        Dispatcher.UIThread.Post(() =>
                        {
                            _updatingChapterFromScroll = false;
                        }, DispatcherPriority.Background);
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error(ex, "Error updating current chapter");
                }
            });
        }
        
        // "vri,myanmar,pts,thai,other" from the page tracker, each the id of a book div or empty, in PageEdition order.
        internal static string[] ParseDivisions(string? divisions)
        {
            var result = new[] { "", "", "", "", "" };
            if (string.IsNullOrEmpty(divisions))
                return result;
            var parts = divisions.Split(',');
            for (int i = 0; i < result.Length && i < parts.Length; i++)
                result[i] = parts[i].Trim();
            return result;
        }

        /// <summary>
        /// Parse anchor name to display format (port of CST4's ParsePage method)
        /// Examples: 'V1.0023' -> '1.23', 'V0.0001' -> '1', 'V01234' -> '1.234'
        /// </summary>
        private string ParsePage(string anchorName)
        {
            if (string.IsNullOrEmpty(anchorName) || anchorName == "*")
                return "*";
                
            try
            {
                // Remove prefix (V, M, P, T, O)
                if (anchorName.Length > 1)
                {
                    string pageNumber = anchorName.Substring(1);
                    
                    // Handle format like "1.0023" -> "1.23" or "0.0001" -> "1"
                    if (pageNumber.Contains('.'))
                    {
                        string[] parts = pageNumber.Split('.');
                        string wholePart = parts[0];
                        string decimalPart = parts[1];
                        
                        // If leading digit is zero, strip "0." and any leading zeroes from decimal part
                        if (wholePart == "0")
                        {
                            return int.Parse(decimalPart).ToString();
                        }
                        else
                        {
                            // Strip leading zeroes from decimal part
                            int trimmedDecimal = int.Parse(decimalPart);
                            return $"{wholePart}.{trimmedDecimal}";
                        }
                    }
                    
                    return pageNumber;
                }
                
                return anchorName;
            }
            catch
            {
                return "*";
            }
        }
        
        /// <summary>
        /// Parse paragraph anchor to display format
        /// Examples: 'para123' -> '123', 'para548-9' -> '548'
        /// Note: For ranges, extracts the start number for CST4 compatibility
        /// </summary>
        private string ParseParagraph(string paragraphAnchor)
        {
            if (string.IsNullOrEmpty(paragraphAnchor) || paragraphAnchor == "*")
                return "*";
                
            try
            {
                // Remove 'para' prefix
                if (paragraphAnchor.StartsWith("para"))
                {
                    string para = paragraphAnchor.Substring(4); // Remove "para"
                    
                    // For ranges like "548-9", extract just the start number
                    // This matches CST4's ParseParaAnchor behavior
                    if (para.Contains("-"))
                    {
                        para = para.Substring(0, para.IndexOf('-'));
                    }
                    
                    return para; // Return start number: "548-9" → "548"
                }
                
                return paragraphAnchor;
            }
            catch
            {
                return "*";
            }
        }

        private void OnFontSettingsChanged(object? sender, EventArgs e)
        {
            // Chrome bindings: the hit counter, status bar and tab title.
            this.RaisePropertyChanged(nameof(CurrentScriptFontFamily));
            this.RaisePropertyChanged(nameof(CurrentScriptFontSize));

            // #42: the BOOK face is baked into the HTML at transform time, so unlike a chrome font it
            // cannot update in place — the document has to be regenerated. Only do so when THIS book's
            // face actually changed, or every book would re-render whenever any script's chrome font was
            // touched.
            var face = BookFontResolver.Resolve(_settingsService, _bookScript);
            if (!FaceChangeNeedsRender(face, _appliedBookFontFamily, _bookFontRenderInFlight)) return;

            _logger.Information("Book font for {Script} changed to {Face} - regenerating", _bookScript, face);

            // Carry the reading position across the reflow. A font change moves every anchor, and without
            // this the reader is thrown elsewhere in the book on each adjustment — the requirement #42
            // records, reusing the machinery the resize and zoom paths already use.
            _pendingPositionToken ??= _lastPositionToken;
            Dispatcher.UIThread.Post(async () => await LoadBookContentAsync());
        }

        // The face the currently rendered HTML was produced with — set only once a transform has succeeded.
        // Null until the first successful render. Read by the settings event to skip a render that would
        // change nothing; NOT used to decide staleness, which is what _attemptedBookFontFamily is for.
        private volatile string? _appliedBookFontFamily;

        // The face the in-flight (or most recent) render set out to produce, whatever became of it. (#613)
        private volatile string? _attemptedBookFontFamily;

        // Whether a render is running. Volatile because it is written from the render task and read by the
        // settings event on the UI thread; the same is true of the two faces above, which were plain fields
        // being handed between threads. (#613)
        private volatile bool _bookFontRenderInFlight;

        /// <summary>
        /// Releases this VM's reactive subscriptions and the FontService event subscription.
        /// Called by CstDockFactory when the book tab is permanently closed, or when the VM is
        /// replaced during float/unfloat. Idempotent. The View/WebView and its timers are owned
        /// by the recycled View, not disposed here.
        /// </summary>
        public void Dispose()
        {
            if (_disposed)
                return;
            _disposed = true;

            if (_fontService != null)
                _fontService.FontSettingsChanged -= OnFontSettingsChanged;

            if (_scriptService != null && _globalScriptChangedHandler != null)
                _scriptService.ScriptChanged -= _globalScriptChangedHandler;

            if (_bookFileWatcher != null && _bookFileChangedHandler != null)
                _bookFileWatcher.BookFileChanged -= _bookFileChangedHandler;

            // Releases the ZoomChanged subscription on the singleton zoom service (#618).
            _zoomReadout?.Dispose();

            _disposables.Dispose();
        }
    }

}