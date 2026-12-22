using CST.Conversion;
using Xunit;

namespace CST.Avalonia.Tests.Conversion;

/// <summary>
/// Tall aa (U+102B) or short aa (U+102C) in Myanmar output, in the vowels aa and o (#1252). The printed Sixth
/// Synod edition decides by the letter that governs the sign: tall for kh, g, n overdot, d, p, v; in a stack the
/// TOP consonant; under kinzi the consonant below the mark; medial wa and ha are skipped. The evidence is
/// VipassanaTech/tipitaka-xml#3432 (OCR of the scans), confirmed in the Moggallanabyakarana print for plain
/// n overdot and d+d. Both implementations are checked, since the fast one must stay byte-identical.
/// </summary>
public class MyanmarTallAaTests
{
    [Theory]
        // changed by #1252
        [InlineData("\u0926\u093E", "\u1012\u102B")]                         // da: tall
        [InlineData("\u0926\u094B", "\u1012\u1031\u102B")]                   // do: tall
        [InlineData("\u0926\u094D\u0926\u093E", "\u1012\u1039\u1012\u102B")] // dda: top d, tall
        [InlineData("\u0926\u094D\u0926\u094B", "\u1012\u1039\u1012\u1031\u102B")]
        [InlineData("\u0926\u094D\u0935\u093E", "\u1012\u103D\u102B")]       // dva: medial wa skipped, tall
        [InlineData("\u0916\u094D\u0935\u093E", "\u1001\u103D\u102B")]       // khva
        [InlineData("\u0935\u094D\u0939\u093E", "\u101D\u103E\u102B")]       // vha: medial ha skipped
        [InlineData("\u092A\u094D\u092B\u093E", "\u1015\u1039\u1016\u102B")] // ppha: top p, tall
        [InlineData("\u0917\u094D\u0918\u093E", "\u1002\u1039\u1003\u102B")] // ggha: top g, tall
        [InlineData("\u0915\u094D\u0916\u093E", "\u1000\u1039\u1001\u102C")] // kkha: top k, short
        [InlineData("\u0915\u094D\u0916\u094B", "\u1000\u1039\u1001\u1031\u102C")]
        [InlineData("\u092E\u094D\u092A\u093E", "\u1019\u1039\u1015\u102C")] // mpa: top m, short
        [InlineData("\u0919\u093E", "\u1004\u102B")]                         // plain n overdot: tall
        // unchanged
        [InlineData("\u0916\u093E", "\u1001\u102B")]                         // kha
        [InlineData("\u0917\u094B", "\u1002\u1031\u102B")]                   // go
        [InlineData("\u092A\u093E", "\u1015\u102B")]                         // pa
        [InlineData("\u0935\u093E", "\u101D\u102B")]                         // va
        [InlineData("\u0926\u094D\u0927\u093E", "\u1012\u1039\u1013\u102B")] // ddha: top d, tall
        [InlineData("\u092A\u094D\u092A\u093E", "\u1015\u1039\u1015\u102B")] // ppa
        [InlineData("\u0917\u094D\u0917\u094B", "\u1002\u1039\u1002\u1031\u102B")] // ggo
        [InlineData("\u0928\u094D\u0927\u093E", "\u1014\u1039\u1013\u102C")] // ndha: short
        [InlineData("\u0927\u093E", "\u1013\u102C")]                         // dha: short
        [InlineData("\u0924\u094D\u0924\u093E", "\u1010\u1039\u1010\u102C")] // tta: short
        [InlineData("\u0915\u093E", "\u1000\u102C")]                         // ka: short
        [InlineData("\u0926\u094D\u0930\u093E", "\u1012\u103C\u102C")]       // dra: medial ra keeps it short
        [InlineData("\u0917\u094D\u0930\u093E", "\u1002\u103C\u102C")]       // gra
        [InlineData("\u0919\u094D\u0917\u093E", "\u1004\u103A\u1039\u1002\u102B")] // kinzi over g: tall
        [InlineData("\u0919\u094D\u0916\u094B", "\u1004\u103A\u1039\u1001\u1031\u102B")] // kinzi over kh
        [InlineData("\u0919\u094D\u0915\u093E", "\u1004\u103A\u1039\u1000\u102C")] // kinzi over k: short
        [InlineData("\u0919\u094D\u0918\u093E", "\u1004\u103A\u1039\u1003\u102C")] // kinzi over gh: short
        [InlineData("\u0906", "\u1021\u102C")]                               // independent aa
    public void The_aa_sign_follows_the_letter_that_governs_it(string deva, string expected)
    {
        Assert.Equal(expected, Deva2Mymr.Convert(deva));
        Assert.Equal(expected, Deva2Mymr.ConvertReference(deva));
    }

    [Fact]
    public void Au_takes_the_tall_sign_where_o_does()
    {
        Assert.Equal("\u1012\u1031\u102B\u103A", Deva2Mymr.Convert("\u0926\u094C"));
        Assert.Equal("\u1000\u1039\u1001\u1031\u102C\u103A", Deva2Mymr.Convert("\u0915\u094D\u0916\u094C"));
    }

    [Fact]
    public void A_joiner_after_the_virama_does_not_change_the_choice()
    {
        // the corpus writes many conjuncts with ZWJ after the virama
        Assert.Equal("\u1000\u1039\u1001\u102C", Deva2Mymr.Convert("\u0915\u094D\u200D\u0916\u093E"));
        Assert.Equal("\u1012\u1039\u1012\u102B", Deva2Mymr.Convert("\u0926\u094D\u200D\u0926\u093E"));
    }
}
