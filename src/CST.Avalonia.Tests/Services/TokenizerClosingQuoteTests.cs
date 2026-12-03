using System.Collections.Generic;
using System.IO;
using CST;                       // DevaXmlTokenizer
using CST.Conversion;
using Lucene.Net.Analysis.TokenAttributes;
using Lucene.Net.Util;
using Xunit;

namespace CST.Avalonia.Tests;

/// <summary>
/// A closing quote inside a word is not part of the word: <c>...ī\u2019ti</c> is indexed as <c>...īti</c>, and a
/// quote at the end of a word is trimmed from the token and from its highlight. The corpus closes quotations
/// with U+2019; the Suttamālā (e0814n), the 218th book, uses U+201D as well. [fsnow, 2026-12-03] "We just decided to leave the
/// double curly quotes that were typed into this text, and convert ASCII double quotes to curly. Please make
/// sure that the tokenizer supports this character like other quotes within words". Each case runs for both
/// quotes, so the two cannot drift apart.
/// </summary>
public class TokenizerClosingQuoteTests
{
    public static IEnumerable<object[]> ClosingQuotes => new[]
    {
        new object[] { '\u2019' },   // right single quote
        new object[] { '\u201D' },   // right double quote
    };

    private static List<(string term, int start, int end)> Tokenize(string deva)
    {
        var tokens = new List<(string, int, int)>();
        using var tok = new DevaXmlTokenizer(LuceneVersion.LUCENE_48, new StringReader(deva));
        var termAtt = tok.GetAttribute<ICharTermAttribute>();
        var offAtt = tok.GetAttribute<IOffsetAttribute>();
        tok.Reset();
        while (tok.IncrementToken())
            tokens.Add((termAtt.ToString(), offAtt.StartOffset, offAtt.EndOffset));
        tok.End();
        return tokens;
    }

    private static string Deva(string latin) => ScriptConverter.Convert(latin, Script.Latin, Script.Devanagari);

    [Theory]
    [MemberData(nameof(ClosingQuotes))]
    public void A_quote_inside_a_word_is_dropped_and_the_word_stays_whole(char quote)
    {
        // vakkhāmī + quote + ti, then a second word
        var doc = Deva("vakkhāmī") + quote + Deva("ti") + " " + Deva("dhammo");
        var tokens = Tokenize(doc);

        Assert.Equal(2, tokens.Count);
        Assert.Equal(Any2Ipe.Convert("vakkhāmīti"), tokens[0].term);
        // The highlight covers the word as written, quote included.
        Assert.Equal((0, doc.IndexOf(' ')), (tokens[0].start, tokens[0].end));
        Assert.Equal(Any2Ipe.Convert("dhammo"), tokens[1].term);
    }

    [Theory]
    [MemberData(nameof(ClosingQuotes))]
    public void A_quote_at_the_end_of_a_word_is_trimmed_from_the_token_and_its_offsets(char quote)
    {
        var word = Deva("kevaṭṭadārako");
        var doc = word + quote + " " + Deva("dhammo");
        var tokens = Tokenize(doc);

        Assert.Equal(2, tokens.Count);
        Assert.Equal(Any2Ipe.Convert("kevaṭṭadārako"), tokens[0].term);
        Assert.Equal((0, word.Length), (tokens[0].start, tokens[0].end));
    }

    [Fact]
    public void Two_closing_quotes_before_ti_are_both_dropped()
    {
        // Two closing quotes in a row. The corpus writes them as two U+2019; a mixed pair must behave the same.
        var doc = Deva("nāraha") + "\u2019\u201D" + Deva("ti");
        var tokens = Tokenize(doc);

        Assert.Single(tokens);
        Assert.Equal(Any2Ipe.Convert("nārahati"), tokens[0].term);
    }

    [Fact]
    public void An_opening_double_quote_still_separates_and_is_not_highlighted()
    {
        // The Suttamālā opens quotations with U+201C, always before a word. It is not a word character.
        var doc = "\u201C" + Deva("sayaṃ") + "\u201D" + Deva("ti");
        var tokens = Tokenize(doc);

        Assert.Single(tokens);
        Assert.Equal(Any2Ipe.Convert("sayaṃti"), tokens[0].term);
        Assert.Equal(1, tokens[0].start);
        Assert.Equal(doc.Length, tokens[0].end);
    }
}
