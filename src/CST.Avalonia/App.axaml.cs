using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Data.Core;
using Avalonia.Data.Core.Plugins;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Reactive;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CST.Avalonia.ViewModels;
using CST.Avalonia.Views;
using CST.Avalonia.Services;
using CST.Avalonia.Models;
using CST.Avalonia.Constants;
using CST.Avalonia.Input;
using Dock.Model.Core;
using Dock.Model.Mvvm.Controls;
using CST;
using CST.Conversion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Events;
using ReactiveUI;
using ReactiveUI.Builder;
using System.Reactive.Concurrency;
using System.Reactive.Linq;
using WebViewControl;
#if MACOS
using CST.Avalonia.Services.Platform.Mac;
#endif

namespace CST.Avalonia;

public partial class App : Application
{
    public static ServiceProvider? ServiceProvider { get; private set; }
    public static Window? MainWindow { get; private set; }

    // Opt-in loopback API server for AI tools; gated on settings at launch (restart to apply). (#186)
    private CST.Avalonia.Services.LocalApi.LocalApiLifecycle? _localApi;

    /// <summary>
    /// True once application shutdown has begun. Floating windows close as part of shutdown too;
    /// consumers (e.g. CstDockFactory.CloseHostWindow's book rescue) use this to distinguish
    /// "user closed this window" from "everything is closing" — after ShutdownRequested the saved
    /// state is already written and ServiceProvider may be disposed, so per-window rescue work
    /// must be skipped. (DOCK-2)
    /// </summary>
    public static bool IsShuttingDown { get; private set; }

    /// <summary>
    /// Resolves a service, or returns null once the provider has been disposed.
    ///
    /// <para>
    /// <c>ServiceProvider?.GetService&lt;T&gt;()</c> guards null but NOT disposal, and shutdown disposes the
    /// provider while work is still draining: a queued dispatcher callback, a CEF notification arriving as
    /// browsers tear down. Such a call throws <see cref="ObjectDisposedException"/> from a context with no
    /// handler, which aborts the process — observed as a crash on quit, from a focus callback that ran one
    /// dispatcher turn too late.
    /// </para>
    ///
    /// <para>
    /// Anything that can run during teardown should resolve through this. It returns null rather than
    /// throwing, which every such caller already handles, because by then there is nothing useful left to do.
    /// </para>
    /// </summary>
    public static T? TryGetService<T>() where T : class
    {
        try
        {
            return ServiceProvider?.GetService<T>();
        }
        catch (ObjectDisposedException)
        {
            return null;
        }
    }
    // Guards the ShutdownRequested handler against re-entrancy: desktop.Shutdown() re-raises ShutdownRequested,
    // so without this the handler would cancel the very shutdown it just initiated (leaving the app alive with
    // its menu bar) and re-run the save against a disposed ServiceProvider. 0 = not started, 1 = cleanup
    // running, 2 = cleanup done (let shutdown proceed).
    private int _shutdownState;

    /// <summary>
    /// The Assistant panel, once the container has built it — recorded by its registration rather than asked of the
    /// container, because asking builds it. Null while the Assistant has never been shown: there is then nothing to
    /// drain at Quit, and constructing the panel just to find that out is what this avoids. (#1018)
    /// </summary>
    private AiAssistantViewModel? _assistantPanel;

    private bool _hasRestoredInitialBooks = false;

    // Menu items for updating checkmarks across all windows
    private List<NativeMenuItem> _selectBookMenuItems = new List<NativeMenuItem>();
    private List<NativeMenuItem> _searchMenuItems = new List<NativeMenuItem>();
    private List<NativeMenuItem> _dictionaryMenuItems = new List<NativeMenuItem>();
    private List<NativeMenuItem> _assistantMenuItems = new List<NativeMenuItem>();

    // #284: the per-window "Window" submenu (main + each floating window). Each is repopulated with the
    // live window list (Minimize + a "jump to window" entry per open window) whenever windows open, close,
    // change title, or change activation. macOS shows the menu bar of the active window, so every window
    // carries its own copy of the (identical) list.
    private readonly Dictionary<Window, NativeMenu> _windowMenus = new();
    // #44: each window's File → "Open Recent" submenu, repopulated from the MRU list on any change.
    private readonly Dictionary<Window, NativeMenu> _recentMenus = new();
    private bool _recentBooksSubscribed;

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
        
        // ReactiveUI 23 replaced the static RxApp config with a builder. Set the UI-thread scheduler
        // (so ReactiveCommands/observables marshal to the UI thread) and the global exception handler.
        // (ReactiveUI.Avalonia was dropped; we supply our own AvaloniaUIThreadScheduler.)
        RxAppBuilder.CreateReactiveUIBuilder()
            .WithMainThreadScheduler(new AvaloniaUIThreadScheduler())
            .WithExceptionHandler(new ReactiveExceptionHandler())
            .Build();

        // Wire up native menu events on macOS
        if (OperatingSystem.IsMacOS())
        {
            SetupNativeMenuEvents();
        }
    }

    public override void OnFrameworkInitializationCompleted()
    {
        // FIX: Prevent "Chromium Safe Storage" keychain prompt on macOS
        // Use mock keychain to avoid system keychain access prompts
        if (OperatingSystem.IsMacOS())
        {
            WebView.Settings.AddCommandLineSwitch("use-mock-keychain", "");
            WebView.Settings.AddCommandLineSwitch("disable-password-generation", "");

            // CRITICAL: Set CEF subprocess path to helper bundle in packaged app
            // CEF needs to find the helper processes in the correct location
            // Use command line switch since WebViewControl doesn't expose CefSettings directly

            // Detect if we're running from an app bundle by checking executable path
            var exePath = Environment.ProcessPath;
            if (exePath != null && exePath.Contains(".app/Contents/MacOS/"))
            {
                // Extract bundle path from executable path
                // Executable: /path/to/CST Reader.app/Contents/MacOS/CST.Avalonia
                var macosIndex = exePath.IndexOf(".app/Contents/MacOS/");
                if (macosIndex > 0)
                {
                    var bundlePath = exePath.Substring(0, macosIndex + 4); // Include ".app"
                    var helperPath = Path.Combine(bundlePath,
                        "Contents/Frameworks/CST Reader Helper.app/Contents/MacOS/CST Reader Helper");

                    if (File.Exists(helperPath))
                    {
                        WebView.Settings.AddCommandLineSwitch("browser-subprocess-path", helperPath);
                        Log.Information("CEF Helper path set to: {HelperPath}", helperPath);
                    }
                    else
                    {
                        Log.Warning("CEF Helper not found at expected path: {HelperPath}", helperPath);
                    }
                }
            }
        }

        // Hardware-acceleration preference (#401). CEF renders off-screen (OSR) and composites onto the Avalonia
        // surface; under some GPUs/drivers (notably virtualized GPUs) that path stalls and the view goes black
        // until an input event. When the user turns hardware acceleration OFF we disable the GPU so CEF composites
        // in software. Windows-gated (the black-out class we've seen is Windows/virtual-GPU); macOS/Linux keep the
        // GPU. This switch must be set before the first WebView initializes CEF, so read the setting from disk here
        // (the same early-read approach as ReadSavedLogLevel; SettingsService isn't built yet).
        if (OperatingSystem.IsWindows() && !ReadSavedUseHardwareAcceleration())
        {
            WebView.Settings.AddCommandLineSwitch("disable-gpu", "");
            WebView.Settings.AddCommandLineSwitch("disable-gpu-compositing", "");
            Log.Information("Hardware acceleration disabled by preference; forcing software compositing for the WebView.");
        }

        // Disable persistent cache to use in-memory storage only
        // We still need to provide a path (WebViewLoader expects it), but PersistCache=false ensures it's temporary
        WebView.Settings.PersistCache = false;
        // Leave CachePath as default (temp directory) to avoid ArgumentNullException on cleanup

        // Welcome page will show startup status instead of separate splash screen
        Log.Information("Starting application with Welcome page status display");

        // Configure services
        var services = new ServiceCollection();
        ConfigureServices(services);
        ServiceProvider = services.BuildServiceProvider();

        // Apply any staged dictionary-asset updates (dpd-cst-subset, dppn, …) BEFORE anything opens those dbs. On
        // Windows a running-app install can't replace an open db, so it stages a ".pending" swap that we apply here
        // on the next launch. Covers ALL known asset paths; unconditional (not tied to whether/when a provider is
        // resolved) and a no-op when nothing is staged / on macOS/Linux. (#394/#468)
        if (DpdUpdateService.ApplyPendingInstall())
            Log.Information("Applied one or more staged dictionary-asset updates on launch.");

        // Bind the lemma provider's reopen to AssetInstalled HERE, before any view model exists. (#563)
        //
        // Order is the whole point. DictionaryViewModel subscribes to the same event to rebuild its picker,
        // and it is constructed a few lines below with the layout — so if this subscription were made later
        // (it used to be made during the background update check) the picker handler would run FIRST. It
        // posts to the UI thread and returns, so a rebuild could be dequeued while Reopen was still opening
        // the database, read DpdDictionarySource.IsAvailable as false, and leave DPD out of the picker with
        // nothing left to rebuild it. That is the reported symptom (#563) arriving by a second route.
        //
        // Subscribing before the layout makes this handler first in the multicast list, and it swaps
        // synchronously — so the provider is live before the picker is ever asked to look. (fable)
        SubscribeLemmaReopen();


        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            // Avoid duplicate validations from both Avalonia and the CommunityToolkit.
            // More info: https://docs.avaloniaui.net/docs/guides/development-guides/data-validation#manage-validationplugins
            DisableAvaloniaDataAnnotationValidation();

            // Get and initialize the OpenBookDialogViewModel BEFORE creating the layout
            var openBookViewModel = ServiceProvider.GetRequiredService<OpenBookDialogViewModel>();

            // Create the main window with dockable layout first so Welcome page can display status
            var layoutViewModel = new LayoutViewModel();
            MainWindow = new SimpleTabbedWindow
            {
                DataContext = layoutViewModel
            };

            desktop.MainWindow = MainWindow;

            // Close application when main window is closed
            desktop.ShutdownMode = ShutdownMode.OnMainWindowClose;

            // #568: a second launch (taskbar, Start menu, desktop shortcut) should bring THIS window forward
            // rather than appear to do nothing. macOS gets that from LaunchServices; everywhere else the
            // running process has to be asked, so start listening now that there is a window to raise.
            StartInstanceActivationListener();

            // Set up window-level menu events (View toggles + checkmarks). On macOS these back the system
            // menu bar; on Windows/Linux they back the in-window <NativeMenuBar/>. SetupWindowMenuEvents is
            // platform-agnostic; the macOS-only #284 Window-list helpers it calls simply no-op off macOS.
            SetupWindowMenuEvents();
            // Update panel visibility to sync initial checkmark state
            layoutViewModel.UpdatePanelVisibility();

            // Get the WelcomeViewModel to update startup status
            var welcomeViewModel = layoutViewModel.GetWelcomeViewModel();

            // When startup/indexing finishes, return focus to the tab that was active at restore - the
            // Welcome tab is only pulled forward while real work runs (re-index/download). (#56)
            if (welcomeViewModel != null)
                welcomeViewModel.StartupCompleted += OnStartupCompletedReturnFocus;

            // Show the window BEFORE starting initialization
            MainWindow.Show();
            // ...and make it the KEY window. macOS renders window-level menus (File/View/Tools/Window, declared
            // in SimpleTabbedWindow.axaml) only for the key window — without this the app can come up frontmost
            // but keyless, showing just the inert application menu from App.axaml until the user clicks the
            // window. Show() alone leaves that to OS goodwill, which doesn't hold when the launching process
            // keeps focus (e.g. started from a terminal). (#510)
            MainWindow.Activate();

            // Start background initialization tasks that depend on settings
            var initTask = Task.Run(async () =>
            {
                // Load settings first - MUST complete before indexing
                Dispatcher.UIThread.Post(() => welcomeViewModel?.SetStartupStatus("Loading settings..."));
                await LoadSettingsAsync();

                // ANNOUNCE THAT THE FONTS ARE REAL NOW. Nothing else does. (#836)
                //
                // Chrome that reads a script font is built BEFORE this: the dock layout is created at
                // startup and MainWindow.Show() has already run, so the tab strip has bound and read its
                // fonts against the DEFAULT settings object - Latin at size 12 - because FontService is a
                // pass-through to whatever SettingsService currently holds.
                //
                // LoadSettingsAsync swaps that object silently. FontSettingsChanged is raised only from the
                // Settings dialog's own setters, which is why opening Settings and changing nothing used to
                // "fix" the Welcome tab: it was the only thing in the app that ever announced fonts.
                //
                // Books escape this by accident rather than design - they are opened later in this same
                // task, after the settings are real. Anything built at layout time needs telling.
                //
                // On the UI thread: handlers raise PropertyChanged, and every existing caller of
                // UpdateFontSettings is a UI-thread setter, so raising from this pool thread would push
                // binding updates off-thread. (fable review)
                Dispatcher.UIThread.Post(() =>
                {
                    try
                    {
                        var fonts = ServiceProvider?.GetService<IFontService>();
                        var settings = ServiceProvider?.GetService<ISettingsService>()?.Settings;
                        if (fonts is not null && settings?.FontSettings is not null)
                            fonts.UpdateFontSettings(settings.FontSettings);
                    }
                    catch (Exception ex)
                    {
                        Log.Debug(ex, "Could not republish font settings after load");
                    }
                });

                // Load application state
                Dispatcher.UIThread.Post(() => welcomeViewModel?.SetStartupStatus("Loading application state..."));
                await LoadApplicationStateAsync();

                // Initialize script service from loaded state (will be called after state loads)
                // State service will notify ScriptService via event when state is ready

                // Pre-load fonts for all scripts to avoid UI delays in settings
                Dispatcher.UIThread.Post(() => welcomeViewModel?.SetStartupStatus("Pre-loading fonts..."));
                await InitializeFontsAsync();

                // Initialize the search index directory BEFORE checking for XML updates.
                // The update flow re-indexes downloaded files via IndexingService, which
                // needs its index directory set first; otherwise BookIndexer throws on an
                // empty path. (InitializeIndexingAsync below calls InitializeAsync again,
                // which is idempotent.)
                var indexingServiceInit = ServiceProvider?.GetRequiredService<IIndexingService>();
                if (indexingServiceInit != null)
                {
                    await indexingServiceInit.InitializeAsync();
                }

                // Check for XML updates first to ensure we have latest files
                Dispatcher.UIThread.Post(() => welcomeViewModel?.SetStartupStatus("Checking for XML updates..."));
                await CheckForXmlUpdatesAsync(welcomeViewModel);

                // Then initialize indexing with the updated files
                Dispatcher.UIThread.Post(() => welcomeViewModel?.SetStartupStatus("Checking search index..."));
                await InitializeIndexingAsync(welcomeViewModel);
            });

            // Wait for initialization to complete and hide status banner
            _ = Task.Run(async () =>
            {
                try
                {
                    await initTask;
                    Log.Information("Initialization completed - hiding welcome status banner");

                    // Hide the startup status banner on UI thread
                    Dispatcher.UIThread.Post(() =>
                    {
                        Log.Information("Calling CompleteStartup() to hide banner");
                        welcomeViewModel?.CompleteStartup();
                        Log.Information("CompleteStartup() called");
                    }, DispatcherPriority.Send);
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "Error during initialization");
                    // Hide status anyway on error
                    Dispatcher.UIThread.Post(() =>
                    {
                        Log.Warning("Hiding banner due to initialization error");
                        welcomeViewModel?.CompleteStartup();
                    }, DispatcherPriority.Send);
                }
            });


            // Handle book open requests - now they open as documents in the dockable layout
            openBookViewModel.BookOpenRequested += (book, anchor) =>
            {
                Log.Information("BookOpenRequested event received for: {BookFile} - {NavPath} at {Anchor}", book.FileName, book.LongNavPath, anchor ?? "start");
                
                // Open book via LayoutViewModel; a work's entry opens at the work (#1065)
                Log.Debug("Opening book via LayoutViewModel: {BookFile}", book.FileName);
                layoutViewModel.OpenBook(book, initialAnchor: anchor);
                Log.Debug("LayoutViewModel.OpenBook completed for: {BookFile}", book.FileName);
            };

            openBookViewModel.CloseRequested += () =>
            {
                // Route through TryShutdown so the ShutdownRequested handler runs the graceful
                // sequence (await state save -> dispose services). The old path fired the save
                // fire-and-forget and then hard-Shutdown()'d, racing the save against process exit. (XCUT-1)
                desktop.TryShutdown();
            };

            // Handle application shutdown to save state. desktop.Shutdown() below RE-RAISES ShutdownRequested,
            // so this handler is re-entrant and must be guarded (_shutdownState), or it cancels the very
            // shutdown it initiated — the "close the main window and the app (menu) stays alive" regression.
            desktop.ShutdownRequested += async (sender, args) =>
            {
                // Cleanup already finished — this is the re-raise from our own desktop.Shutdown(); let it
                // proceed (do NOT cancel, do NOT re-save against the disposed ServiceProvider).
                if (_shutdownState == 2)
                {
                    Log.Information("SHUTDOWN: cleanup already complete — allowing shutdown to proceed");
                    return;
                }

                // Cleanup is in flight from an earlier request (e.g. a second window closing). Cancel this one;
                // the in-flight sequence will finish and exit the app.
                if (_shutdownState == 1)
                {
                    args.Cancel = true;
                    return;
                }

                _shutdownState = 1;
                Log.Information("SHUTDOWN: ShutdownRequested event triggered");

                // From here on, window Closing events are part of shutdown, not user actions. (DOCK-2)
                IsShuttingDown = true;

                // Cancel THIS shutdown so the async save/dispose can complete before the process exits.
                args.Cancel = true;

                var cleanupFailed = false;
                try
                {
                    // The Assistant first, so a turn cut off by Quit is saved — and a first turn's session id is in
                    // application state — before the state save writes it. (#1018)
                    var panel = _assistantPanel;
                    await DrainAssistantThenSaveStateAsync(
                        panel is null
                            ? () => Task.CompletedTask
                            : () => panel.DrainAsync(AiAssistantViewModel.ShutdownDrainBound),
                        SaveApplicationStateAsync);

                    // Dispose ServiceProvider to trigger disposal of all singleton services
                    ServiceProvider?.Dispose();

                    Log.Information("SHUTDOWN: All cleanup completed, proceeding with shutdown");
                }
                catch (Exception ex)
                {
                    Log.Error(ex, "SHUTDOWN: Error during shutdown sequence");
                    cleanupFailed = true;
                }
                finally
                {
                    // Cleanup done (or failed) — re-request shutdown; the re-raise hits the _shutdownState == 2
                    // guard above and is allowed through, so the app actually exits exactly once. (On macOS the
                    // OS re-raise ultimately drives exit code 0; the non-zero code still applies on Win/Linux.)
                    _shutdownState = 2;
                    desktop.Shutdown(cleanupFailed ? 1 : 0);
                }
            };

            RegisterTerminationSignals(desktop);
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// Load settings on startup
    /// </summary>
    private async Task LoadSettingsAsync()
    {
        try
        {
            var settingsService = ServiceProvider?.GetRequiredService<ISettingsService>();
            if (settingsService != null)
            {
                await settingsService.LoadSettingsAsync();
                await StartLocalApiIfEnabledAsync(settingsService);

                // Startup calls the lifecycle directly rather than going through ApplyAiSettingsAsync, so the
                // catalogue refresh hung off that method never fired on a normal launch - a reader who enabled
                // AI once and never re-saved settings rode the same cache forever. (fable review)
                RefreshProviderCatalogueIfEnabled();

                // The layout is built BEFORE this completes -- the window opened seven milliseconds ahead of
                // the settings load in a measured run -- so anything in CreateLayout that reads a setting
                // reads the constructor defaults. The assistant's panel is gated on a setting, so it was
                // silently absent for a reader who HAD enabled it, and ticking an already-ticked box changed
                // nothing and so brought nothing back. Reconciled once, here, where the values are real. (#667)
                ReconcileAssistantPanel(settingsService);

                // Here for the reason the paragraph above gives, and it is the same bug one feature later.
                // SettingsService starts with `new Settings()` — master switch off, no connections — so a
                // gate consulted before this point reads the defaults, decides there is no AI on this
                // machine, and never probes on any launch ever. Placed INSIDE this method rather than after
                // the call to it, so the ordering is a property of the code rather than of where somebody
                // happened to put a line. (#817, fable)
                PrimeShellEnvironment();
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to load settings");
        }
    }

    /// <summary>
    /// Put the assistant panel in step with the settings, once those have actually been read.
    ///
    /// <para>Only ever ADDS a panel that startup could not know about. Removing one is left to the Settings
    /// toggle: a reader who closed the panel by hand this session has said something about what they want on
    /// screen, and a reconciliation pass is not the place to overrule it.</para>
    /// </summary>
    private static void ReconcileAssistantPanel(ISettingsService settingsService)
    {
        try
        {
            var settings = settingsService.Settings;
            if (!settings.Ai.Enabled || !settings.Ai.Chat.Enabled) return;

            Dispatcher.UIThread.Post(() =>
            {
                if (MainWindow?.DataContext is LayoutViewModel layout && !layout.IsAssistantPanelVisible)
                {
                    Log.Information("Assistant is enabled but its panel was not built at startup; adding it now");
                    // activate: false — this is the app catching up with settings that loaded after the
                    // layout was built, not the reader asking for the assistant.
                    //
                    // It does NOT override the #91 restore; it runs BEFORE it, and corrupts its input.
                    // Activating fires AttachLeftToolDockMonitor, which cannot tell an app-initiated
                    // activation from a reader's click — Dock's PropertyChanged carries no provenance — so it
                    // writes "AiAssistantTool" into Current.ActiveLeftToolId. That write lands after the
                    // state file has been read into Current and before #91 captures state.ActiveLeftToolId
                    // (state IS Current, as the capture's own comment notes). #91 then restores faithfully,
                    // from a value the app wrote a moment earlier, and the reader's saved tab is gone.
                    // Logged on 2026-08-30: add at 22.864, then "[#91] Restored active left-tool tab:
                    // AiAssistantTool" at 22.972. Not activating is what stops the write. (#919)
                    layout.ShowAssistantPanel(activate: false);
                }
            });
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Could not reconcile the assistant panel with the settings");
        }
    }

    /// <summary>
    /// Bring the loopback API server in line with the AI settings. This is BOTH the launch path and the path
    /// every later settings toggle takes (#529) — one code path, so the two cannot drift. Before this the
    /// settings were read once at startup and a toggle did nothing until relaunch.
    /// </summary>
    public static Task ApplyAiSettingsAsync()
    {
        // Refresh the provider catalogue whenever the AI settings are applied (#736). Startup calls this
        // separately, because it reaches the lifecycle directly and does not pass through here. Both are
        // needed: without the startup call a normal launch never refreshes; without this one, turning AI on
        // mid-session would wait for a relaunch, which is #529 exactly. Fire-and-forget - a checkbox must not
        // wait on a network call, and the catalogue degrades to its snapshot regardless.
        RefreshProviderCatalogueIfEnabled();

        if (Current is App { _localApi: { } lifecycle }) return lifecycle.ApplyAsync();
        return Task.CompletedTask;
    }

    private static void RefreshProviderCatalogueIfEnabled()
    {
        try
        {
            var settings = ServiceProvider?.GetService<ISettingsService>();
            // The master switch alone: this feeds the PROVIDERS list, which #739/#740 let a reader browse
            // while configuring connections, before the assistant itself is turned on. Keying it to the
            // assistant too would leave that screen on a stale catalogue. (fable review)
            if (settings?.Settings.Ai is not { Enabled: true }) return;

            if (ServiceProvider?.GetService<Services.Ai.IModelsDevCatalog>() is not { } catalogue) return;

            var presets = ServiceProvider?.GetService<Services.Ai.IAiPresetSource>();

            _ = Task.Run(async () =>
            {
                try
                {
                    await catalogue.RefreshAsync().ConfigureAwait(false);

                    // Rebuild after the fetch, so the list the reader sees reflects what just arrived rather
                    // than what was cached when the app started.
                    if (presets is not null) await presets.EnsureLoadedAsync().ConfigureAwait(false);
                }
                catch (Exception ex) { Log.Debug(ex, "Provider catalogue refresh failed (#736)"); }
            });
        }
        catch (Exception ex)
        {
            // Never let a catalogue refresh affect whether the AI settings apply.
            Log.Debug(ex, "Could not schedule a provider catalogue refresh (#736)");
        }
    }

    private async Task StartLocalApiIfEnabledAsync(ISettingsService settingsService)
    {
        var dir = CST.Avalonia.Constants.AppConstants.DataDirectory;   // single source of truth (#317 A6-9)
        var version = typeof(App).Assembly.GetName().Version?.ToString() ?? "unknown";

        _localApi = new CST.Avalonia.Services.LocalApi.LocalApiLifecycle(
            ServiceProvider, version, dir, Log.Logger, () => settingsService.Settings.Ai);

        // The first apply IS the launch start - it reads the same settings and takes the same route a toggle
        // would. LocalApiLifecycle swallows and records start failures, so this does not need its own try.
        await _localApi.ApplyAsync();
    }

    /// <summary>True when the loopback API was enabled but starting it threw, so AI access is silently
    /// non-functional. Surfaced for a Settings status indicator. (#316 A6-4)</summary>
    public bool LocalApiStartFailed => _localApi?.StartFailed ?? false;

    /// <summary>
    /// Pre-load fonts for all scripts to avoid UI delays in settings
    /// </summary>
    private async Task InitializeFontsAsync()
    {
        try
        {
            Log.Information("InitializeFontsAsync() started");

            // Book zoom (#572) reaches CEF through two reflection hops into non-public members of
            // WebViewControl/CefGlue. A package upgrade breaks that silently — the shortcut just stops
            // working — so report resolvability once, here, where it lands in the log next to the other
            // font/text startup lines. CefBrowserAccessTests fails the build for the same cause.
            CefBrowserAccess.Probe(Log.Logger);

            var fontService = ServiceProvider?.GetRequiredService<IFontService>();
            if (fontService != null)
            {
                Log.Information("Pre-loading fonts for all scripts...");
                await fontService.PreloadFontsForAllScriptsAsync();
                Log.Information("Font pre-loading completed successfully");
            }
            else
            {
                Log.Error("Could not get FontService from DI container");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error pre-loading fonts");
        }
    }

    /// <summary>
    /// Initialize the indexing service and build index if needed
    /// </summary>
    private async Task InitializeIndexingAsync(WelcomeViewModel? welcomeViewModel)
    {
        try
        {
            Log.Information("InitializeIndexingAsync() started");

            // Debug: Check if settings are available
            var settingsService = ServiceProvider?.GetRequiredService<ISettingsService>();
            if (settingsService != null)
            {
                Log.Information("Settings check - XmlBooksDirectory: '{XmlDirectory}'", settingsService.Settings.XmlBooksDirectory);
                Log.Information("Settings check - IndexDirectory: '{IndexDirectory}'", settingsService.Settings.IndexDirectory);
            }
            else
            {
                Log.Error("Could not get SettingsService from DI container");
            }

            var indexingService = ServiceProvider?.GetRequiredService<IIndexingService>();
            if (indexingService != null)
            {
                Log.Information("IndexingService obtained from DI container");

                Log.Information("Calling indexingService.InitializeAsync()...");
                await indexingService.InitializeAsync();
                Log.Information("indexingService.InitializeAsync() completed");

                // Always call BuildIndexAsync - it will handle both initial indexing and incremental updates
                Log.Information("Calling BuildIndexAsync to check for updates or build if needed...");

                // Create progress reporter for welcome page
                var progress = new Progress<CST.Lucene.IndexingProgress>(p =>
                {
                    if (p != null && !p.IsComplete)
                    {
                        Dispatcher.UIThread.Post(() =>
                        {
                            if (p.TotalBooks > 0)
                            {
                                welcomeViewModel?.SetStartupStatus($"Indexing book {p.CurrentBook} of {p.TotalBooks}...", isWork: true);
                            }
                            else if (!string.IsNullOrEmpty(p.StatusMessage))
                            {
                                welcomeViewModel?.SetStartupStatus(p.StatusMessage, isWork: true);
                            }
                        });
                    }
                });

                Log.Information("Calling indexingService.BuildIndexAsync()...");
                await indexingService.BuildIndexAsync(progress);
                Log.Information("indexingService.BuildIndexAsync() completed");

                // The search pane restored its query before this build; if a build since the start changed the index, run
                // that search again so its results and saved term selection come from the new index. (#1049)
                var searchVm = ServiceProvider?.GetService<SearchViewModel>();
                if (searchVm != null)
                    await searchVm.RerunRestoredSearchAfterIndexBuildAsync(indexingService.HasIndexedBooks);

                Log.Information("Indexing service initialized successfully");
            }
            else
            {
                Log.Error("Could not get IndexingService from DI container");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to initialize indexing: {ErrorMessage}", ex.Message);
            // Don't fail the app startup if indexing fails
        }
    }

    /// <summary>
    /// Bind the DPD lemma provider's reopen to the asset-install event. Called at startup, before the layout
    /// (and so before <c>DictionaryViewModel</c>) subscribes to the same event. (#536/#563)
    /// </summary>
    /// <summary>
    /// The only variables the shell probe is allowed to keep. (#817)
    ///
    /// <para>Resolved when the probe runs, not when the container is built. The provider catalogue loads
    /// asynchronously, and a set captured at registration would be empty — which would filter out every name
    /// the reader is about to ask about and make the whole feature silently inert. Awaiting the catalogue
    /// costs nothing here because this already runs on the thread pool, behind everything the reader can
    /// see.</para>
    ///
    /// <para>Two sources, and both are needed. The catalogue covers discovery — offering a key the reader has
    /// not connected yet. The stored connections cover the moment of use: a reader who adopted a variable last
    /// session must still authenticate with it after a relaunch, and that name is in settings whether or not
    /// the catalogue ever loads.</para>
    /// </summary>
    private static async Task<IReadOnlyCollection<string>> ShellVariablesOfInterestAsync(
        IServiceProvider services, CancellationToken ct)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);

        var presets = services.GetService<Services.Ai.IAiPresetSource>();
        if (presets is not null)
        {
            // Best effort, and time-boxed. EnsureLoadedAsync serialises behind the models.dev fetch, whose
            // HttpClient allows 30 seconds — and Completion is awaited on the chat send path, so an
            // unreachable network would stall a request for half a minute on behalf of a shell probe that
            // takes milliseconds. Presets are already seeded from the bundled snapshot in the constructor;
            // what the fetch adds is newly listed providers, which is not worth a send-path stall. (fable)
            using var catalogue = CancellationTokenSource.CreateLinkedTokenSource(ct);
            catalogue.CancelAfter(TimeSpan.FromSeconds(3));
            try { await presets.EnsureLoadedAsync(catalogue.Token); }
            catch { /* the bundled snapshot, or the stored connections below, or nothing */ }

            foreach (var preset in presets.Presets)
                foreach (var name in preset.EnvironmentVariables)
                    if (!string.IsNullOrWhiteSpace(name)) names.Add(name);
        }

        var settings = services.GetService<ISettingsService>()?.Settings;
        foreach (var connection in settings?.Ai?.Chat?.Connections ?? new List<Models.AiConnectionRecord>())
            if (connection is { UsesEnvironmentKey: true, EnvironmentVariable: { } variable }
                && !string.IsNullOrWhiteSpace(variable))
                names.Add(variable);

        return names;
    }

    /// <summary>
    /// Runs the shell probe, but only for readers an AI feature is actually live for. (#817)
    ///
    /// <para>CST Reader opens Pāli texts; the AI master switch ships off, and most launches never touch any of
    /// this. Spawning a login shell on every launch to serve a feature most readers have not enabled fails the
    /// proportionality test twice over — it costs everyone for the few, and it puts a <c>zsh -il</c> in the
    /// process list of a text reader, which a reader auditing their machine would be right to ask about.</para>
    /// </summary>
    private void PrimeShellEnvironment()
    {
        var settings = ServiceProvider?.GetService<ISettingsService>()?.Settings;
        if (!ShouldPrimeShellEnvironment(settings)) return;

        ServiceProvider?.GetService<Services.Ai.Credentials.IShellEnvironment>()?.Prime();
    }

    /// <summary>
    /// Whether a launch should probe. Split out to be testable without an app instance. (#817)
    ///
    /// <para>The second arm is the one that matters and the one easy to leave out. A reader can hold a
    /// connection adopted from the environment while the chat surface itself is off, and turning chat back on
    /// does not go through here. Priming on a stored environment-key connection is what stops that reader's
    /// first request of the session losing a race with the probe.</para>
    /// </summary>
    internal static bool ShouldPrimeShellEnvironment(Models.Settings? settings)
    {
        if (settings?.Ai is not { } ai) return false;

        // The reader's own switch, and it ANDs rather than replaces (#820). Proportionality still applies:
        // leaving this on — which is the default — must not make an ordinary launch of a text reader spawn a
        // login shell for a feature nobody on this machine uses.
        if (!ai.ReadLoginShellEnvironment) return false;

        if (ai.Enabled) return true;

        return ai.Chat?.Connections?.Any(
            c => c is { UsesEnvironmentKey: true } && !string.IsNullOrWhiteSpace(c.EnvironmentVariable)) == true;
    }

    private void SubscribeLemmaReopen()
    {
        var updates = ServiceProvider?.GetService<IDpdUpdateService>();
        if (updates is null)
            return;
        var provider = ServiceProvider?.GetService<CST.Lemma.ILemmaProvider>();

        // Resolved here rather than left optional, and complained about when it is missing — the same
        // loudness the provider half already gets below, and for the same reason: this and the DI
        // registration are edited in different places, and a registration renamed away would drop the
        // dossier invalidation silently, leaving stale reports after an asset update with nothing to say so.
        var reports = ServiceProvider?.GetService<Services.ILemmaReportService>();
        if (reports is null)
            Log.Error(
                "No ILemmaReportService is registered, so cached lemma reports will NOT be invalidated when a "
                + "dpd asset is installed: the reader keeps seeing the superseded asset's glosses and version "
                + "for every lemma already visited, until restart (#869).");

        BindLemmaReopen(updates, provider, reports);
    }

    /// <summary>
    /// The binding itself, split out so it can be tested without an app instance. (#563)
    ///
    /// <para>It logs loudly when the registered provider is not reopenable rather than quietly doing nothing.
    /// The DI registration and this handler are edited in different places and years apart; a registration
    /// changed back to a bare <c>SqliteLemmaProvider</c> would otherwise revive #536 with no error, no log and
    /// no failing test — the asset installs, the event fires, and DPD stays dark until the next launch. (fable)</para>
    /// </summary>
    /// <returns>true when the reopen was bound; false when the registered provider cannot be reopened.</returns>
    /// <param name="reports">The dossier cache, cleared alongside the reopen. Optional so the provider half
    /// can still be tested on its own.</param>
    internal static bool BindLemmaReopen(
        IDpdUpdateService updates, CST.Lemma.ILemmaProvider? provider,
        Services.ILemmaReportService? reports = null)
    {
        if (provider is not Services.ReopenableLemmaProvider reopenable)
        {
            Log.Error(
                "The lemma provider is registered as {Type}, which cannot be reopened. A dpd asset installed "
                + "mid-session will not become available until the next launch (#536). Register "
                + "ReopenableLemmaProvider instead.",
                provider?.GetType().Name ?? "nothing");
            return false;
        }

        // An asset that lands mid-session must become usable WITHOUT a restart (#536). The registry already
        // evaluates IsAvailable live, so the only thing that cannot notice on its own is the DPD lemma
        // provider, which binds availability at construction. The dictionary panel rebuilds its own picker off
        // this same event.
        updates.AssetInstalled += id =>
        {
            if (!string.Equals(id, DpdAssetId, StringComparison.OrdinalIgnoreCase))
                return;
            reopenable.Reopen();

            // A dossier is assembled from this asset's glosses and counts and stamped with its version, and
            // up to 32 of them are held. Reopening the provider without clearing them leaves the reader
            // looking at the superseded asset's report — footer version and all — for every lemma they had
            // already visited, which is the same staleness #869 fixes one layer down and would have survived
            // the fix. InvalidateCache existed for exactly this and had no callers. (#869, R13-3)
            reports?.InvalidateCache();

            Log.Information("Reopened the lemma provider after the {Id} asset was installed; available={Available}",
                id, reopenable.IsAvailable);
        };
        return true;
    }

    /// <summary>The manifest id of the DPD asset — the only one the lemma provider reads.</summary>
    internal const string DpdAssetId = "dpd";
    
    /// <summary>
    /// Check for XML data updates from GitHub repository
    /// </summary>
    private async Task CheckForXmlUpdatesAsync(WelcomeViewModel? welcomeViewModel)
    {
        try
        {
            Log.Information("CheckForXmlUpdatesAsync() started");

            // Initialize XmlFileDatesService first since XmlUpdateService depends on it
            var xmlFileDatesService = ServiceProvider?.GetRequiredService<IXmlFileDatesService>();
            if (xmlFileDatesService == null)
            {
                Log.Warning("XmlFileDatesService not available in DI container");
                return;
            }

            Log.Information("Initializing XmlFileDatesService...");
            await xmlFileDatesService.InitializeAsync();
            Log.Information("XmlFileDatesService initialized");

            var xmlUpdateService = ServiceProvider?.GetRequiredService<IXmlUpdateService>();
            if (xmlUpdateService == null)
            {
                Log.Warning("XmlUpdateService not available in DI container");
                return;
            }

            // Subscribe to status updates for logging and welcome page
            xmlUpdateService.UpdateStatusChanged += message =>
            {
                Log.Information("XML Update Status: {Message}", message);

                // Skip completion messages to avoid race condition with banner hiding
                if (message.Contains("up to date", StringComparison.OrdinalIgnoreCase) ||
                    message.Contains("complete", StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                // Update welcome page status
                Dispatcher.UIThread.Post(() =>
                {
                    welcomeViewModel?.SetStartupStatus(message, isWork: true);
                });
            };

            // Check for updates (this will handle first-time download if needed)
            await xmlUpdateService.CheckForUpdatesAsync();

            Log.Information("CheckForXmlUpdatesAsync() completed");

            // dpd-cst-subset asset (lemma / dictionary / sandhi): check + download in the BACKGROUND
            // (fire-and-forget) so a ~60 MB download never delays startup. Availability is driven by file
            // presence, so a freshly downloaded asset simply activates on the NEXT launch. (#390)
            var dpdUpdateService = ServiceProvider?.GetService<IDpdUpdateService>();
            if (dpdUpdateService != null)
            {
                dpdUpdateService.StatusChanged += message => Log.Information("DPD Asset Status: {Message}", message);
                // The AssetInstalled -> Reopen binding is NOT made here. It has to be established before the
                // dictionary panel subscribes to the same event, which happens when the layout is built long
                // before this runs — see SubscribeLemmaReopen at startup. (#536/#563)
                _ = Task.Run(() => dpdUpdateService.CheckAndUpdateAsync());
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error checking for XML updates");
            // Don't propagate the error - allow the app to continue even if update check fails
        }
    }

    /// <summary>
    /// #564: apply any pending user-data migrations and persist the record of what ran. A migration that
    /// fails or defers is left unrecorded so it retries next launch; nothing here blocks startup.
    /// </summary>
    private static async Task RunDataMigrationsAsync(IApplicationStateService stateService)
    {
        try
        {
            var settingsService = ServiceProvider?.GetService<ISettingsService>();
            var context = new DataMigrations.Context
            {
                Settings = settingsService?.Settings,
                DataDirectory = AppConstants.DataDirectory,
                BundledDictionariesDirectory = BundledResourceLocator.Resolve("dictionaries"),
            };

            // Mutate state on the UI thread. ApplicationStateService's snapshot-free serialization rests on
            // "all mutations happen on the UI thread" (STATE-2), and this runs on the startup background
            // task - so without the hop, the 60-second save timer can serialize AppliedDataMigrations while
            // the runner is still adding to it. Migrations themselves are I/O, but they are brief and this
            // already runs before the window is interactive. (#564)
            IReadOnlyList<string> notes = Array.Empty<string>();
            await Dispatcher.UIThread.InvokeAsync(() => notes = DataMigrations.Run(stateService.Current, context));

            foreach (var note in notes)
            {
                // A failure is worth more than an Information line: it means a migration will be retried
                // and may keep failing, which nobody will notice buried among ordinary startup chatter.
                if (note.Contains(DataMigrations.FailureMarker, StringComparison.Ordinal))
                    Log.Error("Data migration: {Note}", note);
                else
                    Log.Information("Data migration: {Note}", note);
            }

            // Dirty the state whenever anything happened. Strictly this over-fires: a deferral records
            // nothing, so that launch rewrites an unchanged file. And for an install that deliberately
            // keeps a retired directory - a glossary of its own in en/ - the deferral is the steady state,
            // so that redundant write recurs every launch rather than being a one-off after something went
            // wrong. One small file write at startup is not worth the alternative, which would mean
            // inspecting the notes to guess whether an id was added and coupling this to their wording.
            if (notes.Count > 0)
                stateService.MarkDirty();
            if (context.SettingsChanged)
                settingsService?.RequestSave();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Data migrations failed; continuing startup");
        }
    }

    /// <summary>
    /// Load application state on startup - equivalent to CST4 AppState.Deserialize()
    /// </summary>
    private async Task LoadApplicationStateAsync()
    {
        try
        {
            var stateService = ServiceProvider?.GetRequiredService<IApplicationStateService>();
            if (stateService != null)
            {
                // Subscribe to state changes for future modifications (not for initial load)
                stateService.StateChanged += OnApplicationStateChanged;
                
                await stateService.LoadStateAsync();

                // #564: migrate the user DATA directory, in one explicit place rather than scattered
                // through the services that own each part of it.
                //
                // Do NOT read an ordering guarantee into this position. DictionaryService is already
                // constructed (and has already seeded) by the time this runs - it is resolved during
                // layout creation, well before this startup task - so this is not "before anything reads
                // the data". A migration must therefore be safe to run against a data directory that is
                // already live, and must not depend on running before or after any particular service.
                await RunDataMigrationsAsync(stateService);

                // Manually handle initial state restoration without StateChanged events
                await InitializeFromLoadedState(stateService.Current);
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to load application state");
        }
        finally
        {
            await SettleStateLoadAsync(
                AssistantRestoreTrigger.Shared,
                async () =>
                {
                    // Deterministic replacement for the Open Book panel's old ctor Task.Delay(100) guess: build
                    // its tree only after the state load has settled, so restore reads the real ExpandedNodeKeys
                    // and the user's first expand/collapse can't clobber the persisted expansion. In finally (not
                    // the try) so a failed load still builds the panel against the default empty state rather than
                    // leaving it blank. Idempotent. (SCRIPT-5)
                    var openBookViewModel = ServiceProvider?.GetService<OpenBookDialogViewModel>();
                    if (openBookViewModel != null)
                        await Dispatcher.UIThread.InvokeAsync(() => openBookViewModel.InitializeFromState());
                });
        }
    }

    /// <summary>
    /// What happens once the state load has settled, whether or not it succeeded. Pulled out of
    /// <see cref="LoadApplicationStateAsync"/> so its ORDER can be tested: <c>App</c> cannot be built in a test
    /// host, but this can, with both steps handed in.
    ///
    /// <para><b>The Assistant's trigger goes first.</b> It tells the restore that
    /// <c>ActiveAssistantSessionId</c> is now real — or, after a failed load, that the defaults are in, which still
    /// have conversations to list — and restores now if the Assistant is on (#849; review finding 5). The
    /// open-book work after it can throw, and anything placed after a throw never runs: the trigger would then
    /// believe state had never loaded, and the Assistant would have no restore and no list for the whole session.
    /// The trigger cannot throw in its turn (<c>AssistantEnabled</c> swallows its own failures; the restore is
    /// posted and failure-isolated), so putting it first protects it without changing how an open-book failure
    /// propagates. (review L1; tested by <c>AppStateLoadSettleTests</c>)</para>
    /// </summary>
    internal static async Task SettleStateLoadAsync(AssistantRestoreTrigger trigger, Func<Task> initializeOpenBook)
    {
        trigger.OnStateLoaded();
        await initializeOpenBook();
    }
    
    /// <summary>
    /// The first two steps of Quit, in order: settle the Assistant, then save application state. Pulled out of the
    /// <c>ShutdownRequested</c> handler, as <see cref="SettleStateLoadAsync"/> was out of the launch, so the ORDER can
    /// be tested without building <c>App</c>. (#1018; tested by <c>AppShutdownDrainTests</c>)
    ///
    /// <para><b>The drain goes first.</b> A conversation's first turn writes <c>ActiveAssistantSessionId</c> when it
    /// ends; ended after the state save, the session file exists and the next launch does not know to reopen it.
    /// When the panel was never built — the Assistant is off, or was never shown — the caller hands in a drain that
    /// does nothing.</para>
    ///
    /// <para><b>A drain that throws cannot cost the state save.</b> The panel's drain already catches its own
    /// failures; this is the second net, because what is behind it — the window layout, the open books — matters to
    /// every reader, and the Assistant to some.</para>
    /// </summary>
    internal static async Task DrainAssistantThenSaveStateAsync(Func<Task> drainAssistant, Func<Task> saveState)
    {
        try
        {
            await drainAssistant();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "SHUTDOWN: the assistant drain failed; saving state anyway");
        }

        await saveState();
    }

    private async Task InitializeFromLoadedState(ApplicationState state)
    {
        // #91: capture the saved active left-tool id NOW, before the window is shown/interactive, so a user
        // clicking a tool tab during startup can't overwrite Current.ActiveLeftToolId before we restore it
        // (state IS Current). Applied on the UI thread after the window state restore below.
        var savedActiveLeftToolId = state.ActiveLeftToolId;

        // Initialize script service with loaded script preference
        var scriptService = ServiceProvider?.GetRequiredService<IScriptService>();
        if (scriptService != null)
        {
            scriptService.InitializeFromState();
        }

        // Restore the Search pane inputs now that state is loaded. The SearchViewModel singleton may be
        // constructed before the async load completes, so its ctor only wires up saving - the restore is
        // applied here. Marshalled to the UI thread (this may run off it) since it constructs the VM if
        // needed and updates bound properties. (#87)
        var searchState = state.SearchDialog;
        Dispatcher.UIThread.Post(() =>
        {
            var searchViewModel = ServiceProvider?.GetService<SearchViewModel>();
            searchViewModel?.ApplyState(searchState);
        });

        // Same story for the Dictionary panel: its VM singleton is built during the dock layout build, before
        // this load completes, so it reads registry order + no saved source. Reapply the persisted source
        // enable/order preference and selection now that state is available. (#479)
        Dispatcher.UIThread.Post(() =>
        {
            var dictionaryViewModel = ServiceProvider?.GetService<DictionaryViewModel>();
            dictionaryViewModel?.ApplyState();
        });

        // The Assistant panel's restore is NOT here: LoadApplicationStateAsync's finally hands it to
        // AssistantRestoreTrigger once this has run, where the "is the assistant on" check and a panel shown by the
        // Settings toggle are decided under one lock. [fsnow]: "Restore the last session silently". (#849)

        // #44: the recent-books menu reads the (now-loaded) persisted MRU list; refresh it so the saved list
        // shows on launch even if the window's menu was registered before this load finished.
        Dispatcher.UIThread.Post(RebuildRecentMenus);
        
        // Restore main window state (dimensions, position, etc.) - MUST be on UI thread
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop &&
            desktop.MainWindow is SimpleTabbedWindow mainWindow)
        {
            await Dispatcher.UIThread.InvokeAsync(() => mainWindow.RestoreWindowState());
            // #91: restore which left-tool tab (Select a Book / Search / Dictionary) was active at last close.
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (mainWindow.DataContext is LayoutViewModel layoutViewModel)
                    layoutViewModel.Factory.RestoreActiveLeftTool(savedActiveLeftToolId);
            });
        }
        
        // Restore book windows if any exist
        if (state.BookWindows.Any() && !_hasRestoredInitialBooks)
        {
            _hasRestoredInitialBooks = true;

            // CRITICAL: Make a copy of BookWindows BEFORE clearing, since state.BookWindows
            // and stateService.Current.BookWindows reference the same list!
            var bookWindowsToRestore = state.BookWindows.ToList();
            Log.Information("Captured {Count} book windows to restore", bookWindowsToRestore.Count);

            // Clear existing bookWindows before restoration so we start clean and only restored books
            // end up in state. This is a plain list mutation (no StateChanged), so it needs no suppression;
            // RestoreBookWindowsAsync suppresses events around the actual book-opening.
            var stateService = ServiceProvider?.GetRequiredService<IApplicationStateService>();
            if (stateService != null)
            {
                Log.Information("Clearing {Count} existing book window entries before restoration", stateService.Current.BookWindows.Count);
                stateService.Current.BookWindows.Clear();
            }

            // Awaited so the event-subscription pass below runs strictly after restoration. The restore
            // waits on the window's readiness signal instead of a fixed delay. (#70)
            await RestoreBookWindowsAsync(bookWindowsToRestore);
        }

        // Ensure all books have event subscriptions. Runs after the window is ready and after any book
        // restoration has completed - on the UI thread, no fixed delay (was Task.Delay(1000)). (#70)
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop2 &&
            desktop2.MainWindow is SimpleTabbedWindow readyWindow)
        {
            await readyWindow.WhenReady;
            await Dispatcher.UIThread.InvokeAsync(() =>
            {
                if (readyWindow.DataContext is LayoutViewModel layoutViewModel &&
                    layoutViewModel.Factory is CstDockFactory factory)
                {
                    Log.Information("Calling EnsureBookEventSubscriptions");
                    factory.EnsureBookEventSubscriptions();
                }
                else
                {
                    Log.Warning("Could not ensure book event subscriptions - factory not found");
                }
            }, DispatcherPriority.Background);
        }
    }

    private void OnApplicationStateChanged(ApplicationState state)
    {
        // This method is called whenever application state changes during normal operation
        // Book window restoration should only happen at startup, not during state changes
        // Removing restoration logic to prevent duplicate book opening bug
        
        // Future: Could add other state change handling here if needed
    }

    private async Task RestoreBookWindowsAsync(List<BookWindowState> bookWindows)
    {
        try
        {
            Log.Information("Restoring {BookCount} book windows from saved state", bookWindows.Count);

            if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop ||
                desktop.MainWindow is not SimpleTabbedWindow mainWindow)
            {
                Log.Warning("Main window not available for book restoration");
                return;
            }

            // Deterministic readiness instead of Task.Delay(500): wait until the window's UI is ready. (#70)
            await mainWindow.WhenReady;

            var stateService = ServiceProvider?.GetRequiredService<IApplicationStateService>();
            try
            {
                // Suppress StateChanged events during restoration to prevent a feedback loop
                if (stateService != null)
                    stateService.SetStateChangedEventsSuppression(true);

                string? selectedBookWindowId = null;

                // First pass: open all books (on the UI thread) and note which one should be selected
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    // Restored in TAB ORDER, not in list order — see BookRestoreOrder for why the distinction
                    // exists and why the sort has to be a stable one. (#623)
                    var bookWindowsCopy = BookRestoreOrder.Apply(bookWindows);
                    foreach (var bookWindowState in bookWindowsCopy)
                    {
                        try
                        {
                            if (bookWindowState.IsSelected)
                                selectedBookWindowId = bookWindowState.WindowId;

                            if (bookWindowState.BookIndex >= 0 && bookWindowState.BookIndex < Books.Inst.Count)
                            {
                                var book = Books.Inst[bookWindowState.BookIndex];
                                if (book.FileName == bookWindowState.BookFileName)
                                {
                                    Log.Information("Restoring book: {BookFile} with WindowId: {WindowId}, SearchTerms: {TermCount}, Positions: {PosCount}, Anchor: {Anchor}",
                                        book.FileName, bookWindowState.WindowId, bookWindowState.SearchTerms.Count, bookWindowState.SearchPositions.Count,
                                        bookWindowState.CurrentAnchor ?? "null");
                                    if (!bookWindowState.IsSelected && !string.IsNullOrEmpty(bookWindowState.WindowId))
                                        BooksRestoredWithoutKeyboard.Add(bookWindowState.WindowId);
                                    mainWindow.OpenBook(book, bookWindowState.SearchTerms, bookWindowState.BookScript, bookWindowState.WindowId,
                                        bookWindowState.DocId, bookWindowState.SearchPositions, bookWindowState.CurrentAnchor,
                                        bookWindowState.CurrentHitIndex, bookWindowState.ShowFootnotes, bookWindowState.ShowSearchTerms,
                                        bookWindowState.ReadingPosition);
                                    Log.Debug("Book restored: {BookFile} with script: {Script}, anchor: {Anchor}",
                                        book.FileName, bookWindowState.BookScript, bookWindowState.CurrentAnchor ?? "null");
                                }
                                else
                                {
                                    Log.Warning("Book filename mismatch: expected {ExpectedFile}, got {ActualFile}", bookWindowState.BookFileName, book.FileName);
                                }
                            }
                            else
                            {
                                Log.Warning("Invalid book index: {BookIndex}", bookWindowState.BookIndex);
                            }
                        }
                        catch (Exception ex)
                        {
                            Log.Error(ex, "Failed to restore book {BookFile}", bookWindowState.BookFileName);
                        }
                    }
                });

                // Remember the active tab so it can be re-selected after startup work (a re-index pulls the
                // Welcome tab forward to show progress). (#56)
                _restoredSelectedWindowId = selectedBookWindowId;

                // Second pass: restore the selected tab after the tabs have had a layout pass. Background
                // priority runs after pending layout - deterministic, replaces Task.Delay(100). (#70)
                if (!string.IsNullOrEmpty(selectedBookWindowId))
                    await Dispatcher.UIThread.InvokeAsync(() => RestoreSelectedBookTab(selectedBookWindowId),
                        DispatcherPriority.Background);
            }
            finally
            {
                if (stateService != null)
                    stateService.SetStateChangedEventsSuppression(false);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to restore book windows");
        }
    }

    /// <summary>
    /// Ids of books restored at startup that were NOT the selected tab at quit: they load without taking the
    /// keyboard, so it lands on the book the reader left active. Consumed by BookDisplayView.TryTakeKeyboard.
    /// </summary>
    internal static readonly HashSet<string> BooksRestoredWithoutKeyboard = new(StringComparer.Ordinal);

    // WindowId of the book tab that was active when state was restored; re-selected after startup work
    // finishes (a re-index pulls the Welcome tab forward). Null/empty when no book tab was active. (#56)
    private string? _restoredSelectedWindowId;

    private void OnStartupCompletedReturnFocus()
    {
        var id = _restoredSelectedWindowId;
        if (string.IsNullOrEmpty(id))
            return; // nothing was active to return to (e.g. user closed on the Welcome tab)

        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop &&
                    desktop.MainWindow is SimpleTabbedWindow mainWindow &&
                    mainWindow.DataContext is LayoutViewModel layoutViewModel)
                {
                    var documentDock = FindDocumentDockInLayout(layoutViewModel.Layout);
                    // Only return focus if the Welcome tab is still active - don't yank a user who
                    // deliberately switched to a book tab while the work was running. (#56)
                    if (documentDock?.ActiveDockable is WelcomeViewModel)
                        RestoreSelectedBookTab(id);
                }
            }
            catch (Exception ex)
            {
                Log.Debug(ex, "Could not return focus to restored tab after startup");
            }
        }, DispatcherPriority.Background);
    }

    private void RestoreSelectedBookTab(string selectedWindowId)
    {
        try
        {
            Log.Debug("Attempting to restore selection to book with WindowId: {WindowId}", selectedWindowId);
            
            // Get the layout to access the document dock
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && 
                desktop.MainWindow is SimpleTabbedWindow mainWindow &&
                mainWindow.DataContext is LayoutViewModel layoutViewModel)
            {
                // Find the document dock by traversing the layout hierarchy
                var documentDock = FindDocumentDockInLayout(layoutViewModel.Layout);
                
                if (documentDock != null)
                {
                    Log.Debug("Found {DockableCount} visible dockables in document dock", documentDock.VisibleDockables?.Count ?? 0);
                    
                    // Log all document IDs for debugging
                    if (documentDock.VisibleDockables != null)
                    {
                        foreach (var doc in documentDock.VisibleDockables)
                        {
                            Log.Debug("  Document ID: {DocumentId}", doc.Id);
                        }
                    }
                    
                    // Find the document with the matching WindowId (exact match)
                    var targetDocument = documentDock.VisibleDockables?
                        .FirstOrDefault(d => d.Id == selectedWindowId);
                    
                    if (targetDocument != null)
                    {
                        documentDock.ActiveDockable = targetDocument;
                        Log.Information("Successfully restored selection to book with WindowId: {WindowId}", selectedWindowId);
                    }
                    else
                    {
                        Log.Warning("Could not find document with WindowId: {WindowId}", selectedWindowId);
                        // Fallback: select the last opened tab if no specific selection found
                        if (documentDock.VisibleDockables?.Count > 0)
                        {
                            documentDock.ActiveDockable = documentDock.VisibleDockables.Last();
                            Log.Debug("Fallback: Selected last opened tab");
                        }
                    }
                }
                else
                {
                    Log.Warning("Could not find document dock for tab selection restoration");
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to restore selected tab");
        }
    }
    
    private IDock? FindDocumentDockInLayout(IDock? dock)
    {
        if (dock == null) return null;
        
        // Check if this dock is the MainDocumentDock or any DocumentDock
        if (dock.Id == "MainDocumentDock" || dock is DocumentDock)
        {
            return dock;
        }
        
        // Recursively search in visible dockables
        if (dock.VisibleDockables != null)
        {
            foreach (var child in dock.VisibleDockables)
            {
                if (child is IDock childDock)
                {
                    var result = FindDocumentDockInLayout(childDock);
                    if (result != null) return result;
                }
            }
        }
        
        return null;
    }

    /// <summary>
    /// Save application state on shutdown - equivalent to CST4 AppState.Serialize()
    /// </summary>
    private async Task SaveApplicationStateAsync()
    {
        try
        {
            Log.Information("SHUTDOWN: Starting final application state save");
            var stateService = ServiceProvider?.GetRequiredService<IApplicationStateService>();
            if (stateService != null)
            {
                // Re-capture the latest live ViewModel state (scroll position, search hit
                // index, etc.) BEFORE serializing. Per-VM capture otherwise only happens on
                // a tab switch, so anything changed since the last switch is lost on close —
                // notably when the window is closed with the red button instead of Cmd+Q.
                if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop &&
                    desktop.MainWindow is SimpleTabbedWindow mainWindow &&
                    mainWindow.DataContext is LayoutViewModel layoutViewModel &&
                    layoutViewModel.Factory is CstDockFactory factory)
                {
                    Log.Information("SHUTDOWN: Re-capturing live book window states before save");
                    await factory.SaveAllBookWindowStatesAsync();

                    // Final main-window geometry capture (bypasses the debounce). On Cmd+Q this
                    // handler runs BEFORE the window's Closing event, so without this the state
                    // file was written with geometry up to 500ms stale — and window MOVES were
                    // previously never captured at all. (DOCK-6)
                    mainWindow.SaveWindowState(force: true);
                }

                // Force immediate save on shutdown
                var success = await stateService.ForceSaveAsync();
                Log.Information("SHUTDOWN: Final state save completed - Success: {Success}", success);
            }
            else
            {
                Log.Warning("SHUTDOWN: ApplicationStateService not available");
            }

            // Flush any pending debounced settings save so a change made within the debounce window
            // isn't lost on close. (#67)
            var settingsService = ServiceProvider?.GetService<ISettingsService>();
            if (settingsService != null)
            {
                await settingsService.FlushPendingSaveAsync();
                Log.Information("SHUTDOWN: Pending settings save flushed");
            }

            if (_localApi != null)
            {
                await _localApi.DisposeAsync();
                Log.Information("SHUTDOWN: Local API server stopped");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "SHUTDOWN: Failed to save application state");
        }
    }

    private static LogEventLevel ParseLogLevel(string? name) => name?.ToLowerInvariant() switch
    {
        "debug" => LogEventLevel.Debug,
        "information" => LogEventLevel.Information,
        "warning" => LogEventLevel.Warning,
        "error" => LogEventLevel.Error,
        "fatal" => LogEventLevel.Fatal,
        _ => LogEventLevel.Information
    };

    // Peek the persisted log level straight from settings.json. This runs before DI is built, and we
    // deliberately don't use SettingsService: its ctor never reads disk (so .Settings would just be
    // defaults), and LoadSettingsAsync() has side effects (migration saves, default-directory creation)
    // that must not fire from a throwaway probe. Returns null (-> default Information) on any failure. (STATE-1)
    private static string? ReadSavedLogLevel()
    {
        try
        {
            var settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                AppConstants.AppDataDirectoryName,
                "settings.json");
            if (!File.Exists(settingsPath))
                return null;

            var json = File.ReadAllText(settingsPath);
            var settings = JsonSerializer.Deserialize<Settings>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return settings?.DeveloperSettings?.LogLevel;
        }
        catch
        {
            return null;
        }
    }

    // Peek the persisted hardware-acceleration preference straight from settings.json, before DI is built (the
    // CEF disable-gpu switch must be set before the first WebView initializes CEF). Same rationale/caveats as
    // ReadSavedLogLevel. Defaults to true (accelerated) when unset or unreadable. (#401)
    private static bool ReadSavedUseHardwareAcceleration()
    {
        try
        {
            var settingsPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                AppConstants.AppDataDirectoryName,
                "settings.json");
            if (!File.Exists(settingsPath))
                return true;

            var json = File.ReadAllText(settingsPath);
            var settings = JsonSerializer.Deserialize<Settings>(json,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return settings?.UseHardwareAcceleration ?? true;
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// The one control over how much gets logged, for the life of the process. (#882)
    ///
    /// <para>Held here rather than passed around because the Settings panel changes it and the logger is
    /// built here; a switch is the whole mechanism, so there is nothing else to share.</para>
    /// </summary>
    internal static readonly Serilog.Core.LoggingLevelSwitch LogLevelSwitch =
        new(Serilog.Events.LogEventLevel.Information);

    private void ConfigureServices(IServiceCollection services)
    {
        // Configure logging with priority: Environment Variable > Saved Setting > Default.
        // Env var wins (debugging); otherwise use the persisted DeveloperSettings.LogLevel. (STATE-1)
        var envLogLevel = Environment.GetEnvironmentVariable("CST_LOG_LEVEL");
        var logLevel = !string.IsNullOrEmpty(envLogLevel)
            ? ParseLogLevel(envLogLevel)
            : ParseLogLevel(ReadSavedLogLevel());

        // Get the logs directory in user's Application Support
        var appSupportDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            AppConstants.AppDataDirectoryName);
        var logsDir = Path.Combine(appSupportDir, "logs");
        
        // Ensure logs directory exists
        if (!Directory.Exists(logsDir))
        {
            Directory.CreateDirectory(logsDir);
        }
        
        var logPath = Path.Combine(logsDir, "cst-avalonia-.log");
        
        // The level is a SWITCH, not a baked-in minimum, so changing it later needs no second logger. (#882)
        //
        // Rebuilding was the old answer, and it is wrong twice over. Serilog's file sink defaults to
        // exclusive access, so on Windows the replacement could not open the log file the original still
        // held and file logging died silently. Disposing the original to free that handle is worse: every
        // `Log.ForContext<T>()` captured at construction — 20+ of them, plus every MEL ILogger<T> the DI
        // container hands out — is bound to the pipeline it was made from, so disposing it silently stops
        // THEIR file output, on every platform, while the console sink goes on working and hides it. Both
        // failures land the moment the reader changes the log level, which is the moment they are trying to
        // gather diagnostics. A switch has neither problem, and unlike either version it applies the new
        // level to loggers already captured. (fable review)
        LogLevelSwitch.MinimumLevel = logLevel;

        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.ControlledBy(LogLevelSwitch)
            .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss.fff} {Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
            .WriteTo.File(logPath, 
                rollingInterval: RollingInterval.Day,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff} [{Level:u3}] {SourceContext} {Message:lj}{NewLine}{Exception}")
            .Enrich.FromLogContext()
            .CreateLogger();

        services.AddLogging(builder => builder.AddSerilog());

#if MACOS
        // Conditionally register the Mac-specific font service
        if (RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            services.AddSingleton<MacFontService>();
        }
#endif

        // Register services
        services.AddSingleton<ILocalizationService, LocalizationService>();
        services.AddSingleton<IScriptService, ScriptService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IFontService, FontService>();
        // Per-script book-text zoom (#572). Separate from IFontService: that owns app chrome fonts, this
        // owns book content size, and #574 made zoom the only per-script size control there is.
        services.AddSingleton<IBookZoomService>(sp =>
            new BookZoomService(sp.GetRequiredService<ISettingsService>()));
        // Which documents the user has recently worked in (#621). A singleton because it is one history
        // across every window: each window selects its own entries by asking whether its layout contains
        // them, which is also what keeps tool activations out of the answer.
        services.AddSingleton<ActiveDocumentTracker>();
        services.AddSingleton<IApplicationStateService, ApplicationStateService>();
        services.AddSingleton<ChapterListsService>();
        // Reloads an open book when its XML file changes on disk (#1239).
        services.AddSingleton<BookFileWatcher>();
        // Recently-opened-books (MRU) list backing the File → Open Recent menu (#44).
        services.AddSingleton<RecentBooksService>();
        // services.AddSingleton<IBookService, BookService>();
        services.AddSingleton<ISearchService, SearchService>();
        // The single "present the reader in context" command shared by every surface (#187).
        services.AddSingleton<Services.Presentation.IPresentationService, Services.Presentation.PresentationService>();
        services.AddSingleton<IDictionaryService, DictionaryService>();

        // Lemma/dictionary/sandhi (dpd-cst-subset asset — our derived DPD subset for CST). NOT AI-gated — a core
        // reading/search feature; availability is driven by FILE PRESENCE alone (no setting), degrading to "off"
        // when absent. Seeded/downloaded to <app-support>/CSTReader/dpd-cst-subset/.
        // Wrapped in ReopenableLemmaProvider because SqliteLemmaProvider binds IsAvailable in its constructor:
        // on a first run the asset downloads AFTER startup, so the raw provider stayed unavailable for the whole
        // session and DPD only appeared after a restart. The wrapper is reopened on AssetInstalled. (#536)
        var dpdCstSubsetPath = Services.DpdUpdateService.DpdSubsetPath;
        services.AddSingleton<CST.Lemma.ILemmaProvider>(_ => new Services.ReopenableLemmaProvider(dpdCstSubsetPath));
        services.AddSingleton<ILemmaSearchService, LemmaSearchService>();

        // Surface B (#580/#593). The bundler takes the lemma service with GetService, not GetRequiredService:
        // the DPD-lemma asset is a separate download, so its absence is a supported configuration that the
        // bundler reports rather than a wiring error.
        services.AddSingleton<Services.Ai.IReaderStateService, Services.Ai.ReaderStateService>();
        services.AddSingleton<Services.Ai.IAiContextBundler>(sp => new Services.Ai.AiContextBundler(
            sp.GetRequiredService<CST.Tools.IPassageTool>(),
            sp.GetService<ILemmaSearchService>(),
            typeof(App).Assembly.GetName().Version?.ToString() ?? "unknown",
            sp.GetRequiredService<ILogger<Services.Ai.AiContextBundler>>()));

        // The prompt layer (#582). Singleton so a rejected user override is reported once rather than
        // re-discovered per request; the store re-reads the override FILE on every Get, so an edit made outside
        // the app takes effect on the next invocation without a restart.
        services.AddSingleton<Services.Ai.IPromptTemplateStore, Services.Ai.PromptTemplateStore>();
        services.AddSingleton<Services.Ai.IPromptBuilder, Services.Ai.PromptBuilder>();

        // The orchestrator (#583). IAiCredentialStore is resolved with GetService because #579 has not landed:
        // its absence is a supported configuration — a local runner on loopback needs no key — which the
        // resolver reports rather than treating as a wiring error.
        services.AddSingleton<Services.Ai.IChatProviderResolver>(sp => new Services.Ai.ChatProviderResolver(
            sp.GetRequiredService<ISettingsService>(),
            sp.GetService<Services.Ai.IAiCredentialStore>(),
            sp.GetRequiredService<ILoggerFactory>(),
            sp.GetService<Services.Ai.Credentials.IAiEnvironmentKeys>(),
            sp.GetService<Services.Ai.IAiPresetSource>()));
        services.AddSingleton<Services.Ai.IAiChatOrchestrator, Services.Ai.AiChatOrchestrator>();

        // Key storage (#579). Registered unconditionally: the store itself reports whether the platform has
        // anywhere safe to put a key, which is what lets the resolver explain the difference between "no key
        // entered" and "this build cannot store one".
        services.AddSingleton<Services.Ai.IAiCredentialStore, Services.Ai.Credentials.AiCredentialStore>();

        // Endpoints the reader has configured (#689). Singleton because the UI binds to its ConnectionsChanged
        // event and every consumer must see the same list.
        services.AddSingleton<Services.Ai.IAiConnectionService>(sp => new Services.Ai.AiConnectionService(
            sp.GetRequiredService<ISettingsService>(),
            sp.GetService<Services.Ai.IAiCredentialStore>(),
            sp.GetService<Services.Ai.IAiPresetSource>(),
            sp.GetService<Services.Ai.Credentials.IAiEnvironmentKeys>()));

        // The reader's login-shell environment (#817). A GUI launch inherits launchd's environment, not the
        // login shell's, so a key exported from a shell profile is invisible to the process; this runs the
        // shell once to see it. Registered unconditionally, primed conditionally — see PrimeShellEnvironment.
        services.AddSingleton<Services.Ai.Credentials.IShellEnvironment>(sp =>
            new Services.Ai.Credentials.ShellEnvironment(
                ct => ShellVariablesOfInterestAsync(sp, ct),
                sp.GetService<ILoggerFactory>()?.CreateLogger<Services.Ai.Credentials.ShellEnvironment>()));

        // Vendor API keys the reader's environment already holds (#714). Discovery only — nothing here adopts
        // a key; that is the reader's click, recorded on the connection.
        services.AddSingleton<Services.Ai.Credentials.IAiEnvironmentKeys>(sp =>
            new Services.Ai.Credentials.AiEnvironmentKeys(
                sp.GetService<Services.Ai.Credentials.IShellEnvironment>()));

        // The models.dev provider catalogue (#736). Singleton because it caches the document in memory and
        // holds the fetch gate; nothing user-visible depends on it yet (#737 turns it into presets).
        services.AddSingleton<Services.Ai.IModelsDevCatalog>(_ => new Services.Ai.ModelsDevCatalog());

        // Presets built from the catalogue plus the hand-kept table (#737). Singleton: it holds the built
        // list and the load gate, and the connection service subscribes to its change event.
        services.AddSingleton<Services.Ai.IAiPresetSource, Services.Ai.AiPresetSource>();

        // Provider logos (#738). Singleton so the per-session "this provider has none" answers are shared;
        // the disk cache lives under cache/provider-logos.
        services.AddSingleton<Services.Ai.IAiProviderLogos>(_ => new Services.Ai.AiProviderLogos());

        // Rendering those logos (#748). Singleton so a mark is rasterised once per theme colour rather than
        // once per row.
        services.AddSingleton<Services.Ai.IAiLogoImages, Services.Ai.AiLogoImages>();

        // Asking a connection what models it offers (#674). Additive to the hand-typed list, never a
        // prerequisite: an endpoint that publishes no listing stays fully usable, so a failure here is
        // reported and nothing more.
        services.AddSingleton<Services.Ai.IAiModelCatalog>(sp => new Services.Ai.AiModelCatalog(
            new System.Net.Http.HttpClient(),
            sp.GetService<Services.Ai.IAiCredentialStore>(),
            sp.GetRequiredService<ILoggerFactory>().CreateLogger<Services.Ai.AiModelCatalog>(),
            sp.GetService<Services.Ai.Credentials.IAiEnvironmentKeys>()));

        // Each connection's last model listing, so the Models tab opens on the provider's list rather than
        // on whatever the reader had saved. Beside models-dev.json rather than in settings.json: provider
        // data, hundreds of entries per connection, and nothing else should share that file's failure
        // mode. (#790)
        services.AddSingleton<Services.Ai.IAiModelListingCache>(_ => new Services.Ai.AiModelListingCache());

        // Assistant conversations, one file each under <DataDirectory>/assistant-sessions/. Not in
        // application-state.json, which keeps only the active session's id — a transcript is a different
        // weight class from a window rectangle, and everything in that file shares its failure mode. (#849)
        services.AddSingleton<Services.Ai.IAiSessionStore, Services.Ai.AiSessionStore>();

        // The fidelity advisory (#584). Data only — Settings (#585) and the panel (#586) surface it.
        services.AddSingleton<ILemmaReportService, LemmaReportService>();

        // Surface-C tool wrappers (exposed over the local API). (#186)
        services.AddSingleton<CST.Tools.ISearchTool, Services.Tools.SearchTool>();

        // The dictionary SOURCE registry — the single list the API (and later the UI, #466) enumerates and
        // queries. Sources: each bundled flat-file dictionary, DPD (when dpd-cst-subset is installed), and each
        // downloaded lexicon (DPPN — present-iff its file exists). (#109/#466)
        // NOTE: the source set is fixed when the registry is first resolved, but AVAILABILITY is live —
        // Registry.Available re-evaluates IsAvailable on every read. A DERIVED asset (dpd-cst-subset, dppn.db)
        // installed mid-session therefore goes live once something re-queries: DpdUpdateService.AssetInstalled
        // reopens the lemma provider and the dictionary panel rebuilds its picker (#536). A flat-file language
        // dir ADDED mid-session still only becomes a source on the next launch. (fable LOW-2)
        var dppnPath = Services.DpdUpdateService.DppnLexiconPath;
        services.AddSingleton(sp => Services.Dictionaries.DictionarySourceFactory.Build(
            sp.GetRequiredService<IDictionaryService>(),
            sp.GetRequiredService<CST.Lemma.ILemmaProvider>(),
            dppnPath));
        services.AddSingleton<CST.Tools.IDictionaryTool>(sp =>
            new Services.Dictionaries.RegistryDictionaryTool(
                sp.GetRequiredService<Services.Dictionaries.DictionarySourceRegistry>()));
        // The user's enable/order preference for the sources (#479). Shared by the Settings editor (mutates)
        // and the dictionary panel VM (consumes + rebuilds its picker). Applied only here, never in the
        // registry/API path — an agent still sees every installed source.
        services.AddSingleton<Services.Dictionaries.DictionarySourcePreferenceService>();
        services.AddSingleton<CST.Tools.IPassageTool, Services.Tools.PassageTool>();
        services.AddSingleton<CST.Tools.IScriptTool, Services.Tools.ScriptTool>();
        services.AddTransient<TreeStateService>();
        
        // Indexing services
        services.AddSingleton<IXmlFileDatesService, XmlFileDatesService>();
        services.AddSingleton<IIndexingService, IndexingService>();
        
        // XML Update service
        services.AddSingleton<IXmlUpdateService, XmlUpdateService>();
        services.AddSingleton<IDpdUpdateService, DpdUpdateService>();

        // SharePoint service for PDF downloads
        services.AddSingleton<ISharePointService, SharePointService>();

        // Register ViewModels
        services.AddSingleton<OpenBookDialogViewModel>();
        services.AddSingleton<SearchViewModel>();
        services.AddSingleton<DictionaryViewModel>();
        // The assistant panel (#586). Singleton like the other tools: it is one dockable, and a turn in
        // flight must survive the panel being hidden and shown again.
        // Recorded as it is built, so Quit can drain the panel without building it (#1018).
        services.AddSingleton<AiAssistantViewModel>(sp => _assistantPanel = new AiAssistantViewModel(
            sp.GetService<Services.Ai.IAiChatOrchestrator>(),
            sp.GetService<Services.Ai.IReaderStateService>(),
            sp.GetService<Services.Ai.IChatProviderResolver>(),
            sp.GetService<ISettingsService>(),
            sp.GetService<Services.Ai.IAiConnectionService>(),
            sp.GetService<Services.Ai.Credentials.IAiEnvironmentKeys>(),
            // The transcript store and the one line of application state that names the active conversation.
            // The panel writes a session at the end of every turn and reloads the last one at launch — see
            // AiAssistantViewModel.RestoreOnceAsync, which AssistantRestoreTrigger calls once state is in. (#849)
            sp.GetService<Services.Ai.IAiSessionStore>(),
            sp.GetService<IApplicationStateService>()));
        // services.AddTransient<MainWindowViewModel>();
    }

    /// <summary>
    /// Kept so the registration stays rooted: a <see cref="PosixSignalRegistration"/> that is collected stops
    /// handling its signal.
    /// </summary>
    private PosixSignalRegistration? _sigtermRegistration;

    /// <summary>
    /// SIGTERM quits the app the way Cmd+Q does: through <c>TryShutdown</c>, so the ShutdownRequested handler
    /// saves state and disposes the services, and the CEF helpers exit with the app. (#1138)
    ///
    /// <para>Before this, the local API's web host took SIGTERM for itself and stopped only the API, so the app
    /// kept running. With no local API running, the runtime's default ended the process at once, and skipped
    /// the state save.</para>
    ///
    /// <para>Once shutdown has begun, a further SIGTERM is not cancelled: the runtime's default ends the process,
    /// so a teardown that hangs can still be stopped with SIGTERM.</para>
    ///
    /// <para>SIGTERM only. Ctrl+C in a terminal sends SIGINT to the whole process group, CEF helpers included,
    /// which die before a graceful save could use them.</para>
    ///
    /// <para>Not on Windows: a GUI process there gets no console signals, and quits through the window or
    /// File &gt; Exit.</para>
    /// </summary>
    private void RegisterTerminationSignals(IClassicDesktopStyleApplicationLifetime desktop)
    {
        if (OperatingSystem.IsWindows()) return;

        _sigtermRegistration = PosixSignalRegistration.Create(PosixSignal.SIGTERM, context =>
        {
            if (Volatile.Read(ref _shutdownState) != 0)
            {
                Log.Information("SHUTDOWN: SIGTERM received during shutdown; letting it end the process");
                return;
            }
            context.Cancel = true;
            Log.Information("SHUTDOWN: SIGTERM received; quitting as Cmd+Q does");
            Dispatcher.UIThread.Post(() => desktop.TryShutdown());
        });
    }

    /// <summary>
    /// Listen for "another launch happened - come forward" requests. (#568)
    ///
    /// <para>Windows only for now. macOS activates through LaunchServices and needs nothing here; Linux would
    /// need a way to raise a window that does not exist yet, and shipping a listener whose request could not be
    /// honoured would only move the silence somewhere else.</para>
    /// </summary>
    private void StartInstanceActivationListener()
    {
        if (!OperatingSystem.IsWindows()) return;

        try
        {
            Services.InstanceActivation.StartListener(
                Constants.AppConstants.DataDirectory,
                () => Dispatcher.UIThread.Post(BringMainWindowForward));
        }
        catch (Exception ex)
        {
            // Never fatal: the app is entirely usable without it.
            Log.Warning("Could not start the instance-activation listener | {Details}", ex.Message);
        }
    }

    /// <summary>
    /// Raise and focus the main window in response to a second launch. (#568)
    ///
    /// <para>Restoring first matters: the likeliest reason someone re-launches is that they minimised the
    /// window and forgot it was open, and <c>Activate()</c> on a minimised window does not restore it.</para>
    /// </summary>
    private void BringMainWindowForward()
    {
        try
        {
            if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop) return;
            if (desktop.MainWindow is not { } window) return;

            // Fully qualified: CST.Avalonia.Models has its own WindowState (saved layout state), and an
            // unqualified name here binds to whichever the compiler prefers rather than the one meant.
            if (window.WindowState == global::Avalonia.Controls.WindowState.Minimized)
                window.WindowState = global::Avalonia.Controls.WindowState.Normal;

            window.Show();
            window.Activate();

            Log.Information("Brought the main window forward for a second launch. (#568)");
        }
        catch (Exception ex)
        {
            Log.Warning("Could not bring the main window forward | {Details}", ex.Message);
        }
    }

    private void SetupNativeMenuEvents()
    {
        // Set up application-level menu (Preferences in app menu)
        var appMenu = NativeMenu.GetMenu(this);
        if (appMenu != null && appMenu.Count() > 0)
        {
            foreach (var item in appMenu)
            {
                if (item is not NativeMenuItem menuItem) continue;

                if (menuItem.Header?.ToString() == "Preferences...")
                {
                    menuItem.Click += async (s, e) =>
                    {
                        Log.Information("Preferences menu clicked via native menu");
                        await ShowSettingsWindow();
                    };
                }
                else if (menuItem.Header?.ToString() == AboutMenuHeader)
                {
                    menuItem.Click += async (s, e) =>
                    {
                        Log.Information("About menu clicked via native menu");
                        await ShowAboutWindow();
                    };
                }
            }
        }
    }

    private void SetupWindowMenuEvents()
    {
        // Set up window-level menu (View menu as top-level menu)
        if (MainWindow != null)
        {
            var windowMenu = NativeMenu.GetMenu(MainWindow);
            if (windowMenu != null && windowMenu.Count() > 0)
            {
                foreach (var item in windowMenu)
                {
                    // Handle View menu
                    if (item is NativeMenuItem viewMenuItem && viewMenuItem.Header?.ToString() == "View")
                    {
                        var viewMenu = viewMenuItem.Menu;
                        if (viewMenu != null)
                        {
                            foreach (var viewItem in viewMenu)
                            {
                                if (viewItem is NativeMenuItem viewSubItem)
                                {
                                    // Must stay in lockstep with the View-menu header in
                                    // SimpleTabbedWindow.axaml: the toggle is wired by matching that string.
                                    if (viewSubItem.Header?.ToString() == "Open a Book")
                                    {
                                        _selectBookMenuItems.Add(viewSubItem);
                                        viewSubItem.ToggleType = NativeMenuItemToggleType.CheckBox;
                                        viewSubItem.IsChecked = true; // Start checked since panels are visible by default
                                        viewSubItem.Click += (s, e) =>
                                        {
                                            Log.Information("Toggle Select a Book panel clicked via View menu (main window)");
                                            ToggleSelectBookPanel();
                                        };
                                    }
                                    else if (viewSubItem.Header?.ToString() == "Search")
                                    {
                                        _searchMenuItems.Add(viewSubItem);
                                        viewSubItem.ToggleType = NativeMenuItemToggleType.CheckBox;
                                        viewSubItem.IsChecked = true; // Start checked since panels are visible by default
                                        viewSubItem.Click += (s, e) =>
                                        {
                                            Log.Information("Toggle Search panel clicked via View menu (main window)");
                                            ToggleSearchPanel();
                                        };
                                    }
                                    else if (viewSubItem.Header?.ToString() == "Dictionary")
                                    {
                                        _dictionaryMenuItems.Add(viewSubItem);
                                        viewSubItem.ToggleType = NativeMenuItemToggleType.CheckBox;
                                        viewSubItem.IsChecked = true; // Start checked since panels are visible by default
                                        viewSubItem.Click += (s, e) =>
                                        {
                                            Log.Information("Toggle Dictionary panel clicked via View menu (main window)");
                                            ToggleDictionaryPanel();
                                        };
                                    }
                                    // Must stay in lockstep with the View-menu header in
                                    // SimpleTabbedWindow.axaml: the toggle is wired by matching that string.
                                    else if (viewSubItem.Header?.ToString() == "AI Assistant")
                                    {
                                        _assistantMenuItems.Add(viewSubItem);
                                        viewSubItem.ToggleType = NativeMenuItemToggleType.CheckBox;
                                        viewSubItem.IsChecked = true;
                                        viewSubItem.Click += (s, e) =>
                                        {
                                            Log.Information("Toggle Assistant panel clicked via View menu (main window)");
                                            ToggleAssistantPanel();
                                        };
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // Subscribe to panel visibility changes to update menu checkmarks
            if (MainWindow.DataContext is LayoutViewModel layoutViewModel)
            {
                layoutViewModel.PanelVisibilityChanged += OnPanelVisibilityChanged;
            }

            // #284: register the main window's "Window" submenu (declared empty in XAML) and fill the list.
            RegisterWindowMenu(MainWindow);
            RebuildWindowMenus();
            // #44: register the main window's "Open Recent" submenu and fill it from the MRU list.
            RegisterRecentMenu(MainWindow);
            RebuildRecentMenus();
        }
    }

    private void OnPanelVisibilityChanged(object? sender, EventArgs e)
    {
        if (sender is LayoutViewModel layoutViewModel)
        {
            // Update all menu checkmarks across all windows
            foreach (var menuItem in _selectBookMenuItems)
            {
                menuItem.IsChecked = layoutViewModel.IsSelectBookPanelVisible;
            }

            foreach (var menuItem in _searchMenuItems)
            {
                menuItem.IsChecked = layoutViewModel.IsSearchPanelVisible;
            }

            foreach (var menuItem in _assistantMenuItems)
            {
                menuItem.IsChecked = layoutViewModel.IsAssistantPanelVisible;
                // Greyed out rather than silently inert when the feature is off, so the menu says which of
                // the two states the reader is in. (#667)
                menuItem.IsEnabled = CstDockFactory.AssistantEnabled();
            }

            foreach (var menuItem in _dictionaryMenuItems)
            {
                menuItem.IsChecked = layoutViewModel.IsDictionaryPanelVisible;
            }

            Log.Debug("Updated menu checkmarks across {SelectBookCount} + {SearchCount} + {DictionaryCount} menu items - SelectBook: {SelectBook}, Search: {Search}, Dictionary: {Dictionary}",
                _selectBookMenuItems.Count, _searchMenuItems.Count, _dictionaryMenuItems.Count,
                layoutViewModel.IsSelectBookPanelVisible, layoutViewModel.IsSearchPanelVisible, layoutViewModel.IsDictionaryPanelVisible);
        }
    }

    // Public method to set up menu events for floating windows
    /// <summary>
    /// Registers the floating window's shortcuts as real key bindings on Windows/Linux. (#511)
    ///
    /// macOS gets these from the system menu bar that <see cref="SetupFloatingWindowMenu"/> builds, and its
    /// accelerators are real OS-level key equivalents. Off macOS there is no such menu - and even where one
    /// is rendered, Avalonia's NativeMenuBarPresenter binds a gesture to the display-only
    /// <c>MenuItem.InputGesture</c> and never to <c>MenuItem.HotKey</c>, so a menu dispatches nothing. The
    /// bindings below are therefore the only route once focus leaves the book's WebView.
    ///
    /// Verified before this change: inside a floated book the JS relay in BookDisplayView already handled
    /// these, and BookDisplayView.OnKeyDown covered G/C/A across the whole view subtree - but D, F, O and P
    /// were no-ops anywhere outside the WebView, with Avalonia receiving the keystroke and nothing acting
    /// on it. Every action here is the same one the macOS menu item invokes.
    ///
    /// macOS is excluded deliberately: a binding here plus the system menu's accelerator would fire twice.
    /// </summary>
    /// <summary>
    /// Applies a book-zoom keystroke to <paramref name="window"/>'s active book, if it is one.
    /// Returns true when handled. (#572)
    /// </summary>
    private bool ApplyZoomKey(KeyEventArgs e, Window window)
    {
        var command = ZoomKeys.Match(e, PlatformGesture.CommandModifier);
        if (command == null) return false;

        Log.Debug("*** FLOATING WINDOW ZOOM SHORTCUT: {Command} (key={Key}, physical={Physical}) ***",
            command, e.Key, e.PhysicalKey);
        e.Handled = true;

        var book = FindActiveBookInFloatingWindow(window)?.BookDisplayControl;
        switch (command)
        {
            case ZoomCommand.In: book?.ZoomIn(); break;
            case ZoomCommand.Out: book?.ZoomOut(); break;
            default: book?.ResetZoom(); break;
        }
        return true;
    }

    public void RegisterFloatingWindowShortcuts(Window window)
    {
        // #572, fable review: on macOS the floating window's NativeMenu declares ⌘=, ⌘- and ⌘0, but a menu
        // item carries one gesture each — so ⌘⇧= (what most people press for "⌘+") and the numpad keys were
        // dead outside the WebView. Register exactly the spellings the menu does not, so nothing double-fires.
        if (OperatingSystem.IsMacOS())
        {
            window.AddHandler(InputElement.KeyDownEvent, (object? s, KeyEventArgs e) =>
            {
                if (ZoomKeys.IsMacMenuEquivalent(e)) return;   // the View menu owns ⌘=, ⌘- and ⌘0
                if (ApplyZoomKey(e, window)) return;
            }, global::Avalonia.Interactivity.RoutingStrategies.Bubble);
            return;
        }

        try
        {
            // Deliberately a bubbling AddHandler rather than window.KeyBindings. Measured on Windows: with a
            // ComboBox dropdown open the keystroke reaches BookDisplayView's AddHandler (logged, with
            // Source=ComboBoxItem) but never fires Window.KeyBindings - an open dropdown lives in its own
            // PopupRoot, so the event routes through the logical chain without reaching the Window. A handler
            // on the same routed-event path sees everything the view sees. (#511)
            //
            // Bubble, and NOT handledEventsToo, is what keeps this single-dispatch: BookDisplayView
            // registers a TUNNEL handler, and the whole tunnel phase completes before any bubble handler
            // runs - so it claims G/C/A and sets e.Handled first, and this handler then only sees
            // keystrokes nothing has claimed. (It is the tunnel/bubble ordering that guarantees this, not
            // proximity in the tree. fable review)
            var shortcuts = new (KeyGesture Gesture, Action Invoke)[]
            {
                (PlatformGesture.Parse("g"),        () => OnGoToMenuItemClickFromFloatingWindow(window)),
                (PlatformGesture.Parse("e"),        () => OnViewSourceFromFloatingWindow(window, secondary: false)),
                (PlatformGesture.Parse("shift+e"),  () => OnViewSourceFromFloatingWindow(window, secondary: true)),
                (PlatformGesture.Parse("d"),        () => _ = SimpleTabbedWindow.LookUpInDictionaryAsync(FindActiveBookInFloatingWindow(window))),
                // #570: F is Find in Page; Search for Selection moves to Shift+F.
                (PlatformGesture.Parse("f"),        () => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.ShowFindBar()),
                (PlatformGesture.Parse("shift+f"),  () => _ = SimpleTabbedWindow.SearchForSelectionAsync(FindActiveBookInFloatingWindow(window))),
                (PlatformGesture.Parse("w"),        () => OnCloseTabFromFloatingWindow(window)),
                (PlatformGesture.Parse("o"),        () => SimpleTabbedWindow.RevealSelectBookPanel()),
                (PlatformGesture.Parse("p"),        () => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.Print()),
                (PlatformGesture.Parse("shift+p"),  () => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.PrintSelection()),
                // #572 zoom is matched separately below, by physical key as well as produced character.
                (PlatformGesture.Parse("OemComma"), () => _ = ShowSettingsWindow()),
            };

            window.AddHandler(InputElement.KeyDownEvent, (object? s, KeyEventArgs e) =>
            {
                foreach (var (gesture, invoke) in shortcuts)
                {
                    if (!gesture.Matches(e)) continue;

                    Log.Debug("*** FLOATING WINDOW SHORTCUT: {Gesture} ***", gesture);
                    e.Handled = true;
                    invoke();
                    return;
                }

                ApplyZoomKey(e, window);   // #572, after the gesture list so it cannot shadow a letter
            }, global::Avalonia.Interactivity.RoutingStrategies.Bubble);

            Log.Information("Registered {Count} shortcuts for floating window: {WindowTitle}",
                shortcuts.Length, window.Title);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to register floating-window key bindings");
        }
    }

    /// <summary>
    /// Builds and wires the native View/Tools menu for a floating dock window (macOS). This is the single
    /// source for the floating-window menu - it creates the items, syncs their initial state, attaches the
    /// click handlers, tracks the toggle items for cross-window state sync, and assigns the menu to the
    /// window. (Previously the structure was built in CstHostWindow's ctor and re-discovered here by header
    /// string; #79.)
    /// </summary>
    public void SetupFloatingWindowMenu(Window window)
    {
        if (!OperatingSystem.IsMacOS()) return;

        try
        {
            var layoutViewModel = MainWindow?.DataContext as LayoutViewModel;

            // View menu: Select a Book / Search (checkable, mirror the panels' visibility)
            var selectBookItem = new NativeMenuItem
            {
                Header = "Open a Book",
                ToggleType = NativeMenuItemToggleType.CheckBox,
                IsChecked = layoutViewModel?.IsSelectBookPanelVisible ?? false
            };
            selectBookItem.Click += (s, e) =>
            {
                Log.Information("Toggle Select a Book panel clicked via View menu (floating window)");
                ToggleSelectBookPanel();
            };
            _selectBookMenuItems.Add(selectBookItem);

            var searchItem = new NativeMenuItem
            {
                Header = "Search",
                ToggleType = NativeMenuItemToggleType.CheckBox,
                IsChecked = layoutViewModel?.IsSearchPanelVisible ?? false
            };
            searchItem.Click += (s, e) =>
            {
                Log.Information("Toggle Search panel clicked via View menu (floating window)");
                ToggleSearchPanel();
            };
            _searchMenuItems.Add(searchItem);

            var dictionaryItem = new NativeMenuItem
            {
                Header = "Dictionary",
                ToggleType = NativeMenuItemToggleType.CheckBox,
                IsChecked = layoutViewModel?.IsDictionaryPanelVisible ?? false
            };
            dictionaryItem.Click += (s, e) =>
            {
                Log.Information("Toggle Dictionary panel clicked via View menu (floating window)");
                ToggleDictionaryPanel();
            };
            _dictionaryMenuItems.Add(dictionaryItem);

            // #656: the assistant can be floated and its window closed, which takes it out of the layout.
            // Without an entry here a reader who did that from a floating window had no way back to it.
            var assistantItem = new NativeMenuItem
            {
                Header = "AI Assistant",
                ToggleType = NativeMenuItemToggleType.CheckBox,
                IsChecked = layoutViewModel?.IsAssistantPanelVisible ?? false
            };
            assistantItem.Click += (s, e) =>
            {
                Log.Information("Toggle Assistant panel clicked via View menu (floating window)");
                ToggleAssistantPanel();
            };
            _assistantMenuItems.Add(assistantItem);

            // #572: book zoom, mirroring the main window's View menu. macOS shows the menu bar of the
            // ACTIVE window, so without these three a floated book would have dead zoom keys — the same
            // hole #448 found for Cmd+D/Cmd+F. Only the "+" spelling can be advertised in a menu; the
            // keyboard handler above also takes shift+OemPlus and the numpad keys.
            var zoomInItem = new NativeMenuItem { Header = "Zoom In", Gesture = PlatformGesture.Parse("OemPlus") };
            zoomInItem.Click += (s, e) => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.ZoomIn();
            var zoomOutItem = new NativeMenuItem { Header = "Zoom Out", Gesture = PlatformGesture.Parse("OemMinus") };
            zoomOutItem.Click += (s, e) => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.ZoomOut();
            var zoomResetItem = new NativeMenuItem { Header = "Actual Size", Gesture = PlatformGesture.Parse("D0") };
            zoomResetItem.Click += (s, e) => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.ResetZoom();

            var viewMenu = new NativeMenu();
            viewMenu.Add(selectBookItem);
            viewMenu.Add(searchItem);
            viewMenu.Add(dictionaryItem);
            viewMenu.Add(new NativeMenuItemSeparator());
            viewMenu.Add(zoomInItem);
            viewMenu.Add(zoomOutItem);
            viewMenu.Add(zoomResetItem);

            // Tools menu: Go To... + View Source (floating windows are book-centric)
            var goToItem = new NativeMenuItem { Header = "Go To...", Gesture = PlatformGesture.Parse("G") };
            goToItem.Click += (s, e) =>
            {
                Log.Information("Go To menu item clicked via Tools menu (floating window)");
                OnGoToMenuItemClickFromFloatingWindow(window);
            };

            // View Source as app-level shortcuts so they work without the WebView having focus. (Cmd+E/Shift+Cmd+E)
            var viewSourceItem = new NativeMenuItem { Header = "View Source", Gesture = PlatformGesture.Parse("E") };
            viewSourceItem.Click += (s, e) => OnViewSourceFromFloatingWindow(window, secondary: false);
            var viewSecondSourceItem = new NativeMenuItem { Header = "View Second Source", Gesture = PlatformGesture.Parse("Shift+E") };
            viewSecondSourceItem.Click += (s, e) => OnViewSourceFromFloatingWindow(window, secondary: true);

            // #448: Look Up in Dictionary (Cmd+D) and Search for Selection (Cmd+F). These were declared only
            // in the main window's Tools menu, and macOS shows the menu bar of whichever window is active —
            // so with a floated book focused they were dead keys. Both act on the floated book's selection
            // and reveal their tool in the main window.
            var lookUpItem = new NativeMenuItem { Header = "Look Up in Dictionary", Gesture = PlatformGesture.Parse("D") };
            lookUpItem.Click += async (s, e) =>
                await SimpleTabbedWindow.LookUpInDictionaryAsync(FindActiveBookInFloatingWindow(window));
            // #570: Find in Page on the floated book. macOS shows the ACTIVE window's menu bar, so without
            // this the key would be dead in a floating window — the hole #448 found for Cmd+D/Cmd+F.
            var findInPageItem = new NativeMenuItem { Header = "Find in Page…", Gesture = PlatformGesture.Parse("F") };
            findInPageItem.Click += (s2, e2) => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.ShowFindBar();
            var searchSelectionItem = new NativeMenuItem { Header = "Search for Selection", Gesture = PlatformGesture.Parse("Shift+F") };
            searchSelectionItem.Click += async (s, e) =>
                await SimpleTabbedWindow.SearchForSelectionAsync(FindActiveBookInFloatingWindow(window));

            var toolsMenu = new NativeMenu();
            toolsMenu.Add(goToItem);
            toolsMenu.Add(lookUpItem);
            toolsMenu.Add(findInPageItem);
            toolsMenu.Add(searchSelectionItem);
            toolsMenu.Add(viewSourceItem);
            toolsMenu.Add(viewSecondSourceItem);

            // #110: File > Close Tab (⌘W) — closes the active document tab in this floating window.
            var closeTabItem = new NativeMenuItem { Header = "Close Tab", Gesture = PlatformGesture.Parse("W") };
            closeTabItem.Click += (s, e) => OnCloseTabFromFloatingWindow(window);
            // #111: Select a Book (Cmd+O) — the tree lives in the main window, so this reveals and focuses
            // it there, the same as the main window's File menu item.
            var selectBookMenuItem = new NativeMenuItem { Header = "Open a Book", Gesture = PlatformGesture.Parse("O") };
            selectBookMenuItem.Click += (s, e) => SimpleTabbedWindow.RevealSelectBookPanel();

            // #112: Print (Cmd+P) and Print Selection (Shift+Cmd+P) the floated book — same native
            // window.print() path as the main window.
            var printItem = new NativeMenuItem { Header = "Print…", Gesture = PlatformGesture.Parse("P") };
            printItem.Click += (s, e) => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.Print();
            var printSelectionItem = new NativeMenuItem { Header = "Print Selection…", Gesture = PlatformGesture.Parse("Shift+P") };
            printSelectionItem.Click += (s, e) => FindActiveBookInFloatingWindow(window)?.BookDisplayControl?.PrintSelection();

            var fileMenu = new NativeMenu();
            fileMenu.Add(selectBookMenuItem);
            // #44: this window's "Open Recent" submenu (populated by RebuildRecentMenus below).
            fileMenu.Add(new NativeMenuItem { Header = "Open Recent", Menu = new NativeMenu() });
            fileMenu.Add(new NativeMenuItemSeparator());
            fileMenu.Add(printItem);
            fileMenu.Add(printSelectionItem);
            fileMenu.Add(new NativeMenuItemSeparator());
            fileMenu.Add(closeTabItem);

            var nativeMenu = new NativeMenu();
            nativeMenu.Add(new NativeMenuItem { Header = "File", Menu = fileMenu });
            nativeMenu.Add(new NativeMenuItem { Header = "View", Menu = viewMenu });
            nativeMenu.Add(new NativeMenuItem { Header = "Tools", Menu = toolsMenu });
            // #284: this window's "Window" submenu (populated by RebuildWindowMenus below).
            nativeMenu.Add(new NativeMenuItem { Header = "Window", Menu = new NativeMenu() });
            NativeMenu.SetMenu(window, nativeMenu);

            // Register + populate the Window list (this new window now also appears in every window's list).
            RegisterWindowMenu(window);
            RebuildWindowMenus();
            // #44: register + populate this window's Open Recent submenu.
            RegisterRecentMenu(window);
            RebuildRecentMenus();

            Log.Information("Floating window menu built - tracked toggle items: {SelectBookCount} select-book, {SearchCount} search",
                _selectBookMenuItems.Count, _searchMenuItems.Count);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to set up floating window menu");
        }
    }

    // ===== #284: menu-bar "Window" menu (jump-to-window list) =====
    // Each window (main + floating) carries a "Window" top-level menu, since macOS shows the menu bar of
    // whichever window is active. The submenu is repopulated with the live window list on any change.
    // (When Avalonia is new enough to expose NativeDock.Menu, the same GetListedWindows/PopulateWindowMenu
    // logic can back a real Dock-icon menu — that's the only piece #284 still wants.)

    // Locate a window's "Window" submenu (main window declares it in XAML; floating windows add it in
    // SetupFloatingWindowMenu), register it for population, and keep it fresh as this window closes/activates.
    private void RegisterWindowMenu(Window owner)
    {
        // Not macOS-only (#564): the in-window NativeMenuBar renders this submenu too, so it must be registered there.
        var menu = NativeMenu.GetMenu(owner);
        var windowItem = menu?.OfType<NativeMenuItem>().FirstOrDefault(i => (i.Header as string) == "Window");
        if (windowItem?.Menu is not NativeMenu submenu) return;

        _windowMenus[owner] = submenu;

        // Historically (#322) this existed to keep the active-window CHECKMARK fresh, back when the mark was
        // rendered from each window's Window.IsActive. It no longer serves that purpose — PopulateWindowMenu
        // now marks this menu's own owner, which cannot go stale. Kept as a cheap belt-and-braces refresh of
        // the window LIST itself (open/close/retitle are covered by Opened/Closed/UpdateHostWindowTitle, so
        // this is defensive rather than load-bearing).
        var activeSub = owner.GetObservable(Window.IsActiveProperty).Subscribe(new AnonymousObserver<bool>(_ => RebuildWindowMenus()));

        // #565a: rebuild once the window is actually SHOWN. Registration happens inside
        // CstDockFactory.CreateCstHostWindow — before Dock shows the window — and GetListedWindows()
        // enumerates desktop.Windows, which only holds shown windows. So the rebuild above ran with the new
        // window still invisible to it, and nothing re-ran afterwards: a freshly floated window was missing
        // from every Window menu until some unrelated activation change happened to refresh them (switching
        // apps and back). Hooking Opened makes the refresh independent of whether the new window takes focus.
        owner.Opened += (_, _) => RebuildWindowMenus();

        owner.Closed += (_, _) => { activeSub.Dispose(); _windowMenus.Remove(owner); RebuildWindowMenus(); };
    }

    // The windows to list, in order: main window first ("CST Reader"), then floating book/tool windows
    // (their live title). Transient dialogs (Settings, Go To) are intentionally excluded.
    private List<(Window Window, string Title)> GetListedWindows()
    {
        var result = new List<(Window, string)>();
        if (MainWindow != null) result.Add((MainWindow, "CST Reader"));
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            foreach (var w in desktop.Windows)
            {
                if (w is CstHostWindow host)
                {
                    var title = string.IsNullOrWhiteSpace(host.Title) ? "CST Reader" : host.Title;
                    result.Add((host, title));
                }
            }
        }
        return result;
    }

    // Repopulate every registered "Window" submenu with the current window list. Cheap (a handful of
    // windows); called on window open/close/retitle/activate. Public so CstDockFactory can call it.
    public void RebuildWindowMenus()
    {
        // No platform guard (#564): _windowMenus only holds windows that registered.
        try
        {
            var windows = GetListedWindows();
            foreach (var pair in _windowMenus.ToList())
            {
                PopulateWindowMenu(pair.Value, pair.Key, windows);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to rebuild Window menus");
        }
    }

    private void PopulateWindowMenu(NativeMenu submenu, Window owner, List<(Window Window, string Title)> windows)
    {
        submenu.Items.Clear();

        // Minimize acts on the window whose menu bar is showing (its owner).
        var minimize = new NativeMenuItem { Header = "Minimize", Gesture = PlatformGesture.Parse("M") };
        minimize.Click += (_, _) => { try { owner.WindowState = global::Avalonia.Controls.WindowState.Minimized; } catch { /* ignore */ } };
        submenu.Add(minimize);

        submenu.Add(new NativeMenuItemSeparator());

        // One entry per open window; checkmark on the frontmost one; click brings it to the front.
        //
        // The checkmark is `win == owner` — this menu's OWN window — not a global "who is active" lookup.
        // macOS only displays a window's menu bar while that window is frontmost (the premise this whole
        // per-window menu design rests on), so the menu you are looking at necessarily belongs to the front
        // window, and marking its owner is exact by construction.
        //
        // The same holds on Windows/Linux, for a different reason (#564): only the main window carries an
        // in-window NativeMenuBar there (floating windows get none), and opening that menu requires clicking
        // it, which activates its window. So by the time the list is visible, owner is frontmost either way.
        //
        // Every previous attempt here tried to keep a global guess in sync and drifted out of it: reading
        // each window's Window.IsActive ticked SEVERAL entries at once (it can read true for more than one
        // window after the app itself loses and regains focus, #565b), and tracking the most recently
        // activated window put the mark on the wrong window, because WindowBase raises Activated BEFORE it
        // sets IsActive. Resolving locally removes that entire class of bug — there is no shared state left
        // to go stale. (#565b, and the #322 staleness it supersedes)
        foreach (var (win, title) in windows)
        {
            var target = win;
            var item = new NativeMenuItem
            {
                Header = title,
                ToggleType = NativeMenuItemToggleType.CheckBox,
                IsChecked = ReferenceEquals(win, owner)
            };
            item.Click += (_, _) => ActivateWindow(target);
            submenu.Add(item);
        }
    }

    private static void ActivateWindow(Window win)
    {
        try
        {
            if (win.WindowState == global::Avalonia.Controls.WindowState.Minimized)
                win.WindowState = global::Avalonia.Controls.WindowState.Normal;
            win.Activate();
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "Failed to activate window from Window menu");
        }
    }

    // ===== #44: File → "Open Recent" menu (recently-opened-books MRU) =====
    // Each window carries an "Open Recent" submenu under File (macOS shows the active window's menu bar).
    // It is repopulated from the shared RecentBooksService whenever the MRU list changes, or the display
    // script changes (labels are script-aware, like book tabs).

    // Locate a window's "Open Recent" submenu (nested under File), register it for population, and drop it
    // when the window closes. Subscribes once to the list/script change signals.
    private void RegisterRecentMenu(Window owner)
    {
        // Not macOS-only (#564): File > Open Recent lives in the same in-window menu bar, blank for the same reason.
        var menu = NativeMenu.GetMenu(owner);
        var fileItem = menu?.OfType<NativeMenuItem>().FirstOrDefault(i => (i.Header as string) == "File");
        var recentItem = (fileItem?.Menu)?.OfType<NativeMenuItem>().FirstOrDefault(i => (i.Header as string) == "Open Recent");
        if (recentItem?.Menu is not NativeMenu submenu) return;

        _recentMenus[owner] = submenu;
        owner.Closed += (_, _) => _recentMenus.Remove(owner);

        if (!_recentBooksSubscribed)
        {
            var recent = ServiceProvider?.GetService<RecentBooksService>();
            if (recent != null)
            {
                // Latch only after a successful subscribe, so an (unexpected) early null resolution doesn't
                // permanently wedge the menus to window-create-only refreshes. (Fable LOW-2)
                _recentBooksSubscribed = true;
                recent.Changed += (_, _) => Dispatcher.UIThread.Post(RebuildRecentMenus);
                var scriptService = ServiceProvider?.GetService<IScriptService>();
                if (scriptService != null)
                    scriptService.ScriptChanged += _ => Dispatcher.UIThread.Post(RebuildRecentMenus);
            }
        }
    }

    // Repopulate every registered "Open Recent" submenu from the current MRU list. Called on list/script
    // change, window-create, and once after state has loaded.
    private void RebuildRecentMenus()
    {
        // No platform guard (#564): _recentMenus only holds windows that registered.
        try
        {
            var recent = ServiceProvider?.GetService<RecentBooksService>();
            if (recent == null) return;
            var script = ServiceProvider?.GetService<IScriptService>()?.CurrentScript ?? Script.Latin;
            var items = recent.Items.ToList();
            foreach (var submenu in _recentMenus.Values.ToList())
                PopulateRecentMenu(submenu, items, script);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to rebuild Open Recent menus");
        }
    }

    private void PopulateRecentMenu(NativeMenu submenu, List<RecentBookItem> items, Script script)
    {
        submenu.Items.Clear();

        if (items.Count == 0)
        {
            submenu.Add(new NativeMenuItem { Header = "No Recent Books", IsEnabled = false });
            return;
        }

        foreach (var item in items)
        {
            var menuItem = new NativeMenuItem { Header = RecentLabel(item, script) };
            menuItem.Click += (_, _) => OpenRecentBook(item);   // per-iteration capture (C# 5+)
            submenu.Add(menuItem);
        }

        submenu.Add(new NativeMenuItemSeparator());
        var clear = new NativeMenuItem { Header = "Clear Menu" };
        clear.Click += (_, _) => ServiceProvider?.GetService<RecentBooksService>()?.Clear();
        submenu.Add(clear);
    }

    // A live, current-script label from the resolved book (matching its tab title); falls back to the label
    // stored when it was recorded, then the filename.
    private static string RecentLabel(RecentBookItem item, Script script)
    {
        try
        {
            if (item.BookIndex >= 0 && item.BookIndex < Books.Inst.Count)
            {
                var book = Books.Inst[item.BookIndex];
                if (book.FileName == item.BookFileName)
                    return RecentBooksService.DisplayName(book, script, item.WorkDivId);
            }
        }
        catch { /* fall through to the stored name */ }
        return string.IsNullOrEmpty(item.DisplayName) ? item.BookFileName : item.DisplayName;
    }

    // Open a recent book in the main window. Resolves by index (validated against filename) then by filename,
    // so a stale entry from a changed corpus is skipped rather than opening the wrong text.
    private void OpenRecentBook(RecentBookItem item)
    {
        try
        {
            Book? book = null;
            if (item.BookIndex >= 0 && item.BookIndex < Books.Inst.Count)
            {
                var candidate = Books.Inst[item.BookIndex];
                if (candidate.FileName == item.BookFileName)
                    book = candidate;
            }
            if (book == null && !string.IsNullOrEmpty(item.BookFileName))
            {
                try { book = Books.Inst[item.BookFileName]; } catch { book = null; }
            }
            if (book == null)
            {
                Log.Warning("Recent book no longer resolvable: {BookFile} (index {Index})", item.BookFileName, item.BookIndex);
                return;
            }

            if (MainWindow?.DataContext is LayoutViewModel layoutViewModel)
            {
                ActivateWindow(MainWindow);
                // A work's entry reopens at the work; a div no longer in the file just opens the book (#1065)
                layoutViewModel.OpenBook(book, initialAnchor: book.WorkAt(item.WorkDivId)?.DivId);
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to open recent book {BookFile}", item.BookFileName);
        }
    }

    // #28: also invoked from the Windows/Linux Tools menu. The macOS Preferences item lives in the
    // application-level NativeMenu, which is only ever realised as the macOS app menu - off macOS the
    // in-window <NativeMenuBar/> renders the *window's* menu, so Settings had no entry point at all.
    /// <param name="category">Category to open on, e.g. "AI". Null opens on the first, as before.</param>
    /// <param name="tab">Sub-tab within that category, where it has any. (#693)</param>
    internal static async Task ShowSettingsWindow(string? category = null, int tab = 0)
    {
        try
        {
            var settingsService = ServiceProvider?.GetRequiredService<ISettingsService>();
            if (settingsService != null && MainWindow != null)
            {
                // ONE SETTINGS WINDOW. ⌘, twice used to stack a second dialog on top of the first. (#865)
                //
                // Off macOS this could not happen: the menu lives inside the owner window and ShowDialog
                // disables it, so there is no way to ask twice. On macOS the application menu AND the ⌘,
                // accelerator both stay live during a window-modal dialog. #746 met this with About, fixed
                // About, and wrote down that Preferences had the same gap. This is that gap.
                if (_settingsWindow is { } open)
                {
                    // Navigated, not merely raised. ShowSettingsWindow takes a category and tab — the model
                    // picker's "Manage models" asks for the Models tab (#693) — so reactivating without
                    // honouring them would show the reader whichever page happened to be open. That is a
                    // quieter bug than the duplicate window, and therefore a worse one.
                    if (category is not null && open.DataContext is SettingsViewModel vm)
                        vm.OpenAt(category, tab);
                    open.Activate();
                    return;
                }

                var sourcePrefs = ServiceProvider!.GetRequiredService<Services.Dictionaries.DictionarySourcePreferenceService>();
                var settingsViewModel = new SettingsViewModel(settingsService, sourcePrefs);
                if (category is not null) settingsViewModel.OpenAt(category, tab);
                _settingsWindow = new SettingsWindow
                {
                    DataContext = settingsViewModel
                };
                // Before ShowDialog: CenterOwner positions using the size the window has when shown, so a
                // size applied afterwards leaves it off-centre. (#42, fable review)
                _settingsWindow.ApplySavedSizeBeforeShowing(MainWindow);

                try
                {
                    await _settingsWindow.ShowDialog(MainWindow);
                }
                finally
                {
                    // In a finally, so a dialog that throws on close cannot leave the guard stuck and make
                    // Settings unopenable for the rest of the session — worse than the duplicate it
                    // prevents. Same reasoning as the About guard below.
                    _settingsWindow = null;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to open settings window from native menu");
        }
    }

    /// <summary>
    /// The header both entry points match on — the macOS application menu declared in App.axaml, and the
    /// Help menu SimpleTabbedWindow builds off macOS. Shared so a reworded menu cannot silently orphan one
    /// of them the way a literal in two files would.
    /// </summary>
    internal const string AboutMenuHeader = "About CST Reader";

    /// <summary>
    /// The About box (#746).
    ///
    /// <para>Shown as a dialog, like Settings. That makes it single-instance off macOS, where the menu lives
    /// inside the owner window and <c>ShowDialog</c> disables it — but <b>not</b> on macOS, where About sits
    /// in the application-level menu that Avalonia leaves enabled during a window-modal dialog. Hence the
    /// explicit guard: without it, App menu -> About twice stacks two dialogs. (Preferences had the same
    /// gap, noted here and left open by #746; closed in #865, which copies this guard.)</para>
    ///
    /// <para>Its view model takes no services deliberately — see AboutViewModel. That means this can still
    /// show the version when whatever the reporter is reporting has left the rest of the app unhappy.</para>
    /// </summary>
    internal static async Task ShowAboutWindow()
    {
        try
        {
            if (MainWindow == null)
            {
                Log.Warning("About requested with no main window to own the dialog");
                return;
            }

            // Bring the existing one forward rather than refusing silently: the reader asked for About and
            // should get About, whether or not one is already behind something.
            if (_aboutWindow is { } open)
            {
                open.Activate();
                return;
            }

            _aboutWindow = new AboutWindow { DataContext = new AboutViewModel() };
            try
            {
                await _aboutWindow.ShowDialog(MainWindow);
            }
            finally
            {
                // In a finally so a dialog that throws on close cannot leave the guard stuck, which would
                // make About unopenable for the rest of the session - worse than the duplicate it prevents.
                _aboutWindow = null;
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to open the About window");
        }
    }

    /// <summary>The open About dialog, or null. UI-thread only, which is the only place the menu handlers
    /// run.</summary>
    private static SettingsWindow? _settingsWindow;

    private static AboutWindow? _aboutWindow;

    private void OnGoToMenuItemClickFromFloatingWindow(Window floatingWindow)
    {
        try
        {
            Log.Information("Go To menu item clicked from floating window: {WindowTitle}", floatingWindow.Title);

            // Resolve the document the user is in - follows focus, so a split inside the floating window
            // resolves to the pane they are actually working in rather than always the first. (#443)
            if (FindActiveBookInFloatingWindow(floatingWindow) is { } bookViewModel)
            {
                Log.Information("Triggering Go To dialog for active book in floating window: {BookFile}",
                    bookViewModel.Book.FileName);
                bookViewModel.InvokeOpenGoToDialog();
                return;
            }

            Log.Warning("Could not find active book document in floating window for Go To command");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error handling Go To from floating window");
        }
    }

    // View Source (Cmd+E = its first source, Shift+Cmd+E = its second) for the active book in a floating window, so the
    // shortcut works without the book's WebView having focus (previously only a JS keydown handled it).
    // #110: ⌘W in a floating window closes its active document tab (book or PDF). Uses the same close path
    // as the main window (SimpleTabbedWindow.CloseDockableIfClosable) — skips a non-closable tab; a float
    // holding only that tab closes with it.
    // The active book in a floating window, or null if its active tab isn't a book. (#448)
    private BookDisplayViewModel? FindActiveBookInFloatingWindow(Window floatingWindow)
    {
        if (floatingWindow is not CstHostWindow hostWindow || hostWindow.Layout == null)
            return null;

        return DocumentTargetResolver.ResolveActiveDocument(
            hostWindow.Layout, SimpleTabbedWindow.ResolveFocusedDockable(hostWindow),
            TryGetService<ActiveDocumentTracker>()?.Recent) as BookDisplayViewModel;
    }

    private void OnCloseTabFromFloatingWindow(Window floatingWindow)
    {
        try
        {
            if (floatingWindow is CstHostWindow hostWindow && hostWindow.Layout != null)
            {
                SimpleTabbedWindow.CloseDockableIfClosable(DocumentTargetResolver.ResolveActiveDocument(
                    hostWindow.Layout, SimpleTabbedWindow.ResolveFocusedDockable(hostWindow),
                    TryGetService<ActiveDocumentTracker>()?.Recent));
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error handling Close Tab from floating window");
        }
    }

    private void OnViewSourceFromFloatingWindow(Window floatingWindow, bool secondary)
    {
        try
        {
            if (floatingWindow is CstHostWindow hostWindow && hostWindow.Layout != null)
            {
                if (DocumentTargetResolver.ResolveActiveDocument(
                        hostWindow.Layout, SimpleTabbedWindow.ResolveFocusedDockable(hostWindow),
                        TryGetService<ActiveDocumentTracker>()?.Recent) is BookDisplayViewModel bookViewModel)
                {
                    Log.Information("View Source ({Edition}) via floating-window menu for book: {BookFile}",
                        secondary ? "second source" : "first source", bookViewModel.Book.FileName);
                    // Queue-intent (see BookDisplayViewModel.RequestShowSource): fire now if the Myanmar page
                    // is resolved, else once it resolves, so a mid-recalc shortcut isn't a silent no-op.
                    bookViewModel.RequestShowSource(secondary);
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error handling View Source from floating window");
        }
    }

    private void ToggleSelectBookPanel()
    {
        try
        {
            if (MainWindow?.DataContext is LayoutViewModel layoutViewModel)
            {
                layoutViewModel.ToggleSelectBookPanel();
            }
            else
            {
                Log.Warning("Cannot toggle Select a Book panel - LayoutViewModel not available");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to toggle Select a Book panel");
        }
    }

    private void ToggleSearchPanel()
    {
        try
        {
            if (MainWindow?.DataContext is LayoutViewModel layoutViewModel)
            {
                layoutViewModel.ToggleSearchPanel();
            }
            else
            {
                Log.Warning("Cannot toggle Search panel - LayoutViewModel not available");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to toggle Search panel");
        }
    }

    private void ToggleAssistantPanel()
    {
        try
        {
            if (MainWindow?.DataContext is LayoutViewModel layoutViewModel)
            {
                layoutViewModel.ToggleAssistantPanel();
            }
            else
            {
                Log.Warning("Cannot toggle Assistant panel - LayoutViewModel not available");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to toggle Assistant panel");
        }
    }

    private void ToggleDictionaryPanel()
    {
        try
        {
            if (MainWindow?.DataContext is LayoutViewModel layoutViewModel)
            {
                layoutViewModel.ToggleDictionaryPanel();
            }
            else
            {
                Log.Warning("Cannot toggle Dictionary panel - LayoutViewModel not available");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Failed to toggle Dictionary panel");
        }
    }

    private void DisableAvaloniaDataAnnotationValidation()
    {
        // Get an array of plugins to remove
        var dataValidationPluginsToRemove =
            BindingPlugins.DataValidators.OfType<DataAnnotationsValidationPlugin>().ToArray();

        // remove each entry found
        foreach (var plugin in dataValidationPluginsToRemove)
        {
            BindingPlugins.DataValidators.Remove(plugin);
        }
    }
}

/// <summary>
/// Global exception handler for ReactiveUI to prevent unhandled exceptions from crashing the app
/// </summary>
public class ReactiveExceptionHandler : IObserver<Exception>
{
    public void OnNext(Exception ex)
    {
        // Log the exception but don't crash the app
        Log.Warning("ReactiveUI Exception (handled): {Message}", ex.Message);
        
        // If it's a threading exception, we can safely ignore it as we've implemented proper UI thread dispatching
        if (ex is InvalidOperationException && ex.Message.Contains("Call from invalid thread"))
        {
            Log.Debug("Threading exception caught and ignored - UI updates are properly handled via Dispatcher");
            return;
        }
        
        // For other exceptions, log more details
        if (ex.InnerException != null)
        {
            Log.Warning("Inner exception: {InnerMessage}", ex.InnerException.Message);
        }
    }

    public void OnError(Exception error)
    {
        Log.Error("ReactiveUI Critical Error: {Message}", error.Message);
    }

    public void OnCompleted()
    {
        // No action needed
    }
}

/// <summary>
/// Custom scheduler implementation for ReactiveUI that ensures operations happen on the UI thread
/// </summary>
public class AvaloniaUIThreadScheduler : IScheduler
{
    public DateTimeOffset Now => DateTimeOffset.Now;

    public IDisposable Schedule<TState>(TState state, Func<IScheduler, TState, IDisposable> action)
    {
        var disposable = new System.Reactive.Disposables.SerialDisposable();
        
        Dispatcher.UIThread.Post(() =>
        {
            try
            {
                disposable.Disposable = action(this, state);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "ReactiveUI scheduler exception");
            }
        });
        
        return disposable;
    }

    public IDisposable Schedule<TState>(TState state, TimeSpan dueTime, Func<IScheduler, TState, IDisposable> action)
    {
        var disposable = new System.Reactive.Disposables.SerialDisposable();
        
        var timer = new DispatcherTimer { Interval = dueTime };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            try
            {
                disposable.Disposable = action(this, state);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "ReactiveUI scheduler exception");
            }
        };
        timer.Start();
        
        return disposable;
    }

    public IDisposable Schedule<TState>(TState state, DateTimeOffset dueTime, Func<IScheduler, TState, IDisposable> action)
    {
        var delay = dueTime - Now;
        return Schedule(state, delay, action);
    }
}
