using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CST.Search
{
    /// <summary>One numbered unit of a book placed by <see cref="GeneratedVerses"/>: a verse, or a prose paragraph.</summary>
    /// <param name="Chapter">The chapter it is counted in, 1-based by heading order; 0 where the book is counted
    /// as one run.</param>
    /// <param name="Number">Its number within <paramref name="Chapter"/>.</param>
    /// <param name="Start">The character position of the <c>&lt;p&gt;</c> that opens it, in the decoded XML.</param>
    /// <param name="End">Just past the <c>&lt;/p&gt;</c> that closes it.</param>
    /// <param name="ParagraphIndex">The 0-based index of its opening <c>&lt;p&gt;</c> among every
    /// <c>&lt;p&gt;</c> element of the book, in document order: where the reader puts its anchor.</param>
    public sealed record GeneratedVerse(int Chapter, int Number, int Start, int End, int ParagraphIndex);

    /// <summary>
    /// Verse numbers for a book that has neither paragraph numbers nor page breaks, so that the reader can say
    /// where in it the user is and the Assistant can cite a passage of it. Worked out from the XML each time
    /// the book is read; nothing is written into the corpus. (#1193)
    ///
    /// <para><b>[fsnow, 2026-12-06]</b>, choosing between numbering in the app and synthetic page markers in the
    /// corpus: <i>"verse numbers generated in the app"</i>, and <i>"I will defer the details of numbering to
    /// you."</i> So the scheme below is an agent's [suggestion], not his.</para>
    ///
    /// <para>[observed, 2026-12-06] Two corpus books qualify: e0608n (Buddhaguṇagāthāvalī, about 1,225
    /// verses) and e0701n (Cūḷaganthavaṃsa, five chapters of verse and prose).</para>
    ///
    /// <para><b>The scheme</b>:</para>
    /// <list type="bullet">
    /// <item><b>Printed numbers win.</b> Where the book's verses end with a printed number between double dandas (U+0965), as "1" is printed at the end of verse 1, those
    /// numbers are used and the units are verses. e0608n prints them on 1,225 of its verses. A verse there runs
    /// from the line after the previous verse's end to the line carrying its number, which follows the print
    /// rather than the markup: three of its lines marked as a verse's last line are mid-verse, and one verse's
    /// number sits on a line marked as a first line. A verse that ends in a double danda without a number (an opening or
    /// closing stanza) is not numbered.</item>
    /// <item><b>Otherwise the app counts</b>, in document order: each verse (a run of <c>gatha…</c> lines
    /// ending at <c>gathalast</c> or <c>gathacentrelast</c>) is one unit, and so is each prose paragraph. One counter rather than one for
    /// verse and one for prose, so a citation range is one run of numbers. Where any unit is prose the units
    /// are called passages, since calling a prose paragraph a verse would be false; where all are verse, verses.
    /// e0701n's are passages.</item>
    /// <item><b>By chapter where there are chapters.</b> A book with two or more chapter headings is counted
    /// per chapter ("chapter 2, passage 14"); one with fewer, as one run ("verse 312"). Units before the
    /// first heading are counted in the first chapter.</item>
    /// </list>
    /// </summary>
    public sealed class GeneratedVerses
    {
        private static readonly Regex ParagraphRx = new(
            "<p(?=[\\s>/])([^>]*)>(.*?)</p>", RegexOptions.Compiled | RegexOptions.Singleline);
        private static readonly Regex RendRx = new("rend\\s*=\\s*\"([^\"]*)\"", RegexOptions.Compiled);
        private static readonly Regex TagRx = new("<[^>]*>", RegexOptions.Compiled);

        // A printed verse number closing a line: digits (Devanagari or ASCII) and a double danda, as the line ends.
        private static readonly Regex PrintedNumberRx = new(
            "([\\u0966-\\u096F0-9]+)\\s*\\u0965\\s*$", RegexOptions.Compiled);

        private const char DoubleDanda = '\u0965';

        private static readonly HashSet<string> VerseRends = new(StringComparer.Ordinal)
            { "gatha1", "gatha2", "gatha3", "gathalast", "gathacentrelast" };
        private static readonly HashSet<string> ProseRends = new(StringComparer.Ordinal)
            { "bodytext", "indent", "unindented", "hangnum" };

        private readonly List<GeneratedVerse> _units;

        // Verses the print leaves unnumbered (e0608n's opening stanza and two-verse coda), as (Start, End)
        // spans: they get no number, but a citation of a window that holds them says so.
        private readonly List<(int Start, int End)> _unnumbered;

        private GeneratedVerses(List<GeneratedVerse> units, bool printed, bool allVerse, bool chaptered,
            List<(int Start, int End)>? unnumbered = null)
        {
            _units = units;
            _unnumbered = unnumbered ?? new List<(int, int)>();
            Printed = printed;
            AllVerse = allVerse;
            Chaptered = chaptered;
        }

        /// <summary>Every unit, in document order.</summary>
        public IReadOnlyList<GeneratedVerse> Units => _units;

        /// <summary>The numbers are the book's own printed verse numbers, not the app's count.</summary>
        public bool Printed { get; }

        /// <summary>Every unit is a verse: the units are called verses, otherwise passages.</summary>
        public bool AllVerse { get; }

        /// <summary>Numbers restart per chapter, and a reference carries the chapter.</summary>
        public bool Chaptered { get; }

        /// <summary>"verse" or "passage".</summary>
        public string UnitName => AllVerse ? "verse" : "passage";

        /// <summary>The prefix of the HTML anchor the reader puts at each unit; see <see cref="AnchorName"/>.
        /// Lower case and hyphenated, so the page script's page (<c>V…</c>, <c>M…</c>), paragraph
        /// (<c>para…</c>) and chapter (<c>[a-z]+\d+(_\d+)*</c>) collectors never take it for one of theirs.</summary>
        public const string AnchorPrefix = "cstverse-";

        /// <summary>
        /// The numbering of <paramref name="xml"/>, or null where it has no unit to number. Called only for a
        /// book with neither paragraph numbers nor page breaks (<see cref="BookMarkers.Verses"/>).
        /// </summary>
        public static GeneratedVerses? Build(string xml)
        {
            var lines = new List<(int Index, string Rend, int Start, int End, string Text)>();
            int index = 0;
            foreach (Match m in ParagraphRx.Matches(xml))
            {
                var rend = RendRx.Match(m.Groups[1].Value) is { Success: true } r ? r.Groups[1].Value : "";
                var text = TagRx.Replace(m.Groups[2].Value, "").Trim();
                lines.Add((index++, rend, m.Index, m.Index + m.Length, text));
            }

            int headings = lines.Count(l => l.Rend == "chapter");
            bool chaptered = headings >= 2;
            var chapterOf = new int[lines.Count];
            int chapter = 0;
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Rend == "chapter") chapter++;
                chapterOf[i] = chaptered ? Math.Max(1, chapter) : 0;
            }

            var unnumbered = new List<(int Start, int End)>();
            var printed = PrintedUnits(lines, chapterOf, unnumbered);
            if (printed is not null)
                return new GeneratedVerses(printed, printed: true, allVerse: true, chaptered, unnumbered);

            var counted = CountedUnits(lines, chapterOf, out bool anyProse);
            return counted.Count == 0
                ? null
                : new GeneratedVerses(counted, printed: false, allVerse: !anyProse, chaptered);
        }

        // The printed numbering, or null where the book does not print one: fewer than half of its verse
        // endings carry a number, or the numbers do not climb within a chapter.
        private static List<GeneratedVerse>? PrintedUnits(
            List<(int Index, string Rend, int Start, int End, string Text)> lines, int[] chapterOf,
            List<(int Start, int End)> unnumbered)
        {
            var units = new List<GeneratedVerse>();
            int endings = 0;
            (int Start, int Index)? open = null;
            var last = new Dictionary<int, int>();

            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (!VerseRends.Contains(line.Rend))
                {
                    open = null;
                    continue;
                }

                open ??= (line.Start, line.Index);
                if (line.Text.Length == 0 || line.Text[^1] != DoubleDanda) continue;

                endings++;
                if (PrintedNumberRx.Match(line.Text) is { Success: true } m
                    && int.TryParse(Digits(m.Groups[1].Value), out int number))
                {
                    int ch = chapterOf[i];
                    if (last.TryGetValue(ch, out int previous) && number <= previous) return null;
                    last[ch] = number;
                    units.Add(new GeneratedVerse(ch, number, open.Value.Start, line.End, open.Value.Index));
                }
                else
                {
                    unnumbered.Add((open.Value.Start, line.End));
                }
                open = null;
            }

            return endings > 0 && units.Count * 2 >= endings ? units : null;
        }

        private static List<GeneratedVerse> CountedUnits(
            List<(int Index, string Rend, int Start, int End, string Text)> lines, int[] chapterOf,
            out bool anyProse)
        {
            anyProse = false;
            var units = new List<GeneratedVerse>();
            int counter = 0, counting = -1;
            (int Start, int Index, int Chapter)? open = null;
            int openEnd = 0;

            void Add(int ch, int start, int end, int paragraphIndex)
            {
                if (ch != counting)
                {
                    counting = ch;
                    counter = 0;
                }
                units.Add(new GeneratedVerse(ch, ++counter, start, end, paragraphIndex));
            }

            void Close()
            {
                if (open is { } o) Add(o.Chapter, o.Start, openEnd, o.Index);
                open = null;
            }

            for (int i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                if (VerseRends.Contains(line.Rend))
                {
                    open ??= (line.Start, line.Index, chapterOf[i]);
                    openEnd = line.End;
                    if (line.Rend is "gathalast" or "gathacentrelast") Close();
                    continue;
                }

                Close();
                if (ProseRends.Contains(line.Rend))
                {
                    anyProse = true;
                    Add(chapterOf[i], line.Start, line.End, line.Index);
                }
            }
            Close();
            return units;
        }

        private static string Digits(string s)
        {
            var chars = s.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
                if (chars[i] >= '\u0966' && chars[i] <= '\u096F') chars[i] = (char)('0' + (chars[i] - '\u0966'));
            return new string(chars);
        }

        /// <summary>The unit with this number, or null. <paramref name="chapter"/> is ignored where the book is
        /// counted as one run.</summary>
        public GeneratedVerse? Find(int number, int chapter = 0)
        {
            int ch = Chaptered ? chapter : 0;
            foreach (var u in _units)
                if (u.Number == number && u.Chapter == ch) return u;
            return null;
        }

        /// <summary>The number as the status bar shows it and the anchor carries it: "312", or "2.14" for
        /// chapter 2, number 14.</summary>
        public string Label(GeneratedVerse unit) => Chaptered ? $"{unit.Chapter}.{unit.Number}" : $"{unit.Number}";

        /// <summary>The HTML anchor name the reader gives a unit: <see cref="AnchorPrefix"/> + its label.</summary>
        public string AnchorName(GeneratedVerse unit) => AnchorPrefix + Label(unit);

        /// <summary>
        /// The readout the page script gives above the first verse anchor: the headings and any unnumbered
        /// opening stanza. A reading window there opens at the start of the book, not at the first verse, so the
        /// stanza is in it. The status bar still shows the first verse. (#1193)
        /// </summary>
        public const string BeforeFirstLabel = "0";

        /// <summary>
        /// A status-bar label, "312" or "2.14", as a chapter and a number. The chapter is 0 for "312".
        /// <see cref="BeforeFirstLabel"/> parses as chapter 0, number 0: before the first unit.
        /// </summary>
        public static bool TryParseLabel(string? label, out int chapter, out int number)
        {
            chapter = 0;
            number = 0;
            if (string.IsNullOrEmpty(label) || label == "*") return false;
            if (label == BeforeFirstLabel) return true;

            var dot = label.IndexOf('.');
            if (dot < 0) return int.TryParse(label, out number) && number > 0;

            return int.TryParse(label[..dot], out chapter) && chapter > 0
                && int.TryParse(label[(dot + 1)..], out number) && number > 0;
        }

        /// <summary>One unit by name: "verse 312", or "chapter 2, passage 14".</summary>
        public string Name(GeneratedVerse unit) =>
            Chaptered ? $"chapter {unit.Chapter}, {UnitName} {unit.Number}" : $"{UnitName} {unit.Number}";

        /// <summary>
        /// The citation for the text between two positions: the units it overlaps. Never null, so a window of
        /// such a book is never cited as a paragraph or as "start of book". (#1193)
        ///
        /// <para><b>A range only where the numbers run straight through</b>, #914's rule for paragraphs: a range
        /// is a claim about everything between its ends. A window that crosses a chapter, where the count
        /// restarts, names both ends and says it is not a continuous range.</para>
        ///
        /// <para><b>Unnumbered verses at either edge are counted</b>: "1 unnumbered verse before verses 1-28",
        /// "verse 1225 and 2 unnumbered verses after it". A window that overlaps no unit is placed by its
        /// neighbour: "2 unnumbered verses after verse 1225", "before verse 1" (a heading alone).</para>
        ///
        /// <para>Numbers the app counted carry "(numbered by the app)": they appear nowhere in the text, and a
        /// reader looking for "14" on the page would otherwise conclude the citation is wrong.</para>
        /// </summary>
        public string Describe(int start, int end)
        {
            // Overlap is judged on the text, not on the closing tag: a window paged on past a verse opens just
            // after its final danda, in front of its </p>, and holds none of it.
            var covered = _units.Where(u => u.Start < end && TextEnd(u.End) > start).ToList();
            string text;

            if (covered.Count == 0)
            {
                int inside = _unnumbered.Count(v => v.Start < end && TextEnd(v.End) > start);
                var previous = _units.LastOrDefault(u => TextEnd(u.End) <= start);
                var lead = inside > 0 ? Unnumbered(inside) + " " : "";
                text = previous is not null
                    ? $"{lead}after {Name(previous)}"
                    : $"{lead}before {Name(_units[0])}";
            }
            else
            {
                var first = covered[0];
                var last = covered[^1];
                bool contiguous = true;
                for (int i = 1; i < covered.Count; i++)
                    if (covered[i].Chapter != covered[i - 1].Chapter || covered[i].Number != covered[i - 1].Number + 1)
                        contiguous = false;

                if (covered.Count == 1)
                    text = Name(first);
                else if (!contiguous)
                    text = $"{Name(first)} through {Name(last)}, not a continuous range";
                else
                {
                    var range = $"{UnitName}s {first.Number}-{last.Number}";
                    text = Chaptered ? $"chapter {first.Chapter}, {range}" : range;
                }

                int before = _unnumbered.Count(v => v.Start < end && TextEnd(v.End) > start && v.End <= first.Start);
                int after = _unnumbered.Count(v => v.Start < end && TextEnd(v.End) > start && v.Start >= last.End);
                if (before > 0) text = $"{Unnumbered(before)} before {text}";
                if (after > 0) text = $"{text} and {Unnumbered(after)} after {(covered.Count == 1 ? "it" : "them")}";
            }

            return Printed ? text : text + " (numbered by the app)";
        }

        // Where a unit's text ends: before the </p> its span closes with.
        private static int TextEnd(int end) => end - "</p>".Length;

        private static string Unnumbered(int n) => n == 1 ? "1 unnumbered verse" : $"{n} unnumbered verses";
    }
}
