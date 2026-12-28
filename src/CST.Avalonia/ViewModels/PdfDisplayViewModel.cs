using System;
using System.Globalization;
using Xilium.CefGlue;
using System.IO;
using System.Reactive;
using System.Threading.Tasks;
using ReactiveUI;
using CST.Avalonia.Services;
using CST.Avalonia.ViewModels.Dock;
using Serilog;

namespace CST.Avalonia.ViewModels
{
    /// <summary>
    /// ViewModel for displaying PDF source documents in a dockable tab.
    /// Downloads PDFs from SharePoint via Graph API and displays them in a WebView.
    /// </summary>
    public class PdfDisplayViewModel : ReactiveDocument
    {
        private readonly ILogger _logger;
        private readonly ISharePointService? _sharePointService;
        private readonly CstDockFactory? _dockFactory;

        private string _bookFilename;
        private Sources.SourceType _sourceType;
        private int _printPage;
        // The volume of the printed page, for a book whose page numbers start over in each volume; null when the
        // page has no volume number. It picks the volume's PDF and mapping. (#546)
        private int? _volume;
        private string? _division;
        private int _targetPage;
        private string _statusText = "Loading...";
        private bool _isLoading = true;
        private bool _isWebViewAvailable = true;
        private string _pdfLocalPath = "";
        private string _pdfUrl = "";

        /// <summary>
        /// Event raised when the PDF URL is ready to be loaded in the WebView.
        /// </summary>
        public event Action<string>? LoadPdfRequested;

        private int? _rawPdfPage;
        private string? _sharePointPath;
        private TaskCompletionSource<int?> _loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        // Each load's number. A load that a later one (a retarget, or Refresh) overtook must not overwrite it.
        private int _loadGeneration;
        // The PDF and page the view was last told to show. A failed retarget leaves the browser on these.
        private string? _shownSharePointPath;
        private int? _shownPdfPage;

        /// <summary>The number of the latest load. The local API compares it after a load ends to tell a load a
        /// later request overtook from one that failed. (#1190)</summary>
        public int LoadGeneration => _loadGeneration;

        /// <summary>
        /// Completes with the PDF page shown once the latest load ends, or null if it failed or a later load
        /// overtook it. The local API waits on it to report the page it opened (#1188); a large PDF on a slow
        /// connection can take minutes. A retarget (#1190) replaces it.
        /// </summary>
        public Task<int?> Loaded => _loaded.Task;

        /// <summary>The PDF's page count, read only for a raw PDF page (#1188), so the API can say when the page
        /// asked for is past the end. Null when it was not read or could not be.</summary>
        public int? PageCount { get; private set; }

        /// <summary>Whether the print page is one the mapping for the PDF on disk lists as missing from the scan.
        /// Set before <see cref="Loaded"/> completes.</summary>
        public bool PrintPageMissingFromScan { get; private set; }

        // The number of pages, and the width in points of one of them. Read together: opening a scan reads all of it.
        private (int? Pages, double? PageWidth) ReadPdf(string localPath, int page)
        {
            int? pages = null;
            try
            {
                using var doc = UglyToad.PdfPig.PdfDocument.Open(localPath);
                pages = doc.NumberOfPages;
                return (pages, page >= 1 && page <= pages ? doc.GetPage(page).Width : null);
            }
            catch (Exception ex)
            {
                _logger.Warning(ex, "Could not read the page count or the width of page {Page} of {Path}", page, localPath);
                return (pages, null);
            }
        }

        public PdfDisplayViewModel(
            string bookFilename,
            Sources.SourceType sourceType,
            int printPage,
            ISharePointService? sharePointService = null,
            CstDockFactory? dockFactory = null,
            string? windowId = null,
            int? pdfPage = null,
            string? sharePointPath = null,
            int? volume = null,
            string? division = null,
            double? zoom = null,
            double? left = null)
        {
            _logger = Log.ForContext<PdfDisplayViewModel>();
            // A PDF page given as is, by the local API (#1188): no mapping applies to it.
            _rawPdfPage = pdfPage;
            // A PDF named by its SharePoint path rather than by a book's mapping (#1188), so a PDF no book is
            // mapped to yet can be shown. It always opens at a raw PDF page.
            _sharePointPath = sharePointPath;
            _bookFilename = bookFilename;
            _sourceType = sourceType;
            // The book's printed page. Which PDF page that is depends on the version of the PDF on disk, so it is
            // worked out once the PDF has been fetched (LoadPdfAsync). (#1136)
            _printPage = printPage;
            _volume = volume;
            _division = division;
            _requestedZoom = zoom;
            _requestedLeft = left;
            _sharePointService = sharePointService;
            _dockFactory = dockFactory;

            // Configure Dock properties
            if (windowId != null)
            {
                Id = windowId;
            }
            else
            {
                Id = $"Pdf_{bookFilename}_{sourceType}_{Guid.NewGuid():N}";
            }
            // The PDF page is known only once the PDF is fetched (LoadPdfAsync sets the title then).
            Title = Sources.GetSourcePaneTitle(sourceType);
            CanClose = true;
            // A PDF tab floats into its own window like a book (#419). Everything the float depends on
            // already handles this type: SplitToWindow disposes the live browser before the move,
            // PrepareCrossWindowMove does the same for a cross-window drag, DisposeAndEvictRecycledView
            // shuts the view down and drops the cache entry, and CloseDockable evicts on close. The fresh
            // view at the destination reloads PdfUrl and builds a new browser, so no live WebView crosses
            // a re-parent.
            //
            // CanDrag is left at its default true, as it always was: CanFloat=false never blocked dragging
            // a PDF INTO an existing floating window - Dock's ValidateDocument gates on CanDrag/CanDrop and
            // never consults CanFloat - so that re-parent was reachable BEFORE #458, which is what crashed;
            // #458 is what made it safe. This flag adds a second way in, not a new hazard.
            CanFloat = true;
            CanPin = false;

            // Initialize commands
            RefreshCommand = ReactiveCommand.CreateFromTask(LoadPdfAsync);

            _logger.Information("PdfDisplayViewModel created for {Book}, {Source}, print page {Page}",
                bookFilename, sourceType, printPage);

            // Start loading the PDF
            _ = LoadPdfAsync();
        }

        #region Properties

        public string BookFilename
        {
            get => _bookFilename;
            set => this.RaiseAndSetIfChanged(ref _bookFilename, value);
        }

        public Sources.SourceType SourceType
        {
            get => _sourceType;
            set => this.RaiseAndSetIfChanged(ref _sourceType, value);
        }

        /// <summary>The PDF page shown: the print page through the mapping for the PDF version on disk.</summary>
        public int TargetPage
        {
            get => _targetPage;
            set => this.RaiseAndSetIfChanged(ref _targetPage, value);
        }

        public string StatusText
        {
            get => _statusText;
            set => this.RaiseAndSetIfChanged(ref _statusText, value);
        }

        public bool IsLoading
        {
            get => _isLoading;
            set => this.RaiseAndSetIfChanged(ref _isLoading, value);
        }

        public bool IsWebViewAvailable
        {
            get => _isWebViewAvailable;
            set => this.RaiseAndSetIfChanged(ref _isWebViewAvailable, value);
        }

        public string PdfUrl
        {
            get => _pdfUrl;
            set => this.RaiseAndSetIfChanged(ref _pdfUrl, value);
        }

        public string PdfLocalPath
        {
            get => _pdfLocalPath;
            set => this.RaiseAndSetIfChanged(ref _pdfLocalPath, value);
        }

        /// <summary>
        /// The tab's title once its PDF has loaded. A book with several editions gets the edition's short name too:
        /// the 2014-2016 and 2024-2025 PDFs have the 1957 file names, so the file name alone doesn't tell the
        /// tabs apart (#1255). <paramref name="bookFilename"/> is null for a PDF opened by its own path.
        /// </summary>
        internal static string LoadedTitle(string pdfName, int pdfPage, string? bookFilename, Sources.SourceType sourceType) =>
            bookFilename != null && Sources.Inst.GetAvailableSources(bookFilename).Count > 1
                ? $"{pdfName} ({Sources.GetSourceLabel(sourceType)}) - Page {pdfPage}"
                : $"{pdfName} - Page {pdfPage}";

        public string SourceTypeName => Sources.GetSourcePaneTitle(_sourceType);

        /// <summary>The SharePoint path of the PDF this tab shows. Before any load has finished, the one asked
        /// for: by path, or by its book's mapping. Null if neither is known. (#1190)</summary>
        public string? SharePointPath =>
            _shownSharePointPath ?? _sharePointPath ?? BookSource?.Path;

        // The mapping for the book's page: its volume's, for a book with a PDF per volume (#546), or its text's, for a
        // book whose texts each number their pages from 1 (#1205). Null when the book has no such source, or that
        // volume or text has no scan.
        private Sources.Source? BookSource =>
            Sources.Inst.GetSource(_bookFilename, _sourceType)?.ForPage(_volume, _division);

        // What the placeholder page says has no scan: the text, when it is a text of the book (#1205), else the volume.
        private string NoScanSubject =>
            _division != null && Sources.Inst.GetSource(_bookFilename, _sourceType)?.Divisions.ContainsKey(_division) == true
                ? "this text" : $"volume {_volume}";

        /// <summary>The PDF page this tab was last sent to, or null before any load has finished. Not where the
        /// reader has since scrolled, which is in the windows listing's Left and VisiblePage. (#1190, #1261)</summary>
        public int? ShownPdfPage => _shownPdfPage;

        #endregion

        #region Commands

        public ReactiveCommand<Unit, Unit> RefreshCommand { get; }

        #endregion

        #region Methods

        /// <summary>
        /// Show another PDF, or another page, in this tab: the local API's windowId (#1190). The tab's own browser
        /// loads the new URL, so nothing is re-parented. Returns the load to wait on, as <see cref="Loaded"/>;
        /// <see cref="LoadGeneration"/> read right after this call names it. The tab keeps its zoom unless
        /// <paramref name="zoom"/>, a percentage, gives another; <paramref name="left"/> places the page as the windows
        /// listing reports it, instead of centring it. (#1261)
        /// </summary>
        public Task<int?> Retarget(string bookFilename, Sources.SourceType sourceType, int printPage, int? pdfPage,
            string? sharePointPath, int? volume = null, string? division = null, double? zoom = null,
            double? left = null)
        {
            BookFilename = bookFilename;
            SourceType = sourceType;
            _printPage = printPage;
            _volume = volume;
            _division = division;
            _rawPdfPage = pdfPage;
            _sharePointPath = sharePointPath;
            _requestedZoom = zoom ?? _requestedZoom;   // one asked for by a load this overtakes still counts
            _requestedLeft = left;                     // but a position belongs to the page asked for with it
            PageCount = null;
            PrintPageMissingFromScan = false;
            ShowsNoScanPlaceholder = false;
            _loaded.TrySetResult(null);   // whoever waited on the previous load: it was overtaken
            _loaded = new TaskCompletionSource<int?>(TaskCreationOptions.RunContinuationsAsynchronously);
            this.RaisePropertyChanged(nameof(SourceTypeName));
            _ = LoadPdfAsync();
            return _loaded.Task;
        }

        private async Task LoadPdfAsync()
        {
            int generation = ++_loadGeneration;
            var loaded = _loaded;
            bool Overtaken() => generation != _loadGeneration;
            IsLoading = true;
            StatusText = "Downloading PDF...";

            try
            {
                // Get source info: none for a PDF opened by path, which has no mapping.
                var source = _sharePointPath == null ? BookSource : null;
                ShowsNoScanPlaceholder = false;
                if (source == null && _sharePointPath == null && Sources.Inst.GetSource(_bookFilename, _sourceType) != null)
                {
                    // A volume or text with no scan (e1007n's part 2, #546; abh09t's first text, #1205): a placeholder page stands in for the PDF, as
                    // placeholder pages stand in for pages a scan lacks. (#546) [suggestion] An agent's choice; asked
                    // whether to grey View Source out instead: [fsnow, 2026-12-13] "Let's leave it. I don't have a strong feeling about it."
                    // The placeholder is not a PDF: hold the zoom for the PDF that comes after it. (#1261)
                    var held = _requestedZoom ?? await ReadZoomAsync();
                    if (Overtaken())
                        return;
                    _heldZoom = held;
                    _requestedZoom = null;
                    _zoomReadable = false;
                    PdfLocalPath = null;
                    PdfUrl = NoScanPlaceholderUrl(NoScanSubject, generation - 1);
                    _shownSharePointPath = null;
                    _shownPdfPage = null;
                    ShowsNoScanPlaceholder = true;
                    Title = $"{SourceTypeName} - no scan of {NoScanSubject}";
                    StatusText = $"No scan of {NoScanSubject}";
                    IsLoading = false;
                    _logger.Information("No {Source} scan of volume {Volume}, div {Division} of {Book}: showing the placeholder page",
                        _sourceType, _volume, _division, _bookFilename);
                    LoadPdfRequested?.Invoke(PdfUrl);
                    return;
                }
                if (source == null && _sharePointPath == null)
                {
                    StatusText = $"No {SourceTypeName} source available for this book";
                    IsLoading = false;
                    _logger.Warning("No source found for {Book}, {Source}", _bookFilename, _sourceType);
                    return;
                }

                if (_sharePointService == null)
                {
                    StatusText = "SharePoint service not available";
                    IsLoading = false;
                    _logger.Error("SharePointService is null");
                    return;
                }

                // Download the PDF
                var sharePointPath = _sharePointPath ?? source!.Path;
                _logger.Information("Downloading PDF: {Path}", sharePointPath);
                var pdf = await _sharePointService.GetPdfAsync(sharePointPath);
                if (Overtaken())
                    return;
                var localPath = pdf?.LocalPath;

                if (string.IsNullOrEmpty(localPath) || !File.Exists(localPath))
                {
                    StatusText = "Failed to download PDF";
                    IsLoading = false;
                    _logger.Error("PDF download failed for {Path}", sharePointPath);
                    return;
                }

                PdfLocalPath = localPath;

                // The page mapping recorded for this version of the PDF, or the latest mapping if this version is not
                // listed. (#1136; the mapping itself: #540)
                var mapping = source?.ForVersion(pdf!.QuickXorHash);
                int pdfPage = _rawPdfPage ?? mapping?.PdfPageFor(_printPage) ?? 1;
                // Asked of the mapping for THIS version: repaired scans fill missing pages with placeholders, so
                // their mapping lists none where the original's did. (#1188 review)
                PrintPageMissingFromScan = _rawPdfPage == null && mapping != null
                    && Array.IndexOf(mapping.MissingPages, _printPage) >= 0;
                double? readWidth = null;
                if (_rawPdfPage != null)
                {
                    int? count;
                    (count, readWidth) = await Task.Run(() => ReadPdf(localPath, pdfPage));
                    if (Overtaken())
                        return;
                    PageCount = count;
                }
                TargetPage = pdfPage;
                if (source != null)
                {
                    bool listed = pdf!.QuickXorHash != null && source.Versions.ContainsKey(pdf.QuickXorHash);
                    _logger.Information("PDF version {Hash} ({Mapping}): {Edition} page {PrintPage} -> PDF page {PdfPage}",
                        pdf.QuickXorHash, listed ? "its own mapping" : "not listed, so the latest mapping",
                        source.PageEdition, _printPage, pdfPage);
                }

                // CEF/PDFium honors a #page=N fragment. Build the file:// URL via Uri.AbsoluteUri so the
                // path is escaped correctly (spaces, '#', Windows drive letters) — string concat was not. (NET-5)
                // Every load after the first gets its own address. The same address again, or one that differs
                // only in its #page fragment, may not make the browser load anything, which would leave a retarget
                // to the same PDF on the old page. (#1190)
                // Read as late as possible: the reader can change the zoom while a PDF downloads. (#1261)
                var zoom = _requestedZoom ?? await ReadZoomAsync();
                if (Overtaken())
                    return;
                // The width is only used to centre a zoomed page.
                double? pageWidth = zoom == null || _requestedLeft != null ? null
                    : readWidth ?? await Task.Run(() => ReadPdf(localPath, pdfPage).PageWidth);
                if (Overtaken())
                    return;
                _heldZoom = zoom;
                _requestedZoom = null;
                _heldLeft = _requestedLeft;
                _requestedLeft = null;
                _zoomReadable = true;
                ShownPageWidth = pageWidth;
                PdfUrl = BuildPdfUrl(localPath, pdfPage, generation - 1, zoom);
                _shownSharePointPath = sharePointPath;
                _shownPdfPage = pdfPage;

                Title = LoadedTitle(Path.GetFileNameWithoutExtension(localPath), pdfPage,
                    _sharePointPath == null ? _bookFilename : null, _sourceType);
                StatusText = $"{SourceTypeName} - Page {pdfPage}";
                IsLoading = false;

                _logger.Information("PDF ready: {Url}", PdfUrl);

                // Notify the View to load the PDF
                LoadPdfRequested?.Invoke(PdfUrl);
                loaded.TrySetResult(pdfPage);
            }
            catch (Exception ex)
            {
                if (!Overtaken())
                {
                    StatusText = $"Error: {ex.Message}";
                    IsLoading = false;
                }
                _logger.Error(ex, "Failed to load PDF");
            }
            finally
            {
                // Every early return above is a failed or overtaken load. A no-op once the success path set it. An
                // overtaken load leaves it alone: a Refresh shares the task with the load that overtook it, and a
                // retarget has already completed the task it replaced.
                if (!Overtaken())
                {
                    // Spent, or meant for a load that failed: not for whatever the tab shows next. (#1261)
                    _requestedZoom = null;
                    _requestedLeft = null;
                    loaded.TrySetResult(null);
                }
            }
        }

        // Build the browser URL for a local PDF at a given page: a properly-escaped file:// URI plus the
        // PDFium #page=N fragment. Uri.AbsoluteUri escapes spaces / '#' and emits file:///C:/... on Windows;
        // the old $"file://{path}#page=N" produced malformed, unescaped URLs. (NET-5)
        //
        // navpanes=0 collapses the thumbnail sidebar (#630). It is not cosmetic sugar on top of page=: it is
        // the simplest lever, because Chromium renders a PDF in an internal plugin frame that
        // ExecuteScript cannot reach (#518, measured), and the DevTools route (PdfViewerPosition) comes too late for a first paint.
        //
        // It also changes the DEFAULT rather than just the initial state. Chromium's parser reads:
        //
        //     if (navpanes === null && toolbar === null) return !sidenavCollapsed;
        //     return navpanes === '1';
        //
        // so with no parameter the sidebar follows viewer state this app never set, and an explicit
        // navpanes short-circuits that and answers the same way every time. The toolbar survives, since
        // shouldShowToolbar is `navpanes === '1' || toolbar !== '0'` and we pass no toolbar parameter — and
        // the reader can still open the sidebar by hand; this only decides where it starts.
        //
        // A nonzero reload adds a ?v= query, which a file URL ignores, so the address is new. (#1190)
        /// <summary>Whether this tab shows the placeholder page for a volume with no scan, rather than a PDF. (#546)
        /// Set before <see cref="Loaded"/> completes, which it does with a null page.</summary>
        public bool ShowsNoScanPlaceholder { get; private set; }

        // The placeholder page for a volume or text with no scan ("volume 2", "this text"): a small local HTML page,
        // loaded by the tab's own browser like a PDF, so nothing is re-parented. Written once per subject.
        internal static string NoScanPlaceholderUrl(string subject, int reload = 0)
        {
            var dir = Path.Combine(Path.GetTempPath(), "cst-reader");
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"no-scan-{subject.Replace(' ', '-')}.html");
            File.WriteAllText(file,
                "<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>No scan</title></head>" +
                "<body style=\"margin:0;height:100vh;display:flex;align-items:center;justify-content:center;" +
                "background:#e8e8e8;font-family:sans-serif;color:#555\">" +
                "<div style=\"background:#fff;padding:4em 5em;box-shadow:0 1px 4px rgba(0,0,0,.2);font-size:1.4em\">" +
                $"No scan of {subject}</div></body></html>");
            return new Uri(file).AbsoluteUri + (reload > 0 ? $"?v={reload}" : "");
        }

        // A zoom goes last, so that CentrePage can add a position to it. (#1261)
        internal static string BuildPdfUrl(string localPath, int page, int reload = 0, double? zoom = null)
            => new Uri(localPath).AbsoluteUri + (reload > 0 ? $"?v={reload}" : "") + $"#page={page}&navpanes=0"
               + (zoom is double z ? "&zoom=" + z.ToString("0.##", CultureInfo.InvariantCulture) : "");

        /// <summary>
        /// The address with the page centred in a pane <paramref name="paneWidth"/> pixels wide. A zoom alone opens a
        /// page at its left edge, so a page zoomed to hide its margins would show the left one and cut off the text on
        /// the right. The viewer takes "zoom=percent,left,top", left and top in pixels of the page at 100%, 96 to the
        /// inch. Left is negative for a page narrower than the pane. Unchanged when there is no zoom, or a width is
        /// not known. (#1261)
        /// </summary>
        internal static string CentrePage(string url, double? zoom, double? pageWidth, double paneWidth)
        {
            if (zoom is not double z || z <= 0 || pageWidth is not double points || points <= 0 || paneWidth <= 0
                || !url.Contains("&zoom=", StringComparison.Ordinal))
                return url;
            double left = (points * 96 / 72 - paneWidth * 100 / z) / 2;
            return url + "," + left.ToString("0.#", CultureInfo.InvariantCulture) + ",0";
        }

        /// <summary>The address for the view to load: <see cref="PdfUrl"/>, at the position asked for, or else centred in
        /// the view's pane. (#1261)</summary>
        internal string AddressFor(string url, double paneWidth) =>
            _heldLeft is double left && _heldZoom != null && url.Contains("&zoom=", StringComparison.Ordinal)
                ? url + "," + left.ToString("0.#", CultureInfo.InvariantCulture) + ",0"
                : CentrePage(url, _heldZoom, ShownPageWidth, paneWidth);

        /// <summary>The width of the page shown, in points, when it is opened at a zoom. (#1261)</summary>
        internal double? ShownPageWidth { get; private set; }

        // The zoom asked for by the local API and not yet used, and the zoom the tab was last given. Percentages.
        private double? _requestedZoom;
        private double? _heldZoom;
        // The same for the horizontal position, in the units of the address.
        private double? _requestedLeft;
        private double? _heldLeft;
        // Whether the browser shows a PDF, whose zoom can be read, rather than nothing yet or the placeholder page.
        private bool _zoomReadable;

        /// <summary>Reads the browser's zoom as a percentage, with how long ago it was given its address. Set by the
        /// view while it has a browser. (#1261)</summary>
        internal Func<Task<(double? Percent, TimeSpan SinceLoad)>>? BrowserZoom { get; set; }

        /// <summary>
        /// The zoom this tab's PDF is shown at, as a percentage, including one the reader set by hand; null when it is
        /// not known yet. (#1261)
        /// </summary>
        public async Task<double?> ReadZoomAsync()
        {
            if (!_zoomReadable || BrowserZoom is not { } read)
                return _heldZoom;
            var (percent, sinceLoad) = await read();
            return SettledZoom(percent, _heldZoom, sinceLoad);
        }

        /// <summary>This tab's browser, and the address it was given; the address is null unless it is that of
        /// <see cref="PdfUrl"/>. Set by the view with <see cref="BrowserZoom"/>. (#1261)</summary>
        internal Func<(CefBrowserHost? Host, string? Address)>? Browser { get; set; }

        // The browser reads 100% from the moment it is given an address until the viewer applies its zoom, so for a
        // while after a load 100% means "not known": the zoom the tab was given is the better answer.
        private static readonly TimeSpan ZoomSettles = TimeSpan.FromSeconds(10);

        internal static double? SettledZoom(double? percent, double? given, TimeSpan sinceLoad) =>
            percent is not double p ? given
            : Math.Abs(p - 100) < 0.01 && sinceLoad < ZoomSettles ? given
            : Math.Round(p, 2);

        #endregion
    }

}
