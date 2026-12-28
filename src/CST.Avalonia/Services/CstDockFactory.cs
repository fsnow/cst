using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Recycling.Model;
using Avalonia.Threading;
using Dock.Model.Core;
using Dock.Model.Controls;
using Dock.Model.Mvvm;
using Dock.Model.Mvvm.Controls;
using CST.Avalonia.ViewModels;
using CST.Avalonia.ViewModels.Dock;
using CST.Avalonia.Views;
using CST.Avalonia.Models;
using CST.Conversion;
using Microsoft.Extensions.DependencyInjection;
using Avalonia.Input;
using Serilog;

namespace CST.Avalonia.Services
{
    public class CstDockFactory : Factory
    {
        internal object? _context;   // the root layout; internal so tests can seed a handcrafted main tree (#494)
        private readonly ILogger _logger;

        // Store the user's desired main dock proportions (LeftTools / MainDocumentDock)
        // These start at 0.25/0.75 but can be adjusted by the user dragging the splitter
        private double _mainDockLeftProportion = 0.25;
        // Misnomer kept for the smaller diff: this is the DOCUMENT dock's proportion, which used to be the
        // rightmost thing in MainDock. Since #586 the assistant sits to its right and has its own field below.
        private double _mainDockRightProportion = 0.50;

        /// <summary>
        /// How wide the assistant column opens. Narrower than the tool rail on the left: that one holds a
        /// book tree whose entries are long canon paths, whereas this holds prose, which is easier to read in
        /// a narrow measure than a wide one — and every pixel it takes comes off the book. A starting point,
        /// not a verdict; the splitter beside it is the answer to disagreeing.
        /// </summary>

        // Typed references to two spine docks, set in CreateLayout, used to recreate the tool container
        // on demand (see EnsureLeftToolDock). Reference-stable: MainDock is protected and never removed.
        internal RootDock? _rootDock;
        internal ProportionalDock? _mainDock;

        // Track which books have Go To event subscriptions to prevent duplicates
        private readonly HashSet<string> _goToSubscribedBooks = new HashSet<string>();

        public CstDockFactory()
        {
            _logger = Log.ForContext<CstDockFactory>();

            // #621 Feed A: the dock model's own activation signal. Dock raises this from the ActiveDockable
            // SETTER (via InitActiveDockable), so one subscription here covers every dock in every window —
            // including docks created later by a split and by floating windows — without per-dock wiring.
            // It fires for user tab clicks, programmatic opens, layout restore, and the neighbour promotion
            // inside CloseDockable, which is what makes the next command after a close land in the same pane.
            //
            // Everything is recorded, tools included; the tracker's contract is that filtering happens on
            // read. A new document's Owner may not be set yet at its first activation, so a containment or
            // type test HERE would silently drop exactly the tab the user just opened.
            ActiveDockableChanged += (_, e) => DocumentTracker?.Note(e.Dockable, "dock-activation");

            // Whether any book is open, for the Assistant's four presets (#1137). Every event that can change it,
            // including the tool's own arrival when the assistant is switched on live, which is what gives a panel
            // built after the books its first value.
            ActiveDockableChanged += (_, _) => ScheduleBookPresence();
            DockableAdded += (_, _) => ScheduleBookPresence();
            DockableRemoved += (_, _) => ScheduleBookPresence();
            DockableClosed += (_, _) => ScheduleBookPresence();
            WindowClosed += (_, _) => ScheduleBookPresence();
            WindowRemoved += (_, _) => ScheduleBookPresence();
        }

        private bool _bookPresencePending;

        /// <summary>
        /// Tell the Assistant whether any book is open, once the dock has settled. (#1137)
        ///
        /// <para>Posted rather than computed in the handler: a close raises several of these events in a row, and
        /// partway through them the closing book can still be some dock's active dockable. One post per burst,
        /// read after the burst, sees the result.</para>
        ///
        /// <para>Only when the app is running and the assistant is switched on: a factory built by a test has no
        /// service provider, and resolving the panel while the assistant is off would build a panel nobody shows.</para>
        /// </summary>
        private void ScheduleBookPresence()
        {
            if (_bookPresencePending || App.ServiceProvider is null) return;
            _bookPresencePending = true;
            Dispatcher.UIThread.Post(() =>
            {
                _bookPresencePending = false;
                if (!AssistantEnabled()) return;
                if (App.TryGetService<AiAssistantViewModel>() is { } panel)
                    panel.HasOpenBook = AnyBookOpen;
            }, DispatcherPriority.Background);
        }

        private ActiveDocumentTracker? _documentTracker;

        /// <summary>
        /// Interaction history for window-level command targeting (#621). Resolved from the service locator
        /// rather than injected because this factory is constructed directly, in several places; settable so
        /// a test can observe the activation feed without an App.
        /// </summary>
        internal ActiveDocumentTracker? DocumentTracker
        {
            get => _documentTracker ??= App.TryGetService<ActiveDocumentTracker>();
            set => _documentTracker = value;
        }

        public override RootDock CreateLayout()
        {
            _logger.Debug("Creating dock layout");
            
            // Get ViewModels from the service provider
            // ViewModels ARE the tools now (ReactiveTool pattern) - no wrapper needed
            var openBookTool = App.ServiceProvider!.GetRequiredService<OpenBookDialogViewModel>();
            var searchTool = App.ServiceProvider!.GetRequiredService<SearchViewModel>();
            var dictionaryTool = App.ServiceProvider!.GetRequiredService<DictionaryViewModel>();
            // The assistant appears only when it is switched on. A panel for a feature the reader has not
            // enabled is an advertisement, and this one is worse than most: its buttons decline every request
            // with an explanation, which reads as four broken buttons. Settings shows and hides it live, so
            // ticking the box is the whole gesture. (#667)
            var assistantEnabled = AssistantEnabled();
            var assistantTool = assistantEnabled
                ? App.ServiceProvider!.GetRequiredService<AiAssistantViewModel>()
                : null;

            _logger.Debug("Created tools - OpenBook: {OpenBookType}, Search: {SearchType}",
                openBookTool.GetType().Name, searchTool.GetType().Name);
            _logger.Debug("OpenBookViewModel BookTree has {BookCount} items", openBookTool.BookTree.Count);

            // Create the book selection tool dock (left side)
            var leftToolDock = new ToolDock
            {
                Id = "LeftToolDock",
                Title = "Tools",
                ActiveDockable = openBookTool,
                // The assistant is the fourth tab when it is switched on. (#906)
                VisibleDockables = assistantTool is null
                    ? CreateList<IDockable>(openBookTool, searchTool, dictionaryTool)
                    : CreateList<IDockable>(openBookTool, searchTool, dictionaryTool, assistantTool),
                Alignment = Alignment.Left,
                GripMode = GripMode.Visible,
                CanDrag = true,
                CanDrop = true
            };
            // #91: persist the active tool tab on switch. Attached AFTER the ActiveDockable=openBookTool
            // initializer above, so the startup default doesn't spuriously overwrite the saved id.
            AttachLeftToolDockMonitor(leftToolDock);

            // Wrap ToolDock in ProportionalDock to enable docking indicators
            var leftTools = new ProportionalDock
            {
                Id = "LeftTools",
                Proportion = 0.25, // 25% of width
                Orientation = Orientation.Vertical,
                IsCollapsable = false,  // Like Notepad sample
                CanDrop = true,
                VisibleDockables = CreateList<IDockable>(leftToolDock)
            };

            // Create a permanent welcome document that prevents tab area collapse
            // WelcomeViewModel IS the document - no wrapper needed (ReactiveDocument pattern)
            // Font service injected rather than looked up later: DI is live here (this method already
            // resolves AiAssistantViewModel from it), and a document that reads a script font wants the
            // service from the start. (#836)
            var welcomeDocument = new WelcomeViewModel(
                new WelcomeUpdateService(), App.TryGetService<IFontService>());

            // Bring the Welcome tab forward only while real work runs (a full re-index or an XML download
            // reports progress), so it is visible instead of hidden behind a restored book tab. Routine
            // startup messages do NOT raise StartupWorkReported, so a fast startup never flashes the Welcome
            // tab over a restored book. App returns focus to the restored tab on StartupCompleted.
            // Self-limited (no-ops after CompleteStartup); defensive so a focus change can never break
            // startup. (#56)
            welcomeDocument.StartupWorkReported += () =>
                Dispatcher.UIThread.Post(() =>
                {
                    try { SetActiveDockable(welcomeDocument); }
                    catch (Exception ex) { Log.Debug(ex, "Could not focus Welcome tab on status update"); }
                });

            // Create document dock for book content (right side)
            var documentDock = new DocumentDock
            {
                Id = "MainDocumentDock",
                Title = "Documents",
                Proportion = 1.0 - 0.25,  // everything the tool rail does not take (#906)
                ActiveDockable = welcomeDocument,
                VisibleDockables = CreateList<IDockable>(welcomeDocument),
                CanCreateDocument = false, // Disable "+" button - books opened via "Select a Book" panel
                CanFloat = true, // Allow floating for multi-window support
                CanPin = false, // Prevent pinning
                CanClose = false, // Prevent closing the entire dock
                CanDrop = true,  // Allow dropping dockables here
                IsCollapsable = false // Prevent dock from collapsing
            };
            
            // Monitor collection changes
            if (documentDock.VisibleDockables is ObservableCollection<IDockable> observableCollection)
            {
                observableCollection.CollectionChanged += (sender, e) =>
                {
                    Log.Information("*** DOCUMENT COLLECTION CHANGED: Action={Action}, NewItems={NewCount}, RemovedItems={RemoveCount} ***", 
                        e.Action, e.NewItems?.Count ?? 0, e.OldItems?.Count ?? 0);
                    if (e.OldItems != null)
                    {
                        foreach (var item in e.OldItems)
                        {
                            Log.Information("*** REMOVED ITEM: {ItemType} {ItemId} ***", item?.GetType().Name, (item as IDockable)?.Id);

                            // NO STATE CLEANUP HERE, deliberately. A removal from this collection does not mean
                            // the book was closed: floating it, or dragging it to another split, removes it from
                            // this dock and adds it to another. Dock reuses the same removal for both, so this
                            // event cannot tell them apart — and deleting the saved state on a MOVE is why a
                            // floated or re-split book never came back on the next launch.
                            //
                            // CloseDockable is the only place that knows a close is a close, and it is reached
                            // by every genuine close path: the tab button, Cmd+W in either window kind,
                            // CloseBook(id), and closing a floating window that still holds books. (#623)
                        }
                    }
                    if (e.NewItems != null)
                    {
                        foreach (var item in e.NewItems)
                        {
                            Log.Information("*** ADDED ITEM: {ItemType} {ItemId} ***", item?.GetType().Name, (item as IDockable)?.Id);
                            
                            // Prevent Tools and ToolDocks from being added to DocumentDock
                            // This handles the center-drop case that bypasses SplitToDock
                            //
                            // ITool, not Tool. Every panel here is a ReactiveTool - ReactiveDockableBase
                            // implementing ITool - and none derives from Dock's Mvvm Tool class, so the
                            // concrete test never matched and this guard was dead for the exact case it
                            // was written for. The DOCK-7 rescue below gets this right. (R9-1, #886)
                            if (IsToolDockable(item as IDockable))
                            {
                                Log.Warning("*** Tool/ToolDock being added to DocumentDock - preventing tab docking ***");
                                // Remove it and float it instead
                                System.Threading.Tasks.Task.Run(async () =>
                                {
                                    await System.Threading.Tasks.Task.Delay(50); // Small delay to let UI update
                                    await global::Avalonia.Threading.Dispatcher.UIThread.InvokeAsync(() =>
                                    {
                                        var dockableItem = item as IDockable;
                                        if (dockableItem != null && observableCollection.Contains(dockableItem))
                                        {
                                            observableCollection.Remove(dockableItem);
                                            // Float the tool instead of losing it
                                            if (item is IDockable dockable)
                                            {
                                                FloatDockable(dockable);
                                                Log.Debug("*** Floated Tool/ToolDock instead of tab docking ***");
                                            }
                                        }
                                    });
                                });
                            }
                        }
                    }
                    
                    // SYNCHRONOUS cleanup when documents are removed - prevent empty areas from ever being visible
                    if (e.Action == NotifyCollectionChangedAction.Remove && e.OldItems?.Count > 0)
                    {
                        Log.Debug("*** SYNCHRONOUS cleanup triggered by document removal ***");
                        try
                        {
                            // Run cleanup synchronously FIRST to prevent any visibility of empty areas
                            CleanupEmptySplits();
                            Log.Debug("*** SYNCHRONOUS cleanup completed successfully ***");
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex, "*** ERROR in synchronous cleanup - scheduling async backup ***");
                        }
                        
                        // Also schedule async cleanup as backup in case synchronous cleanup missed something
                        Dispatcher.UIThread.Post(() =>
                        {
                            Log.Debug("*** ASYNC backup cleanup after document removal ***");
                            CleanupEmptySplits();
                        }, DispatcherPriority.Render);
                    }

                    // Only clean up empty splits in the main dock
                    // NOTE: We do NOT check for empty floating windows here because:
                    // - Main window tab operations (drag, close) shouldn't affect floating windows
                    // - Floating windows monitor their own collection changes (line ~1700)
                    // - CheckForEmptyFloatingWindows() during main dock changes causes floating windows
                    //   to disappear when their document references are temporarily null during cleanup
                    Log.Debug("*** Main dock collection changed - cleaning up empty splits ***");
                    CleanupEmptySplits();
                };
            }
            
            // Monitor ActiveDockable changes to save state when user switches tabs
            if (documentDock is INotifyPropertyChanged propertyChanged)
            {
                propertyChanged.PropertyChanged += (sender, e) =>
                {
                    if (e.PropertyName == nameof(documentDock.ActiveDockable))
                    {
                        Log.Debug("*** ACTIVE TAB CHANGED - Saving all book window states ***");
                        _ = SaveAllBookWindowStatesAsync();
                    }
                };
            }

            // Create splitter between left tool dock and document dock to enable resizing
            var splitter = new ProportionalDockSplitter
            {
                Id = "MainSplitter",
                Title = "MainSplitter"
            };

            // The assistant is a tab in the LEFT tool dock, not a column of its own. (#906)
            //
            // Moved here 2026-08-30 at the maintainer's request, from using the feature: two tool docks left
            // the documents at 0.57 of the window, and the books are what the application exists to show.
            // Four tabs fit the left rail's existing width, so the second column bought nothing. Reading side
            // by side is still a float or a drag away; it is simply no longer the default.
            //
            // Nothing here needs the CEF float protections that guard the book views: the assistant renders
            // in Avalonia controls, never in a WebView (AiAssistantPanel.axaml).

            // Create main proportional dock (horizontal split) with splitter for resizing
            var mainDock = new ProportionalDock
            {
                Id = "MainDock",
                Title = "Main",
                Orientation = Orientation.Horizontal,
                IsCollapsable = false,  // Like Notepad sample
                CanDrop = true,  // Allow dropping dockables here
                VisibleDockables = CreateList<IDockable>(leftTools, splitter, documentDock)
            };

            // Create inner root dock (window layout) with pinned dockables for edge drop indicators
            var windowLayout = (RootDock)CreateRootDock();
            windowLayout.Id = "WindowLayout";
            windowLayout.Title = "Window";
            windowLayout.IsCollapsable = false;
            windowLayout.ActiveDockable = mainDock;
            windowLayout.VisibleDockables = CreateList<IDockable>(mainDock);

            // Create outer root dock (like Notepad sample structure)
            var rootDock = (RootDock)CreateRootDock();
            rootDock.Id = "Root";
            rootDock.Title = "Root";
            rootDock.IsCollapsable = false;
            rootDock.ActiveDockable = windowLayout;
            rootDock.DefaultDockable = windowLayout;
            rootDock.VisibleDockables = CreateList<IDockable>(windowLayout);

            // Set the factory on all dockables
            SetFactory(rootDock);

            // Register the invariant spine by REFERENCE (see IsProtectedSpine). Only these exact
            // instances are protected from cleanup; framework-cloned docks that copy a spine id are not.
            _spineDocks.Clear();
            _spineDocks.AddRange(new IDockable[] { rootDock, windowLayout, mainDock, documentDock });
            _rootDock = rootDock;
            _mainDock = mainDock;

            _logger.Debug("Layout created - Root: {RootCount} dockables, Main: {MainCount}, LeftTool: {LeftCount}, Document: {DocCount}",
                rootDock.VisibleDockables?.Count ?? 0, mainDock.VisibleDockables?.Count ?? 0, 
                leftToolDock.VisibleDockables?.Count ?? 0, documentDock.VisibleDockables?.Count ?? 0);

            return rootDock;
        }

        private void SetFactory(IDockable dockable)
        {
            if (dockable is IDock dock)
            {
                dock.Factory = this;
                if (dock.VisibleDockables != null)
                {
                    foreach (var child in dock.VisibleDockables)
                    {
                        SetFactory(child);
                    }
                }
            }
            else
            {
                // Every dockable carries its factory. This used to be a type-switch over Tool/Document/
                // ReactiveDocument/ReactiveTool/Splitter, which silently missed BookDisplayViewModel — so
                // books ran with Factory == null and any factory-routed command on them no-opped (#110).
                dockable.Factory = this;
            }
        }

        // Required abstract members implementation - simplified for now
        public override IDictionary<IDockable, IDockableControl> VisibleDockableControls { get; } = new Dictionary<IDockable, IDockableControl>();
        public override IDictionary<IDockable, IDockableControl> TabDockableControls { get; } = new Dictionary<IDockable, IDockableControl>();
        public override IDictionary<IDockable, IDockableControl> PinnedDockableControls { get; } = new Dictionary<IDockable, IDockableControl>();
        public override IList<IDockControl> DockControls { get; } = new List<IDockControl>();
        public override ObservableCollection<IHostWindow> HostWindows { get; } = new ObservableCollection<IHostWindow>();


        public void EnableDragAndDropForDock(IDock dock)
        {
            // Enable drag and drop for this dock
            if (dock is DocumentDock documentDock)
            {
                _logger.Debug("Enabling drag/drop for DocumentDock: {DockId}", documentDock.Id);
            }
            
            // Recursively enable for child docks
            if (dock.VisibleDockables != null)
            {
                foreach (var dockable in dock.VisibleDockables)
                {
                    if (dockable is IDock childDock)
                    {
                        EnableDragAndDropForDock(childDock);
                    }
                }
            }
        }

        public void OpenBook(CST.Book book)
        {
            OpenBook(book, (string?)null);
        }

        public void OpenBook(CST.Book book, Script? bookScript)
        {
            OpenBook(book, null, bookScript);
        }

        public void OpenBook(CST.Book book, string? anchor)
        {
            OpenBook(book, anchor, null);
        }

        public void OpenBook(CST.Book book, string? anchor, Script? bookScript)
        {
            OpenBook(book, anchor, bookScript, null);
        }
        
        private static readonly object _searchOpenLock = new object();
        private static DateTime _lastSearchOpenTime = DateTime.MinValue;
        private static string? _lastSearchOpenedBook = null;
        
        // Returns TRUE when the book was actually opened, FALSE when the duplicate-suppression window
        // swallowed it — so a non-UI caller (the #187 present-tool) can't report a false success.
        // Record a genuine (user-initiated) book open into the recent-books MRU list (#44). Best-effort:
        // a failure here must never break opening a book. Session-RESTORE opens are excluded by the caller
        // (OpenBook only records when windowId == null, i.e. a fresh open, not a restored one).
        private static void TryRecordRecent(CST.Book book, string? anchor = null)
        {
            try
            {
                App.ServiceProvider?.GetService<RecentBooksService>()?.Record(book, anchor);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to record recent book {BookFile}", book?.FileName);
            }
        }

        public bool OpenBookInNewTab(CST.Book book, List<string> searchTerms, List<TermPosition> positions)
        {
            _logger.Information("Opening book from search: {BookFile} with {SearchTermCount} search terms and {PositionCount} positions",
                book.FileName, searchTerms.Count, positions.Count);

            // Additional duplicate prevention for search book opening
            lock (_searchOpenLock)
            {
                var now = DateTime.UtcNow;
                var timeSinceLastSearchOpen = now - _lastSearchOpenTime;

                // Prevent duplicate search opens of the same book within 2 seconds
                if (book.FileName == _lastSearchOpenedBook && timeSinceLastSearchOpen.TotalMilliseconds < 2000)
                {
                    _logger.Debug("Duplicate search book open prevented: {BookFile} (opened {TimeAgo}ms ago)", book.FileName, timeSinceLastSearchOpen.TotalMilliseconds);
                    return false;
                }

                _lastSearchOpenTime = now;
                _lastSearchOpenedBook = book.FileName;
            }

            TryRecordRecent(book);   // a search-result open is a genuine user open (#44)

            // Get required services from DI container
            var scriptService = App.ServiceProvider?.GetRequiredService<IScriptService>();
            var chapterListsService = App.ServiceProvider?.GetRequiredService<ChapterListsService>();
            var settingsService = App.ServiceProvider?.GetRequiredService<ISettingsService>();
            var fontService = App.ServiceProvider?.GetRequiredService<IFontService>();

            // Create BookDisplayViewModel with proper services and script
            // Generate unique ID for search results to allow multiple instances
            var searchGuid = Guid.NewGuid();
            var windowId = $"Search_{book.FileName}_{searchGuid:N}";

            var bookDisplayViewModel = new BookDisplayViewModel(
                book,
                searchTerms,  // Pass search terms for highlighting (in IPE format)
                null,         // anchor
                chapterListsService,
                settingsService,
                fontService,
                book.DocId,   // Pass DocId for Lucene offset lookup
                positions,    // NEW: Pass positions with IsFirstTerm flags for two-color highlighting
                windowId,     // Pass unique ID for search results
                this,         // Pass factory for float/unfloat operations
                initialBookScript: scriptService?.CurrentScript  // seed so the set below is a no-op (BOOK-3)
            );

            // Set the correct script after construction (a no-op given the seed; kept as a safety net)
            if (scriptService != null)
            {
                bookDisplayViewModel.BookScript = scriptService.CurrentScript;
                _logger.Debug("Set book script to: {Script} for search result", scriptService.CurrentScript);
            }

            // Add search icon to title for search results
            bookDisplayViewModel.Title = $"🔍 {bookDisplayViewModel.DisplayTitle}";

            // #39: drag-to-float is now safe (the SplitToWindow override disposes the live CEF browser
            // before the new window is built), so books stay floatable — CanFloat keeps its ctor default of
            // true. CanDrag allows tab reordering within a window.
            bookDisplayViewModel.CanDrag = true;

            // Search terms are already passed to BookDisplayViewModel constructor for highlighting

            // Wire ALL per-book handlers (Go To / Attha-Tika / View Source / title sync / script state)
            // through the one shared wiring point. The old inline copy here wired only a subset and
            // pre-added the id to _goToSubscribedBooks, permanently blocking the repair mechanism from
            // completing the wiring — View Source silently no-oped and titles went stale on script
            // change for search-opened books. (DOCK-4)
            EnsureBookEventSubscription(bookDisplayViewModel);

            _logger.Debug("Creating search document with ID: {DocumentId}", bookDisplayViewModel.Id);

            // BookDisplayViewModel is now a ReactiveDocument - add it directly to the dock
            var documentDock = FindDocumentDock();
            if (documentDock != null)
            {
                Log.Debug("*** ADDING SEARCH DOCUMENT TO LAYOUT: {DocumentId} ***", bookDisplayViewModel.Id);

                // Capture current proportions before adding document (preserves user adjustments)
                CaptureMainDockProportions();

                // A null collection would make the ?.Add a silent no-op and leave us reporting success with
                // no tab; treat it as the broken-layout failure it is. (fable)
                if (documentDock.VisibleDockables is not { } searchDockables)
                {
                    Log.Error("*** Document dock has no VisibleDockables collection - cannot add search document ***");
                    return false;
                }
                searchDockables.Add(bookDisplayViewModel);
                documentDock.ActiveDockable = bookDisplayViewModel;
                SetFactory(bookDisplayViewModel);
                LastOpenedDocumentId = bookDisplayViewModel.Id;
                Log.Information("*** SEARCH DOCUMENT ADDED SUCCESSFULLY. Total documents: {DocumentCount} ***", documentDock.VisibleDockables?.Count ?? 0);
                _logger.Debug("Added search document to layout: {DocumentId}", bookDisplayViewModel.Id);

                // Restore user's proportions (framework may have recalculated them)
                RestoreMainDockProportions();
            }
            else
            {
                Log.Error("*** NO DOCUMENT DOCK FOUND - Cannot add search document ***");
                _logger.Error("No document dock found for search document");
                return false;   // nothing was opened — don't let the caller report success (fable)
            }
            
            _logger.Debug("Search book opening completed");
            return true;
        }
        
        private static readonly object _regularOpenLock = new object();
        private static DateTime _lastRegularOpenTime = DateTime.MinValue;
        private static string? _lastRegularOpenedBook = null;
        
        // Returns TRUE when the book was actually opened, FALSE when the duplicate-suppression window
        // swallowed it — so a non-UI caller (the #187 present-tool) can't report a false success.
        public bool OpenBook(CST.Book book, string? anchor, Script? bookScript, string? windowId,
            List<string>? searchTerms = null, int? docId = null, List<TermPosition>? searchPositions = null,
            int? initialCurrentHitIndex = null, bool showFootnotes = true, bool showSearchTerms = true,
            ReadingPositionToken? initialPositionToken = null)
        {
            _logger.Information("Opening book: {BookFile} with anchor: {Anchor}, SearchTerms: {TermCount}, Positions: {PosCount}",
                book.FileName, anchor ?? "null", searchTerms?.Count ?? 0, searchPositions?.Count ?? 0);
            
            // Prevent duplicate opens from rapid event firing while still allowing intentional multiple copies
            // Only prevent if it's the exact same book with no specific windowId within a short timeframe
            if (windowId == null) // Only apply duplicate prevention to new opens, not state restoration
            {
                lock (_regularOpenLock)
                {
                    var now = DateTime.UtcNow;
                    var timeSinceLastOpen = now - _lastRegularOpenTime;
                    
                    // Prevent duplicate opens of the same book within 1 second (for rapid double-clicks/events).
                    // Keyed with the anchor: one file can hold several works, each its own tree entry (#1065).
                    var openKey = anchor == null ? book.FileName : book.FileName + "#" + anchor;
                    if (openKey == _lastRegularOpenedBook && timeSinceLastOpen.TotalMilliseconds < 1000)
                    {
                        _logger.Debug("Duplicate book open prevented: {BookFile} (opened {TimeAgo}ms ago)", book.FileName, timeSinceLastOpen.TotalMilliseconds);
                        return false;
                    }
                    
                    _lastRegularOpenTime = now;
                    _lastRegularOpenedBook = openKey;
                }

                // Record only fresh opens (windowId == null) — session RESTORE passes a windowId and must not
                // reshuffle the MRU on every launch. Inside this block so a duplicate open (returned above)
                // isn't recorded. (#44)
                TryRecordRecent(book, anchor);
            }

            var bookDisplayViewModel = CreateBookViewModel(book, anchor, bookScript, windowId, searchTerms, docId,
                searchPositions, initialCurrentHitIndex, showFootnotes, showSearchTerms, initialPositionToken);

            // Add to the document dock
            var added = AddDocumentToLayout(bookDisplayViewModel);
            if (added)
                LastOpenedDocumentId = bookDisplayViewModel.Id;

            // Don't save state immediately - let tab changes trigger state saving

            _logger.Debug("Book document created: {DocumentId} with title: {Title}", bookDisplayViewModel.Id, bookDisplayViewModel.Title);
            return added;   // no dock => nothing opened; don't report success (fable)
        }

        /// <summary>The id of the tab the last successful book open added: read right after the open, on the UI
        /// thread, by the local API to return a windowId (#1190).</summary>
        internal string? LastOpenedDocumentId { get; private set; }

        // A book's view model, configured and wired, not yet in any dock: shared by OpenBook and ReplaceBook.
        private BookDisplayViewModel CreateBookViewModel(CST.Book book, string? anchor, Script? bookScript,
            string? windowId, List<string>? searchTerms, int? docId, List<TermPosition>? searchPositions,
            int? initialCurrentHitIndex, bool showFootnotes, bool showSearchTerms,
            ReadingPositionToken? initialPositionToken)
        {
            // Allow multiple copies of the same book to be opened
            // This is useful for comparing the same text in different scripts
            
            // Create BookDisplayViewModel for the book content with proper script service
            var scriptService = App.ServiceProvider?.GetRequiredService<IScriptService>();
            var chapterListsService = App.ServiceProvider?.GetRequiredService<ChapterListsService>();
            var settingsService = App.ServiceProvider?.GetRequiredService<ISettingsService>();
            var fontService = App.ServiceProvider?.GetRequiredService<IFontService>();

            // Use the provided script or fall back to the current application setting. Computed BEFORE
            // construction so we can seed it into the VM and avoid the double load. (BOOK-3)
            Script targetScript = bookScript ?? scriptService?.CurrentScript ?? Script.Devanagari;

            // Pass search data if available (for state restoration with highlighting)
            // A restore passes the tab's saved id; keep it, so the selected tab can be found again at startup
            // (App.RestoreSelectedBookTab) and the book restored without the keyboard can be recognised. It was
            // passed as null here, so every restored book got a fresh id and the saved selection never matched:
            // [fsnow], testing beta 8: "The selected tab (book 185) is not getting the selection".
            // This was a regression: the feature's own commit (5f148f43, "Save selected tab") reused the saved id;
            // a later CEF workaround commit dropped it. Ids must stay unique - FindDockable, CloseDockable, the
            // state service's lookups by WindowId and RestoreSelectedBookTab all assume it - so an id already in
            // use, or an empty one (a hand-edited or corrupt state file), falls back to a fresh id. [observed]
            // Dock's ControlRecycling keys its cache by the view-model OBJECT (App.axaml does not set
            // TryToUseIdAsKey), so a restored id cannot hand one book's browser to another.
            var restoredId = !string.IsNullOrEmpty(windowId) && FindDockable(windowId) == null ? windowId : null;
            var bookDisplayViewModel = new BookDisplayViewModel(book, searchTerms, anchor, chapterListsService, settingsService, fontService, docId, searchPositions, restoredId, this, initialCurrentHitIndex, targetScript, initialPositionToken);

            // No-op given the seed above (avoids the second full pipeline run); kept as a safety net.
            bookDisplayViewModel.BookScript = targetScript;
            _logger.Debug("Set book script to: {ActualScript} (requested: {RequestedScript})", targetScript, bookScript?.ToString() ?? "null");

            // #224: apply restored per-book View toggles (default on for fresh opens). Set before the View
            // attaches, so ExecutePendingRestoration applies them on the first paint (no shown-then-hidden flash).
            bookDisplayViewModel.ShowFootnotes = showFootnotes;
            bookDisplayViewModel.ShowSearchTerms = showSearchTerms;

            // #39: drag-to-float is now safe (the SplitToWindow override disposes the live CEF browser
            // before the new window is created), so books stay floatable by drag — CanFloat keeps its ctor
            // default of true. CanDrag allows tab reordering within a window.
            bookDisplayViewModel.CanDrag = true;
            _logger.Debug("Book docking capabilities set: CanDrag={CanDrag}, CanFloat={CanFloat}",
                bookDisplayViewModel.CanDrag, bookDisplayViewModel.CanFloat);

            // Wire ALL per-book handlers (Go To / Attha-Tika / View Source / title sync / script state)
            // through the one shared wiring point, replacing this path's inline copy that had drifted
            // from the search path's. (DOCK-4)
            EnsureBookEventSubscription(bookDisplayViewModel);
            return bookDisplayViewModel;
        }

        /// <summary>
        /// Put another book in a book tab's place (the local API's windowId, #1190): the new tab goes into the same
        /// dock at the same position and is made active, THEN the old tab is closed the normal way. Inserting first
        /// keeps a floating window from emptying and closing in between; closing through CloseDockable disposes
        /// the old browser, so no live WebView is re-parented. The new tab has a new id, which the caller returns.
        /// Returns null when the old tab has no dock to go back into.
        /// </summary>
        internal BookDisplayViewModel? ReplaceBook(BookDisplayViewModel old, CST.Book book, string? anchor,
            Script? bookScript, List<string>? searchTerms, List<TermPosition>? searchPositions, int? hitIndex)
        {
            if (old.Owner is not IDock dock || dock.VisibleDockables is not { } dockables)
                return null;
            int index = dockables.IndexOf(old);
            if (index < 0)
                return null;

            var replacement = CreateBookViewModel(book, anchor, bookScript, null, searchTerms,
                searchTerms is { Count: > 0 } ? book.DocId : null, searchPositions, hitIndex,
                old.ShowFootnotes, old.ShowSearchTerms, null);
            dockables.Insert(index, replacement);
            replacement.Owner = dock;
            SetFactory(replacement);
            dock.ActiveDockable = replacement;
            CloseDockable(old);
            TryRecordRecent(book);   // after the close, so the new book is the latest entry
            _logger.Information("Replaced book tab {OldId} with {NewId} ({Book})", old.Id, replacement.Id, book.FileName);
            return replacement;
        }

        /// <summary>A book tab by its id, in any window. (#1190)</summary>
        internal BookDisplayViewModel? FindBookTab(string id) => FindDockable(id) as BookDisplayViewModel;

        /// <summary>A PDF tab by its id, in any window. (#1190)</summary>
        internal PdfDisplayViewModel? FindPdfTab(string id) => FindDockable(id) as PdfDisplayViewModel;

        /// <summary>Bring a tab to the front of its dock. (#1190)</summary>
        internal void ShowTab(IDockable dockable)
        {
            if (dockable.Owner is IDock dock)
                dock.ActiveDockable = dockable;
        }

        /// <summary>
        /// Every open book and PDF tab, in every window, with whether it is the front tab of its dock and whether
        /// it is in a floating window: the local API's <c>windows</c> listing (#1190).
        /// </summary>
        internal IReadOnlyList<(IDockable Tab, bool Front, bool Floating)> OpenTabs()
        {
            var result = new List<(IDockable, bool, bool)>();
            var mainDocks = FindAllDocumentDocksInLayout(_context as IDock);
            foreach (var dock in CollectAllBookDocks())
            {
                if (dock.VisibleDockables == null) continue;
                bool floating = !mainDocks.Contains(dock);
                foreach (var d in dock.VisibleDockables)
                    if (d is BookDisplayViewModel or PdfDisplayViewModel)
                        result.Add((d, dock.ActiveDockable == d, floating));
            }
            return result;
        }

        /// <summary>
        /// Opens a PDF source document for viewing.
        /// Downloads the PDF from SharePoint and displays it in a dockable tab.
        /// </summary>
        public void OpenPdf(string bookFilename, Sources.SourceType sourceType, int? volume, string? division, int printPage)
            => OpenPdf(bookFilename, sourceType, printPage, pdfPage: null, volume: volume, division: division);

        /// <summary>
        /// Open a book's source PDF at a printed page, or at <paramref name="pdfPage"/> as given when it is set
        /// (the local API, #1188). <paramref name="volume"/> picks the PDF of a book whose page numbers start over in
        /// each volume (#546), and <paramref name="division"/>, the id of the book div the page is in, the mapping of a
        /// text whose page numbers start over inside one volume (#1205). <paramref name="zoom"/> is a percentage, or
        /// null for the viewer's own zoom, and <paramref name="left"/> the position to show it at (#1261). Returns the pane, or null when the document
        /// dock could not take it.
        /// </summary>
        public PdfDisplayViewModel? OpenPdf(string bookFilename, Sources.SourceType sourceType, int printPage, int? pdfPage,
            string? sharePointPath = null, int? volume = null, string? division = null, double? zoom = null,
            double? left = null)
        {
            _logger.Information("Opening PDF for {BookFilename}, {SourceType}, volume {Volume}, div {Division}, print page {Page}, PDF page {PdfPage}",
                bookFilename, sourceType, volume, division, printPage, pdfPage);

            // Get SharePointService from DI
            var sharePointService = App.ServiceProvider?.GetService<ISharePointService>();

            // Create PdfDisplayViewModel
            var pdfViewModel = new PdfDisplayViewModel(
                bookFilename,
                sourceType,
                printPage,
                sharePointService,
                this,
                pdfPage: pdfPage,
                sharePointPath: sharePointPath,
                volume: volume,
                division: division,
                zoom: zoom,
                left: left
            );

            // Add to the document dock
            if (!AddDocumentToLayout(pdfViewModel))
                return null;

            _logger.Debug("PDF document created: {DocumentId} with title: {Title}", pdfViewModel.Id, pdfViewModel.Title);
            return pdfViewModel;
        }

        /// <summary>
        /// Every document dock that can hold a book, in the order the persisted tab order depends on: the
        /// main window's docks in tree-traversal order, then each floating window's, in HostWindows order.
        ///
        /// <para>
        /// The walk used to be <see cref="FindDocumentDock"/>, which returns the FIRST document dock in the
        /// main tree and nothing else — so a book that had been floated or dragged into a second split was
        /// never re-saved. Its entry survived (once the move-path deletes were removed) but froze at whatever
        /// was true when it left the original dock, which would have reopened it at a stale reading position
        /// and left its tab index permanently at zero. (#623)
        /// </para>
        /// </summary>
        internal List<DocumentDock> CollectAllBookDocks()
        {
            var docks = FindAllDocumentDocksInLayout(_context as IDock);
            foreach (var layout in GetFloatingLayouts())
                docks.AddRange(FindAllDocumentDocksInLayout(layout));
            return docks;
        }

        public async Task SaveAllBookWindowStatesAsync()
        {
            try
            {
                var docks = CollectAllBookDocks();
                if (docks.Count == 0) return;

                // Exactly ONE book may carry IsSelected: restore flattens every book into the main dock and
                // takes the LAST entry flagged true, so two of them would make the restored selection depend
                // on list order. The main dock's active document is the rule — it is the tab the user was
                // looking at in the window they were working in. (#623)
                var mainActive = FindDocumentDock()?.ActiveDockable;
                Log.Debug("*** Saving all book states across {DockCount} dock(s) - Active document: {ActiveId} ***",
                    docks.Count, mainActive?.Id ?? "none");

                // One flat counter across the whole walk. Per-dock indices plus a dock ordinal would buy
                // nothing while restore flattens everything, and when layout restoration does arrive it will
                // need dock IDENTITY rather than an ordinal — so half-building it now would be wasted.
                var tabIndex = 0;

                foreach (var dock in docks)
                {
                    if (dock.VisibleDockables == null) continue;

                    // Snapshot before iterating: there is an await inside the loop, and a concurrent dock
                    // drag/cleanup can modify VisibleDockables during it, throwing "Collection was modified".
                    foreach (var dockable in dock.VisibleDockables.ToList())
                    {
                        if (dockable is not BookDisplayViewModel bookDisplayViewModel ||
                            bookDisplayViewModel.Book == null)
                            continue;

                        // The snapshot can contain books closed since we started; don't touch their
                        // (possibly disposed) WebView state. (DOCK-3)
                        if (!dock.VisibleDockables.Contains(dockable))
                        {
                            Log.Debug("*** Skipping state save for {BookFileName} - closed before capture ***",
                                bookDisplayViewModel.Book.FileName);
                            continue;
                        }

                        // Capture final position before saving (ensures very latest scroll position is saved)
                        await bookDisplayViewModel.CaptureCurrentPositionAsync();

                        // The await above can span a tab close: RemoveBookWindowStateByWindowId has
                        // already run for that book, and saving now would re-ADD the removed state
                        // (UpdateBookWindowState is add-if-missing) — a ghost tab on next launch.
                        // Re-check against the LIVE collection, not the snapshot. (DOCK-3)
                        //
                        // Still required after #622, and arguably more so: CloseDockable is now the only
                        // thing that deletes book state, so a re-add here would never be corrected.
                        if (!dock.VisibleDockables.Contains(dockable))
                        {
                            Log.Debug("*** Skipping state save for {BookFileName} - closed during save loop ***",
                                bookDisplayViewModel.Book.FileName);
                            continue;
                        }

                        var isSelected = ReferenceEquals(dockable, mainActive);
                        SaveBookWindowState(bookDisplayViewModel.Book, bookDisplayViewModel, isSelected, tabIndex);
                        Log.Debug("*** Saved state for {BookFileName} - Tab: {TabIndex}, IsSelected: {IsSelected} ***",
                            bookDisplayViewModel.Book.FileName, tabIndex, isSelected);
                        tabIndex++;
                    }
                }

                PruneStateForVanishedBooks();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to save all book window states");
            }
        }

        /// <summary>
        /// Drops persisted entries whose book is in no dock, making the saved set DERIVED from what exists
        /// rather than maintained by removal events. (#624)
        ///
        /// <para>
        /// <b>Deliberately re-walks the docks instead of reusing the set the save loop just built.</b> That
        /// loop is interleaved with <c>await</c>s — a JS round-trip into CEF per book — so a book being
        /// dragged between docks can be transiently absent from every dock while it runs. Pruning against
        /// what that loop happened to see would delete precisely the book the user is moving, which is #623
        /// again in a new place and far harder to reproduce.
        /// </para>
        ///
        /// <para>
        /// <b>The re-walk and the removals are synchronous, with no <c>await</c> between them.</b> That is
        /// what makes this atomic with respect to dock mutations rather than merely likely to be right:
        /// Dock's moves run on the UI thread, so a walk that never yields cannot observe one half-finished.
        /// The thread check below is therefore a correctness guard, not defensive habit — off the UI thread
        /// the whole argument collapses, and skipping is the safe answer.
        /// </para>
        /// </summary>
        private void PruneStateForVanishedBooks()
        {
            if (!Dispatcher.UIThread.CheckAccess())
            {
                // Cannot establish the atomicity this depends on. CloseDockable still deletes on close, so
                // skipping costs nothing but a delayed cleanup.
                Log.Debug("*** Skipping book-state prune - not on the UI thread ***");
                return;
            }

            var stateService = App.ServiceProvider?.GetService<IApplicationStateService>();
            if (stateService == null) return;

            var live = CollectAllBookDocks()
                .SelectMany(d => d.VisibleDockables ?? Enumerable.Empty<IDockable>())
                .OfType<BookDisplayViewModel>()
                .Select(vm => vm.Id)
                .Where(id => !string.IsNullOrEmpty(id))
                .ToList();

            var vanished = BookStatePrune.Vanished(stateService.Current.BookWindows, live);
            if (vanished.Count == 0) return;

            foreach (var windowId in vanished)
            {
                Log.Information("*** Pruning book state for {WindowId} - no longer in any dock ***", windowId);
                stateService.RemoveBookWindowStateByWindowId(windowId);
            }
        }

        /// <param name="tabIndex">
        /// Position in the flat walk order, or null to derive it from the book's OWN owner dock. Null is for
        /// callers outside <see cref="SaveAllBookWindowStatesAsync"/>, which have no walk to count against —
        /// deriving it from <see cref="FindDocumentDock"/> instead would give every floated book the index it
        /// would have had in the main dock, which is nonsense. (#623)
        /// </param>
        private void SaveBookWindowState(CST.Book book, BookDisplayViewModel bookDisplayViewModel,
            bool? isSelected = null, int? tabIndex = null)
        {
            try
            {
                // Get the book index
                var booksList = Books.Inst.ToList();
                var bookIndex = booksList.IndexOf(book);

                if (bookIndex == -1)
                {
                    Log.Warning("Could not find book index for {BookFileName}", book.FileName);
                    return;
                }

                // Get the application state service
                var stateService = App.ServiceProvider?.GetRequiredService<IApplicationStateService>();
                if (stateService == null)
                {
                    Log.Warning("ApplicationStateService not available");
                    return;
                }

                // Use provided isSelected value or determine it dynamically
                var isSelectedValue = isSelected ?? (bookDisplayViewModel == FindDocumentDock()?.ActiveDockable);

                // From the book's OWN dock, not the main one — a book opened straight into a floating window
                // or a second split still gets a meaningful position among its siblings. Only relative order
                // survives to restore, so a raw IndexOf is enough; Welcome and PDF tabs occupying slots is
                // harmless for the same reason. (#623)
                var tabIndexValue = tabIndex
                    ?? (bookDisplayViewModel.Owner as IDock)?.VisibleDockables?.IndexOf(bookDisplayViewModel)
                    ?? 0;
                if (tabIndexValue < 0) tabIndexValue = 0;

                // Get the cached scroll position anchor for restoration on next startup
                // The anchor is updated every 200ms by the scroll timer and persists in the ViewModel
                string? currentAnchor = bookDisplayViewModel.LastCapturedAnchor;
                Log.Information("Using cached scroll position anchor for {BookFileName}: {Anchor}",
                    book.FileName, currentAnchor ?? "null");

                // Create book window state using bookDisplayViewModel.Id as WindowId
                var bookWindowState = new BookWindowState
                {
                    WindowId = bookDisplayViewModel.Id,
                    BookIndex = bookIndex,
                    BookFileName = book.FileName,
                    BookScript = bookDisplayViewModel.BookScript,
                    SearchTerms = bookDisplayViewModel.SearchTerms ?? new List<string>(),
                    DocId = bookDisplayViewModel.DocId,
                    SearchPositions = bookDisplayViewModel.SearchPositions ?? new List<TermPosition>(),
                    CurrentAnchor = currentAnchor, // Save scroll position for restoration (coarse fallback)
                    ReadingPosition = bookDisplayViewModel.LastPositionToken, // #434 exact reading position (preferred)
                    CurrentHitIndex = bookDisplayViewModel.CurrentHitIndex, // Save which search hit was active
                    TotalHits = bookDisplayViewModel.TotalHits,
                    TabIndex = tabIndexValue,
                    IsSelected = isSelectedValue,
                    ShowFootnotes = bookDisplayViewModel.ShowFootnotes,
                    ShowSearchTerms = bookDisplayViewModel.ShowSearchTerms
                };

                // Update the state
                stateService.UpdateBookWindowState(bookWindowState);

                Log.Information("Saved book window state for {BookFileName} (index {BookIndex})", book.FileName, bookIndex);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to save book window state for {BookFileName}", book.FileName);
            }
        }

        /// <summary>
        /// The numbering system the reader last navigated with, or null if they never have. (#844)
        ///
        /// <para>Stored as the enum's NAME, so a value this build does not know - a state file written by
        /// one that knew a system this one does not - comes back as "no preference" rather than as a wrong
        /// one. TryParse is case-SENSITIVE for names, and only this code writes the file, so the only way
        /// to reach the odd corners (a bare number, a comma-separated pair) is to hand-edit it; those parse
        /// to an undefined enum value that Offers rejects every time, which lands in the same place.</para>
        /// </summary>
        private static NavigationType? ReadPreferredGoToNumbering()
        {
            try
            {
                var stored = App.ServiceProvider?.GetService<IApplicationStateService>()?
                    .Current.PreferredGoToNumbering;

                return string.IsNullOrEmpty(stored) ? null
                    : Enum.TryParse<NavigationType>(stored, out var type) ? type
                    : null;
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Could not read the preferred Go To numbering; opening on the book's default");
                return null;
            }
        }

        /// <summary>Records the system a successful Go To used, for the next one. (#844)</summary>
        private static void WritePreferredGoToNumbering(NavigationType type)
        {
            try
            {
                var stateService = App.ServiceProvider?.GetService<IApplicationStateService>();
                if (stateService is null) return;

                if (stateService.Current.PreferredGoToNumbering == type.ToString()) return;

                stateService.Current.PreferredGoToNumbering = type.ToString();
                _ = stateService.SaveStateAsync();
                Log.Information("Remembered Go To numbering: {Type}", type);
            }
            catch (Exception ex)
            {
                // A preference that fails to save costs the reader one re-selection. Never the navigation.
                Log.Warning(ex, "Could not remember the Go To numbering {Type}", type);
            }
        }

        private void UpdateBookScriptInState(string windowId, Script newScript)
        {
            try
            {
                var stateService = App.ServiceProvider?.GetRequiredService<IApplicationStateService>();
                if (stateService != null)
                {
                    stateService.UpdateBookWindowScript(windowId, newScript);
                    Log.Information("Updated book script in state for window {WindowId}: {Script}", windowId, newScript);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to update book script in state for window {WindowId}", windowId);
            }
        }

        // #224: persist the per-book Footnotes / search-highlight toggles when they change.
        private void UpdateBookViewFlagsInState(string windowId, bool showFootnotes, bool showSearchTerms)
        {
            try
            {
                var stateService = App.ServiceProvider?.GetRequiredService<IApplicationStateService>();
                if (stateService != null)
                {
                    stateService.UpdateBookWindowViewFlags(windowId, showFootnotes, showSearchTerms);
                    Log.Information("Updated book view flags in state for window {WindowId}: Footnotes={Foot} SearchTerms={Search}", windowId, showFootnotes, showSearchTerms);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to update book view flags in state for window {WindowId}", windowId);
            }
        }

        private void RemoveBookWindowState(string windowId)
        {
            try
            {
                var stateService = App.ServiceProvider?.GetRequiredService<IApplicationStateService>();
                if (stateService != null)
                {
                    stateService.RemoveBookWindowStateByWindowId(windowId);
                    Log.Information("Removed book window state for window {WindowId}", windowId);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Failed to remove book window state for window {WindowId}", windowId);
            }
        }

        public void CloseBook(string bookId)
        {
            var dockable = FindDockable(bookId);
            if (dockable == null)
            {
                _logger.Debug("CloseBook: no dockable found for {BookId}", bookId);
                return;
            }
            // Route through the real close path. CloseDockable removes by Owner (works whether the book is in the
            // main OR a floating window), disposes the CEF View before its window closes, clears the book window
            // state, and funnels the emptied-floating-window cleanup — none of which the old raw-remove path did.
            // NOTE for a future caller (an API/MCP "close book"): this mutates the dock model, so it must run on
            // the UI thread (which also makes the deferred empty-window close land after this returns). (#494)
            CloseDockable(dockable);
            if (FindDockable(bookId) != null)
                // Tripwire: base.CloseDockable declined the removal (e.g. CanClose=false, or a null Owner). (#494)
                _logger.Debug("CloseBook: {BookId} still present after CloseDockable (close declined)", bookId);
            else
                _logger.Debug("Closed book: {BookId}", bookId);
        }

        public WelcomeViewModel? GetWelcomeViewModel()
        {
            // WelcomeViewModel IS the document now (ReactiveDocument pattern)
            var welcomeDoc = FindDockable("WelcomeDocument");
            return welcomeDoc as WelcomeViewModel;
        }

        public void ShowWelcomeScreen()
        {
            // Activate the Welcome doc within the dock that actually owns it, rather than assuming the main
            // document dock — so it can never set ActiveDockable on a dock that doesn't contain it. (#494)
            var welcomeDoc = FindDockable("WelcomeDocument");
            if (welcomeDoc?.Owner is IDock ownerDock)
            {
                ownerDock.ActiveDockable = welcomeDoc;
                _logger.Debug("Welcome screen activated");
            }
        }

        public void HideWelcomeScreen()
        {
            // Welcome document is always present but can be deactivated
            // by switching to another document tab
            _logger.Debug("HideWelcomeScreen called (no action needed - switch to book tab instead)");
        }

        // Generic dockable finder - works for ReactiveDocument/ReactiveTool as well as Document/Tool
        // Search the main window's dock tree, then each floating window's — so close-by-id and lookups reach a
        // book that has been floated out, not just the main window. Mirrors FindParentDock(IDock). (#494)
        private IDockable? FindDockable(string id)
        {
            var roots = _context is IDock main
                ? new[] { main }.Concat(GetFloatingLayouts())
                : GetFloatingLayouts();
            foreach (var root in roots)
            {
                if (root.VisibleDockables == null) continue;
                foreach (var dockable in root.VisibleDockables)
                {
                    var found = FindDockableRecursive(dockable, id);
                    if (found != null) return found;
                }
            }
            return null;
        }

        // The floating windows' dock layouts. Overridable so tests can inject handcrafted layouts without a
        // real CstHostWindow (which needs an Avalonia platform the headless test host lacks). (#494)
        internal virtual IEnumerable<IDock> GetFloatingLayouts() =>
            HostWindows.OfType<CstHostWindow>().Select(w => w.Layout).OfType<IDock>();

        private IDockable? FindDockableRecursive(IDockable dockable, string id)
        {
            if (dockable.Id == id)
                return dockable;

            if (dockable is IDock dock && dock.VisibleDockables != null)
            {
                foreach (var child in dock.VisibleDockables)
                {
                    var found = FindDockableRecursive(child, id);
                    if (found != null) return found;
                }
            }
            return null;
        }
        
        private void ActivateDocument(IDockable dockable)
        {
            // Find the document dock containing this document and make it active
            var documentDock = FindDocumentDock();
            if (documentDock != null)
            {
                documentDock.ActiveDockable = dockable;
                _logger.Debug("Activated existing document: {DocumentId}", dockable.Id);
            }
        }

        // Returns TRUE when the document was actually added; FALSE when there is no document dock (e.g. the
        // layout spine is still being built), so callers can report an honest failure. (fable / #187)
        private bool AddDocumentToLayout(IDockable dockable)
        {
            var documentDock = FindDocumentDock();
            if (documentDock != null)
            {
                Log.Information("*** ADDING DOCUMENT TO LAYOUT: {DocumentId} ***", dockable.Id);

                // Capture current proportions before adding document (preserves user adjustments)
                CaptureMainDockProportions();

                // Debug: Check for duplicate IDs (this shouldn't happen but let's detect it)
                var existingWithSameId = documentDock.VisibleDockables?.Where(d => d.Id == dockable.Id).ToList();
                if (existingWithSameId?.Any() == true)
                {
                    Log.Error("*** ERROR: Document with ID {DocumentId} already exists {Count} times! ***",
                        dockable.Id, existingWithSameId.Count);
                    _logger.Error("Document with ID {DocumentId} already exists {Count} times", dockable.Id, existingWithSameId.Count);
                }

                // Same guard: a null collection must not be reported as a successful add. (fable)
                if (documentDock.VisibleDockables is not { } dockables)
                {
                    Log.Error("*** Document dock has no VisibleDockables collection - cannot add document ***");
                    return false;
                }
                dockables.Add(dockable);
                documentDock.ActiveDockable = dockable;
                SetFactory(dockable); // Ensure the document has the factory reference
                Log.Information("*** DOCUMENT ADDED SUCCESSFULLY. Total documents: {DocumentCount} ***", documentDock.VisibleDockables?.Count ?? 0);
                _logger.Debug("Added document to layout: {DocumentId}", dockable.Id);

                // Restore user's proportions (framework may have recalculated them)
                RestoreMainDockProportions();
                return true;
            }

            Log.Warning("*** WARNING: Could not find document dock to add book ***");
            _logger.Warning("Could not find document dock to add book");
            return false;
        }
        
        /// <summary>
        /// The active book document of EVERY book window — the main dock and each floating one. Read-only view
        /// for callers that need to know what the user is looking at rather than to drive it (surface B's
        /// context assembly, #593). UI thread only, like everything else here.
        ///
        /// <para>Floating layouts are included deliberately: a floated book can be the one being read, and the
        /// main dock alone would report the wrong book — or none at all when the only book is floated. This
        /// mirrors <c>FindDockable</c>, which was fixed for the same reason in #494. Returning ALL of them
        /// rather than a single "active" one is the honest shape: an API caller carries no focus signal, so
        /// deciding which window wins belongs to the caller, which can refuse.</para>
        /// </summary>
        public IEnumerable<BookDisplayViewModel> ActiveBookDocuments =>
            (_context is IDock main ? new[] { main }.Concat(GetFloatingLayouts()) : GetFloatingLayouts())
                .Select(layout => FindDocumentDockInLayout(layout)?.ActiveDockable)
                .OfType<BookDisplayViewModel>();

        /// <summary>
        /// Whether a book is open in any tab of any window — the front tab or not, any split, any floating window.
        /// (#1137)
        ///
        /// <para>Not <see cref="ActiveBookDocuments"/>, which sees only the front tab of each window's first
        /// document dock: a book with its source PDF or the Welcome tab in front of it, or in a second split, is
        /// absent from that list and still open. [fsnow, 2026-11-19] "Other buttons should grey out if no books are
        /// open." UI thread only.</para>
        /// </summary>
        internal bool AnyBookOpen =>
            CollectAllBookDocks().Any(dock => dock.VisibleDockables?.OfType<BookDisplayViewModel>().Any() == true);

        private DocumentDock? FindDocumentDock()
        {
            if (_context is RootDock rootDock && rootDock.VisibleDockables != null)
            {
                foreach (var dockable in rootDock.VisibleDockables)
                {
                    var docDock = FindDocumentDockRecursive(dockable);
                    if (docDock != null) return docDock;
                }
            }
            return null;
        }
        
        private DocumentDock? FindDocumentDockRecursive(IDockable dockable)
        {
            if (dockable is DocumentDock documentDock)
                return documentDock;
                
            if (dockable is IDock dock && dock.VisibleDockables != null)
            {
                foreach (var child in dock.VisibleDockables)
                {
                    var found = FindDocumentDockRecursive(child);
                    if (found != null) return found;
                }
            }
            return null;
        }
        
        // Override split operations with simplified approach - let framework handle splits, then fix proportions
        /// <summary>
        /// Whether a dockable is a tool panel, or a dock full of them — the things this app keeps out of the
        /// document tab area. (R9-1, #886)
        ///
        /// <para><b>Tested by interface, and that is the whole point.</b> Both guards used to ask
        /// <c>is Tool</c>, meaning Dock's Mvvm <c>Tool</c> class. No panel here derives from it: every one is
        /// a <see cref="ViewModels.Dock.ReactiveTool"/>, which is a <c>ReactiveDockableBase</c> implementing
        /// <see cref="ITool"/>. So both guards were dead for exactly the case they existed for, and a
        /// centre-drop tab-docked Search or the Dictionary into the document dock.</para>
        ///
        /// <para><c>ReactiveDocument</c> implements <c>IDocument</c> only, so books never match this. A
        /// <c>ReactiveTool</c> implements BOTH interfaces — tools are documents too in this layout — which is
        /// why the test asks specifically whether it is a tool rather than whether it is not a document.</para>
        ///
        /// <para>Extracted so it can be tested: the guards themselves end in <c>FloatDockable</c>, which
        /// needs a host window and cannot run headless.</para>
        /// </summary>
        /// <summary>
        /// Whether this dockable carries a live CEF browser, and therefore must be disposed before any
        /// re-parent. (#419)
        ///
        /// <para>Three types do: books, source PDFs, and the Dictionary tool (#466). Carrying any of their
        /// browsers across a re-parent is the #458 SIGSEGV, so this set is the input to
        /// <see cref="SplitToWindow"/> and <see cref="PrepareCrossWindowMove"/> — the two guards that call
        /// <c>DisposeAndEvictRecycledView</c> before the move.</para>
        ///
        /// <para><b>Extracted so membership can be tested.</b> The guards themselves need a host window and
        /// a real ControlRecycling resource and cannot run headless (#655), so before this the only thing a
        /// test could pin was a view model's CanFloat flag — and dropping a type from either pattern, or
        /// gutting its Shutdown, would have passed every test in the suite while re-introducing the crash.
        /// A membership test cannot prove the guards work; it can prove nobody quietly left a type out.</para>
        ///
        /// <para><c>NotNullWhen(true)</c> is load-bearing, not decoration. The guards this replaced were
        /// type patterns, which narrow <c>dockable</c> to non-null for the rest of the method; a plain
        /// <c>bool</c> method throws that away, and <c>PrepareCrossWindowMove</c>'s later
        /// <c>dockable.Id</c> became a CS8602. Extracting a type test into a method has to carry the
        /// nullability the pattern was carrying, or it silently costs the caller its flow analysis.</para>
        /// </summary>
        internal static bool HostsLiveBrowser([NotNullWhen(true)] IDockable? dockable) =>
            dockable is BookDisplayViewModel or PdfDisplayViewModel or DictionaryViewModel;

        internal static bool IsToolDockable(IDockable? dockable) =>
            dockable is ITool || dockable is IToolDock;

        public override void SplitToDock(IDock dock, IDockable dockable, DockOperation operation)
        {
            // Detailed logging for debugging drag operations
            Log.Information("*** SplitToDock called ***");
            Log.Information("  Dock: {DockType} (ID: {DockId})", dock?.GetType().Name, dock?.Id);
            Log.Information("  Dockable: {DockableType} (ID: {DockableId})", dockable?.GetType().Name, dockable?.Id);
            Log.Information("  Operation: {Operation}", operation);
            Log.Information("  Dockable CanFloat: {CanFloat}", (dockable as Document)?.CanFloat ?? false);
            
            // Prevent Tools and ToolDocks from being docked into DocumentDock as tabbed documents
            // But allow split operations (Left, Right, Top, Bottom)
            // ITool/IToolDock rather than the concrete Mvvm classes - see the note on the
            // collection-changed guard above. ReactiveDocument implements IDocument only, so books are
            // untouched by this. (R9-1, #886)
            if (IsToolDockable(dockable) && dock is IDocumentDock)
            {
                // Check if this is a split operation (has direction) or tab operation
                var operationStr = operation.ToString();
                if (operationStr == "Fill" || string.IsNullOrEmpty(operationStr))
                {
                    // This is trying to dock as a tab - prevent it
                    Log.Warning("*** DOCKING REJECTED - Cannot dock Tool/ToolDock as tab in DocumentDock ***");
                    // Try to float it instead
                    if (dockable != null)
                    {
                        FloatDockable(dockable);
                    }
                    return; // Don't allow this operation
                }
                else
                {
                    // This is a split operation (Left, Right, etc) - allow it
                    Log.Debug("*** Allowing Tool/ToolDock split operation: {Operation} ***", operationStr);
                }
            }
            
            Log.Debug("*** Using framework default split behavior ***");

            // Defensive only: on the STANDARD edge-split path Dock re-parents the book via the 4-arg
            // MoveDockable before this runs, and here `dockable` is the intermediate dock (not the book), so
            // the type filter skips it. This call covers any non-standard split that hands us the book
            // directly; the actual same/cross-window split protection lives in PrepareCrossWindowMove's
            // unresolved-target default. (#458)
            PrepareCrossWindowMove(dockable, dock);

            // Let the framework handle the split
            if (dock != null && dockable != null)
            {
                base.SplitToDock(dock, dockable, operation);
            }
            else
            {
                Log.Warning("*** SplitToDock called with null parameters - dock: {Dock}, dockable: {Dockable} ***", dock != null, dockable != null);
                return;
            }
            
            // Immediately set 50/50 proportions for split operations
            var operationString = operation.ToString();
            if (operationString == "Left" || operationString == "Right" || operationString == "Top" || operationString == "Bottom")
            {
                Log.Debug("*** Setting equal proportions after {Operation} split ***", operationString);
                SetEqualProportions(dock);
            }
            
            // IMMEDIATE cleanup after split operations - run at multiple priorities to ensure fast execution
            Dispatcher.UIThread.Post(() =>
            {
                Log.Debug("*** IMMEDIATE Post-split cleanup (priority Render) ***");
                CleanupEmptySplits();
            }, DispatcherPriority.Render);

            Dispatcher.UIThread.Post(() =>
            {
                Log.Debug("*** SECONDARY Post-split cleanup (priority Background) ***");
                CleanupEmptySplits();
            }, DispatcherPriority.Background);
            
            Log.Information("*** SplitToDock completed ***");
            
            // DEBUG: Log complete dock hierarchy after split to identify empty areas
            LogCompleteHierarchy();
        }
        
        /// <summary>
        /// DEBUG: Log the complete dock hierarchy including floating windows to identify structure issues
        /// </summary>
        private void LogCompleteHierarchy()
        {
            try
            {
                Log.Debug("*** ===== COMPLETE DOCK HIERARCHY DEBUG (Main + Floating Windows) ===== ***");
                
                // Log main window hierarchy
                Log.Debug("*** MAIN WINDOW HIERARCHY: ***");
                if (_context is IDock rootDock)
                {
                    LogDockHierarchyRecursive(rootDock, 0);
                }
                else
                {
                    Log.Debug("*** No main window context available ***");
                }
                
                // Log all floating windows
                Log.Debug("*** FLOATING WINDOWS HIERARCHY (Total: {HostWindowCount}): ***", HostWindows.Count);
                for (int i = 0; i < HostWindows.Count; i++)
                {
                    var hostWindow = HostWindows[i];
                    
                    if (hostWindow is CstHostWindow cstHostWindow)
                    {
                        Log.Debug("*** FLOATING WINDOW {Index}: {WindowId} ***", i, cstHostWindow.Id);
                        
                        if (cstHostWindow.Layout is IDock floatingDock)
                        {
                            LogDockHierarchyRecursive(floatingDock, 1);
                        }
                        else
                        {
                            Log.Debug("***   No dock layout ***");
                        }
                    }
                    else
                    {
                        Log.Debug("*** FLOATING WINDOW {Index}: Not CstHostWindow (Type: {WindowType}) ***", i, hostWindow.GetType().Name);
                    }
                }
                
                Log.Debug("*** ===== END DOCK HIERARCHY DEBUG ===== ***");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR logging dock hierarchy ***");
            }
        }
        
        /// <summary>
        /// Recursively log dock hierarchy with indentation
        /// </summary>
        private void LogDockHierarchyRecursive(IDock dock, int level)
        {
            try
            {
                string indent = new string(' ', level * 2);
                string dockInfo = $"{dock.GetType().Name} (ID: {dock.Id ?? "null"})";
                
                if (dock is DocumentDock docDock)
                {
                    var documents = docDock.VisibleDockables?.OfType<Document>().ToList() ?? new List<Document>();
                    dockInfo += $" - {docDock.VisibleDockables?.Count ?? 0} total, {documents.Count} documents";
                    if (documents.Count == 0)
                    {
                        dockInfo += " *** EMPTY DOCUMENT DOCK ***";
                    }
                }
                else if (dock is ProportionalDock propDock)
                {
                    var nonSplitters = propDock.VisibleDockables?.Where(d => !(d is ProportionalDockSplitter)).ToList() ?? new List<IDockable>();
                    dockInfo += $" - {propDock.VisibleDockables?.Count ?? 0} total, {nonSplitters.Count} non-splitters";
                    if (nonSplitters.Count == 0)
                    {
                        dockInfo += " *** EMPTY PROPORTIONAL DOCK ***";
                    }
                    else if (nonSplitters.Count == 1)
                    {
                        dockInfo += " *** SINGLE-CHILD PROPORTIONAL DOCK ***";
                    }
                }
                else if (dock is ToolDock toolDock)
                {
                    var tools = toolDock.VisibleDockables?.OfType<Tool>().ToList() ?? new List<Tool>();
                    dockInfo += $" - {toolDock.VisibleDockables?.Count ?? 0} total, {tools.Count} tools";
                }
                
                Log.Debug($"*** {indent}{dockInfo} ***");
                
                // Log documents in DocumentDocks
                if (dock is DocumentDock docDockForDetails && docDockForDetails.VisibleDockables != null)
                {
                    foreach (var dockable in docDockForDetails.VisibleDockables)
                    {
                        if (dockable is Document doc)
                        {
                            Log.Debug($"*** {indent}  - Document: {doc.Title} (ID: {doc.Id}) ***");
                        }
                        else if (dockable is ReactiveDocument reactiveDoc)
                        {
                            Log.Debug($"*** {indent}  - ReactiveDocument: {reactiveDoc.Title} (ID: {reactiveDoc.Id}) ***");
                        }
                        else
                        {
                            Log.Debug($"*** {indent}  - Other: {dockable.GetType().Name} (ID: {dockable.Id ?? "null"}) ***");
                        }
                    }
                }
                
                // Recursively log child docks
                if (dock.VisibleDockables != null)
                {
                    foreach (var dockable in dock.VisibleDockables)
                    {
                        if (dockable is IDock childDock)
                        {
                            LogDockHierarchyRecursive(childDock, level + 1);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR in LogDockHierarchyRecursive ***");
            }
        }
        
        /// <summary>
        /// Set equal proportions (50/50) for splits by finding the parent and adjusting child proportions
        /// </summary>
        private void SetEqualProportions(IDock dock)
        {
            try
            {
                Log.Debug("*** SetEqualProportions called for dock: {DockType} (ID: {DockId}) ***", 
                    dock?.GetType().Name, dock?.Id);
                
                // Find the parent that contains this dock
                var parent = dock != null ? FindParentDock(dock) : null;
                if (parent is ProportionalDock proportionalParent && proportionalParent.VisibleDockables != null)
                {
                    Log.Debug("*** Found ProportionalDock parent: {ParentId} with {ChildCount} dockables ***",
                        proportionalParent.Id, proportionalParent.VisibleDockables.Count);

                    // IMPORTANT: Don't adjust MainDock proportions - it should maintain 25% LeftTools / 75% DocumentDock
                    if (proportionalParent.Id == "MainDock")
                    {
                        Log.Debug("*** Skipping SetEqualProportions for MainDock - preserving LeftTools (25%) / DocumentDock (75%) split ***");
                        return;
                    }

                    var nonSplitters = proportionalParent.VisibleDockables
                        .Where(d => !(d is ProportionalDockSplitter))
                        .ToList();
                        
                    if (nonSplitters.Count == 2)
                    {
                        Log.Debug("*** Setting 50/50 proportions for 2 child docks ***");
                        nonSplitters[0].Proportion = 0.5;
                        nonSplitters[1].Proportion = 0.5;
                        
                        Log.Debug("*** Proportions set - First: {FirstProp}, Second: {SecondProp} ***", 
                            nonSplitters[0].Proportion, nonSplitters[1].Proportion);
                    }
                    else
                    {
                        Log.Debug("*** Parent has {ChildCount} non-splitter children - not setting proportions ***", 
                            nonSplitters.Count);
                    }
                }
                else
                {
                    Log.Debug("*** No ProportionalDock parent found or parent has no children ***");
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** Error in SetEqualProportions ***");
            }
        }

        /// <summary>
        /// Replace a child dockable in a parent dock
        /// </summary>
        private bool ReplaceInParent(IDock parent, IDockable oldChild, IDockable newChild)
        {
            try
            {
                if (parent.VisibleDockables == null)
                    return false;
                    
                var index = parent.VisibleDockables.IndexOf(oldChild);
                if (index < 0)
                    return false;
                    
                parent.VisibleDockables[index] = newChild;
                
                // Update active dockable if needed
                if (parent.ActiveDockable == oldChild)
                {
                    parent.ActiveDockable = newChild;
                }
                
                Log.Information("*** Replaced child at index {Index} in parent {ParentId} ***", index, parent.Id);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** Error replacing child in parent ***");
                return false;
            }
        }
        
        
        // Override to handle floating operations
        public override void FloatDockable(IDockable dockable)
        {
            Log.Debug("*** FloatDockable called for: {DockableType} (ID: {DockableId}) ***", dockable?.GetType().Name, dockable?.Id);
            Log.Debug("*** Dockable CanFloat: {CanFloat} ***", dockable?.CanFloat ?? false);

            // Check if dockable can float - if not, don't proceed
            if (dockable != null && !dockable.CanFloat)
            {
                Log.Warning("*** FLOATING REJECTED - Dockable CanFloat is false ***");
                return;
            }
            
            try 
            {
                Log.Debug("*** Calling base FloatDockable ***");
                if (dockable != null)
                {
                    base.FloatDockable(dockable);
                }
                else
                {
                    Log.Warning("*** FloatDockable called with null dockable ***");
                    return;
                }
                Log.Debug("*** Base FloatDockable completed successfully ***");
                
                // Clean up any empty splits left behind after floating
                Log.Debug("*** Post-float cleanup - checking for empty splits ***");
                CleanupEmptySplits();
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** FLOATING FAILED - Exception during FloatDockable operation ***");
                Log.Error(ex, "*** This might be why tabs disappear - floating failed but document was already removed from original dock ***");

                // The dockable might have been removed from the original dock but the floating window
                // creation failed - we need to add it back to prevent data loss. Restore by TYPE:
                // AddDocumentToLayout puts things into MainDocumentDock, and a Tool restored there is
                // the exact forbidden state the collection-changed guard fights (it would remove the
                // tool and call FloatDockable again - a 50ms retry loop ending with the tool nowhere).
                // Tools go back to the left tool dock instead. (DOCK-7)
                if (dockable != null)
                {
                    Log.Debug("*** Attempting to restore dockable to original dock after failed float ***");
                    try
                    {
                        if (dockable is ITool)
                        {
                            var toolDock = EnsureLeftToolDock();
                            if (toolDock != null)
                            {
                                AddDockable(toolDock, dockable);
                                SetActiveDockable(dockable);
                                Log.Debug("*** Tool restored to left tool dock ***");
                            }
                            else
                            {
                                Log.Error("*** CRITICAL: No tool dock available to restore tool after failed float ***");
                            }
                        }
                        else
                        {
                            AddDocumentToLayout(dockable);
                            Log.Debug("*** Document restored to original dock ***");
                        }
                    }
                    catch (Exception restoreEx)
                    {
                        Log.Error(restoreEx, "*** CRITICAL: Failed to restore dockable after failed float - document may be lost ***");
                    }
                }
                
                // Don't rethrow - we want to handle this gracefully
            }
            
            Log.Debug("*** FloatDockable completed ***");
        }


        /// <summary>
        /// Clean up empty floating windows after unfloat operations
        /// </summary>
        private void CleanupEmptyFloatingWindows()
        {
            // Use the existing method that properly handles empty window detection and cleanup
            CheckForEmptyFloatingWindows();
        }

        // Override CreateDocumentDock to enable visual drop adorners
        public override DocumentDock CreateDocumentDock()
        {
            var documentDock = new DocumentDock();
            // Stamp a stable unique id so framework-created docks are never anonymous.
            // (The spine's MainDocumentDock is built directly in CreateLayout with its
            //  well-known id, so it is unaffected by this.)
            if (string.IsNullOrEmpty(documentDock.Id))
                documentDock.Id = $"DocDock_{Guid.NewGuid():N}";
            documentDock.CanCreateDocument = false;
            documentDock.IsCollapsable = false;
            return documentDock;
        }

        // Framework-created split containers were previously born with empty ids, which broke
        // every fixed-id lookup and let degraded/anonymous structures accumulate during drags
        // (see docs/architecture/DOCK_SUBSYSTEM.md). Stamp a stable unique id at creation so no
        // dock is ever anonymous. The hand-built spine docks in CreateLayout set their own
        // well-known ids and never go through these factory methods.
        public override ProportionalDock CreateProportionalDock()
        {
            // base returns the concrete Mvvm ProportionalDock (typed as the interface) with its
            // VisibleDockables list initialized — keep that, just stamp an id.
            var dock = (ProportionalDock)base.CreateProportionalDock();
            if (string.IsNullOrEmpty(dock.Id))
                dock.Id = $"PDock_{Guid.NewGuid():N}";
            return dock;
        }

        public override ToolDock CreateToolDock()
        {
            var dock = (ToolDock)base.CreateToolDock();
            if (string.IsNullOrEmpty(dock.Id))
                dock.Id = $"ToolDock_{Guid.NewGuid():N}";
            return dock;
        }

        public override RootDock CreateRootDock()
        {
            // The framework creates a fresh RootDock per floating window; stamp it too so no dock is
            // anonymous. CreateLayout overwrites the two main roots with their well-known ids afterward.
            var dock = (RootDock)base.CreateRootDock();
            if (string.IsNullOrEmpty(dock.Id))
                dock.Id = $"RootDock_{Guid.NewGuid():N}";
            return dock;
        }

        /// <summary>
        /// Returns the LeftToolDock that hosts the tool panels, recreating it (and its LeftTools wrapper)
        /// under the protected MainDock if it has been removed — e.g. both panels were floated out and
        /// their windows closed (failure mode #4). This is what lets View → Show Search / Select-a-Book
        /// always bring panels back instead of no-op'ing on a corrupted layout.
        /// </summary>
        // #91: persist which left-tool tab is active on every switch, so it can be restored next launch.
        // Shared by CreateLayout and EnsureLeftToolDock's recreate path so persistence survives dock recreation
        // (failure mode #4). Resolves the state service and dereferences Current at FIRE time — never captures
        // the MainWindow/state object (they get replaced). MarkDirty routes through the timer/shutdown save.
        private void AttachLeftToolDockMonitor(ToolDock leftToolDock)
        {
            if (leftToolDock is not System.ComponentModel.INotifyPropertyChanged npc) return;
            npc.PropertyChanged += (sender, e) =>
            {
                if (e.PropertyName != nameof(leftToolDock.ActiveDockable)) return;
                var id = leftToolDock.ActiveDockable?.Id;
                if (string.IsNullOrEmpty(id)) return;
                var stateService = App.ServiceProvider?.GetService<IApplicationStateService>();
                if (stateService?.Current != null)
                {
                    stateService.Current.ActiveLeftToolId = id;
                    stateService.MarkDirty();
                }
            };
        }

        // #91: restore the left-tool tab that was active at last close. Direct ActiveDockable assignment
        // (matching the precedent elsewhere in this factory) rather than SetActiveDockable — the setter still
        // routes focus via InitActiveDockable but skips the OnDockableActivated event, and this runs BEFORE
        // RestoreBookWindowsAsync and the #56 startup focus-return, so a restored book document still ends up
        // focused (with no books, the tool keeps focus — desirable). Empty/absent/unknown id → leave the
        // default (Select a Book). Must run on the UI thread.
        internal void RestoreActiveLeftTool(string? toolId)
        {
            if (string.IsNullOrEmpty(toolId)) return;
            var dock = EnsureLeftToolDock();
            var tool = dock?.VisibleDockables?.FirstOrDefault(d => d.Id == toolId);
            if (tool != null)
            {
                dock!.ActiveDockable = tool;
                Log.Information("[#91] Restored active left-tool tab: {ToolId}", toolId);
            }
        }

        internal ToolDock? EnsureLeftToolDock()
        {
            // Reuse an existing LeftToolDock anywhere in the main layout (it may be nested after drags).
            if (_rootDock != null && FindDockByIdRecursive(_rootDock, "LeftToolDock") is ToolDock existing)
            {
                return existing;
            }

            if (_mainDock?.VisibleDockables == null)
            {
                Log.Error("*** EnsureLeftToolDock: MainDock unavailable - cannot recreate tool container ***");
                return null;
            }

            Log.Information("*** EnsureLeftToolDock: LeftToolDock missing - recreating tool container under MainDock ***");

            var leftToolDock = new ToolDock
            {
                Id = "LeftToolDock",
                Title = "Tools",
                Alignment = Alignment.Left,
                GripMode = GripMode.Visible,
                CanDrag = true,
                CanDrop = true,
                VisibleDockables = CreateList<IDockable>(),
                Factory = this
            };
            // #91: the recreated dock is born empty (ActiveDockable null); attach the monitor now so the tools
            // re-added via ShowToolPanel record their active-tab switches too.
            AttachLeftToolDockMonitor(leftToolDock);
            var leftTools = new ProportionalDock
            {
                Id = "LeftTools",
                Proportion = 0.25,
                Orientation = Orientation.Vertical,
                IsCollapsable = false,
                CanDrop = true,
                VisibleDockables = CreateList<IDockable>(leftToolDock),
                Factory = this
            };

            // Insert at the left of MainDock (mirrors CreateLayout: [leftTools, splitter, documents]).
            var splitter = new ProportionalDockSplitter { Id = "MainSplitter", Title = "MainSplitter" };
            _mainDock.VisibleDockables.Insert(0, splitter);
            _mainDock.VisibleDockables.Insert(0, leftTools);

            // Wire the new docks (Owner, Factory, init events) the way CreateLayout/InitLayout does.
            // Without a proper Owner, base.FloatDockable can't detach them, so floating these recreated
            // panels would silently no-op.
            InitDockable(leftTools, _mainDock);
            InitDockable(leftToolDock, leftTools);

            // The rail is born holding 0.25 while the documents still hold whatever they were left with when
            // it went away - 1.0, if the last tool to be hidden freed the width properly. Restating the row
            // is what makes the two agree; without it the rail comes back a sliver wide. (#910)
            RebalanceMainDock();

            return leftToolDock;
        }

        /// <summary>
        /// Whether the assistant is switched on: the AI master switch AND the assistant's own. Read from
        /// settings rather than cached, because Settings toggles it while the app runs. (#667)
        /// </summary>
        internal static bool AssistantEnabled()
        {
            try
            {
                var settings = App.ServiceProvider?.GetService<ISettingsService>()?.Settings;
                return settings?.Ai.Enabled == true && settings.Ai.Chat.Enabled;
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Could not read the assistant's enabled state; treating it as off");
                return false;
            }
        }

        // Override to prevent accidental closes during drag operations
        // The app-wide ControlRecycling instance (App.axaml resource, shared by every DockControl).
        private IControlRecycling? GetControlRecycling()
        {
            try
            {
                if (Application.Current?.TryGetResource("ControlRecyclingKey", null, out var res) == true
                    && res is IControlRecycling recycling)
                    return recycling;
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Could not resolve the ControlRecycling resource");
            }
            return null;
        }

        // On a real tab close, dispose the closed book's recycled View (its CEF WebView) and evict it
        // from the app-wide recycling cache. Dock 11.3.6.5 exposes no per-key removal (only Clear(),
        // which would nuke every other tab's cached View and orphan their live browsers), so we remove
        // this single entry from the private _cache by value — guarded, so a Dock upgrade that renames
        // the field degrades to "WebView disposed (CEF freed), empty View shell retained". (BOOK-1)
        //
        // Releasing the CEF browser is the load-bearing half; do it via the VM's own live View
        // reference too, not only via the cache lookup. The cache hit relies on recycling keying by
        // VM instance (TryToUseIdAsKey stays false in App.axaml) and on the View having been built
        // through the recycling template — flip either and the cache lookup would silently miss and
        // re-leak the browser. vm.BookDisplayControl is a direct, always-correct fallback. (F1)
        // Handles both BookDisplayView and PdfDisplayView — both host a live CEF WebView that outlives
        // detach and must be torn down explicitly on close, or the closed tab strands a browser +
        // renderer for the session. (BookDisplayViewModel also exposes a live-view backref as a
        // cache-miss fallback; PdfDisplayViewModel has none, so it relies on the cache lookup.)
        internal void DisposeAndEvictRecycledView(IDockable dockable)
        {
            var recycling = GetControlRecycling();

            try
            {
                object? cachedControl = recycling != null && recycling.TryGetValue(dockable, out var control) ? control : null;

                // Shut down whichever View we can reach — the cached one, or (for books) the VM's live
                // reference if the cache missed (resource-lookup failure, non-recycled build, key-mode
                // change). Shutdown is idempotent, so hitting the same View twice is harmless.
                object? viewToShutdown = cachedControl
                    ?? (dockable is BookDisplayViewModel bookVm ? bookVm.BookDisplayControl : null);
                switch (viewToShutdown)
                {
                    case BookDisplayView bookView: bookView.Shutdown(); break;  // release the CEF WebView — the actual leak
                    case PdfDisplayView pdfView: pdfView.Shutdown(); break;
                    case DictionaryPanel dictView: dictView.Shutdown(); break;  // #466: the dictionary tool's meaning WebView
                }

                if (recycling == null)
                    return;

                var cacheField = recycling.GetType().GetField("_cache", BindingFlags.NonPublic | BindingFlags.Instance);
                if (cachedControl != null && cacheField?.GetValue(recycling) is IDictionary cache)
                {
                    object? keyToRemove = null;
                    foreach (DictionaryEntry entry in cache)
                    {
                        if (ReferenceEquals(entry.Value, cachedControl))
                        {
                            keyToRemove = entry.Key;
                            break;
                        }
                    }
                    if (keyToRemove != null)
                    {
                        cache.Remove(keyToRemove);
                        Log.Debug("Evicted recycled View for closed dockable {Id} from ControlRecycling", dockable.Id);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "Failed to dispose/evict recycled View for closed dockable {Id}", dockable.Id);
            }
        }

        public override void CloseDockable(IDockable dockable)
        {
            Log.Debug("*** CloseDockable called for: {DockableType} (ID: {DockableId}) ***", dockable?.GetType().Name, dockable?.Id);

            // Allow closing but add logging to help debug accidental closes
            if (dockable is Document document)
            {
                Log.Debug("*** Closing Document: {DocumentTitle} ***", document.Title);
            }
            else if (dockable is ReactiveDocument reactiveDocument)
            {
                Log.Debug("*** Closing ReactiveDocument: {DocumentTitle} ***", reactiveDocument.Title);
            }

            if (dockable != null)
            {
                base.CloseDockable(dockable);

                // AFTER the base call, and only if the dockable actually left. base.CloseDockable can DECLINE
                // (CanClose false, CanCloseLastDockable, a closing-event veto), and deleting first meant a
                // declined close left an open book with no saved state — invisible until it failed to reappear
                // next launch. This is now the ONLY place book state is deleted, so nothing else would heal it.
                // Same tripwire idiom as CloseBook(id). (#623)
                // Under the SAME guard, for the same reason. #621's eviction was placed above it, which put
                // it back on the wrong side of the very rule the comment above states: a DECLINED close
                // would drop the still-open document from the interaction history, and the next command
                // resolved with focus in a browser would then pick an older entry or fall through to the
                // first dock. Narrow in practice today — the reachable close paths pre-check CanClose — but
                // this is the guard-placement mistake §E.1 exists to prevent, and the next decline path
                // added would not heal it. (fable review)
                var actuallyLeft = FindDockable(dockable.Id) == null;
                if (actuallyLeft)
                    DocumentTracker?.Forget(dockable);

                if (dockable is BookDisplayViewModel && actuallyLeft)
                {
                    RemoveBookWindowState(dockable.Id);
                    Log.Debug("*** Removed book window state for {DockableId} ***", dockable.Id);
                }
                else if (dockable is BookDisplayViewModel)
                {
                    Log.Debug("*** Close declined for {DockableId} - book window state kept ***", dockable.Id);
                }

                // Tab permanently closed: release the VM's subscriptions and drop its GoTo id so
                // neither leaks for the rest of the session. (Safe here — CloseDockable is the real
                // close path, not the recycled detach/reorder path.)
                if (dockable is BookDisplayViewModel closedBookVm)
                {
                    // Closing a book you were reading is a strong "recent" signal — promote it to the top of
                    // the MRU (Record de-dupes, so it just moves up). This is the real close path (not the
                    // recycled tab-switch/float-detach path), so it won't fire spuriously. (#44)
                    TryRecordRecent(closedBookVm.Book);

                    _goToSubscribedBooks.Remove(closedBookVm.Id);
                    // Release the recycled View's CEF WebView and drop the cache entry, or the closed
                    // tab leaks a live browser + its rendered DOM + HtmlContent for the session. (BOOK-1)
                    DisposeAndEvictRecycledView(closedBookVm);
                    closedBookVm.Dispose();
                }
                else if (dockable is PdfDisplayViewModel closedPdfVm)
                {
                    // PDFs render in a CEF WebView (PDFium) too, and the close path never disposed it —
                    // so every opened-then-closed PDF stranded a live browser + renderer for the session.
                    // Same treatment as books. (PDF close leak; missed by the BOOK-1 review, which only
                    // covered book views.)
                    DisposeAndEvictRecycledView(closedPdfVm);
                    (closedPdfVm as IDisposable)?.Dispose();
                }
            }
            else
            {
                Log.Warning("*** CloseDockable called with null dockable ***");
            }

            // Clean up empty splits after closing a dockable
            Log.Debug("*** Post-close cleanup - checking for empty splits ***");
            CleanupEmptySplits();
            // (The empty-floating-window check is scheduled centrally in RemoveDockable, which base.CloseDockable
            // routes through — see #39 note there.)
        }

        // Override SwapDockable to debug tab operations and trigger cleanup
        public override void SwapDockable(IDock dock, IDockable sourceDockable, IDockable targetDockable)
        {
            Log.Information("*** SwapDockable called - Dock: {DockId}, Source: {SourceId}, Target: {TargetId} ***", dock?.Id, sourceDockable?.Id, targetDockable?.Id);
            if (dock != null && sourceDockable != null && targetDockable != null)
            {
                base.SwapDockable(dock, sourceDockable, targetDockable);
            }
            else
            {
                Log.Warning("*** SwapDockable called with null parameters ***");
                return;
            }
            Log.Information("*** SwapDockable completed ***");
            
            // Trigger cleanup after swap operations as they can leave empty structures
            Log.Debug("*** Post-swap cleanup - checking for empty splits ***");
            CleanupEmptySplits();
        }
        
        // Override MoveDockable to trigger cleanup after tab moves
        public override void MoveDockable(IDock dock, IDockable sourceDockable, IDockable targetDockable)
        {
            Log.Debug("*** MoveDockable called - Dock: {DockId}, Source: {SourceId}, Target: {TargetId} ***", dock?.Id, sourceDockable?.Id, targetDockable?.Id);
            if (dock != null && sourceDockable != null && targetDockable != null)
            {
                base.MoveDockable(dock, sourceDockable, targetDockable);
            }
            else
            {
                Log.Warning("*** MoveDockable called with null parameters ***");
                return;
            }
            Log.Debug("*** MoveDockable completed ***");

            // Trigger cleanup after move operations as they can leave empty structures
            Log.Debug("*** Post-move cleanup - checking for empty splits ***");
            CleanupEmptySplits();
        }

        // The CROSS-DOCK move overload — the drag path that merges a tab into ANOTHER window's dock. This was
        // NOT overridden before, so it skipped the dispose-before-move discipline: a book/PDF dragged into
        // another window kept the same View with its LIVE CEF browser, and a browser cannot survive its birth
        // window being destroyed — the next re-attach faults in
        // AvnNativeControlHostTopLevelAttachment::InitializeWithChildHandle (SIGSEGV). Dispose + evict first so
        // the destination rebuilds a fresh browser. (#458)
        public override void MoveDockable(IDock sourceDock, IDock targetDock, IDockable sourceDockable, IDockable? targetDockable)
        {
            PrepareCrossWindowMove(sourceDockable, targetDock);
            base.MoveDockable(sourceDock, targetDock, sourceDockable, targetDockable);
            CleanupEmptySplits();
            // Empty-floating-window check runs centrally in RemoveDockable (base.MoveDockable routes through it).
        }

        // Cross-dock swap: both dockables change docks, so either could be a book/PDF crossing windows.
        public override void SwapDockable(IDock sourceDock, IDock targetDock, IDockable sourceDockable, IDockable targetDockable)
        {
            PrepareCrossWindowMove(sourceDockable, targetDock);
            PrepareCrossWindowMove(targetDockable, sourceDock);
            base.SwapDockable(sourceDock, targetDock, sourceDockable, targetDockable);
            CleanupEmptySplits();
        }

        // Close any now-empty floating window after a cross-window move, DEFERRED to the next dispatcher
        // tick. Two reasons: (1) the per-pane collection monitor (SetupFloatingWindowMonitoring) is wired
        // only at window creation, so emptying a pane added by a LATER split fires no handler and the empty
        // window would otherwise linger blank — running the check here covers every drag path regardless of
        // monitoring. (2) Deferring keeps the window Close() (native teardown, with CEF in the mix) out of
        // the middle of base.MoveDockable's half-finished mutation; the check recomputes from live state, so
        // one tick later is harmless. (#39 blank window)
        private void ScheduleEmptyFloatingWindowCheck()
        {
            Dispatcher.UIThread.Post(CheckForEmptyFloatingWindows, DispatcherPriority.Background);
        }

        // Drag-to-float: creating a NEW floating window from a dragged tab. EVERY float-creation trigger funnels
        // through here before the dockable's View detaches — release over empty space, drop on an invalid
        // target, the "float" drop-indicator, tab double-click, and the tab context menu's Float — so this one
        // override gives them all the same dispose-before-move discipline as the cross-window drag: shut down +
        // evict the live browser first, then let the framework build a fresh one in the new window. Same-VM (no
        // fresh-GUID recreate needed); reading position rides the queued #434 token. This is what makes
        // `CanFloat = true` on books safe. (#39)
        public override void SplitToWindow(IDock dock, IDockable dockable, double x, double y, double width, double height)
        {
            // DictionaryViewModel is a CEF-hosting TOOL (#466) — same re-parent hazard as the book/PDF
            // documents, so it gets the same dispose-before-move.
            if (HostsLiveBrowser(dockable))
            {
                if (dockable is BookDisplayViewModel bookVm && bookVm.LastPositionToken is { } token)
                    bookVm.QueuePositionRestore(token);
                Log.Information("#39: drag-to-float of {Id} — disposing live WebView before new-window creation", dockable.Id);
                DisposeAndEvictRecycledView(dockable);
            }
            base.SplitToWindow(dock, dockable, x, y, width, height);
        }

        // "Float all" tears every dockable in a dock out into one new window via its own inline
        // CreateWindowFrom+AddWindow, bypassing SplitToWindow — so it would re-parent N live browsers at once
        // AND sweep the Welcome tab (which is deliberately non-floatable and hosts its own CEF WebView), with no
        // per-item CanFloat check. Nothing in the app needs it; block it rather than special-case every hazard.
        // (#39)
        public override void FloatAllDockables(IDockable dockable)
        {
            Log.Information("#39: FloatAllDockables suppressed — 'float all' would re-parent multiple live CEF browsers at once");
        }

        // When a book/PDF is about to move into a dock in a DIFFERENT window, shut down and evict its recycled
        // View so no live CEF browser crosses the re-parent (see the cross-dock MoveDockable note). Same-window
        // *tab* moves (Fill drops) resolve both roots to the same window and are skipped — the recycled View
        // stays for instant tab switching.
        //
        // NOTE: an edge-SPLIT is different. Dock builds a brand-new, still-ownerless DocumentDock and moves the
        // book into it BEFORE attaching it to a window, so GetRootOwner(target) is null here even for a
        // same-window split. That falls into the "can't confirm same window → dispose" default below, so a
        // same-window split DOES rebuild the browser (a brief flicker + a position-preserving reload). That is
        // deliberate and must stay: the unresolved-target dispose is the ONLY thing protecting a cross-window
        // split (the SplitToDock guard never sees the book — its dockable is the intermediate dock). Erring
        // toward disposing when the window can't be confirmed is the safe side: a needless rebuild only
        // flickers, whereas carrying a live browser crashes. (#458)
        private void PrepareCrossWindowMove(IDockable? dockable, IDock? targetDock)
        {
            // Books, PDFs, and the CEF-hosting Dictionary tool (#466) — everything that carries a live browser.
            if (!HostsLiveBrowser(dockable)) return;
            if (targetDock == null) return;

            var sourceRoot = GetRootOwner(dockable);
            var targetRoot = GetRootOwner(targetDock);

            // Skip ONLY when both roots resolve and are the same window.
            if (sourceRoot != null && targetRoot != null && ReferenceEquals(sourceRoot, targetRoot))
                return;

            // Preserve reading position across the rebuild: queue the last-known token so the fresh
            // destination View restores it, exactly as the float/unfloat paths seed initialPositionToken. (#434)
            if (dockable is BookDisplayViewModel bookVm && bookVm.LastPositionToken is { } token)
                bookVm.QueuePositionRestore(token);

            Log.Information("#458: cross-window move of {Id} — disposing live WebView before re-parent", dockable.Id);
            DisposeAndEvictRecycledView(dockable);
        }

        // The IRootDock at the top of a dockable's ownership chain — its window's layout root. Two dockables
        // are in the same window iff this returns the same instance (each HostWindow.Layout is its own
        // RootDock). Returns the NEAREST root ancestor so a floating window resolves to its own root, not the
        // main one. (#458)
        internal static IRootDock? GetRootOwner(IDockable? dockable)
        {
            var current = dockable;
            for (int i = 0; current != null && i < 64; i++)
            {
                if (current is IRootDock root) return root;
                current = current.Owner;
            }
            return null;
        }
        
        // Override AddDockable to trigger cleanup 
        public override void AddDockable(IDock dock, IDockable dockable)
        {
            Log.Debug("*** AddDockable called - Dock: {DockId}, Dockable: {DockableId} ***", dock?.Id, dockable?.Id);
            if (dock != null && dockable != null)
            {
                // Dockables created outside CreateLayout/SetFactory (every book opened at runtime) would
                // otherwise never get a Factory, so stamp it here — the single funnel every add goes
                // through. Idempotent; leaves an already-assigned factory alone. (#110)
                dockable.Factory ??= this;
                base.AddDockable(dock, dockable);
            }
            else
            {
                Log.Warning("*** AddDockable called with null parameters ***");
                return;
            }
            Log.Debug("*** AddDockable completed ***");
            
            // Trigger cleanup after add operations 
            Log.Debug("*** Post-add cleanup - checking for empty splits ***");
            CleanupEmptySplits();
        }
        
        // Override RemoveDockable to trigger cleanup
        public override void RemoveDockable(IDockable dockable, bool collapse)
        {
            Log.Debug("*** RemoveDockable called - Dockable: {DockableId}, Collapse: {Collapse} ***", dockable?.Id, collapse);
            if (dockable != null)
            {
                // NO STATE CLEANUP HERE. This is Dock's generic removal and it is what runs during a REPARENT:
                // SplitToWindow calls RemoveDockable before re-adding to the new window, and a cross-dock
                // MoveDockable does the same. Deleting the saved state here meant every float and every drag
                // between splits destroyed it. A real close arrives via CloseDockable instead. (#623)
                // Dock makes the tab to the LEFT active, which is Welcome when the removed tab sat right after
                // it - even with books open to its right. Welcome cannot be closed, so the next ⌘W did nothing.
                // [fsnow]: "A close should then select any other open book, not Welcome". (#1066)
                // Chosen BEFORE the removal: Dock then sees the removed tab is no longer active and keeps our
                // choice, so Welcome is never activated in between - which would attach its browser, note it
                // in the #621 history and save the layout with Welcome selected, all for one tick. (review)
                if (dockable.Owner is IDock { VisibleDockables: { } siblings } owner &&
                    ReferenceEquals(owner.ActiveDockable, dockable))
                {
                    var removedIndex = siblings.IndexOf(dockable);
                    var remaining = siblings.Where(d => !ReferenceEquals(d, dockable)).ToList();
                    var dockWouldChoose = remaining.Count > 0 ? remaining[removedIndex > 0 ? removedIndex - 1 : 0] : null;
                    if (NextActiveInsteadOfWelcome(remaining, removedIndex, dockWouldChoose, d => d is WelcomeViewModel)
                        is { } instead)
                    {
                        owner.ActiveDockable = instead;
                    }
                }

                base.RemoveDockable(dockable, collapse);
            }
            else
            {
                Log.Warning("*** RemoveDockable called with null dockable ***");
                return;
            }
            Log.Debug("*** RemoveDockable completed ***");

            // Trigger cleanup after remove operations
            Log.Debug("*** Post-remove cleanup - checking for empty splits ***");
            CleanupEmptySplits();

            // Every removal funnels through here — base.CloseDockable (tab close) and base.MoveDockable
            // (drag out) both call the virtual RemoveDockable — so scheduling the empty-floating-window check
            // HERE covers all of them in one place, regardless of whether the emptied pane was monitored (a
            // later-split pane never is). Deferred so the native window Close() doesn't run inside a
            // half-finished framework mutation; the check recomputes from live state. (#39 blank window)
            ScheduleEmptyFloatingWindowCheck();
        }


        /// <summary>
        /// What a dock should show after its active tab was removed, when Dock's own choice landed on Welcome:
        /// the nearest other tab, looking left first as Dock does, then right. Null to keep Dock's choice -
        /// it was not Welcome, or nothing else is open. (#1066)
        /// </summary>
        internal static IDockable? NextActiveInsteadOfWelcome(IList<IDockable> remaining, int removedIndex,
            IDockable? chosen, Func<IDockable, bool> isWelcome)
        {
            if (chosen == null || !isWelcome(chosen) || removedIndex < 0) return null;

            bool Eligible(IDockable d) => !isWelcome(d) && d is not ISplitter;

            for (var i = Math.Min(removedIndex - 1, remaining.Count - 1); i >= 0; i--)
                if (Eligible(remaining[i])) return remaining[i];
            for (var i = Math.Max(removedIndex, 0); i < remaining.Count; i++)
                if (Eligible(remaining[i])) return remaining[i];
            return null;
        }

        // Initialize host window support for floating windows
        public override void InitLayout(IDockable layout)
        {
            _context = layout;

            // Set up the context locator for proper view resolution
            ContextLocator = new Dictionary<string, Func<object?>>
            {
                ["OpenBookTool"] = () => App.ServiceProvider?.GetRequiredService<OpenBookDialogViewModel>()
            };

            // Set up the default host window locator for floating windows
            DefaultHostWindowLocator = () => CreateCstHostWindow();

            base.InitLayout(layout);

            // Enable drag and drop operations
            if (layout is IDock dock)
            {
                EnableDragAndDropForDock(dock);
            }

            // Debug output
            _logger.Debug("InitLayout called - Layout type: {LayoutType}, RootDock dockables: {Count}",
                layout?.GetType().Name ?? "null",
                (layout as RootDock)?.VisibleDockables?.Count ?? 0);
        }
        
        // CreateWindowFrom(IDockWindow?) deleted (DOCK-8): it was not an override and had no
        // callers — floating windows are created via DefaultHostWindowLocator = CreateCstHostWindow —
        // so its title/position/size customization never ran, and its catch-fallback would have
        // leaked the first, already-tracked window as an untracked zombie while returning a second.

        // Create host window for floating documents - fallback approach
        private IHostWindow CreateCstHostWindow()
        {
            Log.Debug("*** CreateCstHostWindow() called - creating floating window via fallback ***");
            try
            {
                var hostWindow = new CstHostWindow();
                hostWindow.Factory = this;
                HostWindows.Add(hostWindow);

                // Give this floating window its shortcuts. The two calls are complementary and each guards
                // its own platform: the native menu is macOS-only, the key bindings are everywhere else,
                // because off macOS a NativeMenuBar gesture is decoration and dispatches nothing. (#511)
                if (Application.Current is App app)
                {
                    app.SetupFloatingWindowMenu(hostWindow);          // no-op off macOS
                    app.RegisterFloatingWindowShortcuts(hostWindow);  // no-op on macOS
                    Log.Debug("*** Menu/shortcut setup completed for floating window ***");
                }

                Log.Debug("*** Host window created successfully ***");
                Log.Debug("*** Host window properties: Id={Id}, Factory={HasFactory} ***",
                    hostWindow.Id, hostWindow.Factory != null);
                Log.Debug("*** Total host windows: {HostWindowCount} ***", HostWindows.Count);

                return hostWindow;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** CRITICAL: Failed to create host window ***");
                throw;
            }
        }
        

        // Initialize host windows collection for multi-window support
        public void InitializeHostWindows()
        {
            // The framework will create host windows as needed when floating occurs
            _logger.Debug("Host windows initialized for multi-window support");
        }
        
        
        // Set up monitoring for floating window document docks
        public void SetupFloatingWindowMonitoring(IDock layout)
        {
            try
            {
                if (layout is DocumentDock documentDock && documentDock.VisibleDockables is ObservableCollection<IDockable> observableCollection)
                {
                    Log.Debug("*** Setting up collection monitoring for floating window document dock: {DockId} ***", documentDock.Id);
                    
                    observableCollection.CollectionChanged += (sender, e) =>
                    {
                        Log.Debug("*** FLOATING WINDOW COLLECTION CHANGED: Action={Action}, NewItems={NewCount}, RemovedItems={RemoveCount} ***", 
                            e.Action, e.NewItems?.Count ?? 0, e.OldItems?.Count ?? 0);
                        
                        if (e.OldItems != null)
                        {
                            foreach (var item in e.OldItems)
                            {
                                Log.Debug("*** FLOATING WINDOW REMOVED ITEM: {ItemType} {ItemId} ***", item?.GetType().Name, (item as IDockable)?.Id);

                                // NO STATE CLEANUP HERE — same reasoning as the main-dock monitor in
                                // CreateLayout, and the twin this fix would have missed. Removing it from the
                                // main monitor alone would have fixed float-OUT while leaving float-BACK and
                                // float-to-float still deleting the state on the way past. (#623)
                            }
                        }
                        if (e.NewItems != null)
                        {
                            foreach (var item in e.NewItems)
                            {
                                Log.Debug("*** FLOATING WINDOW ADDED ITEM: {ItemType} {ItemId} ***", item?.GetType().Name, (item as IDockable)?.Id);
                            }
                        }
                        
                        // Clean up empty splits in floating windows after any collection change
                        Log.Debug("*** Floating window collection changed - cleaning up empty splits ***");
                        CleanupEmptySplits();

                        // Check for empty floating windows AFTER cleanup, deferred: this handler can fire
                        // mid-mutation (inside base.MoveDockable), and closing a window there — native
                        // teardown with CEF — is the risky moment the comment near the top of this file warns
                        // about. The check recomputes from live state, so a tick later is safe. (#39)
                        ScheduleEmptyFloatingWindowCheck();
                    };
                }
                
                // Recursively set up monitoring for child docks
                if (layout.VisibleDockables != null)
                {
                    foreach (var child in layout.VisibleDockables.OfType<IDock>())
                    {
                        SetupFloatingWindowMonitoring(child);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR setting up floating window monitoring ***");
            }
        }
        
        // Helper method to find DocumentDock in floating window layout hierarchy
        private DocumentDock? FindDocumentDockInLayout(IDock? layout)
        {
            if (layout == null) return null;

            // Direct DocumentDock
            if (layout is DocumentDock documentDock)
                return documentDock;

            // Search recursively in child docks
            if (layout.VisibleDockables != null)
            {
                foreach (var child in layout.VisibleDockables.OfType<IDock>())
                {
                    var found = FindDocumentDockInLayout(child);
                    if (found != null) return found;
                }
            }

            return null;
        }

        // ALL DocumentDocks in a layout, not just the first. A floating window can be SPLIT (a
        // ProportionalDock with two+ DocumentDock panes), and the single-dock FindDocumentDockInLayout above
        // returns only the first in tree order — so "is this window empty?" and "close its tabs" both used to
        // see only one pane. That silently orphaned the other pane's books: drag one pane's book out (or
        // red-button-close a split float) and the survivors vanished. Enumerate every pane instead. (#39 tab-loss)
        private void CollectDocumentDocks(IDock? layout, List<DocumentDock> result)
        {
            if (layout == null) return;
            if (layout is DocumentDock documentDock) result.Add(documentDock);
            if (layout.VisibleDockables != null)
            {
                foreach (var child in layout.VisibleDockables.OfType<IDock>())
                    CollectDocumentDocks(child, result);
            }
        }

        private List<DocumentDock> FindAllDocumentDocksInLayout(IDock? layout)
        {
            var docks = new List<DocumentDock>();
            CollectDocumentDocks(layout, docks);
            return docks;
        }

        // Fallback title for a floating window that momentarily has no content (empty windows are
        // auto-closed, so this is transient).
        private const string DefaultFloatingWindowTitle = "CST Reader";

        // #322 (#284 follow-up): the title-tracking event subscriptions per floating window, kept as
        // detach delegates so they can be removed when the window closes (no leaked handlers / rooted
        // window graph) and re-wired idempotently on a repeat SetLayout (no double-wiring).
        internal readonly Dictionary<IHostWindowTitleTarget, List<Action>> _titleSubscriptions = new();

        // #284: keep a floating window's title in sync with its content. Naming scheme:
        //   single item  -> that item's title (book name or tool name),
        //   multiple items-> active tab's title + "  +N"  (N = the other tabs),
        // updated live as tabs are added/removed, as the active tab changes, and as a leaf's own title
        // changes (e.g. a global script switch retitles a book). (The main window keeps its static
        // "CST Reader" title.) Wired from CstHostWindow.SetLayout, once the layout exists.
        public void SetupHostWindowTitleTracking(CstHostWindow window)
        {
            // Hook the window's close exactly once to detach + forget its subscriptions, then (re)wire.
            if (!_titleSubscriptions.ContainsKey(window))
            {
                window.Closed += (_, _) =>
                {
                    if (_titleSubscriptions.TryGetValue(window, out var subs))
                    {
                        DetachTitleSubscriptions(subs);
                        _titleSubscriptions.Remove(window);
                    }
                };
            }
            WireHostWindowTitle(window);
        }

        // Testable core (#425): (re)wire title tracking for a host and refresh its title. Idempotent —
        // detaches any prior subscriptions first, so it's safe to call repeatedly (a SetLayout re-run, or the
        // tab-set change handler). Has no dependency on a real Avalonia Window, so unit tests drive it with a
        // fake IHostWindowTitleTarget.
        internal void WireHostWindowTitle(IHostWindowTitleTarget host)
        {
            try
            {
                // Idempotent: drop any prior subscriptions before re-wiring.
                if (_titleSubscriptions.TryGetValue(host, out var existing))
                {
                    DetachTitleSubscriptions(existing);
                }

                // Store the list BEFORE wiring so that if WireTitleUpdates throws mid-walk, the handlers it
                // already attached are still reachable (via close / the next re-wire) and don't leak.
                // (Fable review of #357.)
                var detaches = new List<Action>();
                _titleSubscriptions[host] = detaches;
                WireTitleUpdates(host, host.Layout, 0, detaches);

                UpdateHostWindowTitle(host);
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "*** Failed to set up host window title tracking ***");
            }
        }

        private static void DetachTitleSubscriptions(List<Action> detaches)
        {
            foreach (var detach in detaches)
            {
                try { detach(); } catch { /* best-effort unsubscribe */ }
            }
            detaches.Clear();
        }

        // Subscribe the things that change a floating window's title: each dock's tab set
        // (VisibleDockables collection) and active tab (ActiveDockable/FocusedDockable), plus each LEAF
        // dockable's own Title (a book retitles on a global script switch — A8-3). Every subscription is
        // paired with a detach delegate collected into <paramref name="detaches"/> so it can be undone on
        // window close. Docks/leaves present at wire-up are tracked; a later tab add/remove re-runs this
        // wiring via the collection-change handler (#357), so dragged-in leaves get subscribed too.
        private void WireTitleUpdates(IHostWindowTitleTarget host, IDockable? node, int depth, List<Action> detaches)
        {
            if (node == null || depth > 32) return;

            if (node is IDock dock)
            {
                if (dock is INotifyPropertyChanged inpc)
                {
                    PropertyChangedEventHandler h = (_, e) =>
                    {
                        if (e.PropertyName == nameof(IDock.ActiveDockable) ||
                            e.PropertyName == nameof(IDock.FocusedDockable))
                        {
                            UpdateHostWindowTitle(host);
                        }
                    };
                    inpc.PropertyChanged += h;
                    detaches.Add(() => inpc.PropertyChanged -= h);
                }

                if (dock.VisibleDockables is INotifyCollectionChanged incc)
                {
                    // #357: on any tab add/remove, re-run the whole wiring (detach + re-subscribe) so a leaf
                    // dragged INTO an existing float also gets its own Title subscription. Without this, once
                    // the originally-wired tab is gone a later in-place retitle (global script switch) leaves
                    // this window's title bar + Window-menu entry stale. Re-wiring also refreshes the title.
                    NotifyCollectionChangedEventHandler h = (_, _) => WireHostWindowTitle(host);
                    incc.CollectionChanged += h;
                    detaches.Add(() => incc.CollectionChanged -= h);
                }

                if (dock.VisibleDockables != null)
                {
                    foreach (var child in dock.VisibleDockables)
                    {
                        WireTitleUpdates(host, child, depth + 1, detaches);
                    }
                }
            }
            else if (node is INotifyPropertyChanged leaf)
            {
                // Leaf content VM (book/tool): its Title can change in place (script switch → new
                // DisplayTitle → Title). A single-tab float has no tab-switch to otherwise refresh it.
                PropertyChangedEventHandler h = (_, e) =>
                {
                    if (e.PropertyName == nameof(IDockable.Title) || e.PropertyName == "DisplayTitle")
                    {
                        UpdateHostWindowTitle(host);
                    }
                };
                leaf.PropertyChanged += h;
                detaches.Add(() => leaf.PropertyChanged -= h);
            }
        }

        // Compute and apply the title for a floating window from its current content. Short-circuits when
        // the computed title is unchanged, so ordinary focus flapping doesn't churn SetTitle + the native
        // Window-menu rebuild (A8-5).
        internal void UpdateHostWindowTitle(IHostWindowTitleTarget host)
        {
            try
            {
                var newTitle = ComputeFloatingWindowTitle(host.Layout);
                if (string.Equals(host.Title, newTitle, StringComparison.Ordinal)) return;

                host.SetTitle(newTitle);
                // #284: the Window menu shows this title, so refresh the lists when it actually changes.
                (Application.Current as App)?.RebuildWindowMenus();
            }
            catch (Exception ex)
            {
                Log.Warning(ex, "*** Failed to update host window title ***");
            }
        }

        internal string ComputeFloatingWindowTitle(IDock? layout)
        {
            var leaves = new List<IDockable>();
            CollectLeafDockables(layout, leaves, 0);
            if (leaves.Count == 0) return DefaultFloatingWindowTitle;

            var active = FindActiveLeafDockable(layout) ?? leaves[0];
            var baseTitle = string.IsNullOrWhiteSpace(active.Title) ? DefaultFloatingWindowTitle : active.Title;

            var others = leaves.Count - 1;
            return others > 0 ? $"{baseTitle}  +{others}" : baseTitle;
        }

        // Leaves = the actual content view-models (books/tools), i.e. dockables that are not themselves docks.
        private static void CollectLeafDockables(IDockable? node, List<IDockable> leaves, int depth)
        {
            if (node == null || depth > 32) return;
            if (node is IDock dock)
            {
                if (dock.VisibleDockables != null)
                {
                    foreach (var child in dock.VisibleDockables)
                    {
                        CollectLeafDockables(child, leaves, depth + 1);
                    }
                }
            }
            else
            {
                leaves.Add(node);
            }
        }

        // Follow the ActiveDockable chain down to the focused leaf (the visible tab), or null if it
        // doesn't resolve to a leaf (caller then falls back to the first leaf).
        private static IDockable? FindActiveLeafDockable(IDockable? node)
        {
            var guard = 0;
            while (node is IDock dock && dock.ActiveDockable != null && guard++ < 32)
            {
                node = dock.ActiveDockable;
            }
            return node is IDock ? null : node;
        }

        // Check for empty floating windows and close them
        private void CheckForEmptyFloatingWindows()
        {
            try
            {
                Log.Debug("*** CheckForEmptyFloatingWindows called - Total host windows: {HostWindowCount} ***", HostWindows.Count);
                
                var emptyWindows = new List<CstHostWindow>();
                
                foreach (var hostWindow in HostWindows.OfType<CstHostWindow>().ToList())
                {
                    Log.Debug("*** Checking host window: {WindowId} ***", hostWindow.Id);

                    // A floating window is empty when it has NO real content anywhere — no documents AND no
                    // tools. Test the leaves of the whole layout, not a single DocumentDock:
                    //   • split float, drag one pane's book out → the OTHER pane still holds books, so the
                    //     window must stay (the old first-pane check closed it and orphaned them). (#39 tab-loss)
                    //   • move the LAST books out → CleanupEmptySplits removes the emptied DocumentDock entirely,
                    //     leaving a float with no DocumentDock at all; the old "needs a DocumentDock" gate left
                    //     that blank "CST Reader" window open forever. (#39 blank window)
                    // Leaf-based (not document-count) because floated TOOL panels (Search/Dictionary/Select a
                    // Book — all CanFloat=true) are real content with zero documents; a doc-count test would
                    // wrongly close them. Splitters are the only leaves that don't count as content.
                    var leaves = new List<IDockable>();
                    CollectLeafDockables(hostWindow.Layout, leaves, 0);
                    var contentLeaves = leaves.Count(l => l is not ProportionalDockSplitter);

                    Log.Debug("*** Host window {WindowId} - Layout: {LayoutType}, {LeafCount} leaf/leaves, {ContentCount} content (non-splitter) ***",
                        hostWindow.Id, hostWindow.Layout?.GetType().Name ?? "null", leaves.Count, contentLeaves);

                    if (contentLeaves == 0)
                    {
                        Log.Debug("*** EMPTY FLOATING WINDOW DETECTED: {WindowId} (no documents or tools) - scheduling for closure ***", hostWindow.Id);
                        emptyWindows.Add(hostWindow);
                    }
                }
                
                // Close empty windows
                foreach (var emptyWindow in emptyWindows)
                {
                    Log.Debug("*** AUTO-CLOSING EMPTY FLOATING WINDOW: {WindowId} ***", emptyWindow.Id);
                    CloseEmptyHostWindow(emptyWindow);
                }
                
                Log.Debug("*** CheckForEmptyFloatingWindows completed - Closed {EmptyWindowCount} empty windows ***", emptyWindows.Count);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR while checking for empty floating windows ***");
            }
        }
        
        /// <summary>
        /// Recursively traverse all dock layouts (main + floating windows) and clean up empty splits after drag operations.
        /// Internal so LayoutViewModel.RemoveToolFromLayout can collapse the empty dock left by hiding a panel. (DOCK-5)
        /// </summary>
        internal void CleanupEmptySplits()
        {
            try
            {
                Log.Debug("*** CleanupEmptySplits called - starting iterative cleanup (Main + {FloatingCount} floating windows) ***", HostWindows.Count);
                int totalRemoved = 0;
                int iteration = 0;
                
                // Keep running cleanup until no more empty splits are found
                // This ensures that removing one empty split doesn't leave parent splits empty
                while (true)
                {
                    iteration++;
                    Log.Debug("*** CleanupEmptySplits iteration {Iteration} ***", iteration);
                    
                    var emptySplits = new List<IDock>();
                    
                    // Check main window
                    if (_context is IDock rootDock && rootDock.VisibleDockables != null)
                    {
                        Log.Debug("*** Checking main window for empty splits ***");
                        foreach (var dockable in rootDock.VisibleDockables)
                        {
                            if (dockable is IDock dock)
                            {
                                FindEmptySplits(dock, emptySplits);
                            }
                        }
                    }
                    
                    // Check all floating windows
                    for (int i = 0; i < HostWindows.Count; i++)
                    {
                        var hostWindow = HostWindows[i];
                        
                        if (hostWindow is CstHostWindow cstHostWindow)
                        {
                            Log.Debug("*** Checking floating window {Index} ({WindowId}) for empty splits ***", i, cstHostWindow.Id);
                            
                            if (cstHostWindow.Layout is IDock floatingDock)
                            {
                                FindEmptySplits(floatingDock, emptySplits);
                            }
                            else
                            {
                                Log.Debug("***   Floating window {Index} has no dock layout ***", i);
                            }
                        }
                        else
                        {
                            Log.Debug("*** Floating window {Index}: Not CstHostWindow (Type: {WindowType}) ***", i, hostWindow.GetType().Name);
                        }
                    }
                    
                    Log.Debug("*** Iteration {Iteration}: Found {EmptySplitCount} empty splits to clean up ***", 
                        iteration, emptySplits.Count);
                    
                    // If no empty splits found, we're done
                    if (emptySplits.Count == 0)
                    {
                        Log.Debug("*** No more empty splits found - cleanup complete ***");
                        break;
                    }
                    
                    // Safety check: prevent infinite loops
                    if (iteration > 10)
                    {
                        Log.Warning("*** Too many cleanup iterations ({Iteration}) - stopping to prevent infinite loop ***", iteration);
                        break;
                    }
                    
                    // Clean up empty splits (do this in reverse order to avoid collection modification issues)
                    for (int i = emptySplits.Count - 1; i >= 0; i--)
                    {
                        var emptySplit = emptySplits[i];
                        RemoveEmptySplit(emptySplit);
                    }
                    
                    totalRemoved += emptySplits.Count;
                    Log.Debug("*** Iteration {Iteration}: Removed {RemovedCount} empty splits ***", 
                        iteration, emptySplits.Count);
                }
                
                Log.Debug("*** CleanupEmptySplits completed after {Iterations} iterations - Total removed: {TotalRemoved} empty splits ***", 
                    iteration, totalRemoved);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR during CleanupEmptySplits ***");
            }
        }
        
        /// <summary>
        /// Recursively find empty splits in the dock hierarchy
        /// </summary>
        internal void FindEmptySplits(IDock dock, List<IDock> emptySplits)
        {
            try
            {
                if (dock?.VisibleDockables == null)
                {
                    return;
                }
                
                Log.Debug("*** Examining dock: {DockType} (ID: {DockId}) with {DockableCount} dockables ***", 
                    dock.GetType().Name, dock.Id ?? "null", dock.VisibleDockables.Count);
                
                // Check if this is a ProportionalDock (split container)
                if (dock is ProportionalDock proportionalDock)
                {
                    // Count non-splitter dockables
                    var nonSplitterDockables = proportionalDock.VisibleDockables?
                        .Where(d => !(d is ProportionalDockSplitter))
                        .ToList() ?? new List<IDockable>();
                    
                    Log.Debug("*** ProportionalDock {DockId} has {NonSplitterCount} non-splitter dockables ***", 
                        proportionalDock.Id ?? "null", nonSplitterDockables.Count);
                    
                    // List each dockable for debugging
                    for (int i = 0; i < nonSplitterDockables.Count; i++)
                    {
                        var dockable = nonSplitterDockables[i];
                        Log.Debug("***   Child {Index}: {DockableType} (ID: {DockableId}) ***", 
                            i, dockable.GetType().Name, (dockable as IDockable)?.Id ?? "null");
                    }
                    
                    // Self-redundancy: collapse a single-child ProportionalDock regardless of its parent
                    // type. The child-scan below only runs for ProportionalDock parents, so a redundant
                    // wrapper sitting directly under a RootDock (e.g. around the protected MainDock) would
                    // otherwise never be flattened, leaving the tree one level short of the spine.
                    // (Protected spine and the intentional LeftTools wrapper are excluded.)
                    if (nonSplitterDockables.Count == 1 && nonSplitterDockables[0] is IDock
                        && !IsProtectedSpine(proportionalDock) && proportionalDock.Id != "LeftTools")
                    {
                        Log.Debug("*** REDUNDANT SINGLE-CHILD DOCK: {DockId} - collapsing ***", proportionalDock.Id ?? "null");
                        if (!emptySplits.Contains(proportionalDock))
                            emptySplits.Add(proportionalDock);
                    }

                    // Check for empty child docks
                    if (nonSplitterDockables.Count > 0)
                    {
                        bool allChildrenEmpty = true;
                        var emptyChildren = new List<IDock>();
                        
                        // Check ALL children and collect empty ones
                        foreach (var child in nonSplitterDockables)
                        {
                            if (child is IDock childDock)
                            {
                                bool isEmpty = IsEmptyDock(childDock);
                                Log.Debug("***     Child {ChildType} (ID: {ChildId}) is empty: {IsEmpty} ***", 
                                    childDock.GetType().Name, childDock.Id ?? "null", isEmpty);
                                    
                                if (isEmpty)
                                {
                                    emptyChildren.Add(childDock);
                                }
                                else
                                {
                                    allChildrenEmpty = false;
                                }
                            }
                            else
                            {
                                // Non-dock dockable (like a document or tool) - not empty
                                Log.Debug("***     Child {ChildType} is not a dock - not empty ***", 
                                    child.GetType().Name);
                                allChildrenEmpty = false;
                            }
                        }
                        
                        // Strategy 1: If ALL children are empty, mark the whole ProportionalDock for removal.
                        // BUT never mark a protected spine dock — instead fall through to Strategy 2 so its
                        // empty/redundant CHILDREN are removed (e.g. a redundant wrapper under MainDock is
                        // collapsed, promoting MainDocumentDock back up), letting the tree heal toward the
                        // spine without ever trying to delete the spine itself.
                        if (allChildrenEmpty && nonSplitterDockables.Count > 0 && !IsProtectedSpine(proportionalDock))
                        {
                            Log.Debug("*** EMPTY SPLIT DETECTED: ProportionalDock {DockId} - all {ChildCount} children are empty ***",
                                proportionalDock.Id ?? "null", nonSplitterDockables.Count);
                            emptySplits.Add(proportionalDock);
                        }
                        // Strategy 2: If some children are empty but not all, mark individual empty children
                        // (also handles the protected-parent case above: parent stays, empty children go)
                        else if (emptyChildren.Count > 0)
                        {
                            Log.Debug("*** PARTIAL EMPTY SPLIT DETECTED: ProportionalDock {DockId} - {EmptyCount} of {TotalCount} children are empty ***", 
                                proportionalDock.Id ?? "null", emptyChildren.Count, nonSplitterDockables.Count);
                            
                            // Add individual empty children to cleanup list
                            foreach (var emptyChild in emptyChildren)
                            {
                                Log.Debug("*** ADDING INDIVIDUAL EMPTY CHILD FOR CLEANUP: {ChildType} (ID: {ChildId}) ***", 
                                    emptyChild.GetType().Name, emptyChild.Id ?? "null");
                                emptySplits.Add(emptyChild);
                            }
                        }
                    }
                }
                
                // Recursively check child docks
                foreach (var dockable in dock.VisibleDockables)
                {
                    if (dockable is IDock childDock)
                    {
                        FindEmptySplits(childDock, emptySplits);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR in FindEmptySplits for dock {DockId} ***", dock?.Id ?? "null");
            }
        }
        
        /// <summary>
        /// Check if a dock is empty (contains no meaningful content)
        /// </summary>
        // The invariant spine — the ACTUAL dock instances created in CreateLayout (Root, WindowLayout,
        // MainDock, MainDocumentDock). Matched by REFERENCE, not by id: the framework can clone a dock and
        // copy its id (document-area splits produce several "MainDocumentDock"-id'd clones), and those
        // clones must NOT be protected — only the originals. See docs/architecture/DOCK_SUBSYSTEM.md.
        internal readonly List<IDockable> _spineDocks = new();

        internal bool IsProtectedSpine(IDockable? dock) =>
            dock != null && _spineDocks.Any(d => ReferenceEquals(d, dock));

        internal bool IsEmptyDock(IDock dock)
        {
            try
            {
                // Never treat a spine dock as empty/redundant — it stays put even when single-child.
                if (IsProtectedSpine(dock))
                {
                    return false;
                }

                if (dock?.VisibleDockables == null || dock.VisibleDockables.Count == 0)
                {
                    return true;
                }
                
                // For DocumentDock, check if it has any actual documents (Document OR ReactiveDocument)
                if (dock is DocumentDock documentDock)
                {
                    var documents = documentDock.VisibleDockables?
                        .Where(d => d is Document || d is ReactiveDocument)
                        .ToList() ?? new List<IDockable>();

                    // Enhanced logging to debug the empty dock issue
                    if (documentDock.VisibleDockables?.Count > 0)
                    {
                        Log.Debug("***   DocumentDock {DockId} has {Count} dockables:",
                            documentDock.Id ?? "null", documentDock.VisibleDockables.Count);
                        foreach (var dockable in documentDock.VisibleDockables)
                        {
                            Log.Debug("***     - {DockableType} (ID: {DockableId})",
                                dockable.GetType().Name, dockable.Id ?? "null");
                        }
                        Log.Debug("***   But {DocumentCount} are Document/ReactiveDocument", documents.Count);
                    }

                    return documents.Count == 0;
                }

                // For ToolDock, check if it has any actual tools (Tool OR ReactiveTool)
                if (dock is ToolDock toolDock)
                {
                    var tools = toolDock.VisibleDockables?
                        .Where(d => d is Tool || d is ReactiveTool)
                        .ToList() ?? new List<IDockable>();
                    return tools.Count == 0;
                }
                
                // For ProportionalDock, check if all children are empty OR if it's a redundant single-child container
                if (dock is ProportionalDock proportionalDock)
                {
                    var nonSplitterChildren = proportionalDock.VisibleDockables
                        ?.Where(d => !(d is ProportionalDockSplitter))
                        .ToList() ?? new List<IDockable>();
                    
                    if (nonSplitterChildren.Count == 0)
                    {
                        return true;
                    }
                    
                    // Check if this is a redundant single-child ProportionalDock (unnecessary nesting)
                    // IMPORTANT: Skip LeftTools - it's intentional for controlling main dock proportions
                    if (nonSplitterChildren.Count == 1 && nonSplitterChildren[0] is IDock)
                    {
                        if (proportionalDock.Id != "LeftTools")
                        {
                            Log.Debug("*** ProportionalDock {DockId} is redundant - has only one child dock (unnecessary nesting) ***",
                                proportionalDock.Id ?? "null");
                            return true;
                        }
                        else
                        {
                            Log.Debug("*** Skipping redundancy check for LeftTools - it's intentional for proportion control ***");
                            return false; // LeftTools is NOT redundant
                        }
                    }
                    
                    // Note: Duplicate DocumentDock IDs after splits are normal behavior from the framework
                    // Only mark as empty if we have actual empty DocumentDocks, not just duplicates
                    
                    // All children must be empty for the ProportionalDock to be empty
                    foreach (var child in nonSplitterChildren)
                    {
                        if (child is IDock childDock)
                        {
                            if (!IsEmptyDock(childDock))
                            {
                                return false;
                            }
                        }
                        else
                        {
                            // Non-dock dockable - not empty
                            return false;
                        }
                    }
                    
                    return true; // All children are empty
                }
                
                // Default: if dock has any visible dockables, it's not empty
                return false;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR in IsEmptyDock for dock {DockId} ***", dock?.Id ?? "null");
                return false;
            }
        }
        
        /// <summary>
        /// Remove an empty split from the layout
        /// </summary>
        private void RemoveEmptySplit(IDock emptySplit)
        {
            try
            {
                // Defense-in-depth: never remove a protected spine dock, even if something flagged it.
                if (IsProtectedSpine(emptySplit))
                {
                    Log.Warning("*** Refusing to remove protected spine dock: {DockId} ***", emptySplit.Id ?? "null");
                    return;
                }

                Log.Information("*** Removing empty split: {DockType} (ID: {DockId}) ***",
                    emptySplit.GetType().Name, emptySplit.Id ?? "null");
                
                // Find the parent dock
                var parent = FindParentDock(emptySplit);
                if (parent?.VisibleDockables != null && parent.VisibleDockables.Contains(emptySplit))
                {
                    // Special handling for ProportionalDock issues
                    if (emptySplit is ProportionalDock problemSplit)
                    {
                        var nonSplitterChildren = problemSplit.VisibleDockables
                            ?.Where(d => !(d is ProportionalDockSplitter))
                            .ToList() ?? new List<IDockable>();
                        
                        // Handle single-child ProportionalDock - replace with child
                        if (nonSplitterChildren.Count == 1 && nonSplitterChildren[0] is IDock onlyChild)
                        {
                            Log.Information("*** Replacing single-child ProportionalDock with its child: {ChildType} (ID: {ChildId}) ***", 
                                onlyChild.GetType().Name, onlyChild.Id ?? "null");
                            
                            // Replace the single-child ProportionalDock with its child
                            var index = parent.VisibleDockables.IndexOf(emptySplit);
                            if (index >= 0)
                            {
                                parent.VisibleDockables[index] = onlyChild;

                                // Re-home the surviving child: without this its Owner still points at the now-
                                // detached wrapper, so a follow-up base.SplitToDock (edge-drop is a two-step
                                // move+split) resolves `dockable.Owner` to the dead wrapper and splits inside a
                                // tree unreachable from any window — silently losing the dragged tab. (#39 data loss)
                                onlyChild.Owner = parent;

                                // Repoint active/default away from the removed wrapper, or the floating
                                // RootDock renders a dangling ActiveDockable → a blank window. (#39 blank window)
                                if (parent.ActiveDockable == emptySplit)
                                    parent.ActiveDockable = onlyChild;
                                if (parent.DefaultDockable == emptySplit)
                                    parent.DefaultDockable = onlyChild;

                                Log.Information("*** Successfully replaced single-child ProportionalDock with child ***");
                            }
                            else
                            {
                                Log.Warning("*** Could not find index of single-child ProportionalDock in parent ***");
                                // Fallback to regular removal
                            }
                            return;
                        }
                        
                        // Normal ProportionalDock removal - no special duplicate handling needed
                        // The framework creates duplicate DocumentDock IDs during splits which is normal behavior
                        
                        // If we get here, it's a ProportionalDock without special handling needed
                        Log.Debug("*** ProportionalDock has no special handling - removing completely ***");
                        parent.VisibleDockables.Remove(emptySplit);
                    }
                    else
                    {
                        Log.Information("*** Removing empty dock completely ***");
                        parent.VisibleDockables.Remove(emptySplit);
                    }

                    // A removed split must not stay referenced as the parent's active/default dockable — the
                    // floating RootDock renders ActiveDockable, so a dangling reference is a blank window.
                    // Repoint at a surviving non-splitter child (or null). (#39 blank window)
                    if (ReferenceEquals(parent.ActiveDockable, emptySplit) || ReferenceEquals(parent.DefaultDockable, emptySplit))
                    {
                        var survivor = parent.VisibleDockables?.FirstOrDefault(d => d is not ProportionalDockSplitter);
                        if (ReferenceEquals(parent.ActiveDockable, emptySplit)) parent.ActiveDockable = survivor;
                        if (ReferenceEquals(parent.DefaultDockable, emptySplit)) parent.DefaultDockable = survivor;
                    }

                    // If parent is also a ProportionalDock, clean up splitters
                    if (parent is ProportionalDock parentProportional)
                    {
                        CleanupSplitters(parentProportional);
                    }
                    
                    Log.Information("*** Successfully processed empty split ***");
                }
                else
                {
                    Log.Warning("*** Could not find parent dock for empty split: {DockId} ***", emptySplit.Id ?? "null");
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR removing empty split {DockId} ***", emptySplit?.Id ?? "null");
            }
        }
        
        /// <summary>
        /// Clean up unnecessary splitters in a ProportionalDock
        /// </summary>
        private void CleanupSplitters(ProportionalDock proportionalDock)
        {
            try
            {
                if (proportionalDock?.VisibleDockables == null)
                    return;
                
                var nonSplitterDockables = proportionalDock.VisibleDockables
                    .Where(d => !(d is ProportionalDockSplitter))
                    .ToList();
                
                Log.Debug("*** Cleaning up splitters in ProportionalDock {DockId} - {NonSplitterCount} non-splitter dockables ***", 
                    proportionalDock.Id ?? "null", nonSplitterDockables.Count);
                
                // If there's only one non-splitter dockable left, remove all splitters
                if (nonSplitterDockables.Count <= 1)
                {
                    var splitters = proportionalDock.VisibleDockables
                        .OfType<ProportionalDockSplitter>()
                        .ToList();
                    
                    foreach (var splitter in splitters)
                    {
                        Log.Information("*** Removing unnecessary splitter from ProportionalDock {DockId} ***", 
                            proportionalDock.Id ?? "null");
                        proportionalDock.VisibleDockables.Remove(splitter);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR cleaning up splitters in ProportionalDock {DockId} ***", 
                    proportionalDock?.Id ?? "null");
            }
        }
        
        /// <summary>
        /// Find the parent dock of a given dock by searching all dock hierarchies (main + floating windows)
        /// </summary>
        private IDock? FindParentDock(IDock targetDock)
        {
            try
            {
                Log.Debug("*** FindParentDock searching for parent of: {TargetDockType} (ID: {TargetDockId}) ***", 
                    targetDock?.GetType().Name, targetDock?.Id ?? "null");
                
                // Search in main window first
                if (_context is IDock rootDock && rootDock.VisibleDockables != null)
                {
                    Log.Debug("*** Searching in main window hierarchy ***");
                    var parent = targetDock != null ? FindParentDockRecursive(rootDock, targetDock) : null;
                    if (parent != null)
                    {
                        Log.Debug("*** Found parent in main window: {ParentType} (ID: {ParentId}) ***", 
                            parent.GetType().Name, parent.Id ?? "null");
                        return parent;
                    }
                }
                
                // Search in all floating windows
                for (int i = 0; i < HostWindows.Count; i++)
                {
                    var hostWindow = HostWindows[i];
                    
                    if (hostWindow is CstHostWindow cstHostWindow && cstHostWindow.Layout is IDock floatingDock)
                    {
                        Log.Debug("*** Searching in floating window {Index} ({WindowId}) ***", i, cstHostWindow.Id);
                        var parent = targetDock != null ? FindParentDockRecursive(floatingDock, targetDock) : null;
                        if (parent != null)
                        {
                            Log.Debug("*** Found parent in floating window {Index}: {ParentType} (ID: {ParentId}) ***", 
                                i, parent.GetType().Name, parent.Id ?? "null");
                            return parent;
                        }
                    }
                }
                
                Log.Warning("*** Parent dock not found in any hierarchy for: {TargetDockType} (ID: {TargetDockId}) ***", 
                    targetDock?.GetType().Name, targetDock?.Id ?? "null");
                return null;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR finding parent dock for {DockId} ***", targetDock?.Id ?? "null");
                return null;
            }
        }
        
        /// <summary>
        /// Recursively search for the parent dock
        /// </summary>
        private IDock? FindParentDockRecursive(IDock currentDock, IDock targetDock)
        {
            try
            {
                if (currentDock?.VisibleDockables == null)
                    return null;
                
                // Check if targetDock is a direct child of currentDock
                if (currentDock.VisibleDockables.Contains(targetDock))
                {
                    return currentDock;
                }
                
                // Recursively search in child docks
                foreach (var dockable in currentDock.VisibleDockables)
                {
                    if (dockable is IDock childDock)
                    {
                        var parent = FindParentDockRecursive(childDock, targetDock);
                        if (parent != null)
                        {
                            return parent;
                        }
                    }
                }
                
                return null;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR in FindParentDockRecursive for {CurrentDockId} ***", 
                    currentDock?.Id ?? "null");
                return null;
            }
        }

        /// <summary>
        /// Capture the current main dock proportions before adding documents
        /// This preserves any user adjustments to the splitter position
        /// </summary>
        /// <summary>
        /// State the whole MainDock row at once — the tool rail and the documents — so the columns always sum
        /// to one. Unconditional, unlike <see cref="RestoreMainDockProportionsImpl"/>, which only acts when it
        /// sees drift: after a column has been removed and rebuilt there is nothing to compare against, and
        /// the values that need writing are frequently the ones already stored.
        ///
        /// <para>The row lost its third column when the assistant moved into the tool rail (#906).</para>
        /// </summary>
        private void ApplyMainDockProportions()
        {
            try
            {
                if (ApplyMainDockRow(_mainDock, _mainDockLeftProportion) is not { } documentsShare) return;

                _mainDockRightProportion = documentsShare;

                Log.Debug("*** ApplyMainDockProportions: left={Left:F3}, documents={Docs:F3} ***",
                    1.0 - documentsShare, documentsShare);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** Error in ApplyMainDockProportions ***");
            }
        }

        /// <summary>
        /// Write the row's shares and answer what the documents ended up with, or null when there is no row to
        /// state. Split out from <see cref="ApplyMainDockProportions"/> so the arithmetic can be exercised
        /// without a constructed layout — everything the instance method adds is field access and logging,
        /// and the layout itself cannot be built in a test until #655 lands headless support.
        /// </summary>
        internal static double? ApplyMainDockRow(IDock? mainDock, double leftProportion)
        {
            if (mainDock?.VisibleDockables == null) return null;

            var left = mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "LeftTools")
                       ?? mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "LeftToolDock");
            var documents = mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "MainDocumentDock");

            // Only the columns actually present get a share, so hiding one hands its width to the
            // documents rather than leaving a gap the framework has to guess about.
            var leftShare = left != null ? leftProportion : 0;

            if (left != null) left.Proportion = leftShare;
            if (documents != null) documents.Proportion = 1.0 - leftShare;

            return 1.0 - leftShare;
        }

        /// <summary>
        /// Restate the column widths after a panel has been shown or hidden. The hide side matters as much as
        /// the show side: without it the closed column's width is left unclaimed and the framework decides
        /// what to do with it.
        /// </summary>
        internal void RebalanceMainDock()
        {
            ApplyMainDockProportions();
            Dispatcher.UIThread.Post(ApplyMainDockProportions, DispatcherPriority.Render);
            Dispatcher.UIThread.Post(ApplyMainDockProportions, DispatcherPriority.Loaded);
        }

        private void CaptureMainDockProportions()
        {
            try
            {
                if (_context is RootDock rootDock)
                {
                    // Find MainDock
                    var mainDock = FindDockByIdRecursive(rootDock, "MainDock") as ProportionalDock;
                    if (mainDock?.VisibleDockables == null)
                    {
                        Log.Debug("*** CaptureMainDockProportions: MainDock not found ***");
                        return;
                    }

                    // Find left dock - try both LeftTools (ProportionalDock wrapper) and LeftToolDock (direct ToolDock)
                    // The structure changes during app lifecycle
                    var leftDock = mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "LeftTools")
                                   ?? mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "LeftToolDock");
                    var documentDock = mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "MainDocumentDock");

                    if (leftDock != null && documentDock != null)
                    {
                        var oldLeft = _mainDockLeftProportion;
                        var oldRight = _mainDockRightProportion;

                        _mainDockLeftProportion = leftDock.Proportion;
                        _mainDockRightProportion = documentDock.Proportion;

                        Log.Debug("*** CaptureMainDockProportions: Captured Left={Left:F3} (ID: {LeftId}), Right={Right:F3} (was Left={OldLeft:F3}, Right={OldRight:F3}) ***",
                            _mainDockLeftProportion, leftDock.Id, _mainDockRightProportion, oldLeft, oldRight);
                    }
                    else
                    {
                        Log.Warning("*** CaptureMainDockProportions: Could not find left dock or MainDocumentDock (leftDock={LeftFound}, docDock={DocFound}) ***",
                            leftDock != null, documentDock != null);

                        // Debug: Log all visible dockables in MainDock to diagnose
                        Log.Debug("*** CaptureMainDockProportions: MainDock has {Count} visible dockables ***",
                            mainDock.VisibleDockables.Count);
                        foreach (var dockable in mainDock.VisibleDockables)
                        {
                            Log.Debug("***   - {Type} (ID: {Id}, Proportion: {Prop:F3}) ***",
                                dockable.GetType().Name, dockable.Id ?? "null", dockable.Proportion);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR in CaptureMainDockProportions ***");
            }
        }

        /// <summary>
        /// Restore the main dock proportions after adding documents
        /// This reverts any framework recalculation back to the user's chosen proportions
        /// Uses Dispatcher to delay restoration until after UI updates complete
        /// </summary>
        private void RestoreMainDockProportions()
        {
            // Schedule restoration with multiple priorities to ensure it happens after framework recalculation
            Dispatcher.UIThread.Post(() => RestoreMainDockProportionsImpl(), DispatcherPriority.Render);
            Dispatcher.UIThread.Post(() => RestoreMainDockProportionsImpl(), DispatcherPriority.Background);
            Dispatcher.UIThread.Post(() => RestoreMainDockProportionsImpl(), DispatcherPriority.Loaded);
        }

        /// <summary>
        /// Implementation of proportion restoration
        /// </summary>
        private void RestoreMainDockProportionsImpl()
        {
            try
            {
                if (_context is RootDock rootDock)
                {
                    // Find MainDock
                    var mainDock = FindDockByIdRecursive(rootDock, "MainDock") as ProportionalDock;
                    if (mainDock?.VisibleDockables == null)
                    {
                        Log.Debug("*** RestoreMainDockProportions: MainDock not found ***");
                        return;
                    }

                    // Find left dock - try both LeftTools (ProportionalDock wrapper) and LeftToolDock (direct ToolDock)
                    // The structure changes during app lifecycle
                    var leftDock = mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "LeftTools")
                                   ?? mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "LeftToolDock");
                    var documentDock = mainDock.VisibleDockables.FirstOrDefault(d => d.Id == "MainDocumentDock");

                    if (leftDock != null && documentDock != null)
                    {
                        var currentLeft = leftDock.Proportion;
                        var currentRight = documentDock.Proportion;

                        // Only restore if proportions have changed significantly (framework recalculated)
                        if (Math.Abs(currentLeft - _mainDockLeftProportion) > 0.01 ||
                            Math.Abs(currentRight - _mainDockRightProportion) > 0.01)
                        {
                            leftDock.Proportion = _mainDockLeftProportion;
                            documentDock.Proportion = _mainDockRightProportion;

                            Log.Debug("*** RestoreMainDockProportions: Restored proportions from Left={CurrentLeft:F3} (ID: {LeftId}), Right={CurrentRight:F3} to Left={TargetLeft:F3}, Right={TargetRight:F3} ***",
                                currentLeft, leftDock.Id, currentRight, _mainDockLeftProportion, _mainDockRightProportion);
                        }
                        else
                        {
                            Log.Debug("*** RestoreMainDockProportions: Proportions unchanged (Left={CurrentLeft:F3}, Right={CurrentRight:F3}), no restore needed ***",
                                currentLeft, currentRight);
                        }
                    }
                    else
                    {
                        Log.Warning("*** RestoreMainDockProportions: Could not find left dock or MainDocumentDock (leftDock={LeftFound}, docDock={DocFound}) ***",
                            leftDock != null, documentDock != null);

                        // Debug: Log all visible dockables in MainDock to diagnose
                        Log.Debug("*** RestoreMainDockProportions: MainDock has {Count} visible dockables ***",
                            mainDock.VisibleDockables.Count);
                        foreach (var dockable in mainDock.VisibleDockables)
                        {
                            Log.Debug("***   - {Type} (ID: {Id}, Proportion: {Prop:F3}) ***",
                                dockable.GetType().Name, dockable.Id ?? "null", dockable.Proportion);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR in RestoreMainDockProportions ***");
            }
        }

        /// <summary>
        /// Find a dock by ID recursively in the dock hierarchy
        /// </summary>
        private IDockable? FindDockByIdRecursive(IDock dock, string dockId)
        {
            if (dock.Id == dockId)
                return dock;

            if (dock.VisibleDockables != null)
            {
                foreach (var dockable in dock.VisibleDockables)
                {
                    if (dockable.Id == dockId)
                        return dockable;

                    if (dockable is IDock childDock)
                    {
                        var found = FindDockByIdRecursive(childDock, dockId);
                        if (found != null)
                            return found;
                    }
                }
            }

            return null;
        }

        // Close an empty host window without moving documents (since it's already empty)
        private void CloseEmptyHostWindow(CstHostWindow hostWindow)
        {
            try
            {
                Log.Debug("*** Closing empty host window: {WindowId} ***", hostWindow.Id);

                // Remove from our tracking first
                HostWindows.Remove(hostWindow);

                // Close the actual window
                hostWindow.Close();

                Log.Debug("*** Empty host window closed successfully ***");
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR closing empty host window: {WindowId} ***", hostWindow.Id);
            }
        }
        
        // Handle closing of host windows (manually closed or with remaining documents)
        public void CloseHostWindow(CstHostWindow hostWindow)
        {
            Log.Debug("*** CloseHostWindow called for: {WindowId} ***", hostWindow.Id);

            // Untrack FIRST: the close below empties this window's dock, and the collection-changed
            // monitor reacts to that by closing any empty window it finds in HostWindows — running
            // that against a window already inside its own Closing event would re-enter Close().
            // (Idempotent: CloseEmptyHostWindow untracks before Close(), so this is often a no-op.)
            HostWindows.Remove(hostWindow);
            Log.Debug("*** Host window removed from tracking. Remaining host windows: {Count} ***", HostWindows.Count);

            // Closing a floating window closes the tabs inside it, the way a browser window does.
            // (Originally these books were silently dropped — leaked VMs, ghost tabs next launch — DOCK-2
            // then rescued them back into the main window; that surprised users, since the red button
            // read as "close", so they are now really closed.)
            CloseDockablesInClosingWindow(hostWindow);

            // A CEF-hosting TOOL (the dictionary, #466) floated into this window is NOT covered above:
            // CloseDockablesInClosingWindow only walks DocumentDocks, and the tool is CanClose=false anyway.
            // Left alone, its live WebView stays in the recycling cache (keyed by the singleton VM); the next
            // View → Dictionary re-attaches that dead-window browser → SIGSEGV (#458). Dispose + evict it so a
            // fresh panel with a fresh browser is built when it's next shown. (#466, Fable)
            DisposeCefToolsInClosingWindow(hostWindow);

            // Update panel visibility state after removing window
            // This ensures menu checkmarks update correctly when panels were in the closed window
            if (App.MainWindow?.DataContext is LayoutViewModel layoutViewModel)
            {
                layoutViewModel.UpdatePanelVisibility();
                Log.Debug("*** Panel visibility updated after window close ***");
            }
        }

        // Dispose + evict the recycled View of any CEF-hosting TOOL (the dictionary) in a closing floating
        // window, so its live browser can't be re-attached from a destroyed window later. The tool's
        // singleton VM survives; only its View/browser is released, and a fresh one is built when the tool is
        // next shown. Skipped during shutdown (the whole app is going away). (#466)
        private void DisposeCefToolsInClosingWindow(CstHostWindow hostWindow)
        {
            if (App.IsShuttingDown) return;
            try
            {
                var leaves = new List<IDockable>();
                CollectLeafDockables(hostWindow.Layout, leaves, 0);
                foreach (var tool in leaves.OfType<DictionaryViewModel>())
                {
                    Log.Information("#466: disposing dictionary WebView with its closing floating window {WindowId}", hostWindow.Id);
                    DisposeAndEvictRecycledView(tool);
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "#466: error disposing CEF tool(s) in closing window {WindowId}", hostWindow.Id);
            }
        }

        // Close every tab in a closing floating window (books, PDFs) through the normal close path, so
        // each one gets its persisted state removed, its CEF browser disposed and its VM disposed —
        // the same treatment as closing the tab with the tab button or Cmd+W.
        private void CloseDockablesInClosingWindow(CstHostWindow hostWindow)
        {
            // During app shutdown every floating window closes as a matter of course: the books' states
            // are already saved and must stay saved so they restore next launch, so nothing is closed here.
            if (App.IsShuttingDown)
            {
                Log.Information("*** Skipping tab close for {WindowId} - application is shutting down ***", hostWindow.Id);
                return;
            }

            try
            {
                // Close tabs from EVERY pane, not just the first DocumentDock — a split floating window has
                // more than one, and closing only the first orphaned the rest (they stayed in the destroyed
                // window's dead layout, leaking a live browser). (#39 tab-loss)
                var toClose = FindAllDocumentDocksInLayout(hostWindow.Layout)
                    .SelectMany(d => d.VisibleDockables ?? Enumerable.Empty<IDockable>())
                    .ToList();
                if (toClose.Count == 0)
                {
                    Log.Debug("*** No tabs to close - window was already empty ***");
                    return;
                }

                Log.Information("*** Closing {Count} tab(s) with floating window {WindowId} ***", toClose.Count, hostWindow.Id);

                foreach (var dockable in toClose)
                {
                    try
                    {
                        if (dockable.CanClose)
                        {
                            CloseDockable(dockable);
                        }
                        else
                        {
                            // Nothing in a floating document dock opts out of closing today; if something
                            // ever does, leave it be rather than force it - and say so.
                            Log.Warning("*** Tab {Title} is not closable - left in the closing window {WindowId} ***",
                                dockable.Title, hostWindow.Id);
                        }
                    }
                    catch (Exception ex)
                    {
                        Log.Error(ex, "*** ERROR closing tab {Title} with its floating window ***", dockable.Title);
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, "*** ERROR closing tabs in closing window {WindowId} ***", hostWindow.Id);
            }
        }

        // Find which window contains a specific book instance
        private Window? FindWindowContainingBook(BookDisplayViewModel bookViewModel)
        {
            _logger.Debug("Searching for window containing book: {BookFile}", bookViewModel.Book.FileName);

            // Every document dock in the layout, not just the first one. A split has several, so a book in
            // the second pane used to be "not found in any window" and the dialog opened owned by the main
            // window instead. (#633)
            //
            // The consequence was not cosmetic: an owner in another window takes ACTIVATION with it, and on
            // macOS the click that returns activation to the book's own window is consumed by activating it
            // — never reaching the browser. So the next single click did not focus the book, and the
            // shortcut after it acted on whatever browser still held CEF focus. Reproduced with three books
            // in a split: the first two worked, the one whose dialog had just closed did not.
            if (App.MainWindow != null && DocumentTargetResolver.IsDocumentOf(_rootDock, bookViewModel))
            {
                _logger.Information("Book found in main window");
                return App.MainWindow;
            }

            foreach (var hostWindow in HostWindows)
            {
                if (hostWindow is CstHostWindow cstHostWindow &&
                    DocumentTargetResolver.IsDocumentOf(cstHostWindow.Layout, bookViewModel))
                {
                    _logger.Information("Book found in floating window: {WindowTitle}", cstHostWindow.Title);
                    return cstHostWindow;
                }
            }

            _logger.Warning("Book not found in any window");
            return null;
        }

        // Ensure all existing books have event subscriptions
        public void EnsureBookEventSubscriptions()
        {
            _logger.Debug("Ensuring event subscriptions for all books");
            int subscriptionCount = 0;

            // Subscribe to books in main window
            var mainDocDock = FindDocumentDock();
            if (mainDocDock?.VisibleDockables != null)
            {
                foreach (var dockable in mainDocDock.VisibleDockables)
                {
                    if (dockable is BookDisplayViewModel bookViewModel)
                    {
                        EnsureBookEventSubscription(bookViewModel);
                        subscriptionCount++;
                    }
                }
            }

            // Subscribe to books in floating windows
            foreach (var hostWindow in HostWindows.OfType<CstHostWindow>())
            {
                if (hostWindow.Layout != null)
                {
                    var docDock = FindDocumentDockInLayout(hostWindow.Layout) as DocumentDock;
                    if (docDock?.VisibleDockables != null)
                    {
                        foreach (var dockable in docDock.VisibleDockables)
                        {
                            if (dockable is BookDisplayViewModel bookViewModel)
                            {
                                EnsureBookEventSubscription(bookViewModel);
                                subscriptionCount++;
                            }
                        }
                    }
                }
            }

            _logger.Information("Event subscriptions ensured for {Count} books", subscriptionCount);
        }

        // Prefix carried by search-result tab titles; must survive title refreshes on script change. (DOCK-4)
        internal const string SearchTitlePrefix = "🔍 ";

        // Ensure a single book has ALL its per-book wiring (idempotent - won't duplicate subscriptions).
        // This is the ONE wiring point shared by the regular open path, the search open path, and
        // float/unfloat/rescue recreation — the two open paths previously wired slightly different
        // subsets inline and had drifted (search-opened books had no View Source, no title sync, and
        // no script-state handler; worse, they pre-added their id to _goToSubscribedBooks, which made
        // this method skip them forever). (DOCK-4)
        private void EnsureBookEventSubscription(BookDisplayViewModel bookViewModel)
        {
            // Check if already subscribed using the book's unique ID
            if (!_goToSubscribedBooks.Contains(bookViewModel.Id))
            {
                _logger.Debug("Adding book-action event subscriptions (Go To / Attha-Tika / View Source / title+script sync) for book: {BookFile} (ID: {BookId})",
                    bookViewModel.Book.FileName, bookViewModel.Id);

                bookViewModel.OpenGoToDialogRequested += () =>
                {
                    _logger.Information("OpenGoToDialogRequested event fired for book: {BookFile}", bookViewModel.Book.FileName);
                    Dispatcher.UIThread.Post(async () =>
                    {
                        try
                        {
                            await ShowGoToDialog(bookViewModel);
                        }
                        catch (Exception ex)
                        {
                            _logger.Error(ex, "Error showing Go To dialog");
                        }
                    });
                };

                // Attha/Tika linked-book buttons. Must be re-wired here (not only in the open-book create
                // path) so float/unfloat-created ViewModels keep working — they get a fresh GUID and route
                // through this method, so without this the buttons silently no-op after any float/unfloat.
                bookViewModel.OpenBookRequested += (linkedBook, anchorForLinked) =>
                {
                    _logger.Debug("Opening linked book: {BookFile} with anchor: {Anchor}", linkedBook.FileName, anchorForLinked ?? "null");
                    OpenBook(linkedBook, anchorForLinked);
                };

                // View Source PDFs — same reasoning as OpenBookRequested above.
                bookViewModel.OpenPdfRequested += (bookFilename, sourceType, volume, division, printPage) =>
                {
                    _logger.Information("OpenPdfRequested event fired for book: {BookFile}, source: {SourceType}, volume {Volume}, div {Division}, print page: {Page}",
                        bookFilename, sourceType, volume, division, printPage);
                    OpenPdf(bookFilename, sourceType, volume, division, printPage);
                };

                // Keep the tab title in sync when a script change regenerates DisplayTitle, preserving
                // the search-result prefix; and persist per-tab script changes into application state.
                bookViewModel.PropertyChanged += (sender, e) =>
                {
                    if (e.PropertyName == nameof(BookDisplayViewModel.DisplayTitle))
                    {
                        var prefix = bookViewModel.Title?.StartsWith(SearchTitlePrefix) == true
                            ? SearchTitlePrefix : string.Empty;
                        _logger.Information("DisplayTitle changed for document {DocumentId}: {OldTitle} -> {NewTitle}",
                            bookViewModel.Id, bookViewModel.Title, prefix + bookViewModel.DisplayTitle);
                        bookViewModel.Title = prefix + bookViewModel.DisplayTitle;
                    }
                    else if (e.PropertyName == nameof(BookDisplayViewModel.BookScript))
                    {
                        UpdateBookScriptInState(bookViewModel.Id, bookViewModel.BookScript);
                    }
                    // #224: persist the Footnotes / search-highlight toggles as the user flips them.
                    else if (e.PropertyName == nameof(BookDisplayViewModel.ShowFootnotes) ||
                             e.PropertyName == nameof(BookDisplayViewModel.ShowSearchTerms))
                    {
                        UpdateBookViewFlagsInState(bookViewModel.Id, bookViewModel.ShowFootnotes, bookViewModel.ShowSearchTerms);
                    }
                };

                _goToSubscribedBooks.Add(bookViewModel.Id);
            }
        }

        // Show Go To dialog for a book
        // Guards against a second Go To dialog stacking on top of the first. Every trigger (native menu,
        // the Avalonia tunnel handler, and the JS forward) funnels through here, so one flag covers them
        // all - a fast double ⌘G, or a menu click while a dialog is already up, no longer stacks modals.
        private bool _goToDialogOpen;

        private async System.Threading.Tasks.Task ShowGoToDialog(BookDisplayViewModel bookViewModel)
        {
            if (_goToDialogOpen)
            {
                _logger.Debug("Go To dialog already open - ignoring repeat request");
                return;
            }
            _goToDialogOpen = true;
            try
            {
                _logger.Information("Showing Go To dialog for book: {BookFile}", bookViewModel.Book.FileName);

                // Create dialog ViewModel, opening on whatever the reader last navigated with (#844).
                var dialogViewModel = new GoToDialogViewModel(bookViewModel, ReadPreferredGoToNumbering());

                // Create and show dialog
                var dialog = new GoToDialog(dialogViewModel);

                // Find the owner window - check if book is in a floating window or main window
                Window? ownerWindow = FindWindowContainingBook(bookViewModel);
                if (ownerWindow == null)
                {
                    _logger.Warning("Cannot find window containing book - falling back to main window");
                    ownerWindow = App.MainWindow;
                }

                if (ownerWindow == null)
                {
                    _logger.Warning("Cannot show Go To dialog - no window found");
                    return;
                }

                _logger.Information("Showing dialog with owner: {OwnerType}", ownerWindow.GetType().Name);

                // Show dialog modally
                var result = await dialog.ShowDialog<bool>(ownerWindow);

                if (result && !string.IsNullOrEmpty(dialogViewModel.ConstructedAnchor))
                {
                    _logger.Information("Go To navigation requested: {Anchor}", dialogViewModel.ConstructedAnchor);

                    // Remember the system the reader pressed OK with. Not on open, and not on cancel: the
                    // dialog may have OPENED on a fallback because this book lacks the reader's system, and
                    // writing that back merely for having been shown would convert them to it. (#844)
                    //
                    // Deliberately not gated on the navigation working: InvokeNavigateToChapter raises an
                    // event whose consumer runs JS that swallows a missing anchor, so "it succeeded" is not
                    // a fact this side can learn. What is recorded is what the reader chose.
                    WritePreferredGoToNumbering(dialogViewModel.SelectedType);

                    // Trigger navigation via internal invoke method
                    bookViewModel.InvokeNavigateToChapter(dialogViewModel.ConstructedAnchor);
                }
                else
                {
                    _logger.Debug("Go To dialog cancelled or no anchor constructed");
                }
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error showing Go To dialog");
            }
            finally
            {
                _goToDialogOpen = false;
            }
        }

    }
}