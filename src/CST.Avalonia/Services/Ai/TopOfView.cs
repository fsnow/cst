using System.Collections.Generic;
using System.Globalization;
using CST.Navigation;

namespace CST.Avalonia.Services.Ai;

/// <summary>
/// The anchors at the top of a book's view, measured in the page at one offset: the last paragraph mark and, per
/// edition, the last page anchor at or above it. What the Assistant places the reader by (#1194).
///
/// <para>[fsnow, 2026-12-21] chose "Nearest anchor": "Use the anchor nearest the top of the view, whether a page break
/// or a paragraph". Of the two, the later in the document is the nearer.</para>
///
/// <para><b>Why not the status readouts.</b> They are not comparable with each other: the page readout measures 20px
/// below the top and, at a section start, looks DOWN to the section's first page break (#542); the paragraph readout
/// measures 100px below. Compared, they put a reader at the head of a section below the paragraphs on screen.</para>
///
/// <para><b>Why not the #434 token</b>, which the option named: its anchor list keeps one position per anchor name,
/// so a paragraph number repeated within one section is seen only at its first copy, and it mixes every edition's
/// page anchors with chapter anchors.</para>
/// </summary>
/// <param name="Paragraph">The last paragraph mark's name without "para": "5", "5_kn1_2" (the deepest of a
/// paragraph's marks, which names its section), "548-9". Null above every paragraph mark.</param>
/// <param name="ParagraphPosition">Its position in the page.</param>
/// <param name="Pages">Per edition, the last page anchor, with the book div its <c>data-div</c> names, and its
/// position.</param>
/// <param name="SectionHead">A section starts between the last anchors and the top of the view: a heading at the top
/// pushes its section's first paragraph down. The page then reports that section's FIRST paragraph mark and page
/// anchors on screen instead, and the earlier of them is the nearer, as the status bar's page readout looks down at a
/// section start (#542). Without it the reader at a sutta's heading was placed at the end of the sutta before.</param>
public sealed record TopOfView(
    string? Paragraph, int ParagraphPosition,
    IReadOnlyDictionary<PageEdition, (NavigationReference.Page Page, int Position)> Pages,
    bool SectionHead = false)
{
    /// <summary>The status field: <c>"name,pos;V,n,div,pos;M,...;P,...;T,...;O,...;head"</c>, any part empty, head
    /// "1" or empty. Null when it is empty (the anchor cache is not built) or not that shape.</summary>
    public static TopOfView? Parse(string? field)
    {
        if (string.IsNullOrEmpty(field)) return null;
        var parts = field.Split(';');
        if (parts.Length != 7 || (parts[6].Length > 0 && parts[6] != "1")) return null;

        string? paragraph = null;
        int paragraphPosition = -1;
        if (parts[0].Length > 0)
        {
            var p = parts[0].Split(',');
            if (p.Length != 2 || !p[0].StartsWith("para") || !TryPosition(p[1], out paragraphPosition)) return null;
            paragraph = p[0].Substring(4);
        }

        var pages = new Dictionary<PageEdition, (NavigationReference.Page, int)>();
        for (int i = 1; i < 6; i++)
        {
            if (parts[i].Length == 0) continue;
            var g = parts[i].Split(',');
            if (g.Length != 4) return null;
            PageEdition? edition = g[0] switch
            {
                "V" => PageEdition.Vri, "M" => PageEdition.Myanmar, "P" => PageEdition.Pts,
                "T" => PageEdition.Thai, "O" => PageEdition.Other, _ => null,
            };
            if (edition is null || !TryPosition(g[3], out var position)) return null;
            if (!ReaderStateService.TryParsePage(g[1], out var volume, out var number)) continue;
            pages[edition.Value] = (new NavigationReference.Page(
                edition.Value, number, volume, g[2].Length == 0 ? null : g[2]), position);
        }
        return new TopOfView(paragraph, paragraphPosition, pages, parts[6] == "1");
    }

    /// <summary>
    /// The nearer anchor: the paragraph where its mark is at or below the page anchor of <paramref name="edition"/>
    /// (or there is none), else the page; at a <see cref="SectionHead"/>, the paragraph where its mark is at or ABOVE
    /// the page anchor. At a tie the paragraph, whose window opens at the same place. A printed range ("548-9") is
    /// placed by its first number, as the paragraph readout (<c>ParseParagraph</c>) and the selection script do. Null
    /// where neither places the reader, and the caller falls back to the readouts.
    /// </summary>
    public NavigationReference? Nearest(PageEdition? edition)
    {
        (NavigationReference.Page Page, int Position)? page =
            edition is PageEdition e && Pages.TryGetValue(e, out var p) ? p : null;

        bool paragraphIsNearer = page is null
            || (SectionHead ? ParagraphPosition <= page.Value.Position : ParagraphPosition >= page.Value.Position);
        if (Paragraph is not null && paragraphIsNearer)
        {
            int underscore = Paragraph.IndexOf('_');
            var number = underscore < 0 ? Paragraph : Paragraph[..underscore];
            int dash = number.IndexOf('-');
            if (dash >= 0) number = number[..dash];
            if (int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var n) && n > 0)
                return new NavigationReference.Paragraph(n, underscore < 0 ? null : Paragraph[(underscore + 1)..]);
        }
        return page?.Page;
    }

    private static bool TryPosition(string s, out int position) =>
        int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out position);
}
