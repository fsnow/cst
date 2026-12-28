using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Xsl;
using CST.Avalonia.Models;
using CST.Avalonia.Services;
using CST.Conversion;
using Xunit;

namespace CST.Avalonia.Tests.Services;

/// <summary>#1266: Noto Serif Tibetan ships with the app, and Tibetan books use it.</summary>
public class BundledBookFontsTests
{
    private static string UrlIn(string rule) => Regex.Match(rule, "url\\(\"([^\"]+)\"\\)").Groups[1].Value;

    // The app's source folder: the locator walks up from the running assembly, which here is the test project's.
    private static string AppFolder(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Directory.Exists(Path.Combine(dir.FullName, "src")))
            dir = dir.Parent;
        return Path.Combine(dir!.FullName, "src", "CST.Avalonia", name);
    }

    [Fact]
    public void TheTibetanRuleNamesAShippedFileAndTheDefaultFace()
    {
        var rule = BundledBookFonts.FontFaceRule(Script.Tibetan, AppFolder(BundledBookFonts.DirectoryName));
        var path = new Uri(UrlIn(rule)).LocalPath;

        Assert.True(File.Exists(path), rule);
        Assert.Equal("wOF2", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(path), 0, 4));
        Assert.Contains("font-family: \"Noto Serif Tibetan\"", rule);
        // The font's own line height is twice Kailasa's.
        Assert.Contains("ascent-override: 115%; descent-override: 95%; line-gap-override: 0%;", rule);
        Assert.StartsWith("\"Noto Serif Tibetan\"", BookFontDefaults.For(Script.Tibetan));
        Assert.True(File.Exists(Path.Combine(Path.GetDirectoryName(path)!, "NotoSerifTibetan-OFL.txt")));
    }

    [Fact]
    public void OtherScriptsAndAMissingFileGiveNoRule()
    {
        foreach (var script in BookFontDefaults.All.Keys.Where(s => s != Script.Tibetan))
            Assert.Equal("", BundledBookFonts.FontFaceRule(script, AppFolder(BundledBookFonts.DirectoryName)));

        Assert.Equal("", BundledBookFonts.FontFaceRule(Script.Tibetan, null));
        Assert.Equal("", BundledBookFonts.FontFaceRule(Script.Tibetan, Path.GetTempPath()));
    }

    [Fact]
    public void TheRuleSurvivesTheStylesheet_WhateverTheInstallFolderIsCalled()
    {
        var dir = Path.Combine(Path.GetTempPath(), "cst 'a' & b " + Guid.NewGuid().ToString("n"));
        Directory.CreateDirectory(dir);
        try
        {
            var file = Path.Combine(dir, "NotoSerifTibetan.woff2");
            File.WriteAllText(file, "x");
            var rule = BundledBookFonts.FontFaceRule(Script.Tibetan, dir);

            var xsl = new XslCompiledTransform();
            xsl.Load(Path.Combine(AppFolder("xsl"), "tipitaka.xsl"));
            var args = new XsltArgumentList();
            args.AddParam("bookFontFamily", "", "serif");
            args.AddParam("bookFontFace", "", rule);
            var doc = new XmlDocument();
            doc.LoadXml("<TEI.2><text><body/></text></TEI.2>");
            using var writer = new StringWriter();
            xsl.Transform(doc, args, writer);

            Assert.Contains(rule, writer.ToString());
            Assert.Equal(Path.GetFullPath(file), new Uri(UrlIn(rule)).LocalPath);
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    // [fsnow, 2026-12-26: "We can set the default to Noto Serif Tibetan in beta 12 for everyone."]
    [Fact]
    public void ASavedTibetanBookFontIsClearedOnce_AndALaterChoiceIsKept()
    {
        var settings = new Settings();
        settings.FontSettings.ScriptFonts["Tibetan"].BookFontFamily = "Kailasa";
        settings.FontSettings.ScriptFonts["Tibetan"].FontFamily = "Kailasa";
        settings.FontSettings.ScriptFonts["Thai"].BookFontFamily = "Thonburi";
        var state = new ApplicationState();

        var first = NewContext(settings);
        DataMigrations.Run(state, first);
        Assert.True(first.SettingsChanged);
        Assert.Equal("", settings.FontSettings.ScriptFonts["Tibetan"].BookFontFamily);
        Assert.Equal("Kailasa", settings.FontSettings.ScriptFonts["Tibetan"].FontFamily);
        Assert.Equal("Thonburi", settings.FontSettings.ScriptFonts["Thai"].BookFontFamily);

        settings.FontSettings.ScriptFonts["Tibetan"].BookFontFamily = "Kokonor";
        var second = NewContext(settings);
        DataMigrations.Run(state, second);
        Assert.False(second.SettingsChanged);
        Assert.Equal("Kokonor", settings.FontSettings.ScriptFonts["Tibetan"].BookFontFamily);
    }

    private static DataMigrations.Context NewContext(Settings settings) => new()
    {
        DataDirectory = Path.Combine(Path.GetTempPath(), "cst-none-" + Guid.NewGuid().ToString("n")),
        Settings = settings,
    };
}
