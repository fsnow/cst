using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using Microsoft.Extensions.Logging;

namespace CST.Avalonia.Services;

/// <summary>
/// Watches the XML folder and reports a book file that changed on disk, so an open book can reload it (#1239).
/// [fsnow, 2026-12-18] "let's do the watcher. This will allow me to make edits manually or with another session
/// and see them immediately"
///
/// <para>A change is reported once the file has been quiet for <see cref="QuietPeriod"/>: an editor saves in
/// several writes, or writes a temporary file and renames it over the book, and the reader should see one
/// reload, of the finished file. Only the corpus's own file names are reported.</para>
///
/// <para>The folder is the XML directory setting. It is checked again on each <see cref="EnsureWatching"/>, which
/// an opening book calls, so a changed setting is followed without a settings event.</para>
/// </summary>
public sealed class BookFileWatcher : IDisposable
{
    /// <summary>How long a file must be quiet before its change is reported.</summary>
    internal TimeSpan QuietPeriod { get; init; } = TimeSpan.FromMilliseconds(400);

    /// <summary>
    /// Raised with the book's file name (e.g. "e0815n.nrf.xml") once its file has changed and settled. Raised on a
    /// thread-pool thread: a subscriber that touches the UI must marshal.
    /// </summary>
    public event Action<string>? BookFileChanged;

    private readonly Func<string?> _directory;
    private readonly HashSet<string> _bookFiles;
    private readonly ILogger<BookFileWatcher>? _logger;
    private readonly object _gate = new();
    private readonly TimeProvider _time;
    // One timer per file still settling. A new change replaces it rather than rescheduling it, so a timer that has
    // already fired cannot report early: Settled acts only for the timer that is still current.
    private readonly Dictionary<string, ITimer> _pending = new(StringComparer.OrdinalIgnoreCase);
    private FileSystemWatcher? _watcher;
    private string? _watchedDirectory;
    private bool _disposed;

    public BookFileWatcher(ISettingsService settingsService, ILogger<BookFileWatcher> logger)
        : this(() => settingsService.Settings?.XmlBooksDirectory, CST.Books.Inst.Select(b => b.FileName), logger)
    {
    }

    /// <summary>For tests: the folder and the book file names given directly, and the clock the quiet period is
    /// measured by (the system's when null).</summary>
    internal BookFileWatcher(Func<string?> directory, IEnumerable<string> bookFiles, ILogger<BookFileWatcher>? logger,
        TimeProvider? time = null)
    {
        _time = time ?? TimeProvider.System;
        _directory = directory;
        _bookFiles = new HashSet<string>(bookFiles, StringComparer.OrdinalIgnoreCase);
        _logger = logger;
    }

    /// <summary>The folder being watched, or null when none is.</summary>
    internal string? WatchedDirectory { get { lock (_gate) return _watchedDirectory; } }

    /// <summary>
    /// Starts watching the configured XML folder, or moves to it if the setting has changed. Cheap when nothing
    /// has: each opening book calls it.
    /// </summary>
    public void EnsureWatching()
    {
        lock (_gate)
        {
            if (_disposed) return;
            var dir = _directory();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
            dir = Path.GetFullPath(dir);
            if (_watcher != null && string.Equals(dir, _watchedDirectory, StringComparison.Ordinal)) return;

            _watcher?.Dispose();
            _watcher = null;
            _watchedDirectory = null;
            try
            {
                var w = new FileSystemWatcher(dir)
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                };
                w.Changed += (_, e) => Touched(e.Name);
                w.Created += (_, e) => Touched(e.Name);
                // A save-by-rename (write a temporary file, rename it over the book) arrives as a rename TO the book.
                w.Renamed += (_, e) => Touched(e.Name);
                w.Error += (_, e) => _logger?.LogWarning(e.GetException(), "XML folder watcher error");
                w.EnableRaisingEvents = true;
                _watcher = w;
                _watchedDirectory = dir;
                _logger?.LogInformation("Watching {Directory} for book file changes", dir);
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Could not watch {Directory} for book file changes", dir);
            }
        }
    }

    /// <summary>Records a change to <paramref name="name"/> and (re)starts its quiet period. Internal for tests.</summary>
    internal void Touched(string? name)
    {
        if (string.IsNullOrEmpty(name)) return;
        name = Path.GetFileName(name);
        if (!_bookFiles.Contains(name)) return;

        lock (_gate)
        {
            if (_disposed) return;
            if (_pending.TryGetValue(name, out var old)) old.Dispose();
            ITimer? timer = null;
            timer = _time.CreateTimer(_ => Settled(name, timer!), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            _pending[name] = timer;
            timer.Change(QuietPeriod, Timeout.InfiniteTimeSpan);
        }
    }

    private void Settled(string name, ITimer timer)
    {
        lock (_gate)
        {
            if (_disposed) return;
            if (!_pending.TryGetValue(name, out var current) || !ReferenceEquals(current, timer)) return; // replaced
            _pending.Remove(name);
            timer.Dispose();
        }

        _logger?.LogInformation("Book file changed on disk: {FileName}", name);
        try { BookFileChanged?.Invoke(name); }
        catch (Exception ex) { _logger?.LogError(ex, "Error handling the change to {FileName}", name); }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _watcher?.Dispose();
            _watcher = null;
            foreach (var t in _pending.Values) t.Dispose();
            _pending.Clear();
        }
    }
}
