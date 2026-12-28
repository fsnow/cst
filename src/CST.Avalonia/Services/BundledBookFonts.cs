using System;
using System.Collections.Generic;
using System.IO;
using CST.Conversion;

namespace CST.Avalonia.Services;

/// <summary>
/// Fonts that ship with the app for book text, in <c>book-fonts/</c> with their licences. (#1266)
///
/// <para>
/// They are not installed on the computer: the book page names the file in an <c>@font-face</c> rule. The app's own
/// controls (tree, tabs, search results) don't use them.
/// </para>
/// </summary>
public static class BundledBookFonts
{
    /// <summary>The folder's name in the source tree and in both packages.</summary>
    public const string DirectoryName = "book-fonts";

    // Family, file and weight range. NotoSerifTibetan.woff2 is Noto Serif Tibetan 2.103 (SIL Open Font License),
    // reduced to the Tibetan block, ASCII and common punctuation, and to weights 400 to 700, by
    // docs/development/subset-book-font.py.
    //
    // Ascent and descent replace the font's own (146.6% and 134.9%), which put the lines twice as far apart as
    // Kailasa does. At 210% in all, an estimated one stack in 100,000 or fewer reaches into the line below, over the
    // text of the 220 books (2026-12-28); at 200% it is more than ten times as many.
    private static readonly Dictionary<Script, (string Family, string File, string Weights, string Ascent, string Descent)> Fonts = new()
    {
        [Script.Tibetan] = ("Noto Serif Tibetan", "NotoSerifTibetan.woff2", "400 700", "115%", "95%"),
    };

    /// <summary>
    /// The <c>@font-face</c> rule for <paramref name="script"/>'s font, or empty when the app ships none for it or
    /// the file is missing.
    /// </summary>
    public static string FontFaceRule(Script script) =>
        FontFaceRule(script, BundledResourceLocator.Resolve(DirectoryName));

    internal static string FontFaceRule(Script script, string? directory)
    {
        if (directory == null || !Fonts.TryGetValue(script, out var font)) return "";

        var path = Path.Combine(directory, font.File);
        if (!File.Exists(path)) return "";

        // The address goes inside a CSS string in a <style> element. AbsoluteUri escapes quotes, spaces and angle
        // brackets; it leaves an ampersand, which the stylesheet's output could rewrite.
        var url = new Uri(Path.GetFullPath(path)).AbsoluteUri.Replace("&", "%26");
        return $"@font-face {{ font-family: \"{font.Family}\"; src: url(\"{url}\") format(\"woff2\"); " +
               $"font-weight: {font.Weights}; ascent-override: {font.Ascent}; descent-override: {font.Descent}; " +
               "line-gap-override: 0%; }";
    }
}
