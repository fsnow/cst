using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CST.Conversion;

namespace CST.Lexicon
{
    /// <summary>
    /// Turns a published headword into its canonical IPE lookup key, and splits off a homonym marker — the
    /// SINGLE place that logic lives, so a lexicon built by the converter and a query typed at runtime can
    /// never disagree on how text becomes a key. The runtime query path (DictionaryService) does
    /// <c>StripQuotes → StripJoiners → ToLowerInvariant → NFC → Any2Ipe</c>; a headword does the same, after first removing
    /// the things a query never carries (HTML tags, a trailing homonym number).
    /// </summary>
    public static class LexiconKey
    {
        // Zero-width joiner / non-joiner: Any2Ipe classifies them Unknown and passes them through, so a key or
        // query that kept them would match nothing. Same set DictionaryService/MultiWordSearch strip. (SRCH-3)
        private static string StripJoiners(string s) => s.Replace("\u200C", string.Empty).Replace("\u200D", string.Empty);

        /// <summary>
        /// Remove the four curly quotes, U+2018, U+2019, U+201C and U+201D. The corpus writes a closing one inside a
        /// word (<c>bhavissat\u012b\u2019ti</c>); neither the search index nor any dictionary headword has one. (#1183)
        /// </summary>
        public static string StripCurlyQuotes(string s) =>
            s.Replace("\u2018", string.Empty).Replace("\u2019", string.Empty)
             .Replace("\u201C", string.Empty).Replace("\u201D", string.Empty);

        /// <summary>Remove every quote mark, curly or straight, from a dictionary query. (#1183)</summary>
        public static string StripQuotes(string s) =>
            StripCurlyQuotes(s).Replace("'", string.Empty).Replace("\"", string.Empty);

        private static readonly Regex TagRx = new("<[^>]+>", RegexOptions.Compiled);

        /// <summary>
        /// Reduce a headword to its plain text: strip HTML tags (some upstream sources wrap the name in markup),
        /// then decode HTML entities. Decoding AFTER the tag strip is deliberate — an entity-escaped headword
        /// like <c>N&amp;#257;ga</c> must become <c>Nāga</c> (else its key contains literal <c>&amp;#257;</c> and
        /// the entry is permanently unfindable), while genuine escaped text (<c>a &amp;lt; b</c>) is left as the
        /// literal it denotes rather than being re-interpreted as a tag. (fable MED-1)
        /// </summary>
        public static string StripHtml(string headword) =>
            string.IsNullOrEmpty(headword)
                ? headword
                : System.Net.WebUtility.HtmlDecode(TagRx.Replace(headword, string.Empty)).Trim();

        /// <summary>
        /// Split a trailing homonym number off a headword: <c>"Nāgita 1"</c> → (<c>"Nāgita"</c>, 1);
        /// <c>"Sāvatthī"</c> → (<c>"Sāvatthī"</c>, 0). A homonym marker is a final space-separated token that is a
        /// bare integer, or a hyphenated integer RANGE (<c>"Piyasutta 5-6"</c>, one entry covering homonyms 5–6,
        /// as DPPN publishes) — the first number is the sort homonym. NOT split: an interior number, a token with
        /// other non-digits, or a DOTTED sub-homonym like DPD's <c>"dhamma 1.01"</c> — this deliberately differs
        /// from <c>SqliteLemmaProvider.StripHomonym</c> (which allows dots) because the proper-name/import sources
        /// this serves publish plain integer markers; a dotted DPD-shaped source keeps its whole headword
        /// (harmless — still findable by prefix).
        /// </summary>
        public static (string Base, int Homonym) SplitHomonym(string headword)
        {
            if (string.IsNullOrEmpty(headword)) return (headword, 0);
            int sp = headword.LastIndexOf(' ');
            if (sp <= 0 || sp + 1 >= headword.Length) return (headword, 0);
            var m = HomonymTail.Match(headword[(sp + 1)..]);
            // TryParse, not Parse: an absurdly long all-digit run overflows int and falls back to (whole, 0).
            return m.Success && int.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int n)
                ? (headword[..sp].TrimEnd(), n)
                : (headword, 0);
        }

        // A final token that is a bare integer or a hyphenated integer range ("5" / "5-6"). The first number is
        // the sort homonym. A dotted token ("1.01") is not matched (see the doc above).
        private static readonly Regex HomonymTail = new(@"^(\d+)(?:-\d+)?$", RegexOptions.Compiled);

        /// <summary>
        /// The IPE lookup key for a headword base (homonym + HTML already removed). Mirrors the runtime query
        /// normalization exactly so keys and queries collate identically.
        /// </summary>
        public static string DeriveKey(string headwordBase) =>
            Any2Ipe.Convert(StripJoiners(headwordBase).ToLowerInvariant().Normalize(NormalizationForm.FormC));

        /// <summary>
        /// Normalize a runtime query the same way DictionaryService does, to compare against stored keys: quote
        /// marks go (#1183), as no headword has one. No HTML/homonym stripping — a query never carries those.
        /// </summary>
        public static string DeriveQueryKey(string query) =>
            string.IsNullOrEmpty(query)
                ? string.Empty
                : Any2Ipe.Convert(StripJoiners(StripQuotes(query)).ToLowerInvariant().Normalize(NormalizationForm.FormC));

        /// <summary>
        /// IPE <c>ḷ</c> (U+00EF) read as <c>l</c> (U+00E9), for MATCHING ONLY. (#933)
        ///
        /// <para><b>Not a claim that they are the same letter.</b> They are distinct phonemes in Pāli. What
        /// this reconciles is two editorial traditions: DPPN follows Malalasekera's PTS spelling while the
        /// corpus and DPD follow the Burmese/CST one, and the corpus itself disagrees - नाळन्द… occurs 102
        /// times against नालन्द…'s 24. Applied to a query and to a key alike, so it works in both
        /// directions.</para>
        ///
        /// <para>Lives here, beside <see cref="DeriveKey"/>, because two lookups need it - this library's
        /// <c>LexiconReader</c> and the flat-file <c>DictionaryIndex</c> - and a rule about WHICH codepoints
        /// fold is exactly the kind that drifts once it is written down twice. There is no combined ḷh
        /// codepoint in IPE, so a single-character replacement covers ḷh as well.</para>
        /// </summary>
        public static string FoldRetroflexL(string ipe) => ipe.Replace('\u00EF', '\u00E9');
    }
}
