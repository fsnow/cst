using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using CST.Search;

namespace CST.Avalonia.Services
{
    /// <summary>
    /// The Links menu's view of the corpus (#174): the books' "comments on" data, and each linked file's markers, read
    /// from the XML on first use and again when the file changes (a corrected file, #1239).
    /// </summary>
    internal static class LinkedTexts
    {
        private static readonly ConcurrentDictionary<string, (DateTime Stamp, long Length, BookMarkers Markers)> Cache = new();

        /// <summary>The links, with each file's book divs read from <paramref name="booksDir"/>.</summary>
        public static BookLinks Links(string? booksDir) =>
            new(Books.Inst, Books.Commentaries,
                file => (IReadOnlyCollection<string>?)MarkersOf(booksDir, file)?.DistinctBookCodes() ?? Array.Empty<string>());

        /// <summary>A file's markers, or null when the file is not there.</summary>
        public static BookMarkers? MarkersOf(string? booksDir, string file)
        {
            if (string.IsNullOrEmpty(booksDir)) return null;
            var path = Path.Combine(booksDir, file);
            var info = new FileInfo(path);
            if (!info.Exists) return null;
            if (Cache.TryGetValue(path, out var c) && c.Stamp == info.LastWriteTimeUtc && c.Length == info.Length)
                return c.Markers;
            var markers = BookMarkers.Build(File.ReadAllText(path, System.Text.Encoding.Unicode));
            Cache[path] = (info.LastWriteTimeUtc, info.Length, markers);
            return markers;
        }
    }
}
