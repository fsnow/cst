using CST.Avalonia.Views;
using Xunit;

namespace CST.Avalonia.Tests.Views;

/// <summary>The word Look Up in Dictionary takes from a selection, without the quotes the text has (#1183).</summary>
public class ExtractLookupWordTests
{
    [Theory]
    [InlineData("\u201Cnasi", "nasi")]
    [InlineData("vakkh\u0101m\u012b\u2019", "vakkh\u0101m\u012b")]
    [InlineData("vakkh\u0101m\u012b\u201Dti", "vakkh\u0101m\u012bti")]
    [InlineData("bhavissat\u012b\u2019\u2019ti.", "bhavissat\u012bti")]
    [InlineData("\u2018\u2018 eva\u1E43 me", "eva\u1E43")]
    [InlineData("(dhammo),", "dhammo")]
    [InlineData("\"dhammo\" 'ti", "dhammo")]
    [InlineData("\u2019\u201D", "")]
    [InlineData(null, "")]
    public void The_word_loses_its_quotes(string? selection, string expected) =>
        Assert.Equal(expected, SimpleTabbedWindow.ExtractLookupWord(selection));
}
