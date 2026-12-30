using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CST.Avalonia.ViewModels
{
    /// <summary>One item on the left of a book's status bar, with its label in full and abbreviated.</summary>
    /// <param name="DropsLast">Outlasts the items before it: the app's own verse number (#1193), the only reference
    /// a book without page or paragraph numbers has.</param>
    public sealed record StatusField(string Full, string Abbreviated, bool DropsLast = false);

    /// <summary>What a book's status bar shows at one width.</summary>
    /// <param name="CutRight">The right side is too long for what is left of the bar and is cut with an ellipsis.</param>
    /// <param name="Shortened">Something is abbreviated, cut or hidden, so the tooltip gives the full text.</param>
    public sealed record StatusBarText(string Left, string Right, bool CutRight, bool Shortened);

    /// <summary>
    /// What a book's status bar shows when it doesn't all fit (#1181): the first of these that does.
    /// <list type="number">
    /// <item>everything, with the book's short path;</item>
    /// <item>the title in place of the path;</item>
    /// <item>abbreviated labels;</item>
    /// <item>the title cut with an ellipsis;</item>
    /// <item>no title;</item>
    /// <item>fewer references, dropped from the right end; the first always stays.</item>
    /// </list>
    /// </summary>
    public static class StatusBarFit
    {
        private const string Separator = "   ";
        private const string Ellipsis = "\u2026";

        // A cut title shorter than this says too little to be worth its space.
        private const int FewestCutTitleCharacters = 4;

        /// <param name="leftWidth">The width a text takes on the left, margins included.</param>
        /// <param name="rightWidth">The same for the right, which has the book's own font.</param>
        public static StatusBarText Choose(
            IReadOnlyList<StatusField> fields, string path, string title, double available,
            Func<string, double> leftWidth, Func<string, double> rightWidth)
        {
            var full = FullText(fields);
            var fullWidth = leftWidth(full);
            if (fullWidth + rightWidth(path) <= available) return new(full, path, false, false);

            var titleWidth = rightWidth(title);
            if (fullWidth + titleWidth <= available) return new(full, title, false, true);

            var shown = fields.ToList();
            var left = string.Join(Separator, shown.Select(f => f.Abbreviated));
            var width = leftWidth(left);
            if (width + titleWidth <= available) return new(left, title, false, true);

            // Counted after the nikaya that a shared title keeps before it.
            var name = title.LastIndexOf('/') + 1;
            var characters = StringInfo.ParseCombiningCharacters(title.Substring(name));
            if (characters.Length > FewestCutTitleCharacters)
            {
                var shortest = title.Substring(0, name + characters[FewestCutTitleCharacters]) + Ellipsis;
                if (width + rightWidth(shortest) <= available) return new(left, title, true, true);
            }

            while (width > available && shown.Count > 1)
            {
                var drop = shown.FindLastIndex(f => !f.DropsLast);
                shown.RemoveAt(drop >= 0 ? drop : shown.Count - 1);
                left = string.Join(Separator, shown.Select(f => f.Abbreviated));
                width = leftWidth(left);
            }
            return new(left, "", false, true);
        }

        public static string FullText(IReadOnlyList<StatusField> fields) =>
            string.Join(Separator, fields.Select(f => f.Full));

        /// <summary>The book in full: its path, and its title too where the path doesn't end with it. That is a file of
        /// several works, whose title is the work being read. (#1065)</summary>
        public static string FullBook(string path, string title) =>
            path.EndsWith(title, StringComparison.Ordinal) ? path : path + "\n" + title;
    }
}
