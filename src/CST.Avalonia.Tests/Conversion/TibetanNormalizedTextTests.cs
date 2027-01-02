using System.Text;
using CST.Conversion;
using CST.Lexicon;
using Xunit;

namespace CST.Avalonia.Tests.Conversion;

/// <summary>
/// Tibetan gh, jh, .dh, dh and bh can be one character or two that look the same, and the mark of l underdot can come
/// before or after its vowel. Both forms must be read as the one letter, in the dictionary and in search. (#1284)
/// </summary>
public class TibetanNormalizedTextTests
{
    [Theory]
    [InlineData("buddho")]
    [InlineData("dhammo")]
    [InlineData("sa\u1E45gho")]
    [InlineData("gh\u0101na\u1E43")]
    [InlineData("jh\u0101na\u1E43")]
    [InlineData("nijjh\u0101na\u1E43")]
    [InlineData("vu\u1E0D\u1E0Dhi")]
    [InlineData("bhikkhu")]
    [InlineData("gabbho")]
    [InlineData("p\u0101\u1E37i")]
    [InlineData("n\u012B\u1E37\u0101")]
    [InlineData("ta\u1E37\u0101ka\u1E43")]
    [InlineData("gotamo")]
    public void A_word_is_read_the_same_as_written_or_in_NFC(string latin)
    {
        var written = ScriptConverter.Convert(latin, Script.Latin, Script.Tibetan);
        var nfc = written.Normalize(NormalizationForm.FormC);
        var deva = ScriptConverter.Convert(latin, Script.Latin, Script.Devanagari);

        Assert.Equal(latin == "gotamo", written == nfc);
        foreach (var text in new[] { written, nfc })
        {
            Assert.Equal(deva, Tibt2Deva.Convert(text).Replace("\u200D", ""));
            Assert.Equal(Tibt2Deva.Convert(text), Tibt2Deva.ConvertReference(text));
            Assert.Equal(Any2Ipe.Convert(latin), Any2Ipe.Convert(text));                  // search
            Assert.Equal(LexiconKey.DeriveKey(latin), LexiconKey.DeriveQueryKey(text));   // dictionary
        }
    }

    [Theory]
    [InlineData("\u0F42\u0FB7", "\u0918")]
    [InlineData("\u0F4C\u0FB7", "\u0922")]
    [InlineData("\u0F51\u0FB7", "\u0927")]
    [InlineData("\u0F56\u0FB7", "\u092D")]
    [InlineData("\u0F5B\u0FB7", "\u091D")]
    [InlineData("\u0F40\u0F92\u0FB7", "\u0915\u094D\u0918")]
    [InlineData("\u0F40\u0F9C\u0FB7", "\u0915\u094D\u0922")]
    [InlineData("\u0F40\u0FA1\u0FB7", "\u0915\u094D\u0927")]
    [InlineData("\u0F40\u0FA6\u0FB7", "\u0915\u094D\u092D")]
    [InlineData("\u0F40\u0FAB\u0FB7", "\u0915\u094D\u091D")]
    [InlineData("\u0F61\u0FB7", "\u092F\u094D\u0939")] // yha and vha stay two letters
    [InlineData("\u0F5D\u0FB7", "\u0935\u094D\u0939")]
    public void Each_pair_is_one_letter(string tibetan, string deva)
    {
        Assert.Equal(deva, Tibt2Deva.Convert(tibetan));
        Assert.Equal(deva, Tibt2Deva.ConvertReference(tibetan));
    }
}
