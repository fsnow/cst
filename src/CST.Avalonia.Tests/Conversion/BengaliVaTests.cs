using System.Text;
using CST.Conversion;
using Xunit;

namespace CST.Avalonia.Tests.Conversion;

/// <summary>
/// Bengali va (#1258): ba (U+09AC) when joined to the consonant before it, U+09F1 everywhere else. Builds before
/// the fix wrote U+09F0, the Assamese ra, so tva looked like tra. Both implementations are checked, each way.
/// All non-ASCII text here is written as escapes.
/// </summary>
public class BengaliVaTests
{
    [Theory]
    [InlineData("\u0924\u094D\u0935\u0902", "\u09A4\u09CD\u09AC\u0982")]             // tvam
    [InlineData("\u0926\u094D\u0935\u0947", "\u09A6\u09CD\u09AC\u09C7")]             // dve
    [InlineData("\u0938\u094D\u0935\u093E", "\u09B8\u09CD\u09AC\u09BE")]             // svaa
    [InlineData("\u0928\u094D\u0924\u094D\u0935\u093E", "\u09A8\u09CD\u09A4\u09CD\u09AC\u09BE")] // ntvaa
    [InlineData("\u0933\u094D\u0935", "\u09B2\u09BC\u09CD\u09AC")]                   // l underdot + va
    [InlineData("\u0935\u094D\u0935", "\u09F1\u09CD\u09AC")]                         // vva
    [InlineData("\u0935\u093F", "\u09F1\u09BF")]                                     // vi: no consonant beside it
    [InlineData("\u0905\u0935", "\u0985\u09F1")]                                     // ava
    [InlineData("\u0935\u094D\u0939\u093E", "\u09F1\u09CD\u09B9\u09BE")]             // vhaa: va comes first
    [InlineData("\u0935\u094D\u092F", "\u09F1\u09CD\u09AF")]                         // vya
    [InlineData("\u092C\u094D\u0935", "\u09AC\u09CD\u09F1")]                         // bva: apart from bba
    [InlineData("\u092E\u094D\u0935", "\u09AE\u09CD\u09F1")]                         // mva: apart from mba
    [InlineData("\u0924\u094D\u200C\u0935", "\u09A4\u09CD\u200C\u09F1")]             // ZWNJ: no conjunct
    [InlineData("\u092C\u094D\u092C", "\u09AC\u09CD\u09AC")]                         // bba
    [InlineData("\u092E\u094D\u092C", "\u09AE\u09CD\u09AC")]                         // mba
    [InlineData("\u0924\u094D\u0930", "\u09A4\u09CD\u09B0")]                         // tra
    public void Va_is_ba_when_joined_and_the_Assamese_va_elsewhere(string deva, string beng)
    {
        Assert.Equal(beng, Deva2Beng.Convert(deva));
        Assert.Equal(beng, Deva2Beng.ConvertReference(deva));
        Assert.Equal(deva, Beng2Deva.Convert(beng));
        Assert.Equal(deva, Beng2Deva.ConvertReference(beng));
        Assert.Equal(deva, Any2Deva.Convert(beng));
    }

    [Fact]
    public void A_ZWJ_after_the_virama_still_joins()
    {
        // the corpus writes kva with one, and Beng2Deva puts it back
        const string kva = "\u0915\u094D\u200D\u0935", beng = "\u0995\u09CD\u09AC";
        Assert.Equal(beng, Deva2Beng.Convert(kva));
        Assert.Equal(beng, Deva2Beng.ConvertReference(kva));
        Assert.Equal(kva, Beng2Deva.Convert(beng));
        Assert.Equal(kva, Beng2Deva.ConvertReference(beng));
    }

    [Fact]
    public void A_ba_joined_to_another_consonant_is_not_read_as_va()
    {
        // tba, only in misspellings and Sanskrit: a ZWNJ keeps the virama visible
        const string tba = "\u0924\u094D\u092C", beng = "\u09A4\u09CD\u200C\u09AC";
        Assert.Equal(beng, Deva2Beng.Convert(tba));
        Assert.Equal(beng, Deva2Beng.ConvertReference(tba));
        Assert.Equal(Deva2Ipe.Convert(tba), Any2Ipe.Convert(beng));
    }

    [Theory]
    [InlineData("\u09A4\u09CD\u09F0\u0982", "\u0924\u094D\u0935\u0902")] // tvam
    [InlineData("\u09F0\u09BF", "\u0935\u093F")]                         // vi
    public void Text_from_builds_before_1258_still_reads_as_va(string beng, string deva)
    {
        Assert.Equal(deva, Beng2Deva.Convert(beng));
        Assert.Equal(deva, Beng2Deva.ConvertReference(beng));
    }

    // Every string of up to five of these letters: the two implementations agree, and the text comes back
    // apart from joiners.
    [Fact]
    public void Both_implementations_agree_on_every_short_sequence()
    {
        const string letters = "\u0924\u092C\u092E\u0935\u0933\u094D\u093E\u200C\u200D ";
        var sb = new StringBuilder();
        for (int len = 1; len <= 5; len++)
        {
            int total = 1;
            for (int i = 0; i < len; i++) total *= letters.Length;
            for (int n = 0; n < total; n++)
            {
                sb.Clear();
                for (int i = 0, x = n; i < len; i++, x /= letters.Length) sb.Append(letters[x % letters.Length]);
                var deva = sb.ToString();
                var beng = Deva2Beng.Convert(deva);
                if (beng != Deva2Beng.ConvertReference(deva)) Assert.Fail("Deva2Beng: " + Escape(deva));
                var back = Beng2Deva.Convert(beng);
                if (back != Beng2Deva.ConvertReference(beng)) Assert.Fail("Beng2Deva: " + Escape(beng));

                if (Plain(back) != Plain(deva))
                    Assert.Fail("round trip: " + Escape(deva));
            }
        }
    }

    private static string Plain(string s) => s.Replace("\u200C", "").Replace("\u200D", "");

    private static string Escape(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in s) sb.Append("\\u").Append(((int)c).ToString("X4"));
        return sb.ToString();
    }
}
