using System;
using System.Reactive.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ReactiveUI;
using WebViewControl;
using CST.Avalonia.Input;
using CST.Avalonia.Services;
using CST.Avalonia.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace CST.Avalonia.Views;

public partial class PdfDisplayView : UserControl
{
    private readonly ILogger _logger;
    private PdfDisplayViewModel? _viewModel;
    private WebView? _webView;
    private string? _loadedUrl;   // the URL this view's browser was last pointed at
    private DateTime _loadedAt;   // when, in UTC

    public PdfDisplayView()
    {
        InitializeComponent();

        _logger = Log.ForContext<PdfDisplayView>();

        // Try to create WebView
        TryCreateWebView();
    }

    /// <summary>
    /// The window this view's browser belongs to, for the #458 invariant check below.
    ///
    /// <para>Adopted at the FIRST attach rather than at creation, because <c>TryCreateWebView</c> runs in the
    /// constructor when there is no visual root yet — the same reason <c>BookDisplayView</c> uses <c>??=</c>
    /// here. Cleared in <c>DisposeWebView</c>, which is the only place this view's browser goes away: nothing
    /// here rebuilds one, so a disposed view stays disposed until the factory replaces it wholesale.</para>
    ///
    /// <para><c>_webView != null</c> is a proxy for "live", not a guarantee of it — WebViewControl
    /// self-disposes when its root window's <c>PlatformImpl</c> goes null, and on a failed browser init — so
    /// the check below can in principle report a violation for an already-dead browser. That direction is
    /// harmless: a false alarm costs a log line, where a missed one costs a crash.</para>
    /// </summary>
    private Window? _browserBirthWindow;

    /// <summary>
    /// #458 invariant: a <b>live</b> browser must never re-attach to a window other than the one it was born
    /// in — that is the crash, and on macOS it is a SIGSEGV with nothing in the log before it.
    ///
    /// <para>With dispose-before-move in place this cannot happen: every re-parent funnels through
    /// <c>SplitToWindow</c> or <c>PrepareCrossWindowMove</c>, which call <c>DisposeAndEvictRecycledView</c>
    /// first, so the view that arrives at the destination is a fresh one with no browser yet. If this Error
    /// ever appears, a re-parent path is missing the guard — better a log line than a crash report. (#419)</para>
    ///
    /// <para><b>A log and nothing more, and that matches <c>BookDisplayView</c> — which appears to rescue
    /// here but does not.</b> Its window-change branch tests <c>_currentWindow</c>, which
    /// <c>OnDetachedFromVisualTree</c> nulls unconditionally; Avalonia detaches before it attaches on every
    /// re-parent, so that field is always null at attach and the dispose-and-rebuild branch cannot execute.
    /// An earlier version of this comment described declining to copy that rescue. There is no rescue to
    /// copy: both views are protected solely by the <c>CstDockFactory</c> funnel, and the check in both is
    /// diagnostic. (Established in review of #419; the dead branch itself is left alone.)</para>
    /// </summary>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);

        if (this.GetVisualRoot() is not Window newWindow) return;

        if (_webView != null && _browserBirthWindow != null && !ReferenceEquals(_browserBirthWindow, newWindow))
        {
            _logger.Error("*** #458 VIOLATION: live PDF WebView re-attaching to a different window — {Book} {Source}, born in {OldHash}, now {NewHash}. A re-parent path is carrying a live browser (crash risk). ***",
                _viewModel?.BookFilename ?? "null", _viewModel?.SourceType.ToString() ?? "null",
                _browserBirthWindow.GetHashCode(), newWindow.GetHashCode());
        }

        _browserBirthWindow ??= newWindow;
    }

    private void TryCreateWebView()
    {
        try
        {
            _webView = this.FindControl<WebView>("webView");
            if (_webView != null)
            {
                _webView.Navigated += OnNavigationCompleted;
                _webView.TitleChanged += OnShortcutTitleChanged;   // #518

                // #621: the PDF body is the case that motivated this — clicking into it left the keyboard
                // acting on whatever book was in the first dock. Verified to fire even though Chromium
                // renders the page in an internal plugin frame, which is where the #518 relay dies.
                if (_webView is Controls.CstWebView focusReporter)
                {
                    // Named, so the dispose path can detach it — see BookDisplayView. (fable review)
                    focusReporter.BrowserGotFocus -= OnBrowserGotFocus;
                    focusReporter.BrowserGotFocus += OnBrowserGotFocus;
                }
                _logger.Debug("PDF WebView control found and events attached");
            }
            else
            {
                _logger.Error("Failed to find WebView control in PdfDisplayView");
            }
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Failed to initialize WebView for PDF display");
            _webView = null;
        }
    }

    // Tags this view's shortcut messages so a background WebView can't act on a keystroke aimed at the
    // visible one - the same guard BookDisplayView applies with its tab id. (#518)
    private readonly string _shortcutViewId = "pdf_" + Guid.NewGuid().ToString("n").Substring(0, 8);

    // #518: the PDF viewer is a CEF WebView with no keyboard capture, so window shortcuts are dead while
    // it has focus. Unlike the other two this loads a URL rather than LoadHtml, but the injection point is
    // the same - after navigation completes.
    //
    // MEASURED LIMITATION (Windows, 2026-08-05): this does NOT actually restore shortcuts here. The relay
    // injects cleanly - twice, in fact, since Navigated fires per frame - but Ctrl+D and Ctrl+F produce
    // nothing. Chromium renders the PDF in an internal plugin frame that ExecuteScript cannot reach and
    // that consumes keystrokes itself, so our listener never sees them. Predicted in review before it was
    // tested, and confirmed.
    //
    // Kept rather than removed: it is inert, it costs nothing, and it starts working the moment this view
    // shows anything that is not a plugin-rendered PDF. Ctrl+F is deliberately excluded (includeFind:
    // false) so that if the plugin frame ever does become reachable (the DevTools protocol reaches it, see PdfViewerPosition), we do not take find-in-page away.
    // The PDF viewer therefore remains an open item on #518.
    private void InjectShortcutRelay()
    {
        try
        {
            // includeFind: false — no find here, for two independent reasons. The source PDFs are page
            // SCANS with no text layer, so there is nothing in them to find and there never will be; and
            // the plugin frame below does not deliver the key to us in any case.
            //
            // An earlier comment here claimed the opt-out was to leave Ctrl+F to "Chromium's own
            // find-in-page, which genuinely works there". It does not exist: Chrome's find bar is browser
            // chrome, not web content, so CEF ships the API (CefBrowserHost.Find) with no UI, and
            // WebViewControl does not surface even that. Find in the book tabs is our own find bar
            // (BookDisplayView.ShowFindBar), which is why it works there and only there. (#846)
            _webView?.ExecuteScript(WebViewShortcutRelay.BuildScript(_shortcutViewId, includeFind: false));
            _logger.Debug("PdfDisplayView: shortcut relay injected (view {ViewId})", _shortcutViewId);
        }
        catch (Exception ex)
        {
            // Non-fatal: the PDF still displays, the shortcuts simply stay dead here.
            _logger.Warning("PdfDisplayView: failed to inject shortcut relay | {Details}", ex.Message);
        }
    }

    private void OnShortcutTitleChanged()
    {
        WebViewShortcutRelay.TryHandle(_webView?.Title, _shortcutViewId, _logger);
    }

    // Reads DataContext at event time, as the original lambda did.

    private void OnBrowserGotFocus()
    {
        App.TryGetService<Services.ActiveDocumentTracker>()
            ?.Note(DataContext as ViewModels.PdfDisplayViewModel, "browser-focus:pdf");
        // #633: keep Avalonia's focus record on this document rather than the one the user left.
        Services.DocumentFocusReporter.AlignFocusWithBrowser(this);
    }


    private void DisposeWebView()
    {
        if (_webView != null)
        {
            try
            {
                _logger.Information("Disposing PDF WebView");
                _webView.Navigated -= OnNavigationCompleted;
                _webView.TitleChanged -= OnShortcutTitleChanged;   // #518
                if (_webView is Controls.CstWebView focusReporter)
                    focusReporter.BrowserGotFocus -= OnBrowserGotFocus;   // (fable review)
                _webView.Dispose();
                _webView = null;
                _browserBirthWindow = null;  // no live browser, so no window to be born in (#419)
                _loadedUrl = null;  // Reset so PDF reloads after recreate
                _logger.Information("PDF WebView disposed successfully");
            }
            catch (Exception ex)
            {
                _logger.Error(ex, "Error while disposing PDF WebView");
                _webView = null;
                _browserBirthWindow = null;
            }
        }
    }

    // Called by the dock factory when the PDF tab is permanently closed, to release the CEF WebView.
    // Like BookDisplayView.Shutdown: the WebView deliberately survives tab-switch/detach (so it isn't
    // torn down on recycling), so it must be disposed explicitly on close or the closed PDF tab leaks
    // a live browser + renderer for the session. Idempotent (DisposeWebView null-guards). (PDF close leak)
    public void Shutdown() => DisposeWebView();

    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);

        _viewModel = DataContext as PdfDisplayViewModel;
        if (_viewModel == null)
        {
            _logger.Warning("DataContext is not PdfDisplayViewModel");
            return;
        }

        _logger.Information("PdfDisplayView loaded for {Book}, {Source}",
            _viewModel.BookFilename, _viewModel.SourceType);

        // Subscribe to LoadPdfRequested event from ViewModel
        _viewModel.LoadPdfRequested += OnLoadPdfRequested;
        _viewModel.BrowserZoom = ReadBrowserZoomAsync;   // kept while unloaded: the browser is still there (#1261)
        _viewModel.Browser = () => (CefBrowserAccess.TryGetBrowserHost(_webView, _logger),
            ShowsTabsUrl ? _webView?.Address : null);

        // Load the tab's URL if this view has not loaded it yet: the first time, or after the tab was retargeted
        // while it was not shown, when no view was listening for LoadPdfRequested (#1190). A tab switch back to
        // the same URL does not reload, which keeps the reader's place in the PDF.
        if (!string.IsNullOrEmpty(_viewModel.PdfUrl) && _viewModel.PdfUrl != _loadedUrl)
            LoadPdf(_viewModel.PdfUrl);
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);

        // Don't dispose WebView on tab switch - only unsubscribe from events
        // WebView disposal only happens during float/unfloat or when document is closed
        if (_viewModel != null)
        {
            _viewModel.LoadPdfRequested -= OnLoadPdfRequested;
        }

        _logger.Information("PdfDisplayView unloaded (WebView kept alive)");
    }

    private void OnLoadPdfRequested(string url) => LoadPdf(url);

    // False when the tab was retargeted while this view was not shown: the browser still has the old page. (#1261)
    private bool ShowsTabsUrl => _loadedUrl != null && _loadedUrl == _viewModel?.PdfUrl;

    private async Task<(double? Percent, TimeSpan SinceLoad)> ReadBrowserZoomAsync()
    {
        if (!ShowsTabsUrl)
            return (null, TimeSpan.Zero);
        var level = await CefBrowserAccess.ReadZoomLevelAsync(_webView, _logger);
        return (level is double l ? BookZoomService.FromCefZoomLevel(l) * 100 : null, DateTime.UtcNow - _loadedAt);
    }

    private void LoadPdf(string url)
    {
        if (_webView == null)
        {
            _logger.Warning("Cannot load PDF - WebView not available");
            return;
        }

        try
        {
            _logger.Information("Loading PDF: {Url}", url);
            // The pane's width is known only here, so centring a zoomed page is added here. (#1261)
            _webView.Address = _viewModel?.AddressFor(url, _webView.Bounds.Width) ?? url;
            _loadedUrl = url;
            _loadedAt = DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            _logger.Error(ex, "Error loading PDF: {Url}", url);
        }
    }

    // WebViewControl's Navigated delegate is (string url, string frameName). This previously declared
    // (object? sender, string url), which bound contravariantly and silently shifted the arguments - the
    // log printed the frame name as the URL. (fable review)
    private void OnNavigationCompleted(string url, string frameName)
    {
        _logger.Information("PDF navigation completed: {Url} (frame: {Frame})", url, frameName);

        // Re-inject after every navigation - a new document drops the previous listener. The script
        // guards itself against double-binding, so repeating it is safe. (#518)
        InjectShortcutRelay();
    }

}
