using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using Lucene.Net.Analysis;
using Lucene.Net.Analysis.TokenAttributes;
using Lucene.Net.Util;
using CST.Conversion;

namespace CST
{
    public class DevaXmlTokenizer : Tokenizer
    {
        /// <summary>
        /// The version of the terms this tokenizer writes for a given text. Raise it with any change that gives
        /// existing books different terms or offsets: the index records it, and the app rebuilds an index that
        /// has another one (IndexIpeStamp).
        /// <para>History. 1: indexes that record no tokenizer version. 2: hyphens are dropped from inside a word
        /// (#1172, 2027-01).</para>
        /// </summary>
        public const int Version = 2;

        private StringBuilder text = null!;

        // this is the index into the book string
        private int pos;

        private ImmutableHashSet<char> wordChars = null!;

        // this tokenizer generates three attributes:
        // term offset, positionIncrement and type
        private ICharTermAttribute termAtt = null!;
        private IOffsetAttribute offsetAtt = null!;
        private IPositionIncrementAttribute posIncrAtt = null!;
        private ITypeAttribute typeAtt = null!;

        /// <summary>
        /// Creates a new instance of the <see cref="DevaXmlTokenizer"/>.  Attaches
        /// the <paramref name="input"/> to the newly created JFlex-generated (then ported to .NET) scanner.
        /// </summary>
        /// <param name="matchVersion"> Lucene compatibility version - See <see cref="DevaXmlTokenizer"/> </param>
        /// <param name="input"> The input reader
        public DevaXmlTokenizer(LuceneVersion matchVersion, TextReader input)
            : base(input)
        {
            //Init(input);
            InitInstance();
        }

        /// <summary>
        /// Creates a new <see cref="DevaXmlTokenizer"/> with a given <see cref="AttributeSource.AttributeFactory"/> 
        /// </summary>
        public DevaXmlTokenizer(LuceneVersion matchVersion, AttributeFactory factory, TextReader input)
            : base(factory, input)
        {
            //Init(input);
            InitInstance();
        }

        private void InitInstance()
        {
            termAtt = AddAttribute<ICharTermAttribute>();
            posIncrAtt = AddAttribute<IPositionIncrementAttribute>();
            offsetAtt = AddAttribute<IOffsetAttribute>();
            typeAtt = AddAttribute<ITypeAttribute>();

            HashSet<char> tempHashSet = new HashSet<char>
            {
                '\x0902', // niggahita

                // independent vowels
                '\x0905', // a
                '\x0906', // aa
                '\x0907', // i
                '\x0908', // ii
                '\x0909', // u
                '\x090A', // uu
                '\x090F', // e
                '\x0913', // o

                // velar stops
                '\x0915', // ka
                '\x0916', // kha
                '\x0917', // ga
                '\x0918', // gha
                '\x0919', // n overdot a

                // palatal stops
                '\x091A', // ca
                '\x091B', // cha
                '\x091C', // ja
                '\x091D', // jha
                '\x091E', // n(tilde)a

                // retroflex stops
                '\x091F', // t underdot a
                '\x0920', // t underdot ha
                '\x0921', // d underdot a
                '\x0922', // d underdot ha
                '\x0923', // n underdot a

                // dental stops
                '\x0924', // ta
                '\x0925', // tha
                '\x0926', // da
                '\x0927', // dha
                '\x0928', // na

                // labial stops
                '\x092A', // pa
                '\x092B', // pha
                '\x092C', // ba
                '\x092D', // bha
                '\x092E', // ma

                // liquids, fricatives, etc.
                '\x092F', // ya
                '\x0930', // ra
                '\x0932', // la
                '\x0935', // va
                '\x0938', // sa
                '\x0939', // ha
                '\x0933', // l underdot a

                // dependent vowel signs
                '\x093E', // aa
                '\x093F', // i
                '\x0940', // ii
                '\x0941', // u
                '\x0942', // uu
                '\x0947', // e
                '\x094B', // o

                // Sanskrit letters added to IPE (#1049). Without them a word containing one would be split
                // at that letter and its pieces indexed as separate words.
                '\x0903', // visarga
                '\x090B', // vocalic r
                '\x0910', // ai
                '\x0914', // au
                '\x0936', // palatal sa
                '\x0937', // retroflex sa
                '\x0943', // vocalic r sign
                '\x0948', // ai sign
                '\x094C', // au sign

                '\x094D', // virama
                '\x200C', // ZWNJ (ignore)
                '\x200D', // ZWJ (ignore)

                '-', // hyphen, which only makes a compound clearer (#1172); dropped below
                '\x2019', // right single quote (in words ending in (quote)ti or (quote)nti
                '\x201D', // right double quote, the same use: the Suttamālā (e0814n) closes quotations with it ("...(quote)ti")
                '_' // placeholder for <hi rend="bold"> and </hi>, which can occur inside words
            };
            wordChars = tempHashSet.ToImmutableHashSet<char>();
        }

        /// <summary>
        /// Buffers the whole document from the current reader (<c>m_input</c>) and strips XML/non-token
        /// characters. Lucene calls this at the start of every token stream — i.e. once per book — so the
        /// per-document state lives entirely on the tokenizer instance, with nothing shared through the
        /// analyzer. (SRCH-14)
        /// </summary>
        public override void Reset()
        {
            base.Reset(); // makes m_input the active reader (the one passed to the ctor or SetReader)
            text = new StringBuilder(m_input.ReadToEnd());
            FirstPass();
            pos = 0;
        }

        /// <summary>
        /// Removes XML and non-token characters from the document, replacing with spaces.
        /// Does not change the offsets of valid tokens.
        /// </summary>
        private void FirstPass()
        {
			string openHiBold = "<hi rend=\"bold\">";
			string closeHiBold = "</hi>";
			string str = text.ToString();
			str = str.Replace(openHiBold, "".PadRight(openHiBold.Length, '_'));
			str = str.Replace(closeHiBold, "".PadRight(closeHiBold.Length, '_'));
			text = new StringBuilder(str);

			bool inXml = false;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '<')
                {
                    inXml = true;
                    text[i] = ' ';
                }
                else if (text[i] == '>')
                {
                    inXml = false;
                    text[i] = ' ';
                }
                else if (inXml)
                {
                    text[i] = ' ';
                }
                else if (wordChars.Contains(text[i]) == false)
                {
                    text[i] = ' ';
                }
            }
        }

        /// <summary>
        /// Sets attributes of the next token in the stream and returns true, or false at EOS.
        /// </summary>
        /// <returns>True if there was another token</returns>
        public override sealed bool IncrementToken()
        {
            ClearAttributes();

            while (true)
            {
                if (pos >= text.Length)
                {
                    return false;
                }

                // advance to a deva char
                while (pos < text.Length && wordChars.Contains(text[pos]) == false)
                    pos++;

                if (pos >= text.Length)
                {
                    return false;
                }

                int startPos = pos;
                string token = "";
                while (pos < text.Length && wordChars.Contains(text[pos]))
                {
                    token += text[pos];
                    pos++;
                }

                string foo = token;

                // chop off leading underscores and hyphens and change the start offset
                // (StringComparison.Ordinal so ZWJ/ZWNJ in the token can't be treated as
                // ignorable by the current culture/ICU — indexing must be locale-independent)
                while (token.StartsWith("_", StringComparison.Ordinal) || token.StartsWith("-", StringComparison.Ordinal))
                {
                    token = token.Substring(1);
                    startPos++;
                }

                // endOffset is EXCLUSIVE (standard Lucene convention): the index one past the token's
                // last source char. After the accumulation loop above, `pos` already points one past
                // the last char, so endPos = pos. (Previously `pos - 1` stored an INCLUSIVE end offset,
                // which made single-source-char tokens like "ca" = च zero-width [start == end]; search
                // then discarded them, so any multi-word query containing one returned nothing — #53.)
                int endPos = pos;
                // chop off any final hyphens, closing quotes or underscores and shrink the end
                // offset accordingly (endPos-- keeps the exclusive end of the shortened token).
                // StringComparison.Ordinal so a trailing ZWJ/ZWNJ can't make the current
                // culture/ICU match (and then trim) the wrong char — indexing must be deterministic.
                while (token.EndsWith("-", StringComparison.Ordinal) || token.EndsWith("\x2019", StringComparison.Ordinal)
                       || token.EndsWith("\x201D", StringComparison.Ordinal) || token.EndsWith("_", StringComparison.Ordinal))
                {
                    token = token.Substring(0, token.Length - 1);
                    endPos--;
                }

                // remove quotes and hyphens from within the token, but don't change the end offset.
                // [fsnow, 2026-12-02] "hyphen should be treated like intra-word quotes" (#1172)
                token = token.Replace("\x2019", "").Replace("\x201D", "").Replace("-", "");

                // remove underscores from within the token, but don't change the offsets
                token = token.Replace("_", "");

                token = token.Trim();

                if (token.Length > 0)
                {
                    // We store the token in IPE, "Ideal Pali Encoding".
                    // The offsets are of the original Devanagari word, because we
                    // need those to be correct for search term highlighting
                    string ipeToken = Deva2Ipe.Convert(token);

                    termAtt.SetEmpty();
                    termAtt.Append(ipeToken);
                    termAtt.Length = ipeToken.Length;
                    //termAtt.Length = endPos - startPos + 1;

                    typeAtt.Type = "<ALPHANUM>";

                    posIncrAtt.PositionIncrement = 1;

                    offsetAtt.SetOffset(startPos, endPos);

                    return true;
                }
            }
        }
    }
}
