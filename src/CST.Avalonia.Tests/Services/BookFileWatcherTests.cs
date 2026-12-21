using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CST.Avalonia.Services;
using Xunit;

namespace CST.Avalonia.Tests.Services;

/// <summary>
/// The XML folder watcher that reloads an open book when its file changes (#1239).
/// </summary>
public sealed class BookFileWatcherTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "cst-watcher-" + Guid.NewGuid().ToString("N"));
    private readonly ConcurrentQueue<string> _changed = new();
    // The quiet-period tests run on this clock: Advance fires the watcher's timers before it returns, so they
    // assert on what has been reported without waiting. The tests that write files keep the system clock.
    private readonly ManualTimeProvider _clock = new();

    public BookFileWatcherTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { }
    }

    private BookFileWatcher Watcher(Func<string?>? directory = null, int quietMs = 100, bool systemClock = false)
    {
        var w = new BookFileWatcher(directory ?? (() => _dir), new[] { "e0815n.nrf.xml", "s0101m.mul.xml" }, null,
            systemClock ? null : _clock)
        {
            QuietPeriod = TimeSpan.FromMilliseconds(quietMs),
        };
        w.BookFileChanged += _changed.Enqueue;
        return w;
    }

    /// <summary>Waits until <paramref name="count"/> changes have arrived, or the timeout passes.</summary>
    private async Task<string[]> Changes(int count, int timeoutMs = 5000)
    {
        var until = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (_changed.Count < count && DateTime.UtcNow < until) await Task.Delay(25);
        return _changed.ToArray();
    }

    [Fact]
    public void Several_writes_inside_the_quiet_period_are_one_change()
    {
        using var w = Watcher(quietMs: 200);
        for (int i = 0; i < 5; i++) { w.Touched("e0815n.nrf.xml"); _clock.Advance(30); }   // writes at 0-120 ms

        // 250 ms: past a quiet period counted from the first write, inside one counted from the last.
        _clock.Advance(100);
        Assert.Empty(_changed);

        _clock.Advance(70);   // 320 ms: 200 ms after the last write
        Assert.Equal(new[] { "e0815n.nrf.xml" }, _changed.ToArray());
        _clock.Advance(1000);
        Assert.Single(_changed);
    }

    [Fact]
    public void A_pause_longer_than_the_quiet_period_is_two_changes()
    {
        using var w = Watcher(quietMs: 200);
        w.Touched("e0815n.nrf.xml");
        _clock.Advance(250);
        w.Touched("e0815n.nrf.xml");
        _clock.Advance(250);
        Assert.Equal(new[] { "e0815n.nrf.xml", "e0815n.nrf.xml" }, _changed.ToArray());
    }

    [Fact]
    public void A_replaced_timer_that_fires_late_reports_nothing()
    {
        // A real timer's callback can already be queued when a new write replaces the timer. Two reports from writes
        // inside the quiet period would need that late callback to report; the watcher's "replaced" check stops it.
        using var w = Watcher(quietMs: 200);
        w.Touched("e0815n.nrf.xml");   // timer 0
        _clock.Advance(100);
        w.Touched("e0815n.nrf.xml");   // timer 1 replaces it
        _clock.FireLate(0);
        Assert.Empty(_changed);

        _clock.Advance(200);
        Assert.Equal(new[] { "e0815n.nrf.xml" }, _changed.ToArray());
    }

    [Fact]
    public void A_timer_that_fires_late_after_dispose_reports_nothing()
    {
        var w = Watcher();
        w.Touched("e0815n.nrf.xml");
        w.Dispose();
        _clock.FireLate(0);
        Assert.Empty(_changed);
    }

    [Fact]
    public void A_file_that_is_not_a_book_is_ignored()
    {
        using var w = Watcher();
        w.Touched("notes.xml");
        w.Touched(".e0815n.nrf.xml.swp");
        w.Touched(null);
        _clock.Advance(1000);
        Assert.Empty(_changed);
    }

    [Fact]
    public void Two_books_are_reported_separately()
    {
        using var w = Watcher();
        w.Touched("e0815n.nrf.xml");
        w.Touched("s0101m.mul.xml");
        _clock.Advance(100);
        Assert.Equal(new[] { "e0815n.nrf.xml", "s0101m.mul.xml" }, _changed.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void Nothing_is_reported_after_dispose()
    {
        var w = Watcher();
        w.Touched("e0815n.nrf.xml");
        w.Dispose();
        _clock.Advance(1000);
        Assert.Empty(_changed);
    }

    [Fact]
    public async Task Writing_a_book_file_on_disk_is_reported()
    {
        var path = Path.Combine(_dir, "e0815n.nrf.xml");
        File.WriteAllText(path, "<a/>");
        using var w = Watcher(systemClock: true);
        w.EnsureWatching();
        await Task.Delay(200); // let the watcher start before the edit

        File.WriteAllText(path, "<a>edited</a>");
        Assert.Contains("e0815n.nrf.xml", await Changes(1));
    }

    [Fact]
    public async Task A_save_by_rename_over_the_book_is_reported()
    {
        var path = Path.Combine(_dir, "e0815n.nrf.xml");
        File.WriteAllText(path, "<a/>");
        using var w = Watcher(systemClock: true);
        w.EnsureWatching();
        await Task.Delay(200);

        var temp = Path.Combine(_dir, "e0815n.nrf.xml.tmp");
        File.WriteAllText(temp, "<a>edited</a>");
        File.Move(temp, path, overwrite: true);
        Assert.Contains("e0815n.nrf.xml", await Changes(1));
    }

    [Fact]
    public void It_follows_a_changed_folder_setting()
    {
        var other = Path.Combine(_dir, "other");
        Directory.CreateDirectory(other);
        string? setting = _dir;
        using var w = Watcher(() => setting);

        w.EnsureWatching();
        Assert.Equal(Path.GetFullPath(_dir), w.WatchedDirectory);

        setting = other;
        w.EnsureWatching();
        Assert.Equal(Path.GetFullPath(other), w.WatchedDirectory);
    }

    [Fact]
    public void A_missing_or_unset_folder_is_not_watched()
    {
        using var unset = Watcher(() => "");
        unset.EnsureWatching();
        Assert.Null(unset.WatchedDirectory);

        using var missing = Watcher(() => Path.Combine(_dir, "nope"));
        missing.EnsureWatching();
        Assert.Null(missing.WatchedDirectory);
    }
}
