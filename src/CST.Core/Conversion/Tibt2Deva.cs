using System;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;

namespace CST.Conversion
{
    public static class Tibt2Deva
    {
        private static IDictionary<string, string> tibt2Deva;
        private static IDictionary<char, string> tibtChar2Deva;

        // Fast tables for the optimized Convert(): multiStarter marks chars that can begin a multi-char tibt2Deva
        // key; charMap is the tibtChar2Deva value (Tibetan block), null = pass through. (#86)
        private const int MapLen = 0x1000; // covers the Tibetan block (source chars)
        private static readonly bool[] multiStarter = new bool[MapLen];
        private static readonly string[] charMap = new string[MapLen];

        static Tibt2Deva()
        {
            tibt2Deva = new Dictionary<string, string>();
            tibtChar2Deva = new Dictionary<char, string>();

            // niggahita
            tibtChar2Deva['\u0F7E'] = "\u0902";

            // independent vowels (reverse of Deva2Tibt multi-char mappings)
            tibtChar2Deva['\u0F68'] = "\u0905"; // a (single char)
            tibt2Deva["\u0F68\u0F71"] = "\u0906"; // aa
            tibt2Deva["\u0F68\u0F72"] = "\u0907"; // i
            tibt2Deva["\u0F68\u0F71\u0F72"] = "\u0908"; // ii
            tibt2Deva["\u0F68\u0F74"] = "\u0909"; // u
            tibt2Deva["\u0F68\u0F71\u0F74"] = "\u090A"; // uu
            tibt2Deva["\u0F68\u0F7A"] = "\u090F"; // e
            tibt2Deva["\u0F68\u0F7C"] = "\u0913"; // o
            tibt2Deva["\u0F68\u0F7B"] = "\u0910"; // ai (#1049)
            tibt2Deva["\u0F68\u0F7D"] = "\u0914"; // au (#1049)
            tibt2Deva["\u0F62\u0F80"] = "\u090B"; // vocalic r: ra + reversed gi gu (#1049)
            tibt2Deva["\u0FB2\u0F80"] = "\u0943"; // vocalic r sign: subjoined ra + reversed gi gu (#1049)

            // velar stops
            tibtChar2Deva['\u0F40'] = "\u0915"; // ka
            tibtChar2Deva['\u0F41'] = "\u0916"; // kha
            tibtChar2Deva['\u0F42'] = "\u0917"; // ga
            tibtChar2Deva['\u0F43'] = "\u0918"; // gha
            tibtChar2Deva['\u0F44'] = "\u0919"; // n overdot a

            // palatal stops (tsa, tsha, dza, dzha series)
            tibtChar2Deva['\u0F59'] = "\u091A"; // ca
            tibtChar2Deva['\u0F5A'] = "\u091B"; // cha
            tibtChar2Deva['\u0F5B'] = "\u091C"; // ja
            tibtChar2Deva['\u0F5C'] = "\u091D"; // jha
            tibtChar2Deva['\u0F49'] = "\u091E"; // n tilde a

            // retroflex stops
            tibtChar2Deva['\u0F4A'] = "\u091F"; // t underdot a
            tibtChar2Deva['\u0F4B'] = "\u0920"; // t underdot ha
            tibtChar2Deva['\u0F4C'] = "\u0921"; // d underdot a
            tibtChar2Deva['\u0F4D'] = "\u0922"; // d underdot ha
            tibtChar2Deva['\u0F4E'] = "\u0923"; // n underdot a

            // dental stops
            tibtChar2Deva['\u0F4F'] = "\u0924"; // ta
            tibtChar2Deva['\u0F50'] = "\u0925"; // tha
            tibtChar2Deva['\u0F51'] = "\u0926"; // da
            tibtChar2Deva['\u0F52'] = "\u0927"; // dha
            tibtChar2Deva['\u0F53'] = "\u0928"; // na

            // labial stops
            tibtChar2Deva['\u0F54'] = "\u092A"; // pa
            tibtChar2Deva['\u0F55'] = "\u092B"; // pha
            tibtChar2Deva['\u0F56'] = "\u092C"; // ba
            tibtChar2Deva['\u0F57'] = "\u092D"; // bha
            tibtChar2Deva['\u0F58'] = "\u092E"; // ma

            // liquids, fricatives, etc.
            tibtChar2Deva['\u0F61'] = "\u092F"; // ya
            tibtChar2Deva['\u0F62'] = "\u0930"; // ra
            tibtChar2Deva['\u0F63'] = "\u0932"; // la
            tibtChar2Deva['\u0F5D'] = "\u0935"; // va
            tibtChar2Deva['\u0F66'] = "\u0938"; // sa
            tibtChar2Deva['\u0F7F'] = "\u0903"; // visarga (#1049)
            tibtChar2Deva['\u0F7B'] = "\u0948"; // ai (#1049)
            tibtChar2Deva['\u0F7D'] = "\u094C"; // au (#1049)
            tibtChar2Deva['\u0F64'] = "\u0936"; // palatal sa (#1049)
            tibtChar2Deva['\u0F65'] = "\u0937"; // retroflex sa (#1049)
            tibtChar2Deva['\u0F67'] = "\u0939"; // ha
            tibt2Deva["\u0F63\u0F39"] = "\u0933"; // l underdot a (multi-char)

            // dependent vowel signs (including multi-char sequences)
            tibtChar2Deva['\u0F71'] = "\u093E"; // aa (single)
            tibtChar2Deva['\u0F72'] = "\u093F"; // i (single)
            tibt2Deva["\u0F71\u0F72"] = "\u0940"; // ii
            tibtChar2Deva['\u0F74'] = "\u0941"; // u (single)
            tibt2Deva["\u0F71\u0F74"] = "\u0942"; // uu
            tibtChar2Deva['\u0F7A'] = "\u0947"; // e
            tibtChar2Deva['\u0F7C'] = "\u094B"; // o

            tibtChar2Deva['\u0F84'] = "\u094D"; // virama
            tibtChar2Deva['\u0F0D'] = "\u0964"; // danda
            tibtChar2Deva['\u0F0E'] = "\u0965"; // double danda

            // numerals
            tibtChar2Deva['\u0F20'] = "\u0966";
            tibtChar2Deva['\u0F21'] = "\u0967";
            tibtChar2Deva['\u0F22'] = "\u0968";
            tibtChar2Deva['\u0F23'] = "\u0969";
            tibtChar2Deva['\u0F24'] = "\u096A";
            tibtChar2Deva['\u0F25'] = "\u096B";
            tibtChar2Deva['\u0F26'] = "\u096C";
            tibtChar2Deva['\u0F27'] = "\u096D";
            tibtChar2Deva['\u0F28'] = "\u096E";
            tibtChar2Deva['\u0F29'] = "\u096F";

            // Build subjoined consonant mappings (U+0F90-0FB9 \u2192 halant + consonant)
            // These map subjoined forms back to virama + base consonant
            for (int i = 0; i <= 39; i++)
            {
                char subjoinedChar = (char)(0xF90 + i);
                char baseChar = (char)(0xF40 + i);

                // Map subjoined consonant to virama + base consonant in Tibetan
                // We'll convert this to Devanagari later
                tibtChar2Deva[subjoinedChar] = "\u0F84" + baseChar;
            }

            // Special cases for fixed-form subjoined consonants
            tibtChar2Deva['\u0FBB'] = "\u0F84\u0F61"; // subjoined ya (yya)
            tibtChar2Deva['\u0FBA'] = "\u0F84\u0F5D"; // subjoined va (vva)

            // Build the fast tables (#86).
            foreach (var kvp in tibt2Deva)
                if (kvp.Key.Length > 0 && kvp.Key[0] < MapLen) multiStarter[kvp.Key[0]] = true;
            foreach (var kvp in tibtChar2Deva)
                if (kvp.Key < MapLen) charMap[kvp.Key] = kvp.Value;
        }

        // gh, jh, .dh, dh and bh, full or subjoined, written as two characters: the unaspirated letter + subjoined ha
        // (U+0FB7). Unicode's NFC turns the single character into this pair, and a keyboard may type it. The single
        // character is the code point after the unaspirated letter's. Deva2Tibt writes the conjuncts g + h, d + h and
        // so on with the same pair; Pali has none, and they look like the aspirates. (#1284)
        private static readonly Regex AspiratePair =
            new Regex("[\u0F42\u0F4C\u0F51\u0F56\u0F5B\u0F92\u0F9C\u0FA1\u0FA6\u0FAB]\u0FB7", RegexOptions.Compiled);

        // l underdot is la + U+0F39, which NFC moves behind a vowel sign or halant. (#1284)
        private static readonly Regex SplitRetroflexLa =
            new Regex("\u0F63([\u0F71-\u0F7D\u0F80\u0F84]+)\u0F39", RegexOptions.Compiled);

        // Put the letters that NFC writes differently back as Deva2Tibt writes them.
        private static string UndoNfc(string tibtStr) =>
            SplitRetroflexLa.Replace(
                AspiratePair.Replace(tibtStr, m => ((char)(m.Value[0] + 1)).ToString()),
                "\u0F63\u0F39$1");

        // Optimized (#86): byte-identical to ConvertReference (verified by tests). Keeps the reference's six
        // preprocessing Replaces, then replaces the two stateful Substring/dictionary loops with char-table
        // lookups (multi-char probes only when the char can begin a key).
        public static string Convert(string tibtStr)
        {
            if (string.IsNullOrEmpty(tibtStr))
                return tibtStr;

            // Pre-processing (identical to the reference).
            tibtStr = UndoNfc(tibtStr);
            tibtStr = tibtStr.Replace("\u0F5B\u0F84\u0F5C", "\u0F5B\u0FAC"); // jjha
            tibtStr = tibtStr.Replace("\u0F61\u0F84\u0F67", "\u0F61\u0FB7"); // yha
            tibtStr = tibtStr.Replace("\u0F5D\u0F84\u0F67", "\u0F5D\u0FB7"); // vha
            tibtStr = tibtStr.Replace("\u0F61\u0FBB", "\u0F61\u0FB1");       // yya
            tibtStr = tibtStr.Replace("\u0F5D\u0FBA", "\u0F5D\u0FAD");       // vva
            tibtStr = tibtStr.Replace("\u0F0B", "");                          // remove intersyllabic tsheg
            // A halant still before a consonant (not jjha/yha/vha, handled above; not the vowel carrier U+0F68)
            // does not join: virama + ZWNJ. (#1206)
            tibtStr = Regex.Replace(tibtStr, "\u0F84(?=[\u0F40-\u0F67\u0F69-\u0F6C])", "\u094D\u200C");

            var sb = new StringBuilder(tibtStr.Length);
            int i = 0;
            while (i < tibtStr.Length)
            {
                bool matched = false;
                char c0 = tibtStr[i];
                bool starter = c0 < MapLen && multiStarter[c0]; // can this char begin a multi-char key?

                if (starter && i + 3 < tibtStr.Length
                    && tibt2Deva.TryGetValue(tibtStr.Substring(i, 4), out string? four))
                { sb.Append(four); i += 4; matched = true; }

                if (!matched && starter && i + 2 < tibtStr.Length
                    && tibt2Deva.TryGetValue(tibtStr.Substring(i, 3), out string? three))
                { sb.Append(three); i += 3; matched = true; }

                if (!matched && starter && i + 1 < tibtStr.Length
                    && tibt2Deva.TryGetValue(tibtStr.Substring(i, 2), out string? two))
                { sb.Append(two); i += 2; matched = true; }

                if (!matched)
                {
                    char c = tibtStr[i];
                    string? m = (c < MapLen) ? charMap[c] : null;
                    if (m != null) sb.Append(m); else sb.Append(c);
                    i++;
                }
            }

            string intermediate = sb.ToString();

            // Convert Tibetan halant (U+0F84) + base consonant -> Deva virama + Deva consonant.
            var finalSb = new StringBuilder(intermediate.Length);
            i = 0;
            while (i < intermediate.Length)
            {
                char c = intermediate[i];
                if (c == 0x0F84 && i + 1 < intermediate.Length)
                {
                    char tib = intermediate[i + 1];
                    string? dc = (tib < MapLen) ? charMap[tib] : null;
                    if (dc != null) { finalSb.Append('\u094D'); finalSb.Append(dc); i += 2; }
                    else { finalSb.Append(c); i++; }
                }
                else { finalSb.Append(c); i++; }
            }

            return finalSb.ToString();
        }

        /// <summary>
        /// FROZEN reference implementation - the correctness oracle for the optimized Convert(). Do NOT change;
        /// tests assert Convert == ConvertReference over the corpus. (#86)
        /// </summary>
        public static string ConvertReference(string tibtStr)
        {
            tibtStr = UndoNfc(tibtStr); // (#1284)

            // Pre-processing: Handle special exceptions that use explicit halant
            // jjha: \u0F5B\u0F84\u0F5C \u2192 \u0F5B\u0FAC
            tibtStr = tibtStr.Replace("\u0F5B\u0F84\u0F5C", "\u0F5B\u0FAC");
            // yha: \u0F61\u0F84\u0F67 \u2192 \u0F61\u0FB7
            tibtStr = tibtStr.Replace("\u0F61\u0F84\u0F67", "\u0F61\u0FB7");
            // vha: \u0F5D\u0F84\u0F67 \u2192 \u0F5D\u0FB7
            tibtStr = tibtStr.Replace("\u0F5D\u0F84\u0F67", "\u0F5D\u0FB7");

            // Pre-processing: Handle fixed-form subjoined consonants
            // yya: \u0F61\u0FBB \u2192 \u0F61\u0FB1
            tibtStr = tibtStr.Replace("\u0F61\u0FBB", "\u0F61\u0FB1");
            // vva: \u0F5D\u0FBA \u2192 \u0F5D\u0FAD
            tibtStr = tibtStr.Replace("\u0F5D\u0FBA", "\u0F5D\u0FAD");

            // Remove intersyllabic tsheg (U+0F0B)
            tibtStr = tibtStr.Replace("\u0F0B", "");

            // A halant still before a consonant (not jjha/yha/vha, handled above; not the vowel carrier U+0F68)
            // does not join: virama + ZWNJ. (#1206)
            tibtStr = Regex.Replace(tibtStr, "\u0F84(?=[\u0F40-\u0F67\u0F69-\u0F6C])", "\u094D\u200C");

            StringBuilder sb = new StringBuilder();
            int i = 0;

            while (i < tibtStr.Length)
            {
                bool matched = false;

                // Try four-character mappings first (e.g., independent vowels)
                if (i + 3 < tibtStr.Length)
                {
                    string fourChar = tibtStr.Substring(i, 4);
                    if (tibt2Deva.ContainsKey(fourChar))
                    {
                        sb.Append(tibt2Deva[fourChar]);
                        i += 4;
                        matched = true;
                    }
                }

                // Try three-character mappings
                if (!matched && i + 2 < tibtStr.Length)
                {
                    string threeChar = tibtStr.Substring(i, 3);
                    if (tibt2Deva.ContainsKey(threeChar))
                    {
                        sb.Append(tibt2Deva[threeChar]);
                        i += 3;
                        matched = true;
                    }
                }

                // Try two-character mappings (dependent vowels, l underdot)
                if (!matched && i + 1 < tibtStr.Length)
                {
                    string twoChar = tibtStr.Substring(i, 2);
                    if (tibt2Deva.ContainsKey(twoChar))
                    {
                        sb.Append(tibt2Deva[twoChar]);
                        i += 2;
                        matched = true;
                    }
                }

                if (!matched)
                {
                    // Try single character mapping
                    char c = tibtStr[i];
                    if (tibtChar2Deva.ContainsKey(c))
                    {
                        sb.Append(tibtChar2Deva[c]);
                        i++;
                    }
                    else
                    {
                        // Pass through unmapped characters
                        sb.Append(c);
                        i++;
                    }
                }
            }

            string intermediateStr = sb.ToString();

            // Post-processing: Convert Tibetan virama+consonant sequences to Devanagari
            // At this point, subjoined consonants have been converted to \u0F84 + base Tibetan consonant
            // We need to convert these Tibetan sequences to Devanagari
            StringBuilder finalSb = new StringBuilder();
            i = 0;

            while (i < intermediateStr.Length)
            {
                // Check for Tibetan virama + consonant pattern
                if (i + 1 < intermediateStr.Length && intermediateStr[i] == '\u0F84')
                {
                    // Next char is Tibetan consonant, convert both to Devanagari
                    char tibConsonant = intermediateStr[i + 1];
                    if (tibtChar2Deva.ContainsKey(tibConsonant))
                    {
                        finalSb.Append("\u094D"); // Devanagari virama
                        finalSb.Append(tibtChar2Deva[tibConsonant]); // Devanagari consonant
                        i += 2;
                    }
                    else
                    {
                        // Shouldn't happen, but pass through
                        finalSb.Append(intermediateStr[i]);
                        i++;
                    }
                }
                else
                {
                    finalSb.Append(intermediateStr[i]);
                    i++;
                }
            }

            return finalSb.ToString();
        }
    }
}
