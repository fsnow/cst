using System;
using System.Linq;
using CST.Conversion;
using Xunit;

namespace CST.Avalonia.Tests.Conversion;

/// <summary>
/// ZWNJ (U+200C) after a virama: the virama stays visible and no conjunct forms (#1206).
///
/// <para>The corpus's first ZWNJ is e0201n's aaranka-to (tipitaka-xml#3404): nga + virama + ZWNJ + ka, where the
/// Myanmar print has nga with the asat, then ka, with no conjunct. [fsnow, 2026-12-17] confirmed the rules: search,
/// dictionary and Find ignore it; Myanmar writes the asat, never a stacked form or kinzi; the Indic scripts keep
/// the ZWNJ; Latin, Cyrillic and IPE drop it; Myanmar asat + consonant comes back as virama + ZWNJ.</para>
///
/// <para>Each Myanmar case runs through the fast Convert and the frozen ConvertReference, in both directions.
/// Escapes only: no non-Latin glyphs in source.</para>
/// </summary>
public class ZwnjTests
{
    // aa ra nga virama ZWNJ ka ta o
    private const string Word = "\u0906\u0930\u0919\u094D\u200C\u0915\u0924\u094B";
    private const string WordNoZwnj = "\u0906\u0930\u0919\u094D\u0915\u0924\u094B";

    private static string Cp(string s) => string.Join(" ", s.Select(c => ((int)c).ToString("X4")));

    private static void Both(Func<string, string> fast, Func<string, string> reference, string input, string expected)
    {
        Assert.True(expected == fast(input), $"fast: [{Cp(fast(input))}], expected [{Cp(expected)}]");
        Assert.True(expected == reference(input), $"reference: [{Cp(reference(input))}], expected [{Cp(expected)}]");
    }

    [Fact]
    public void Myanmar_writes_the_asat_with_no_kinzi_and_no_stack()
    {
        // a aa ra nga asat ka ta e aa
        Both(Deva2Mymr.Convert, Deva2Mymr.ConvertReference, Word,
            "\u1021\u102C\u101B\u1004\u103A\u1000\u1010\u1031\u102C");
        // without the ZWNJ the kinzi is unchanged
        Both(Deva2Mymr.Convert, Deva2Mymr.ConvertReference, WordNoZwnj,
            "\u1021\u102C\u101B\u1004\u103A\u1039\u1000\u1010\u1031\u102C");
    }

    [Fact]
    public void Myanmar_virama_ZWNJ_before_ya_is_the_asat_not_the_medial()
    {
        // ka virama ZWNJ ya -> ka asat ya (never the medial ya U+103B)
        Both(Deva2Mymr.Convert, Deva2Mymr.ConvertReference, "\u0915\u094D\u200C\u092F", "\u1000\u103A\u101A");
    }

    [Fact]
    public void Myanmar_asat_before_a_consonant_comes_back_as_virama_ZWNJ()
    {
        Both(Mymr2Deva.Convert, Mymr2Deva.ConvertReference,
            "\u1021\u102C\u101B\u1004\u103A\u1000\u1010\u1031\u102C", Word);
        // unchanged: a kinzi, a final asat (a visible halant), and an asat before a space
        Both(Mymr2Deva.Convert, Mymr2Deva.ConvertReference, "\u101E\u1004\u103A\u1039\u1003", "\u0938\u0919\u094D\u0918");
        Both(Mymr2Deva.Convert, Mymr2Deva.ConvertReference, "\u101A\u1012\u103A", "\u092F\u0926\u094D");
        Both(Mymr2Deva.Convert, Mymr2Deva.ConvertReference, "\u101A\u1012\u103A \u1000", "\u092F\u0926\u094D \u0915");
    }

    public static TheoryData<Script, string> Indic => new()
    {
        // nga virama ZWNJ ka, as each script writes it
        { Script.Bengali,   "\u0999\u09CD\u200C\u0995" },
        { Script.Gujarati,  "\u0A99\u0ACD\u200C\u0A95" },
        { Script.Gurmukhi,  "\u0A19\u0A4D\u200C\u0A15" },
        { Script.Kannada,   "\u0C99\u0CCD\u200C\u0C95" },
        { Script.Malayalam, "\u0D19\u0D4D\u200C\u0D15" },
        { Script.Odia,      "\u0B19\u0B4D\u200C\u0B15" },
        { Script.Telugu,    "\u0C19\u0C4D\u200C\u0C15" },
    };

    [Theory]
    [MemberData(nameof(Indic))]
    public void Indic_scripts_keep_the_ZWNJ_and_bring_it_back(Script script, string expected)
    {
        var src = "\u0919\u094D\u200C\u0915";
        var output = ScriptConverter.Convert(src, Script.Devanagari, script);
        Assert.True(expected == output, $"{script}: [{Cp(output)}], expected [{Cp(expected)}]");
        Assert.Equal(src, ScriptConverter.Convert(output, script, Script.Devanagari));
    }

    [Theory]
    [InlineData(Script.Latin)]
    [InlineData(Script.Cyrillic)]
    [InlineData(Script.Ipe)]
    public void Latin_Cyrillic_and_IPE_drop_it(Script script)
    {
        Assert.Equal(ScriptConverter.Convert(WordNoZwnj, Script.Devanagari, script),
            ScriptConverter.Convert(Word, Script.Devanagari, script));
    }

    [Fact]
    public void Sinhala_already_writes_al_lakuna_and_ZWNJ()
    {
        Assert.Equal("\u0D86\u0DBB\u0D9E\u0DCA\u200C\u0D9A\u0DAD\u0DDC",
            ScriptConverter.Convert(Word, Script.Devanagari, Script.Sinhala));
    }

    [Theory]
    // se nga virama ZWNJ ka; so nga virama ZWNJ ka; e nga virama ZWNJ ka
    [InlineData("\u0938\u0947\u0919\u094D\u200C\u0915", "\u0D38\u0D46\u0D19\u0D4D\u200C\u0D15")]
    [InlineData("\u0938\u094B\u0919\u094D\u200C\u0915", "\u0D38\u0D4A\u0D19\u0D4D\u200C\u0D15")]
    [InlineData("\u090F\u0919\u094D\u200C\u0915", "\u0D0E\u0D19\u0D4D\u200C\u0D15")]
    public void Malayalam_keeps_e_and_o_short_before_a_cluster_with_a_ZWNJ(string deva, string expected)
    {
        // [fsnow, 2026-12-17] "Short vowel, as before": the ZWNJ stops the conjunct glyph, not the double consonant
        Both(Deva2Mlym.Convert, Deva2Mlym.ConvertReference, deva, expected);
        Both(Deva2Mlym.Convert, Deva2Mlym.ConvertReference, deva.Replace("\u200C", ""), expected.Replace("\u200C", ""));
    }

    [Theory]
    // ka virama ya / ra / ka: joined with ZWJ as before; with a source ZWNJ the al-lakuna stays visible
    [InlineData("\u092F", "\u0DBA")]
    [InlineData("\u0930", "\u0DBB")]
    [InlineData("\u0915", "\u0D9A")]
    public void Sinhala_keeps_the_al_lakuna_visible_where_it_would_join(string devaNext, string sinhNext)
    {
        // [fsnow, 2026-12-17] "Yes, keep the al-lakuna visible"
        Both(Deva2Sinh.Convert, Deva2Sinh.ConvertReference, "\u0915\u094D\u200C" + devaNext,
            "\u0D9A\u0DCA\u200C" + sinhNext);
        Both(Deva2Sinh.Convert, Deva2Sinh.ConvertReference, "\u0915\u094D" + devaNext,
            "\u0D9A\u0DCA\u200D" + sinhNext);
    }

    [Fact]
    public void Khmer_writes_the_viriam_and_reads_it_back_before_a_consonant()
    {
        // a aa ra nga viriam ka ta o; without the ZWNJ the coeng (U+17D2) subscripts ka as before
        Both(Deva2Khmr.Convert, Deva2Khmr.ConvertReference, Word,
            "\u17A2\u17B6\u179A\u1784\u17D1\u1780\u178F\u17C4");
        Both(Deva2Khmr.Convert, Deva2Khmr.ConvertReference, WordNoZwnj,
            "\u17A2\u17B6\u179A\u1784\u17D2\u1780\u178F\u17C4");
        Both(Khmr2Deva.Convert, Khmr2Deva.ConvertReference,
            "\u17A2\u17B6\u179A\u1784\u17D1\u1780\u178F\u17C4", Word);
        // a final viriam is still a plain visible halant (#1048)
        Both(Khmr2Deva.Convert, Khmr2Deva.ConvertReference, "\u1799\u1791\u17D1", "\u092F\u0926\u094D");
    }

    [Fact]
    public void Tibetan_keeps_the_halant_visible_and_reads_it_back_before_a_consonant()
    {
        // a aa tsheg ra tsheg nga halant ka tsheg ta o; without the ZWNJ ka is subjoined (U+0F90) as before
        Both(Deva2Tibt.Convert, Deva2Tibt.ConvertReference, Word,
            "\u0F68\u0F71\u0F0B\u0F62\u0F0B\u0F44\u0F84\u0F40\u0F0B\u0F4F\u0F7C");
        Both(Deva2Tibt.Convert, Deva2Tibt.ConvertReference, WordNoZwnj,
            "\u0F68\u0F71\u0F0B\u0F62\u0F0B\u0F44\u0F90\u0F0B\u0F4F\u0F7C");
        Both(Tibt2Deva.Convert, Tibt2Deva.ConvertReference,
            "\u0F68\u0F71\u0F0B\u0F62\u0F0B\u0F44\u0F84\u0F40\u0F0B\u0F4F\u0F7C", Word);
        // jjha writes a visible halant too, but it is a conjunct: it comes back with no ZWNJ
        Both(Tibt2Deva.Convert, Tibt2Deva.ConvertReference, "\u0F5B\u0F84\u0F5C", "\u091C\u094D\u091D");
    }
}
