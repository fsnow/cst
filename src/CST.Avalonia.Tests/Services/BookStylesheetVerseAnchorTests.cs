using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Xsl;
using CST.Avalonia.ViewModels;
using CST.Search;
using Xunit;

namespace CST.Avalonia.Tests.Services;

/// <summary>
/// The anchors the reader puts at each verse the app numbers, in a book with neither paragraph numbers nor page
/// breaks, so the page script can say which verse is on screen. (#1193)
///
/// <para>Two things must hold: each anchor lands on the verse it names, and the rendered text does not change.
/// The anchors are placed by the index of a verse's opening <c>&lt;p&gt;</c>, counted in the raw XML and
/// applied to the parsed document, so the count must agree between the two.</para>
/// </summary>
public class BookStylesheetVerseAnchorTests
{
    private static string Render(XmlDocument doc)
    {
        var xsl = new XslCompiledTransform();
        xsl.Load(Path.Combine(RepoRoot(), "src", "CST.Avalonia", "xsl", "tipitaka.xsl"));
        var args = new XsltArgumentList();
        args.AddParam("bookFontFamily", "", "serif");
        using var writer = new StringWriter();
        xsl.Transform(doc, args, writer);
        return writer.ToString();
    }

    private static XmlDocument Load(string xml)
    {
        var doc = new XmlDocument();
        doc.LoadXml(xml);
        return doc;
    }

    private static readonly Regex VerseAnchorRx = new("<a name=\"(cstverse-[^\"]*)\"\\s*/?>(</a>)?");

    private const string Book =
        "<TEI.2><text><body>" +
        "<p rend=\"chapter\">1. one</p>" +
        "<p rend=\"gatha1\">va\u0964</p><p rend=\"gathalast\">vb\u0965</p>" +
        "<p rend=\"bodytext\">prose\u0964</p>" +
        "<p rend=\"chapter\">2. two</p>" +
        "<p rend=\"bodytext\">more\u0964</p>" +
        "</body></text></TEI.2>";

    [Fact]
    public void Each_unit_gets_its_anchor_and_the_text_is_unchanged()
    {
        var verses = GeneratedVerses.Build(Book)!;
        var plain = Render(Load(Book));

        var doc = Load(Book);
        Assert.Equal(3, BookDisplayViewModel.AddVerseAnchors(doc, verses));
        var anchored = Render(doc);

        Assert.Equal(new[] { "cstverse-1.1", "cstverse-1.2", "cstverse-2.1" },
            VerseAnchorRx.Matches(anchored).Select(m => m.Groups[1].Value));
        Assert.Equal(plain, VerseAnchorRx.Replace(anchored, ""));
        // The anchor opens the verse's first line.
        Assert.Contains("<p class=\"gatha1\"><a name=\"cstverse-1.1\"", anchored.Replace("\r", "").Replace("\n", ""));
    }

    [Theory]
    [InlineData("e0608n.nrf.xml")]
    [InlineData("e0701n.nrf.xml")]
    public void In_the_installed_corpus_every_anchor_lands_on_the_first_line_of_its_unit(string book)
    {
        var dir = Environment.GetEnvironmentVariable("CST_XML_DIR")
                  ?? Path.Combine(Environment.GetEnvironmentVariable("HOME") ?? "",
                      "Library/Application Support/CSTReader/xml");
        var path = Path.Combine(dir, book);
        if (!File.Exists(path)) return;

        var xml = File.ReadAllText(path, Encoding.Unicode);
        var verses = BookMarkers.Build(xml).Verses!;
        var doc = Load(xml);
        var paragraphs = doc.GetElementsByTagName("p");

        // The raw count and the parsed one name the same element: same rend, same text.
        foreach (var unit in verses.Units)
        {
            var element = (XmlElement)paragraphs[unit.ParagraphIndex]!;
            var raw = xml.Substring(unit.Start, unit.End - unit.Start);
            Assert.StartsWith($"<p rend=\"{element.GetAttribute("rend")}\"", raw);
            Assert.Contains(element.InnerText.Trim(), Regex.Replace(raw, "<[^>]*>", ""));
        }

        var plain = Render(Load(xml));
        Assert.Equal(verses.Units.Count, BookDisplayViewModel.AddVerseAnchors(doc, verses));
        var anchored = Render(doc);

        Assert.Equal(verses.Units.Select(verses.AnchorName), VerseAnchorRx.Matches(anchored).Select(m => m.Groups[1].Value));
        Assert.Equal(plain, VerseAnchorRx.Replace(anchored, ""));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
