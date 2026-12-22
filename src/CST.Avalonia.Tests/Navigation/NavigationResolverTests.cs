using System;
using System.Collections.Generic;
using System.Linq;
using CST;
using CST.Navigation;
using Xunit;

namespace CST.Avalonia.Tests.Navigation
{
    /// <summary>
    /// Unit tests for the pure-logic navigation core (#187 / AI_INTEGRATION.md §4.1). Uses the real book
    /// catalog (Books.Inst is an in-memory, hardcoded catalog — no XML/IO) for book resolution + BookType,
    /// and a hand-built fake anchor catalog to exercise range-validation and disambiguation.
    /// </summary>
    public class NavigationResolverTests
    {
        private static readonly Books Catalog = Books.Inst;

        private static Book NonMultiBook() =>
            Catalog.First(b => b.BookType != BookType.Multi && !string.IsNullOrEmpty(b.FileName));

        private static Book MultiBook() =>
            Catalog.First(b => b.BookType == BookType.Multi);

        private static NavigationResolver Resolver(IAnchorCatalog? catalog = null) =>
            new NavigationResolver(Catalog, catalog);

        // --- book resolution -------------------------------------------------

        [Fact]
        public void UnknownBook_returns_UnknownBook()
        {
            var r = Resolver().Resolve(new NavigationRequest("no-such-book.xml", new NavigationReference.WholeBook()));
            Assert.Equal(NavigationStatus.UnknownBook, r.Status);
        }

        [Fact]
        public void FileName_match_is_case_insensitive()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName.ToUpperInvariant(), new NavigationReference.WholeBook()));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal(b.FileName, r.Target!.BookFileName);
        }

        [Fact]
        public void WholeBook_resolves_to_empty_anchor()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.WholeBook()));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("", r.Target!.Anchor);
        }

        // --- paragraphs ------------------------------------------------------

        [Fact]
        public void Paragraph_nonMulti_builds_para_anchor()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(123)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para123", r.Target!.Anchor);
        }

        [Fact]
        public void Paragraph_zero_or_negative_is_InvalidReference()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(0)));
            Assert.Equal(NavigationStatus.InvalidReference, r.Status);
        }

        [Fact]
        public void Paragraph_multi_without_code_and_no_catalog_is_InvalidReference()
        {
            var b = MultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(5)));
            Assert.Equal(NavigationStatus.InvalidReference, r.Status);
        }

        [Fact]
        public void Paragraph_multi_with_explicit_code_builds_suffixed_anchor()
        {
            var b = MultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(5, "an5")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para5_an5", r.Target!.Anchor);
            Assert.Contains("an5", r.Target!.NormalizedReference);
        }

        [Fact]
        public void Paragraph_multi_single_catalog_code_is_auto_suffixed()
        {
            var b = MultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { new ParagraphAnchor(5, "an5") });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(5)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para5_an5", r.Target!.Anchor);
        }

        [Fact]
        public void Paragraph_multi_multiple_catalog_codes_is_Ambiguous_with_candidates()
        {
            var b = MultiBook();
            var cat = new FakeCatalog(b.FileName,
                paragraphs: new[] { new ParagraphAnchor(5, "an5"), new ParagraphAnchor(5, "an6") });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(5)));
            Assert.Equal(NavigationStatus.AmbiguousReference, r.Status);
            Assert.Equal(2, r.Candidates!.Count);
            Assert.Contains(r.Candidates!, c => c.Anchor == "para5_an5");
            Assert.Contains(r.Candidates!, c => c.Anchor == "para5_an6");
        }

        [Fact]
        public void Paragraph_nonMulti_missing_in_catalog_is_OutOfRange()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { new ParagraphAnchor(1, null) });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(999)));
            Assert.Equal(NavigationStatus.ReferenceOutOfRange, r.Status);
        }

        // --- pages -----------------------------------------------------------

        [Fact]
        public void Page_with_volume_builds_padded_anchor()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Page(PageEdition.Vri, 50, 2)));
            Assert.Equal("V2.0050", r.Target!.Anchor);
        }

        [Fact]
        public void A_page_in_a_named_text_builds_the_anchor_that_names_it()
        {
            // The id the XSL gives a page marker inside a book div, {ed}{n}_{div}: the bare name is the first text's.
            // (#1229)
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(
                b.FileName, new NavigationReference.Page(PageEdition.Myanmar, 100, 0, "abh2a")));
            Assert.Equal("M0.0100_abh2a", r.Target!.Anchor);
        }

        [Fact]
        public void Page_without_volume_asks_for_one_rather_than_guessing_zero()
        {
            // Volume 0 used to be assumed here. On a multi-volume book that produces a DEAD anchor which reports
            // Resolved and then silently fails to scroll — the worst kind of failure. Without a catalog we cannot
            // tell the cases apart, so ask. Note 0 is NOT a safe fallback to suggest: most single-FILE books
            // still carry a print-set volume (s0101m.mul is volume 1), so the caller must supply the volume from
            // the reference itself. (#314)
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Page(PageEdition.Myanmar, 7)));
            Assert.Equal(NavigationStatus.InvalidReference, r.Status);
            Assert.Contains("needs a volume", r.Message);
        }

        [Fact]
        public void An_explicit_volume_still_works_without_a_catalog_but_is_not_validated()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(
                b.FileName, new NavigationReference.Page(PageEdition.Myanmar, 7, Volume: 0)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("M0.0007", r.Target!.Anchor);
            // The assertion this test is NAMED for: nothing checked that M0.0007 exists, so it must not claim
            // to be validated. Without this line the page path stamped validated:true on an unchecked anchor —
            // the exact lie Validated exists to prevent. (fable HIGH-1)
            Assert.False(r.Target.Validated);
        }

        [Fact]
        public void A_page_validated_by_the_catalog_is_marked_validated()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, pages: new[] { new PageAnchor(PageEdition.Pts, 3, 42) });
            var r = Resolver(cat).Resolve(new NavigationRequest(
                b.FileName, new NavigationReference.Page(PageEdition.Pts, 42, Volume: 3)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.True(r.Target!.Validated);
        }

        [Fact]
        public void A_sub_book_code_matches_case_insensitively_and_emits_the_catalog_casing()
        {
            // The reader looks anchors up in the DOM case-SENSITIVELY, so matching leniently is only safe if we
            // then emit the catalog's (== the XML's) casing rather than the caller's. (#314)
            var b = MultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { new ParagraphAnchor(5, "an5") });
            var r = Resolver(cat).Resolve(new NavigationRequest(
                b.FileName, new NavigationReference.Paragraph(5, "AN5")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para5_an5", r.Target!.Anchor);
            Assert.True(r.Target.Validated);
        }

        [Fact]
        public void A_chapter_id_matches_case_insensitively_and_emits_the_catalog_casing()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, chapterIds: new[] { "dn1" });
            var r = Resolver(cat).Resolve(new NavigationRequest(
                b.FileName, new NavigationReference.Chapter("DN1")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("dn1", r.Target!.Anchor);
            Assert.True(r.Target.Validated);
        }

        [Fact]
        public void An_uncoded_paragraph_in_a_multi_book_resolves_to_a_bare_anchor()
        {
            // vin02t.tik is a Multi book whose 654 paragraphs carry NO book-div id, so BookCodesFor is empty for
            // every one of them. Treating "no codes" as "no paragraph" made every vin02t paragraph unreachable;
            // the bare paraN anchor is what the XSL emits and is real. (#314)
            var b = MultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { new ParagraphAnchor(5, null) });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(5)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para5", r.Target!.Anchor);
            Assert.True(r.Target.Validated);
        }

        [Fact]
        public void A_missing_paragraph_in_a_multi_book_is_still_out_of_range()
        {
            // The other side of the fallthrough: absent codes must not become a blanket "resolve anyway".
            var b = MultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { new ParagraphAnchor(5, null) });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(99)));
            Assert.Equal(NavigationStatus.ReferenceOutOfRange, r.Status);
        }

        [Fact]
        public void Resolved_without_a_catalog_is_not_marked_validated()
        {
            // The contract is "callers inspect Status, never guess" — but Status alone said nothing about
            // whether the anchor actually EXISTS. Degraded (catalog-free) results must be distinguishable. (#314)
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(99999)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.False(r.Target!.Validated);
            Assert.False(r.IsValidated);
        }

        [Fact]
        public void Catalog_validated_results_are_marked_validated()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { new ParagraphAnchor(5, null) });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(5)));
            Assert.True(r.Target!.Validated);
            Assert.True(r.IsValidated);
        }

        [Fact]
        public void A_raw_anchor_is_never_marked_validated()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { new ParagraphAnchor(5, null) });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.RawAnchor("V9.9999")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.False(r.Target!.Validated);   // arbitrary strings cannot be checked against a typed catalog
        }

        // --- sections (#447) ---------------------------------------------------
        // A printed paragraph number repeats within a book wherever the print restarts its numbering per section.
        // [fsnow, 2026-11-21] accepted "emit the deepest, accept any level that's unique". This replaces the
        // #314 refusal of a code on a non-Multi book: a section id is exactly what disambiguates one.

        private static ParagraphAnchor Para(int n, params string[] divIds) => new(n, divIds[0], divIds);

        [Fact]
        public void A_repeated_number_in_a_non_multi_book_is_ambiguous_with_one_candidate_per_section()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { Para(1, "kn1", "kn1_1"), Para(1, "kn1", "kn1_2") });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(1)));
            Assert.Equal(NavigationStatus.AmbiguousReference, r.Status);
            Assert.Equal(new[] { "para1_kn1_1", "para1_kn1_2" }, r.Candidates!.Select(c => c.Anchor).ToArray());
        }

        [Fact]
        public void A_section_qualifier_picks_out_the_paragraph_and_emits_the_deepest_form()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { Para(1, "kn1", "kn1_1"), Para(1, "kn1", "kn1_2") });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(1, "KN1_2")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para1_kn1_2", r.Target!.Anchor);   // the catalog's casing, not the caller's
            Assert.True(r.Target.Validated);
        }

        [Fact]
        public void A_shallower_qualifier_is_accepted_where_it_is_unique_but_the_anchor_is_still_the_deepest()
        {
            // abh03m4: abh6_1 is enough to pick out paragraph 1, and its deepest div is abh6_1_1.
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[]
            {
                Para(1, "abh6", "abh6_1", "abh6_1_1"), Para(1, "abh6", "abh6_2", "abh6_2_1"),
            });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(1, "abh6_1")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para1_abh6_1_1", r.Target!.Anchor);
        }

        [Fact]
        public void A_bare_number_that_is_unique_resolves_to_its_deepest_form()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { Para(7, "kn1", "kn1_1"), Para(1, "kn1", "kn1_2") });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(7)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para7_kn1_1", r.Target!.Anchor);
        }

        [Fact]
        public void A_qualifier_that_encloses_no_such_paragraph_is_out_of_range()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { Para(1, "kn1", "kn1_1") });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(1, "kn1_9")));
            Assert.Equal(NavigationStatus.ReferenceOutOfRange, r.Status);
            Assert.Contains("kn1_9", r.Message);
        }

        [Fact]
        public void A_number_repeated_within_one_section_resolves_to_the_first_and_says_so()
        {
            // A duplicated printed number (cf. #1087): no anchor tells the two apart, so offering two identical
            // candidates would be no help. The reader lands on the first; the description admits it.
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, paragraphs: new[] { Para(274, "kn5", "kn5_3"), Para(274, "kn5", "kn5_3") });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(274)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para274_kn5_3", r.Target!.Anchor);
            Assert.Contains("first of 2", r.Target.NormalizedReference);
        }

        [Fact]
        public void A_qualifier_without_a_catalog_is_passed_through_unvalidated()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(5, "kn1_2")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para5_kn1_2", r.Target!.Anchor);
            Assert.False(r.Target.Validated);
        }

        [Fact]
        public void An_unknown_page_edition_is_refused_rather_than_silently_becoming_VRI()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(
                b.FileName, new NavigationReference.Page((PageEdition)99, 5, Volume: 1)));
            Assert.Equal(NavigationStatus.InvalidReference, r.Status);
        }

        [Fact]
        public void A_negative_volume_is_refused()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(
                b.FileName, new NavigationReference.Page(PageEdition.Vri, 5, Volume: -1)));
            Assert.Equal(NavigationStatus.InvalidReference, r.Status);
        }

        [Fact]
        public void A_resolved_result_cannot_be_constructed_without_a_target()
        {
            // The documented "exactly one of Target/Candidates" invariant was unenforced, so a caller following
            // the contract (Target! after Resolved) got an NRE instead of a clear failure. (#314)
            Assert.Throws<System.ArgumentException>(() =>
                new NavigationResult(NavigationStatus.Resolved));
            Assert.Throws<System.ArgumentException>(() =>
                new NavigationResult(NavigationStatus.AmbiguousReference));
        }

        [Fact]
        public void A_non_resolved_result_cannot_smuggle_a_target()
        {
            // "Exactly one of Target/Candidates" — the doc claimed both halves, so enforce both. (fable LOW-4)
            var target = new ResolvedTarget("x.xml", 0, 0, "para1", "paragraph 1", System.Array.Empty<string>(), true);
            Assert.Throws<System.ArgumentException>(() =>
                new NavigationResult(NavigationStatus.InvalidReference, Target: target));
            Assert.Throws<System.ArgumentException>(() =>
                new NavigationResult(NavigationStatus.Resolved, Target: target,
                    Candidates: new[] { new NavigationCandidate("a", "b") }));
        }

        [Fact]
        public void Page_without_volume_resolves_single_volume_from_catalog()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, pages: new[] { new PageAnchor(PageEdition.Pts, 3, 42) });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Page(PageEdition.Pts, 42)));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("P3.0042", r.Target!.Anchor);
        }

        [Fact]
        public void Page_without_volume_multiple_volumes_is_Ambiguous()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName,
                pages: new[] { new PageAnchor(PageEdition.Vri, 1, 10), new PageAnchor(PageEdition.Vri, 2, 10) });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Page(PageEdition.Vri, 10)));
            Assert.Equal(NavigationStatus.AmbiguousReference, r.Status);
            Assert.Equal(2, r.Candidates!.Count);
        }

        [Fact]
        public void Page_out_of_range_with_catalog_is_OutOfRange()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, pages: new[] { new PageAnchor(PageEdition.Vri, 1, 10) });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Page(PageEdition.Vri, 999, 1)));
            Assert.Equal(NavigationStatus.ReferenceOutOfRange, r.Status);
        }

        // --- chapters / raw / passthrough -----------------------------------

        [Fact]
        public void Chapter_passes_through_id_as_anchor()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Chapter("dn1")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("dn1", r.Target!.Anchor);
        }

        [Fact]
        public void Chapter_missing_in_catalog_is_OutOfRange()
        {
            var b = NonMultiBook();
            var cat = new FakeCatalog(b.FileName, chapterIds: new[] { "dn1" });
            var r = Resolver(cat).Resolve(new NavigationRequest(b.FileName, new NavigationReference.Chapter("zz9")));
            Assert.Equal(NavigationStatus.ReferenceOutOfRange, r.Status);
        }

        [Fact]
        public void RawAnchor_passes_through()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.RawAnchor("para42_sn1")));
            Assert.Equal(NavigationStatus.Resolved, r.Status);
            Assert.Equal("para42_sn1", r.Target!.Anchor);
        }

        [Fact]
        public void SearchTerms_are_carried_through()
        {
            var b = NonMultiBook();
            var terms = new[] { "metta", "karuna" };
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.Paragraph(1), terms));
            Assert.Equal(terms, r.Target!.SearchTerms);
        }

        [Fact]
        public void SearchTerms_default_to_empty_not_null()
        {
            var b = NonMultiBook();
            var r = Resolver().Resolve(new NavigationRequest(b.FileName, new NavigationReference.WholeBook()));
            Assert.NotNull(r.Target!.SearchTerms);
            Assert.Empty(r.Target!.SearchTerms);
        }

        // --- fake catalog ----------------------------------------------------

        private sealed class FakeCatalog : IAnchorCatalog
        {
            private readonly string _file;
            private readonly BookAnchors _anchors;

            public FakeCatalog(
                string file,
                IReadOnlyList<ParagraphAnchor>? paragraphs = null,
                IReadOnlyList<PageAnchor>? pages = null,
                IReadOnlyList<string>? chapterIds = null)
            {
                _file = file;
                _anchors = new BookAnchors(
                    paragraphs ?? Array.Empty<ParagraphAnchor>(),
                    pages ?? Array.Empty<PageAnchor>(),
                    chapterIds ?? Array.Empty<string>());
            }

            public BookAnchors? GetBookAnchors(string bookFileName) =>
                string.Equals(bookFileName, _file, StringComparison.OrdinalIgnoreCase) ? _anchors : null;
        }
    }
}
