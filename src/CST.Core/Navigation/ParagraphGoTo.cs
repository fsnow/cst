using System;
using System.Collections.Generic;
using System.Linq;
using CST.Search;

namespace CST.Navigation
{
    /// <summary>
    /// Where Go To takes the reader for a paragraph number. A printed paragraph number repeats within a book
    /// wherever the print restarts its numbering per section (#447), so the number alone may mean several
    /// paragraphs.
    ///
    /// <para>The rule: look in the section being read first; where the number is not there, look in the section
    /// around that, and so on out to the whole book, stopping at the first level that holds the number. One
    /// paragraph there is the target; several are offered as candidates.
    /// [fsnow, 2026-11-21: "Go To with a repeated paragraph number. I accept your suggestion."] — the suggestion
    /// being to look in the section being read first and offer the candidates only if the number is not there.
    /// [fsnow, 2026-12-19] chose "Widen outward" for what "the section being read" means inside nested sections,
    /// and chose to offer the candidates inside the Go To dialog.</para>
    ///
    /// <para>Enter takes the first candidate, which the dialog preselects. [fsnow, 2026-12-19] on "Should Enter
    /// wait for you to pick a row instead?": "No, go the first (default) choice".</para>
    ///
    /// <para>Two paragraphs with one number in one section are not told apart by any anchor; the target is the
    /// first of them. [fsnow, 2026-11-22: "First instance is fine in those cases."]</para>
    /// </summary>
    public static class ParagraphGoTo
    {
        public static ParagraphGoToResult Resolve(BookMarkers markers, int number, string? currentSection)
        {
            if (markers is null) throw new ArgumentNullException(nameof(markers));

            // Innermost first, then each enclosing div, then the whole book (null).
            var levels = new List<string?>();
            if (!string.IsNullOrEmpty(currentSection))
                levels.AddRange(markers.EnclosingDivs(currentSection).Reverse());
            levels.Add(null);

            foreach (var level in levels)
            {
                var matches = markers.AllParagraphs(number, level);
                if (matches.Count == 0) continue;

                // One per section: a number repeated within one section, or covered by two overlapping ranges there
                // ("45-6", "46-7"), is one place to the reader, not a choice. Within a section the exact number wins
                // over a range covering it (#446), then the first in document order. A section holding the number
                // only inside a range is still a section that holds it. [fsnow, 2026-12-19: "yes"]
                var distinct = matches
                    .GroupBy(m => m.SectionId ?? "")
                    .Select(g => g.FirstOrDefault(m => m.Exact) ?? g.First())
                    .OrderBy(m => m.Position)
                    .ToList();
                if (distinct.Count == 1)
                    return new ParagraphGoToResult(distinct[0].Anchor, Array.Empty<ParagraphCandidate>(), Found: true);

                int shared = SharedDivs(distinct);
                var candidates = distinct
                    .Select(m => new ParagraphCandidate(m.Anchor, Headings(markers, m, shared)))
                    .ToList();
                return new ParagraphGoToResult(null, candidates, Found: true);
            }
            return new ParagraphGoToResult(null, Array.Empty<ParagraphCandidate>(), Found: false);
        }

        // How many enclosing divs, from the outermost, every candidate shares.
        private static int SharedDivs(IReadOnlyList<ParagraphMatch> matches)
        {
            int n = matches.Min(m => m.DivIds.Count);
            for (int i = 0; i < n; i++)
                if (matches.Any(m => m.DivIds[i] != matches[0].DivIds[i])) return i;
            return n;
        }

        // The headings of the divs that tell this candidate apart: those below the ones all candidates share,
        // outermost first, skipping divs without one. Where none of them has a heading, the nearest one above.
        private static IReadOnlyList<string> Headings(BookMarkers markers, ParagraphMatch match, int shared)
        {
            var ids = match.DivIds;
            var below = ids.Skip(shared).Select(markers.HeadingOf).OfType<string>().ToList();
            if (below.Count > 0) return below;
            var above = ids.Take(shared).Reverse().Select(markers.HeadingOf).OfType<string>().FirstOrDefault();
            return above is null ? Array.Empty<string>() : new[] { above };
        }
    }

    /// <summary>
    /// Go To's answer for a paragraph number: an <see cref="Anchor"/> to go to, or <see cref="Candidates"/> to
    /// choose from, or neither when <see cref="Found"/> is false (no such paragraph in the book).
    /// </summary>
    public sealed record ParagraphGoToResult(string? Anchor, IReadOnlyList<ParagraphCandidate> Candidates, bool Found);

    /// <summary>
    /// One paragraph Go To offers: its anchor, and the headings (Devanagari, as written) of the sections that tell
    /// it apart from the other candidates, outermost first. Empty where no section around it has a heading.
    /// </summary>
    public sealed record ParagraphCandidate(string Anchor, IReadOnlyList<string> Headings);
}
