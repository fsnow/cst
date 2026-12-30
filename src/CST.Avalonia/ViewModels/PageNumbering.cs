using System;
using System.Collections.Generic;
using CST.Navigation;

namespace CST.Avalonia.ViewModels
{
    /// <summary>
    /// What page-numbering systems a book actually carries, and how to present that.
    ///
    /// <para>#457 and #541 were the same missing fact seen from two sides: Go To <b>hid</b> systems a book
    /// does have, because it read the page numbers in effect at the current scroll position; the status bar
    /// <b>showed</b> systems the book does not have, because it composed all five unconditionally. Both are
    /// answered by <c>BookMarkers.Editions()</c> — the distinct <c>&lt;pb&gt;</c> editions parsed out of the
    /// book's XML, which depends on neither scroll position nor cache readiness.</para>
    ///
    /// <para><b>Absence is not a data gap.</b> Most of the corpus legitimately carries no PTS or Thai
    /// numbering — the VRI print set is 140 volumes and the extra-canonical texts were never published
    /// outside Myanmar. A blank <c>PTS:</c> field reads to a scholar as "the PTS page here is unknown", which
    /// is a different and wrong claim. Omitting the field says "not applicable", which is the true one.</para>
    /// </summary>
    public static class PageNumbering
    {
        /// <summary>
        /// The order Go To prefers the systems in. Not the status bar's: see <see cref="StatusOrder"/>.
        /// </summary>
        private static readonly PageEdition[] Order =
        {
            PageEdition.Vri, PageEdition.Myanmar, PageEdition.Pts, PageEdition.Thai, PageEdition.Other,
        };

        /// <summary>
        /// The status bar's items, in display order; null is the paragraph number. Also their priority: when the
        /// bar is too narrow they go from the end (#1181). [fsnow] "Let's change the order to Myanmar, Para, VRI,
        /// PTS, Thai, Other"
        ///
        /// <para>The labels are kept in one place deliberately. The format string this replaced was flagged in-code
        /// as temporary pending localization (#26); this is the seam that work replaces, so a localized build swaps
        /// this table rather than hunting an interpolated string.</para>
        /// </summary>
        private static readonly (PageEdition? Edition, string Label, string Abbreviation)[] StatusOrder =
        {
            (PageEdition.Myanmar, "Myanmar", "M "),
            (null, "Para", "\u00B6"),
            (PageEdition.Vri, "VRI", "V "),
            (PageEdition.Pts, "PTS", "P "),
            (PageEdition.Thai, "Thai", "T "),
            (PageEdition.Other, "Other", "O "),
        };

        // A book numbered by the app (#1193): its units are verses, or passages where some are prose.
        private const string VerseLabel = "Verse";
        private const string PassageLabel = "Passage";

        /// <summary>
        /// Whether <paramref name="edition"/> is one the book carries.
        ///
        /// <para><b><paramref name="editions"/> is nullable on purpose</b>, and null does NOT mean "none".
        /// It means the book's markers have not been built yet — the state #457's first symptom lived in,
        /// where Go To opened before the anchor cache resolved and greyed out every system on every book.
        /// Unknown answers <c>true</c>: offering a system that turns out to be empty costs the reader one
        /// failed lookup, while withholding one the book has leaves them no route in at all. When the two
        /// error directions are unequal, take the cheap one.</para>
        /// </summary>
        public static bool Has(IReadOnlyList<PageEdition>? editions, PageEdition edition)
        {
            if (editions is null) return true;
            for (int i = 0; i < editions.Count; i++)
                if (editions[i] == edition) return true;
            return false;
        }

        /// <summary>
        /// The navigation type Go To should open on.
        ///
        /// <para>Paragraph was the hardcoded default, and it is the <i>weakest</i> address in the corpus:
        /// paragraph numbers restart per sub-book in the 7 Multi volumes, so a bare number is ambiguous in
        /// 102 of 217 books (#447, #596). Where the book carries a page edition, prefer it — page numbers
        /// are unambiguous within a volume. Editions are offered in <see cref="Order"/>, so VRI wins when
        /// present, which is the numbering the reader is most likely holding.</para>
        /// </summary>
        public static NavigationType DefaultType(IReadOnlyList<PageEdition>? editions)
        {
            if (editions is null || editions.Count == 0) return NavigationType.Paragraph;

            foreach (var edition in Order)
                if (Has(editions, edition))
                    return ToNavigationType(edition);

            return NavigationType.Paragraph;
        }

        /// <summary>
        /// Whether Go To can offer <paramref name="type"/> for a book carrying <paramref name="editions"/>.
        ///
        /// <para>Paragraph is always offered: every book has paragraphs, which is why it is the fallback
        /// even though it is the weakest address. For the page systems this defers to <see cref="Has"/>,
        /// including its deliberate "unknown answers true" for a book whose markers are not built yet.</para>
        ///
        /// <para>Walks <see cref="Order"/> rather than carrying an inverse of
        /// <see cref="ToNavigationType"/>: a second switch would be a second thing to keep in step, and this
        /// one cannot drift from the table the rest of the class already uses.</para>
        /// </summary>
        public static bool Offers(IReadOnlyList<PageEdition>? editions, NavigationType type)
        {
            if (type == NavigationType.Paragraph) return true;

            foreach (var edition in Order)
                if (ToNavigationType(edition) == type)
                    return Has(editions, edition);

            return false;
        }

        /// <summary>
        /// The type Go To should open on, given what the reader last chose. (#844)
        ///
        /// <para><b>Choosing is not remembering.</b> A reader who works in PTS opens a book with no PTS
        /// pagination, and this returns the book's own default so the dialog is usable — but merely being
        /// shown a system is not evidence of anything, so this cannot be what updates the preference. It is
        /// a pure function of its two inputs and cannot mutate the preference, because it cannot see it.
        /// The caller decides what to record, after the reader has done something.</para>
        ///
        /// <para><b>[fsnow] settled what counts as "done something", and it is simpler than the guard an
        /// earlier version of this comment described:</b> <i>"'the dialog opened on something and you
        /// pressed OK'. That's not a thing. You wouldn't use a numbering system just because it opened to
        /// it."</i> Pressing OK means a page number was typed <i>in</i> that system, which is a use. So a
        /// fallback the reader actually navigates with is recorded, and rightly — what is not recorded is a
        /// fallback merely displayed.</para>
        ///
        /// <para><paramref name="preferred"/> null means the reader has never chosen — a first run, or a
        /// state file from before this existed — and falls through to <see cref="DefaultType"/>, which is
        /// exactly the behaviour that shipped before.</para>
        ///
        /// <para><b>The two functions disagree about a null <paramref name="editions"/>, on purpose.</b>
        /// <see cref="DefaultType"/> reads it pessimistically and answers Paragraph — with nothing known,
        /// pick the address every book has. <see cref="Offers"/> reads it optimistically and answers
        /// available — see <see cref="Has"/> for why. So during the brief window before a book's markers
        /// are built, this honours the preference rather than falling back, and the reader can get an
        /// anchor for a system the book turns out to lack. That costs one failed lookup, which is the same
        /// trade <see cref="Has"/> already makes deliberately, and it is preferable to overriding a
        /// standing choice on a technicality of load order. Recorded because the asymmetry is real and
        /// neither function used to mention the other.</para>
        /// </summary>
        public static NavigationType Resolve(NavigationType? preferred, IReadOnlyList<PageEdition>? editions)
            => preferred is { } want && Offers(editions, want) ? want : DefaultType(editions);

        /// <summary>Maps an edition to the Go To navigation type that addresses it.</summary>
        public static NavigationType ToNavigationType(PageEdition edition) => edition switch
        {
            PageEdition.Vri => NavigationType.VriPage,
            PageEdition.Myanmar => NavigationType.MyanmarPage,
            PageEdition.Pts => NavigationType.PtsPage,
            PageEdition.Thai => NavigationType.ThaiPage,
            PageEdition.Other => NavigationType.OtherPage,
            _ => NavigationType.Paragraph,
        };

        /// <summary>
        /// The status bar's references: only the systems this book carries, each with its page at the current
        /// position, and the paragraph number.
        ///
        /// <para>The paragraph number is always shown. #684 removed it on the strength of an old code comment
        /// calling it "for debugging"; that was not the maintainer's decision, and he had it restored: "I missed
        /// this in testing until now. We need to put that back." (fsnow, 2026-10-11). Which books should drop
        /// it, because their paragraph numbers do not address a unique place, is open under #422.</para>
        ///
        /// <para>A book whose markers are not built yet (<paramref name="editions"/> null) shows every
        /// system, matching <see cref="Has"/> — the alternative is a status bar that flickers from empty to
        /// populated on load, which reads as a fault.</para>
        /// </summary>
        /// <param name="pageFor">The page currently in effect for an edition, as the reader reports it.
        /// <c>"*"</c> means no page of that edition is in effect at this scroll position — a real state
        /// (above the first page break, say), distinct from the book not having the edition at all.</param>
        /// <param name="paragraph">The paragraph number at the current position, as the reader reports it.</param>
        /// <param name="verse">In a book with neither paragraph numbers nor page breaks, the verse the app
        /// numbers the current position by, "312" or "2.14"; null in every other book, which shows no such
        /// field. Shown after the paragraph field, which stays. (#1193)</param>
        /// <param name="passages">The book's units include prose, so they are called passages, not verses.</param>
        public static IReadOnlyList<StatusField> StatusFields(
            IReadOnlyList<PageEdition>? editions,
            Func<PageEdition, string> pageFor,
            string paragraph,
            string? verse = null,
            bool passages = false)
        {
            var fields = new List<StatusField>();
            foreach (var (edition, label, abbreviation) in StatusOrder)
            {
                if (edition is { } e && !Has(editions, e)) continue;
                var value = edition is { } shown ? pageFor(shown) : paragraph;
                fields.Add(new StatusField(label + ": " + value, abbreviation + value));
                if (edition is null && verse is not null)
                {
                    var unit = passages ? PassageLabel : VerseLabel;
                    fields.Add(new StatusField(unit + ": " + verse, unit + " " + verse, DropsLast: true));
                }
            }
            return fields;
        }
    }
}
