using System;
using System.Collections.Generic;
using System.Linq;
using CST.Search;

namespace CST.Navigation
{
    /// <summary>
    /// Where a link opens: which of a text's files or works, and at which anchor, for a reader at paragraph
    /// <c>number</c> inside the sections <c>readerSections</c> (innermost first). (#174, #447)
    ///
    /// <para><b>The principle.</b> [fsnow, 2026-12-19] "These commentaries are mostly in mula text order. There are
    /// exceptions but that is true on the whole. So the guiding principle is that we want to put the reader in the
    /// location that is close as possible, on the assumption that they will be reading the texts in parallel."</para>
    ///
    /// <para><b>The reader's own section.</b> A section id names the same section at every level (dn1_2 is the
    /// Sāmaññaphala in the mūla, the aṭṭhakathā and the ṭīkā), so the link opens in the innermost of the reader's
    /// sections that the target has: ¶<c>number</c> there; else the nearest ¶ before it there; else the section's
    /// start. It does not look for the number in a wider section, which would open another sutta's or chapter's
    /// commentary. [fsnow, 2026-12-19] chose "Nearest ¶ before" for a paragraph the commentary lacks, and "Stay in
    /// the section" over looking for it in a wider one first.</para>
    ///
    /// <para><b>A section the target skips.</b> Where the target has no section for the one being read (a commentary
    /// that skips kn10_44-48, or markup that stops higher up), the link opens the target's last section before it:
    /// ¶<c>number</c> there, else its last ¶ before it. [fsnow, 2026-12-19] "End of previous section".</para>
    ///
    /// <para><b>Which target.</b> Among a text's files (the Paṭṭhāna in five mūla files), the one holding the
    /// reader's narrowest section wins; among those, one holding ¶<c>number</c> there, then the nearest before it.</para>
    ///
    /// <para><b>A target with none of the reader's sections</b> (a ṭīkā without divs, as the DN1 Abhinavaṭīkā, or a
    /// work named by its own div) is searched as a whole: ¶<c>number</c>, else the nearest ¶ before it, choosing
    /// among files the one that holds it (¶1-149 in s0104t, ¶150-559 in s0105t). Else it opens at the work's start
    /// or the top of the first file.</para>
    /// </summary>
    public static class LinkLanding
    {
        public static (LinkText Target, string? Anchor) Choose(
            IReadOnlyList<(LinkText Text, BookMarkers Markers)> targets, int? number, IReadOnlyList<string> readerSections)
        {
            if (targets.Count == 0) throw new ArgumentException("No targets.", nameof(targets));

            // Each target's innermost section shared with the reader, ranked by its depth in the reader's chain.
            var homes = targets
                .Select(t => (t.Text, t.Markers, Home: HomeOf(t.Text, t.Markers, readerSections)))
                .ToList();
            var withHome = homes.Where(h => h.Home is not null).ToList();
            if (withHome.Count > 0)
            {
                int rank = withHome.Min(h => h.Home!.Value.Rank);
                var best = withHome.Where(h => h.Home!.Value.Rank == rank).ToList();
                string home = best[0].Home!.Value.Section;
                // In the reader's own section, or in a home with no sections inside it (the target's markup stops
                // there, and the home is the narrowest place it has): ¶N there, else the nearest ¶ before.
                if (rank == 0 || best.All(h => h.Markers.ChildDivs(home).Count == 0))
                    return Within(best.Select(h => (h.Text, h.Markers)).ToList(), number, home, endOfSection: false);

                // The target has no section for the one being read (it skips it, or its markup stops higher up): the
                // last section it has before the reader's, inside the home. [fsnow, 2026-12-19] chose "End of previous
                // section": "The commentary's last commented section before yours, at ¶N there if it has one, else
                // its last ¶ before N."
                string readerChild = Swap(readerSections[rank - 1], readerSections[rank], home);
                foreach (var h in best)
                    if (PreviousSibling(h.Markers, home, readerChild) is { } previous)
                        return Within(new List<(LinkText, BookMarkers)> { (h.Text, h.Markers) }, number, previous, endOfSection: true);
                // The reader is before every section the target has there: the home's start.
                return (best[0].Text, home);
            }

            // No shared section: each target as a whole (its work, when it is named by one).
            var whole = targets.Select(t => (t.Text, t.Markers)).ToList();
            return Within(whole, number, null, endOfSection: false);
        }

        /// <summary>
        /// Where a link opens: by order for a single target listed in <paramref name="byOrder"/> (file -> which ¶1 starts
        /// the counted run, <see cref="Books.LinkByOrder"/>), else by section and number (<see cref="Choose"/>). (#174)
        /// </summary>
        public static (LinkText Target, string? Anchor) Land(
            IReadOnlyList<(LinkText Text, BookMarkers Markers)> targets, int? number, IReadOnlyList<string> readerSections,
            IReadOnlyDictionary<string, int> byOrder)
        {
            if (targets.Count == 1 && byOrder.TryGetValue(targets[0].Text.File, out int run))
                return ByOrder(targets[0].Text, targets[0].Markers, number, run);
            return Choose(targets, number, readerSections);
        }

        /// <summary>
        /// Where a link opens in a text that goes by order (<see cref="Books.LinkByOrder"/>): the page on which the Nth
        /// numbered paragraph of the run starting at its <paramref name="run"/>th ¶1 starts, as the anchor "M" + that
        /// page's <c>@n</c>, never para{N}, which there names more than one place. Past the run's end, its last
        /// paragraph; with no number, the run's start (the Nyāsa's introduction is on the Kaccāyana's opening verses,
        /// which begin the grammar). Where the text has no such run, or no Myanmar page there, its start (a null
        /// anchor). (#174)
        /// </summary>
        public static (LinkText Target, string? Anchor) ByOrder(LinkText target, BookMarkers markers, int? number, int run)
        {
            var ones = markers.AllParagraphs(1);
            if (run < 1 || ones.Count < run) return (target, null);
            int start = ones[run - 1].Position;
            int count = markers.ParagraphCountFrom(start);
            int n = number is int k && k >= 1 ? Math.Min(k, count) : 1;
            int pos = markers.NthParagraphFrom(start, n);
            foreach (var page in markers.RefsAt(pos).Pages)
                if (page.Edition == PageEdition.Myanmar
                    && markers.TryGetPageAnchor(PageEdition.Myanmar, page.Volume, page.Number, out var raw))
                    return (target, "M" + raw);
            return (target, null);
        }

        // ¶n inside `section` (null: each target's work or whole file), else the nearest before it, else the section.
        // In a previous section (endOfSection), the last of several matches: the end of its discussion.
        private static (LinkText, string?) Within(List<(LinkText Text, BookMarkers Markers)> targets, int? number, string? section,
            bool endOfSection)
        {
            if (number is int n)
            {
                foreach (var (text, markers) in targets)
                {
                    var matches = markers.AllParagraphs(n, section ?? text.Div);
                    if (matches.Count == 0) continue;
                    // The first section's paragraph, its exact number before a range covering it.
                    var perSection = matches.GroupBy(m => m.SectionId ?? "")
                        .Select(g => g.FirstOrDefault(m => m.Exact) ?? g.First())
                        .OrderBy(m => m.Position).ToList();
                    return (text, (endOfSection ? perSection[^1] : perSection[0]).Anchor);
                }

                (int Last, LinkText Text, string Anchor)? before = null;
                foreach (var (text, markers) in targets)
                {
                    if (markers.ParagraphBefore(n, section ?? text.Div, endOfSection) is not { } p) continue;
                    int last = LastNumber(p);
                    if (before is null || last > before.Value.Last) before = (last, text, p.Anchor);
                }
                if (before is { } near) return (near.Text, near.Anchor);
            }
            return (targets[0].Text, section ?? targets[0].Text.Div);
        }

        // The innermost of the reader's sections that the target has (inside its work, when it is named by one). For a
        // work named by its div, the reader's section is also tried under that work's id: abh02t's anuṭīkā (abh2a)
        // numbers its sections as the mūlaṭīkā (abh2) does, abh2a_1_1 beside abh2_1_1.
        private static (int Rank, string Section)? HomeOf(LinkText text, BookMarkers markers, IReadOnlyList<string> readerSections)
        {
            string? book = readerSections.Count > 0 ? readerSections[^1] : null;
            for (int i = 0; i < readerSections.Count; i++)
            {
                foreach (var s in Candidates(readerSections[i]))
                {
                    var chain = markers.EnclosingDivs(s);
                    if (chain.Count > 0 && (text.Div is null || chain.Contains(text.Div)))
                        return (i, s);
                }
            }
            return null;

            IEnumerable<string> Candidates(string s)
            {
                yield return s;
                if (text.Div is { } work && book is not null && work != book)
                {
                    if (s == book) yield return work;
                    else if (s.StartsWith(book + "_", StringComparison.Ordinal)) yield return work + s.Substring(book.Length);
                }
            }
        }

        // The reader's section one level below `readerHome`, written as the target names it: the same id, or with the
        // work's prefix where the home was found under a sibling work's id (abh2 -> abh2a).
        private static string Swap(string readerChild, string readerHome, string home) =>
            readerHome == home || !readerChild.StartsWith(readerHome + "_", StringComparison.Ordinal)
                ? readerChild
                : home + readerChild.Substring(readerHome.Length);

        // The last section directly inside `home` that comes before `readerChild` in the text's order (kn10_43 for
        // kn10_44), by the ordinal the ids carry, else by document order; null when there is none.
        private static string? PreviousSibling(BookMarkers markers, string home, string readerChild)
        {
            int? Ordinal(string id) =>
                id.StartsWith(home + "_", StringComparison.Ordinal)
                && int.TryParse(id.Substring(home.Length + 1).Split('_')[0], out int k) ? k : null;

            var reader = Ordinal(readerChild);
            if (reader is null) return null;
            string? previous = null;
            foreach (var child in markers.ChildDivs(home))
                if (Ordinal(child) is int k && k < reader) previous = child;
            return previous;
        }

        // The last number of a paragraph ("196-7" is 197).
        private static int LastNumber(ParagraphMatch p) =>
            BookMarkers.TryParseParagraphSpan(p.RawNumber, out _, out int last) ? last : 0;
    }
}
