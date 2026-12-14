using System.Collections.Generic;
using System.Linq;
using CST.Avalonia.Services.LocalApi;
using CST.Navigation;
using Xunit;

namespace CST.Avalonia.Tests.Services.LocalApiSource;

/// <summary>
/// How <c>open_source</c> reads a book page (#1188). [fsnow, 2026-12-05] "We are adding this feature so that you
/// can prompt me to look at a PDF page as we fix the last of the Sources.cs mapping issues." So a doubtful page
/// opens where View Source would open it, with a note; only a page that can't be read is refused.
/// </summary>
public class SourceResolvePageTests
{
    // A run of page breaks, in the book div 'div' (#1205), or outside any.
    private static IReadOnlyList<(int, int, string?)> Run(int volume, int from, int to, string? div = null) =>
        Enumerable.Range(from, to - from + 1).Select(n => (volume, n, div)).ToList();

    private static IReadOnlyList<(int, int, string?)> Concat(params IReadOnlyList<(int, int, string?)>[] runs) =>
        runs.SelectMany(r => r).ToList();

    private static SourceService.ResolvedPage Resolve(string? page, IReadOnlyList<(int, int, string?)>? pages,
        PageEdition edition = PageEdition.Myanmar) => SourceService.ResolvePage(page, edition, pages);

    [Theory]
    [InlineData("120")]
    [InlineData("1.0120")]
    [InlineData("1.120")]
    [InlineData("M1.0120")]
    [InlineData("m1.0120")]
    public void A_page_in_the_book_opens_without_a_note(string page)
    {
        var r = Resolve(page, Run(1, 1, 300));
        Assert.Null(r.Error);
        Assert.Null(r.Note);
        Assert.Equal(120, r.PrintPage);
        Assert.Equal("M1.0120", r.BookPage);
    }

    [Fact]
    public void No_page_opens_the_book_at_its_first_page()
    {
        var r = Resolve(null, Run(5, 114, 300));
        Assert.Equal(114, r.PrintPage);
        Assert.Equal("M5.0114", r.BookPage);
    }

    [Fact]
    public void No_page_in_a_book_without_page_breaks_opens_print_page_1() =>
        Assert.Equal(1, Resolve(null, new List<(int, int, string?)>()).PrintPage);

    [Theory]
    [InlineData("x")]
    [InlineData("1.2.3")]
    [InlineData("0")]
    public void A_page_that_cannot_be_read_is_refused(string page) =>
        Assert.NotNull(Resolve(page, Run(1, 1, 300)).Error);

    [Fact]
    public void A_page_in_another_numbering_is_refused()
    {
        var r = Resolve("V1.0120", Run(1, 1, 300));
        Assert.Contains("Myanmar", r.Error);
    }

    [Fact]
    public void The_Sihala_books_count_in_O_pages() =>
        Assert.Equal("O1.0040", Resolve("O1.0040", Run(1, 1, 90), PageEdition.Other).BookPage);

    [Fact]
    public void A_page_in_a_later_volume_opens_in_that_volume()
    {
        // vin01a's shape: volume 1 runs from 1, volume 2 starts over at 1, in a PDF of its own (#546).
        var pages = Concat(Run(1, 1, 400), Run(2, 1, 300));
        var r = Resolve("2.0050", pages);
        Assert.Null(r.Error);
        Assert.Null(r.Note);
        Assert.Equal(2, r.Volume);
        Assert.Equal(50, r.PrintPage);
        Assert.Equal("M2.0050", r.BookPage);
    }

    [Fact]
    public void A_bare_page_in_a_restarting_book_opens_the_first_one_and_names_the_other()
    {
        var r = Resolve("50", Concat(Run(1, 1, 400), Run(2, 1, 300)));
        Assert.Equal(1, r.Volume);
        Assert.Equal(50, r.PrintPage);
        Assert.Equal("M1.0050", r.BookPage);
        Assert.Contains("M2.0050", r.Note);
    }

    [Fact]
    public void A_bare_page_does_not_suggest_a_volume_with_no_scan()
    {
        // e1007n's shape: part 2 has no scan, so 'M2.0010' would only open a placeholder page.
        var r = SourceService.ResolvePage("10", PageEdition.Myanmar, Concat(Run(1, 1, 196), Run(2, 1, 184)),
            hasScan: v => v != 2);
        Assert.Equal(1, r.Volume);
        Assert.Null(r.Note);
    }

    [Fact]
    public void A_bare_page_only_a_later_volume_has_opens_in_it()
    {
        var r = Resolve("350", Concat(Run(1, 1, 300), Run(2, 1, 400)));
        Assert.Equal(2, r.Volume);
        Assert.Equal("M2.0350", r.BookPage);
        Assert.Null(r.Note);
    }

    [Fact]
    public void No_page_opens_the_first_pages_volume() =>
        Assert.Equal(5, Resolve(null, Run(5, 114, 300)).Volume);

    [Fact]
    public void A_restart_inside_one_volume_is_found()
    {
        // abh06t's shape: several texts, all in volume 0, each numbered from 1.
        var pages = Concat(Run(0, 1, 186), Run(0, 1, 160), Run(0, 1, 100));
        var r = Resolve("150", pages);
        Assert.Equal("M0.0150", r.BookPage);
        Assert.Contains("occurs again", r.Note);
        Assert.Contains("probably the wrong page", Resolve("170", Concat(Run(0, 1, 95), Run(0, 1, 488))).Note);
    }

    [Fact]
    public void A_volume_that_continues_the_numbering_is_part_of_the_first_run()
    {
        // abh08t's shape: volume 0 1-138, volume 1 139-360 continue it; volume 2 starts over in its own PDF.
        var pages = Concat(Run(0, 1, 138), Run(1, 139, 360), Run(2, 1, 378));
        Assert.Null(Resolve("1.0300", pages).Note);
        var bare = Resolve("200", pages);
        Assert.Equal("M1.0200", bare.BookPage);  // volume 1, not volume 0, which ends at 138
        Assert.Equal(1, bare.Volume);
        Assert.Contains("M2.0200", bare.Note);
        Assert.Null(Resolve("2.0370", pages).Note);
        var only2 = Resolve("370", pages);         // only volume 2 has it
        Assert.Equal((2, "M2.0370"), (only2.Volume, only2.BookPage));
        Assert.Null(only2.Note);
    }

    [Fact]
    public void A_page_outside_the_book_opens_with_a_note()
    {
        var r = Resolve("999", Run(1, 1, 300));
        Assert.Null(r.Error);
        Assert.Equal(999, r.PrintPage);
        Assert.Contains("from 1 to 300", r.Note);
    }

    [Fact]
    public void A_page_with_no_page_break_opens_with_a_note()
    {
        // s0402a's shape: blank leaves at 68 and 248 leave no marker (#540).
        var pages = Run(1, 1, 397).Where(p => p.Item2 is not (68 or 248)).ToList();
        var r = Resolve("68", pages);
        Assert.Equal(68, r.PrintPage);
        Assert.Null(r.BookPage);
        Assert.Contains("blank page", r.Note);
    }

    [Fact]
    public void A_volume_the_book_does_not_have_opens_with_a_note()
    {
        var r = Resolve("3.0010", Run(1, 1, 300));
        Assert.Null(r.Error);
        Assert.Equal(10, r.PrintPage);
        Assert.Contains("no Myanmar volume 3", r.Note);
        Assert.Null(r.Volume);                   // the book's own PDF
    }

    [Fact]
    public void No_page_in_an_unreadable_or_markerless_book_opens_with_a_note()
    {
        Assert.Contains("could not be read", Resolve(null, null).Note);
        Assert.Contains("no Myanmar page breaks", Resolve(null, new List<(int, int, string?)>()).Note);
    }

    [Fact]
    public void Unreadable_or_markerless_books_open_the_number_with_a_note()
    {
        Assert.Contains("not checked", Resolve("12", null).Note);
        Assert.Contains("no Myanmar page breaks", Resolve("12", new List<(int, int, string?)>()).Note);
        Assert.Equal(12, Resolve("12", null).PrintPage);
    }
}
