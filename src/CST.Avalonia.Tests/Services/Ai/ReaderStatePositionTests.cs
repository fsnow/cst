using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CST.Avalonia.Models;
using CST.Avalonia.Services;
using CST.Avalonia.Services.Ai;
using CST.Avalonia.Services.Tools;
using CST.Conversion;
using CST.Navigation;
using CST.Search;
using CST.Tools;
using Moq;
using Xunit;

namespace CST.Avalonia.Tests.Services.Ai;

/// <summary>
/// Where the reader is, for the Assistant: a paragraph, a page, or a refusal (#1193).
///
/// <para>The bug: a book with no paragraph numbers reported <c>"*"</c> for its paragraph for good, and every
/// request was refused as "still settling". These pin the rules that replaced that, and that a book WITH
/// paragraph numbers is placed exactly as before.</para>
/// </summary>
public class ReaderStatePositionTests
{
    private static Func<PageEdition, string?> Pages(params (PageEdition Edition, string Page)[] pages) =>
        edition => pages.FirstOrDefault(p => p.Edition == edition).Page ?? "*";

    private static readonly PageEdition[] MyanmarOnly = { PageEdition.Myanmar };

    [Fact]
    public void A_paragraph_number_is_the_position_whatever_else_is_known()
    {
        var (paragraph, page, _, problem) = ReaderStateService.ResolvePosition(
            "12", MyanmarOnly, Pages((PageEdition.Myanmar, "40")));

        Assert.Equal(12, paragraph);
        Assert.Null(page);
        Assert.Null(problem);
    }

    [Fact]
    public void Before_the_anchor_cache_is_built_any_book_is_still_settling()
    {
        // The transient case keeps its refusal: both readouts are still "*".
        var (paragraph, page, _, problem) = ReaderStateService.ResolvePosition(
            "*", MyanmarOnly, Pages());

        Assert.Null(paragraph);
        Assert.Null(page);
        Assert.Equal(ReaderStateProblem.PositionUnknown, problem);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("585a")]
    [InlineData("*")]
    public void A_paragraph_readout_that_is_not_a_positive_number_falls_back_to_the_page_in_any_book(string readout)
    {
        // The rule, on a hypothetical book that has both paragraph numbers and page breaks. A positive
        // paragraph number would win; anything else is placed by the page.
        var (paragraph, page, _, problem) = ReaderStateService.ResolvePosition(
            readout, MyanmarOnly, Pages((PageEdition.Myanmar, "1")));

        Assert.Null(problem);
        Assert.Null(paragraph);
        Assert.Equal(new NavigationReference.Page(PageEdition.Myanmar, 1, 0), page);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("585a")]   // e0814n's real configuration: paragraph numbers, no page breaks [observed, 2026-12-06]
    public void A_paragraph_book_with_no_page_breaks_waits_for_its_paragraph_as_before(string readout)
    {
        // Unchanged by #1193. Whether e0814n's "585a" should be placed some other way is the maintainer's call.
        var (_, page, _, problem) = ReaderStateService.ResolvePosition(
            readout, Array.Empty<PageEdition>(), Pages());

        Assert.Null(page);
        Assert.Equal(ReaderStateProblem.PositionUnknown, problem);
    }

    [Fact]
    public void A_book_without_paragraph_numbers_is_placed_by_its_page()
    {
        var (paragraph, page, _, problem) = ReaderStateService.ResolvePosition(
            "*", MyanmarOnly, Pages((PageEdition.Myanmar, "23")));

        Assert.Null(problem);
        Assert.Null(paragraph);
        Assert.Equal(new NavigationReference.Page(PageEdition.Myanmar, 23, 0), page);
    }

    [Fact]
    public void A_volume_page_is_carried_as_volume_and_page()
    {
        var (_, page, _, _) = ReaderStateService.ResolvePosition(
            "*", MyanmarOnly, Pages((PageEdition.Myanmar, "2.105")));

        Assert.Equal(new NavigationReference.Page(PageEdition.Myanmar, 105, 2), page);
    }

    [Fact]
    public void Myanmar_is_preferred_and_otherwise_the_edition_the_book_has()
    {
        Assert.Equal(PageEdition.Myanmar,
            ReaderStateService.PageEditionFor(new[] { PageEdition.Vri, PageEdition.Myanmar, PageEdition.Pts }));
        Assert.Equal(PageEdition.Other, ReaderStateService.PageEditionFor(new[] { PageEdition.Other }));
        Assert.Null(ReaderStateService.PageEditionFor(Array.Empty<PageEdition>()));
        Assert.Null(ReaderStateService.PageEditionFor(null));

        // The three Sinhala-print books carry only ed="O".
        var (_, page, _, _) = ReaderStateService.ResolvePosition(
            "*", new[] { PageEdition.Other }, Pages((PageEdition.Other, "7")));
        Assert.Equal(new NavigationReference.Page(PageEdition.Other, 7, 0), page);
    }

    [Fact]
    public void A_book_without_paragraph_numbers_whose_page_is_not_resolved_yet_is_still_settling()
    {
        // Before the anchor cache is built the page reads "*" too. That one IS transient.
        var (_, page, _, problem) = ReaderStateService.ResolvePosition(
            "*", MyanmarOnly, Pages());

        Assert.Null(page);
        Assert.Equal(ReaderStateProblem.PositionUnknown, problem);
    }

    // ---- Books with neither paragraph numbers nor page breaks: placed by verse (#1193) ----------------

    [Theory]
    [InlineData("312", 0, 312)]
    [InlineData("2.14", 2, 14)]
    public void A_book_with_neither_paragraph_nor_page_numbers_is_placed_by_its_verse(
        string readout, int chapter, int number)
    {
        var (paragraph, page, verse, problem) = ReaderStateService.ResolvePosition(
            "*", Array.Empty<PageEdition>(), Pages(), readout);

        Assert.Null(problem);
        Assert.Null(paragraph);
        Assert.Null(page);
        Assert.Equal(new NavigationReference.Verse(number, chapter), verse);
    }

    [Fact]
    public void A_verse_book_whose_verse_is_not_resolved_yet_is_still_settling()
    {
        // Before the anchor cache is built the verse readout is "*": transient, as for a page.
        var (_, page, verse, problem) = ReaderStateService.ResolvePosition(
            "*", Array.Empty<PageEdition>(), Pages(), "*");

        Assert.Null(page);
        Assert.Null(verse);
        Assert.Equal(ReaderStateProblem.PositionUnknown, problem);
    }

    [Fact]
    public void A_verse_readout_never_overrides_a_paragraph_or_a_page()
    {
        // Only a book the app numbers reports one, and such a book has neither; if both came, the printed
        // markers win.
        var (paragraph, _, verse, _) = ReaderStateService.ResolvePosition(
            "12", MyanmarOnly, Pages((PageEdition.Myanmar, "4")), "3");
        Assert.Equal(12, paragraph);
        Assert.Null(verse);

        var (_, page, verse2, _) = ReaderStateService.ResolvePosition(
            "*", MyanmarOnly, Pages((PageEdition.Myanmar, "4")), "3");
        Assert.Equal(new NavigationReference.Page(PageEdition.Myanmar, 4, 0), page);
        Assert.Null(verse2);
    }

    [Fact]
    public void Position_and_passage_reference_are_the_verse_for_a_book_numbered_by_the_app()
    {
        var verse = new NavigationReference.Verse(14, 2);
        var state = new ReaderState("e0701n.nrf.xml", null, "dhamma", Verse: verse);

        Assert.Equal(verse, state.Position);
        Assert.Equal(verse, state.PassageReference);
        Assert.Equal("verse 2.14", state.DescribePosition());
    }

    [Theory]
    [InlineData("23", 0, 23)]
    [InlineData("1.5", 1, 5)]
    [InlineData("0.7", 0, 7)]
    public void The_status_bar_page_form_parses(string text, int volume, int number)
    {
        Assert.True(ReaderStateService.TryParsePage(text, out var v, out var n));
        Assert.Equal(volume, v);
        Assert.Equal(number, n);
    }

    [Theory]
    [InlineData("*")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("x.3")]
    [InlineData("0")]
    public void Anything_else_is_not_a_page(string? text) =>
        Assert.False(ReaderStateService.TryParsePage(text, out _, out _));

    [Fact]
    public void Position_and_passage_reference_are_the_paragraph_for_a_paragraph_book()
    {
        var state = new ReaderState("s0101m.mul.xml", 12, null);
        Assert.Equal(new NavigationReference.Paragraph(12), state.Position);
        Assert.Equal(new NavigationReference.Paragraph(12), state.PassageReference);

        // The selection's own paragraph still wins over the scroll's (#649).
        var selected = state with { SelectionText = "x", SelectionParagraph = 40 };
        Assert.Equal(new NavigationReference.Paragraph(40), selected.PassageReference);
        Assert.Equal(new NavigationReference.Paragraph(12), selected.Position);
    }

    [Fact]
    public void Position_and_passage_reference_are_the_page_for_a_book_without_paragraph_numbers()
    {
        var page = new NavigationReference.Page(PageEdition.Myanmar, 3, 0);
        var state = new ReaderState("e0901n.nrf.xml", null, "dhamma", Page: page);

        Assert.Equal(page, state.Position);
        Assert.Equal(page, state.PassageReference);
    }

    // ---- Against the installed corpus ----------------------------------------------------------------

    private static ISettingsService Settings(string dir)
    {
        var m = new Mock<ISettingsService>();
        m.SetupGet(s => s.Settings).Returns(new Settings { XmlBooksDirectory = dir });
        return m.Object;
    }

    [CorpusFact]
    public async Task Every_installed_book_without_paragraph_numbers_but_with_pages_gives_a_passage_for_its_pages()
    {
        // [observed, 2026-12-06] 13 books: e0501n, e0803n, e0804n, e0901n-e0904n, e0906n, e0907n, e1102n (Myanmar)
        // and e1205n, e1211n, e1212n (ed="O"). Read through the same path the Assistant uses: the page the
        // reader would report, resolved by the passage tool, cited by page. Reads the installed corpus,
        // and reports skipped without one.
        var dir = InstalledCorpus.Directory;

        var tool = new PassageTool(Settings(dir));
        var failures = new List<string>();
        int checkedBooks = 0;

        foreach (var file in Directory.GetFiles(dir, "*.xml").OrderBy(f => f, StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            if (!PassageTool.IsCatalogBook(name)) continue;

            var markers = BookMarkers.Build(File.ReadAllText(file, Encoding.Unicode));
            if (markers.HasParagraphs) continue;
            if (ReaderStateService.PageEditionFor(markers.Editions()) is not PageEdition edition) continue;

            checkedBooks++;
            var xml = File.ReadAllText(file, Encoding.Unicode);

            // Every page window opens at a paragraph or a sentence, never mid-sentence, except where neither is
            // within reach of the break (#1193). [observed, 2026-12-06] Every break in these books sits inside
            // a paragraph, one word in, so a window from the break alone would always open mid-sentence.
            foreach (var (volume, number) in markers.Pages(edition))
            {
                int pb = markers.PositionOfPage(edition, number, volume);
                int start = TeiPassageReader.PageWindowStart(xml, pb);
                bool clean = xml.AsSpan(start).StartsWith("<p") || (start > 0 && xml[start - 1] == '\u0964')
                             || (start > 0 && xml[start - 1] == '\u0965');
                if (!clean && start != pb)
                    failures.Add($"{name} {edition} {volume}.{number}: window opens at neither a paragraph, a sentence nor the break");
            }

            var pages = markers.Pages(edition);
            foreach (var (volume, number) in new[] { pages[0], pages[pages.Count / 2], pages[^1] })
            {
                var r = await tool.FetchPassageAsync(new PassageRequest(
                    name, new NavigationReference.Page(edition, number, volume), MaxChars: 2400));

                // A window of the ordinary size (the page itself can be one printed line), covering the page asked
                // for, and cited by the pages it covers.
                bool coversPage = r.Pages.Any(p => p.Edition == edition && p.Volume == volume && p.Number == number);
                bool shortOfTheEnd = r.Text.Length < 1000 && r.NextCursor is not null;
                if (string.IsNullOrWhiteSpace(r.Text) || shortOfTheEnd || !coversPage
                    || r.NormalizedReference != PassageTool.DescribePages(edition, r.Pages))
                    failures.Add($"{name} {edition} {volume}.{number}: '{r.NormalizedReference}', {r.Text.Length} chars");
            }
        }

        Assert.Empty(failures);
        Assert.True(checkedBooks > 0);
    }

    [CorpusFact]
    public void Every_installed_book_has_something_to_place_a_position_by()
    {
        // Why ReaderStateProblem has no refusal for a book with nothing to place it by any more (#1193): every
        // book has paragraph numbers, page breaks, or verses the app numbers. A book that had none would read
        // "*" for good and be refused as still settling, the bug #1193 began as.
        var dir = InstalledCorpus.Directory;

        var none = new List<string>();
        var numbered = new List<string>();
        foreach (var file in Directory.GetFiles(dir, "*.xml").OrderBy(f => f, StringComparer.Ordinal))
        {
            var name = Path.GetFileName(file);
            if (!PassageTool.IsCatalogBook(name)) continue;
            var markers = BookMarkers.Build(File.ReadAllText(file, Encoding.Unicode));
            if (markers.Verses is not null) numbered.Add(name);
            else if (!markers.HasParagraphs && markers.Editions().Count == 0) none.Add(name);
        }

        Assert.Empty(none);
        // [observed, 2026-12-06] Exactly these two have neither paragraph numbers nor page breaks.
        Assert.Equal(new[] { "e0608n.nrf.xml", "e0701n.nrf.xml" }, numbered);
    }

    [CorpusTheory]
    [InlineData("e0608n.nrf.xml")]
    [InlineData("e0701n.nrf.xml")]
    public async Task A_book_numbered_by_the_app_is_placed_and_cited_by_verse_at_its_start_middle_and_end(string book)
    {
        // The reader's path end to end, short of the WebView: the label the page script reads off a verse's
        // anchor, resolved to a position, read by the passage tool, cited. (#1193)
        var dir = InstalledCorpus.Directory;
        var path = Path.Combine(dir, book);

        var xml = File.ReadAllText(path, Encoding.Unicode);
        var verses = BookMarkers.Build(xml).Verses;
        Assert.NotNull(verses);
        var units = verses!.Units;
        var tool = new PassageTool(Settings(dir));

        foreach (var unit in new[] { units[0], units[units.Count / 2], units[^1] })
        {
            var (_, _, verse, problem) = ReaderStateService.ResolvePosition(
                "*", Array.Empty<PageEdition>(), Pages(), verses.Label(unit));
            Assert.Null(problem);
            var state = new ReaderState(book, null, null, Verse: verse);

            var r = await tool.FetchPassageAsync(new PassageRequest(
                book, state.PassageReference, MaxChars: 2400, OutputScript: Script.Devanagari));

            // Opens at the verse on screen: its first words are the window's first words.
            var firstLine = System.Text.RegularExpressions.Regex.Replace(
                xml.Substring(unit.Start, unit.End - unit.Start), "<[^>]*>", "").Trim();
            Assert.StartsWith(firstLine.Substring(0, Math.Min(12, firstLine.Length)), r.Text);

            // Cited from that verse. A range only where the numbers run straight through, so a window that
            // crosses into the next chapter (e0701n's middle passage, at the end of chapter 4) names both ends.
            Assert.StartsWith(verses.Name(unit), r.NormalizedReference.Replace($"{verses.UnitName}s ", $"{verses.UnitName} "));
            if (r.NormalizedReference.Contains("not a continuous range"))
                Assert.Contains($"through chapter {unit.Chapter + 1}, ", r.NormalizedReference);
            Assert.Equal(!verses.Printed, r.NormalizedReference.EndsWith("(numbered by the app)"));
            if (unit != units[^1]) Assert.True(r.Text.Length > 1000, $"{book} {verses.Label(unit)}: {r.Text.Length} chars");
        }
    }

    // ---- The adversarial review of ce46e46a (#1193) ------------------------------------------------------

    [Fact]
    public void A_book_with_nothing_to_place_it_by_is_refused_as_such_not_as_still_settling()
    {
        // No installed book is like this; a future one must not sit at "still settling" for good.
        var (_, _, _, problem) = ReaderStateService.ResolvePosition(
            "*", Array.Empty<PageEdition>(), Pages(), "*", hasPositionMarkers: false);
        Assert.Equal(ReaderStateProblem.NoPositionMarkers, problem);

        // Not yet read: transient.
        var (_, _, _, unread) = ReaderStateService.ResolvePosition(
            "*", Array.Empty<PageEdition>(), Pages(), "*", hasPositionMarkers: null);
        Assert.Equal(ReaderStateProblem.PositionUnknown, unread);
    }

    [Fact]
    public void Above_the_first_verse_the_position_is_before_it()
    {
        var (_, _, verse, problem) = ReaderStateService.ResolvePosition(
            "*", Array.Empty<PageEdition>(), Pages(), GeneratedVerses.BeforeFirstLabel, hasPositionMarkers: true);
        Assert.Null(problem);
        Assert.Equal(new NavigationReference.Verse(0), verse);
    }

    [Fact]
    public void A_selections_own_verse_beats_the_verse_at_the_top_of_the_screen()
    {
        var state = new ReaderState("e0608n.nrf.xml", null, "x",
            Verse: new NavigationReference.Verse(100), SelectionVerse: new NavigationReference.Verse(104));

        Assert.Equal(new NavigationReference.Verse(100), state.Position);
        Assert.Equal(new NavigationReference.Verse(104), state.PassageReference);
    }

    [CorpusFact]
    public async Task E0608n_a_refrain_selected_in_verse_104_with_verse_100_on_top_is_read_in_verse_104()
    {
        // [observed, reviewer] 1223 of the 1225 verses end with the same half-line. With verse 100 at the top and
        // the refrain selected in verse 104, the window used to be built round verse 100's copy ("verses 99-101").
        var dir = InstalledCorpus.Directory;
        const string book = "e0608n.nrf.xml";
        var xml = File.ReadAllText(Path.Combine(dir, book), Encoding.Unicode);
        var verses = BookMarkers.Build(xml).Verses!;
        var v104 = verses.Find(104)!;

        var state = new ReaderState(book, null, "buddhaṃ taṃ paṇamāmyahaṃ",
            Verse: new NavigationReference.Verse(100), SelectionVerse: new NavigationReference.Verse(104));
        var r = await new PassageTool(Settings(dir)).FetchPassageAsync(new PassageRequest(
            book, state.PassageReference, MaxChars: 2400, OutputScript: Script.Devanagari,
            SelectionText: state.SelectionText));

        var firstLine = System.Text.RegularExpressions.Regex.Replace(
            xml.Substring(v104.Start, v104.End - v104.Start), "<[^>]*>", "").Trim();
        Assert.Contains(firstLine.Substring(0, 12), r.Text);
        var m = System.Text.RegularExpressions.Regex.Match(r.NormalizedReference, @"^verses? (\d+)(?:-(\d+))?$");
        Assert.True(m.Success, r.NormalizedReference);
        int from = int.Parse(m.Groups[1].Value), to = m.Groups[2].Success ? int.Parse(m.Groups[2].Value) : from;
        Assert.InRange(104, from, to);
    }

    [CorpusFact]
    public async Task E0608n_the_opening_stanza_and_the_coda_are_cited_honestly()
    {
        var dir = InstalledCorpus.Directory;
        const string book = "e0608n.nrf.xml";
        var tool = new PassageTool(Settings(dir));

        var opening = await tool.FetchPassageAsync(new PassageRequest(
            book, new NavigationReference.Verse(0), MaxChars: 2400, OutputScript: Script.Devanagari));
        Assert.StartsWith("1 unnumbered verse before verses 1-", opening.NormalizedReference);

        var last = await tool.FetchPassageAsync(new PassageRequest(
            book, new NavigationReference.Verse(1225), MaxChars: 2400, OutputScript: Script.Devanagari));
        Assert.Equal("verse 1225 and 2 unnumbered verses after it", last.NormalizedReference);

        // A small window paged past verse 1225 holds only the coda: never "start of book".
        var xml = File.ReadAllText(Path.Combine(dir, book), Encoding.Unicode);
        var afterLast = BookMarkers.Build(xml).Verses!.Find(1225)!.End;
        var coda = await tool.FetchPassageAsync(new PassageRequest(
            book, Cursor: xml.IndexOf("<p", afterLast, StringComparison.Ordinal), MaxChars: 150,
            OutputScript: Script.Devanagari));
        Assert.StartsWith("2 unnumbered verses after verse 1225", coda.NormalizedReference
            .Replace("1 unnumbered verse after", "2 unnumbered verses after"));
    }
}
