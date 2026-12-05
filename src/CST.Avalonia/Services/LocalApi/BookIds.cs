using System;
using System.Linq;

namespace CST.Avalonia.Services.LocalApi
{
    /// <summary>
    /// The book a caller's id names: the full file name ("s0101m.mul.xml") or the part left of its first dot
    /// ("s0101m"), in any case. [fsnow, 2026-12-05] "let's also modify navigate to take the left-of-dot ID"
    /// (#1188). The stems are unique across the corpus; <c>BookIdsTests</c> holds that, since a duplicate
    /// would make a short id name two books.
    /// </summary>
    internal static class BookIds
    {
        public static global::CST.Book? Find(string? id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;
            var trimmed = id.Trim();
            return global::CST.Books.Inst.FirstOrDefault(b =>
                       string.Equals(b.FileName, trimmed, StringComparison.OrdinalIgnoreCase))
                   ?? global::CST.Books.Inst.FirstOrDefault(b =>
                       string.Equals(Stem(b.FileName), trimmed, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>The file name left of its first dot: "s0101m" for "s0101m.mul.xml".</summary>
        public static string Stem(string fileName)
        {
            int dot = fileName.IndexOf('.');
            return dot < 0 ? fileName : fileName[..dot];
        }
    }
}
