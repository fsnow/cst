using System;
using System.IO;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Xsl;
using Xunit;

namespace CST.Avalonia.Tests.Services;

/// <summary>
/// A block's style follows its rend, whatever the element. [fsnow, 2026-12-14] "Whether it is p or head shouldn't
/// matter for the styling. Only the rend." and "If that is not the case it is a bug. That was always my intention"
///
/// <para>[observed, 2026-12-14] It was not the case: the templates for subhead, bodytext, indent, unindented and the
/// gatha rends matched p only, so the corpus's 955 <c>head rend="subhead"</c> and 11 <c>trailer rend="bodytext"</c>
/// fell to XSLT's built-in rule and rendered as unstyled bare text.</para>
/// </summary>
public class BookStylesheetRendTests
{
    private static string Render(string body)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
            dir = dir.Parent;
        var xsl = new XslCompiledTransform();
        xsl.Load(Path.Combine(dir!.FullName, "src", "CST.Avalonia", "xsl", "tipitaka.xsl"));
        var doc = new XmlDocument();
        doc.LoadXml("<TEI.2><text><body><div id=\"x1\" n=\"x1\" type=\"book\">" + body + "</div></body></text></TEI.2>");
        var args = new XsltArgumentList();
        args.AddParam("bookFontFamily", "", "serif");
        using var writer = new StringWriter();
        xsl.Transform(doc, args, writer);
        return Regex.Replace(writer.ToString(), @"\s+", " ");
    }

    // The rendered block holding TEXT: its HTML tag and class, from the opening tag before the text.
    private static string BlockOf(string html)
    {
        var m = Regex.Match(html, "<(p|div)( class=\"[^\"]*\")?[^>]*>(?:<a [^>]*></a>\\s*)*TEXT");
        Assert.True(m.Success, "TEXT is not in a block of its own: " + html[Math.Max(0, html.IndexOf("TEXT") - 120)..]);
        return m.Groups[1].Value + m.Groups[2].Value;
    }

    [Theory]
    [InlineData("bodytext")]
    [InlineData("unindented")]
    [InlineData("indent")]
    [InlineData("centre")]
    [InlineData("subsubhead")]
    [InlineData("book")]
    [InlineData("chapter")]
    [InlineData("subhead")]
    [InlineData("nikaya")]
    [InlineData("title")]
    [InlineData("gatha1")]
    [InlineData("gatha2")]
    [InlineData("gatha3")]
    [InlineData("gathalast")]
    [InlineData("gathacentrelast")]
    public void P_head_and_trailer_with_the_same_rend_render_alike(string rend)
    {
        var p = BlockOf(Render($"<p rend=\"{rend}\">TEXT</p>"));
        Assert.Equal(p, BlockOf(Render($"<head rend=\"{rend}\">TEXT</head>")));
        Assert.Equal(p, BlockOf(Render($"<trailer rend=\"{rend}\">TEXT</trailer>")));
    }

    // Centering put the line far to the right of its verse on a wide screen.
    [Fact]
    public void A_centered_last_gatha_line_has_a_double_indent()
    {
        var html = Render("<p rend=\"gathacentrelast\" n=\"5\">TEXT</p>");

        Assert.Equal("p class=\"gathacentrelast\"", BlockOf(html));
        Assert.Contains("<a name=\"para5_x1\">", html);
        Assert.Contains(".gathacentrelast { font-size: 12pt; margin-bottom: 0.5cm; margin-left: 8em;}", html);
    }

    // The number's 4em gutter is the first half of the indent there.
    [Fact]
    public void Beside_a_hanging_number_a_centered_last_line_keeps_the_rest_of_its_indent()
    {
        var html = Render("<p rend=\"hangnum\" n=\"2\">2.</p><p rend=\"gathacentrelast\">TEXT</p>");

        Assert.Matches("<div class=\"hanggrid\"> ?<p class=\"hangnum\">.*?</p> ?<p class=\"gathacentrelast\">TEXT</p> ?</div>", html);
        Assert.Contains(".hanggrid > p.gathacentrelast:not(.hangnum) { margin-left: 4em; }", html.Replace("&gt;", ">"));
    }
}
