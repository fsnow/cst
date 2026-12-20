using System;
using System.Collections.Generic;
using System.Linq;

namespace CST
{
    /// <summary>
    /// The level of a text in the Links menu. <see cref="Other"/> is for texts outside the mūla, aṭṭhakathā and ṭīkā
    /// sequence of the canon (the Visuddhimagga and its mahāṭīkā, the Kaccāyana and its Nyāsa, the Vinayavinicchaya
    /// and its ṭīkā): the menu shows such a text by its name alone.
    /// </summary>
    public enum LinkLevel { Mula, Atthakatha, Tika, Anutika, Other }

    /// <summary>
    /// A text that takes part in a link: a book's file, or one work in it named by its div id, written "file#div"
    /// as in <see cref="Books.DisplayAfter"/> (abh02t.tik.xml#abh2a, the Vibhaṅga anuṭīkā).
    /// </summary>
    public sealed record LinkText(string File, string? Div = null)
    {
        public static LinkText Parse(string s)
        {
            int hash = s.IndexOf('#');
            return hash < 0 ? new LinkText(s) : new LinkText(s.Substring(0, hash), s.Substring(hash + 1));
        }

        public override string ToString() => Div is null ? File : $"{File}#{Div}";
    }

    /// <summary>
    /// One "comments on" fact: <see cref="Texts"/> comment on <see cref="On"/>. Several texts are the volumes of one
    /// commentary (s0104t and s0105t, the DN1 Abhinavaṭīkā); several bases are the texts it covers (vin06t on the
    /// Samantapāsādikā's five volumes). <see cref="Name"/> is the commentary's name, shown when its level holds
    /// more than one text; <see cref="Level"/> overrides the level its book's Matn gives (an anuṭīkā).
    /// <see cref="ByNumber"/> false says the texts' ¶ numbers do not correspond to those of the texts they are linked
    /// with (the Kaṅkhāvitaraṇī family, whose only numbered paragraphs in vin09t_2 are its closing verses), so a link
    /// to or from them opens the shared section or the work's start, never ¶N. (#174)
    /// </summary>
    public sealed record Commentary(IReadOnlyList<LinkText> Texts, IReadOnlyList<LinkText> On, string? Name = null,
        LinkLevel? Level = null, bool ByNumber = true);

    /// <summary>One item of the Links menu: a text, the files or works it is in, and the label the menu shows.</summary>
    public sealed record LinkEntry(LinkLevel Level, string? Name, string Label, IReadOnlyList<LinkText> Targets);

    /// <summary>
    /// The Links menu, worked out from the "comments on" facts in <see cref="Books.Commentaries"/> (#174). It replaces
    /// the single Mūla/Aṭṭhakathā/Ṭīkā index each book used to carry, which held in the four nikāyas and failed in
    /// the Vinaya and Abhidhamma. [fsnow, 2026-12-19] "MulaIndex, AtthakathaIndex and TikaIndex are the remnants of
    /// the naive mul/attha/tika model that holds true in, say, MN, but fails badly in Vin. and Abh."
    ///
    /// <para><b>What a reader is offered</b> is every text reached by going up from the text being read (what it
    /// comments on, and what that comments on) and then down (what comments on those), so a ṭīkā is offered its
    /// mūla, its aṭṭhakathā and the other ṭīkās on that aṭṭhakathā. Asked whether a ṭīkā's menu should list the other
    /// ṭīkās on the same aṭṭhakathā (the Vajirabuddhi from the Sāratthadīpanī): [fsnow, 2026-12-19] "Yes, I think so."</para>
    ///
    /// <para><b>Which part of a file</b> follows from the book div ids, which are the same at every level: vin3 is the
    /// same text in vin02m2, vin02a2, vin02t, vin06t and vin07t. [fsnow, 2026-12-19] "all that sync'ing of div IDs was
    /// done for what you are doing right now". So a text reached while reading inside book div vin3 is offered only if
    /// its file has no book divs or has vin3. A text named with its own div (abh02t.tik.xml#abh2a) is exact, and its
    /// div is what the walk carries on from it.</para>
    ///
    /// <para><b>Labels:</b> a level holding one text shows the level alone; a level holding several, counting the
    /// text being read, shows "Level: Name". [fsnow, 2026-12-19] "Ṭīkā: Abhinavaṭīkā", and for one text "just
    /// Ṭīkā".</para>
    ///
    /// <para>A text at <see cref="LinkLevel.Other"/> is labelled by its name alone, whatever else its level holds.</para>
    /// </summary>
    public sealed class BookLinks
    {
        private readonly Func<string, IReadOnlyCollection<string>> _bookDivsOf;
        private readonly Dictionary<string, Book> _books;
        private readonly List<(LinkText From, LinkText To)> _edges = new();   // commentary -> base
        private readonly Dictionary<LinkText, (LinkLevel? Level, string? Name)> _declared = new();
        private readonly Dictionary<LinkText, int> _order = new();
        private readonly HashSet<LinkText> _unnumbered = new();

        /// <param name="bookDivsOf">The ids of a file's book divs (empty when it has none), read from the XML: the
        /// markup changes, so they are not copied into the data.</param>
        public BookLinks(IEnumerable<Book> books, IEnumerable<Commentary> commentaries,
            Func<string, IReadOnlyCollection<string>> bookDivsOf)
        {
            _bookDivsOf = bookDivsOf;
            _books = books.ToDictionary(b => b.FileName, StringComparer.Ordinal);
            foreach (var c in commentaries)
            {
                foreach (var t in c.Texts)
                {
                    Order(t);
                    _declared[t] = (c.Level, c.Name);
                    if (!c.ByNumber) _unnumbered.Add(t);
                    foreach (var on in c.On)
                    {
                        Order(on);
                        _edges.Add((t, on));
                    }
                }
            }
        }

        private void Order(LinkText t) => _order.TryAdd(t, _order.Count);

        /// <summary>
        /// Whether a link from <paramref name="file"/> (inside <paramref name="bookDiv"/>) to <paramref name="entry"/>
        /// may land by ¶ number: false when the text being read or any of the entry's texts is marked
        /// <see cref="Commentary.ByNumber"/> false.
        /// </summary>
        public bool ByNumber(string file, string? bookDiv, LinkEntry entry) =>
            !entry.Targets.Any(_unnumbered.Contains)
            && !_unnumbered.Any(t => t.File == file && (t.Div is null || bookDiv is null || t.Div == bookDiv));

        /// <summary>Every text named in the data, for validation.</summary>
        public IEnumerable<LinkText> Texts => _order.Keys;

        /// <summary>
        /// The Links menu for a reader in <paramref name="file"/>, inside the book div <paramref name="bookDiv"/>
        /// (null when not known or the file has none): Mūla, Aṭṭhakathā, Ṭīkā, Anuṭīkā, each in the data's order.
        /// </summary>
        public IReadOnlyList<LinkEntry> For(string file, string? bookDiv)
        {
            var start = _order.Keys
                .Where(t => t.File == file && (t.Div is null || bookDiv is null || t.Div == bookDiv))
                .ToList();
            if (start.Count == 0) return Array.Empty<LinkEntry>();

            // Up: the texts these comment on, and so on. Each carries the book div it is read inside.
            var seen = new Dictionary<LinkText, string?>();
            foreach (var s in start) seen[s] = s.Div ?? bookDiv;
            var up = new List<LinkText>(start);
            for (int i = 0; i < up.Count; i++)
            {
                var from = up[i];
                foreach (var (f, to) in _edges)
                    if (f == from) Visit(to, seen[from], up, seen);
            }

            // Down from every text reached: what comments on it.
            var all = new List<LinkText>(up);
            for (int i = 0; i < all.Count; i++)
            {
                var on = all[i];
                foreach (var (from, to) in _edges)
                    if (to == on) Visit(from, seen[on], all, seen);
            }

            var own = start.Select(KeyOf).ToHashSet();
            var groups = all
                .Where(t => !start.Contains(t))
                .GroupBy(KeyOf)
                .Where(g => !own.Contains(g.Key))
                .Select(g => (g.Key, Targets: g.OrderBy(t => _order[t]).ToList()))
                .OrderBy(g => g.Key.Level)
                .ThenBy(g => g.Targets.Min(t => _order[t]))
                .ToList();

            var entries = new List<LinkEntry>();
            foreach (var g in groups)
            {
                int texts = groups.Count(o => o.Key.Level == g.Key.Level) + own.Count(o => o.Level == g.Key.Level);
                string label = g.Key.Level == LinkLevel.Other ? g.Key.Name ?? g.Targets[0].ToString()
                    : texts > 1 && g.Key.Name != null ? $"{LevelLabel(g.Key.Level)}: {g.Key.Name}" : LevelLabel(g.Key.Level);
                entries.Add(new LinkEntry(g.Key.Level, g.Key.Name, label, g.Targets));
            }
            return entries;
        }

        private void Visit(LinkText to, string? div, List<LinkText> list, Dictionary<LinkText, string?> seen)
        {
            if (seen.ContainsKey(to) || !Holds(to, div)) return;
            seen[to] = to.Div ?? div;
            list.Add(to);
        }

        // Whether a text belongs to what is being read inside book div `div`.
        private bool Holds(LinkText t, string? div)
        {
            if (t.Div != null || div is null) return true;
            var divs = _bookDivsOf(t.File);
            return divs.Count == 0 || divs.Contains(div);
        }

        private (LinkLevel Level, string? Name) KeyOf(LinkText t)
        {
            _declared.TryGetValue(t, out var d);
            return (d.Level ?? LevelOf(t.File), d.Name);
        }

        private LinkLevel LevelOf(string file) =>
            _books.TryGetValue(file, out var b) ? b.Matn switch
            {
                CommentaryLevel.Mula => LinkLevel.Mula,
                CommentaryLevel.Atthakatha => LinkLevel.Atthakatha,
                _ => LinkLevel.Tika,
            } : LinkLevel.Tika;

        /// <summary>The menu's name for a level.</summary>
        public static string LevelLabel(LinkLevel level) => level switch
        {
            LinkLevel.Mula => "M\u016Bla",
            LinkLevel.Atthakatha => "A\u1E6D\u1E6Dhakath\u0101",
            LinkLevel.Tika => "\u1E6C\u012Bk\u0101",
            LinkLevel.Anutika => "Anu\u1E6D\u012Bk\u0101",
            _ => "",
        };
    }
}
