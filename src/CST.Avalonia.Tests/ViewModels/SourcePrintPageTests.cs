using System.Collections.Generic;
using CST.Avalonia.ViewModels;
using CST.Navigation;
using Xunit;

namespace CST.Avalonia.Tests.ViewModels;

/// <summary>
/// The print page View Source opens a PDF at (#1179). [fsnow, 2026-12-03] "View Source opens the PDF at its start
/// page instead of greying out", for a book with no page markers, such as the Suttamālā (e0814n) before its markers
/// are added. A book that has the markers must never open page 1 merely because its page has not resolved yet (#54),
/// and a book with markers in another numbering keeps the greyed button, which shows a wrong mapping (#1100).
/// </summary>
public class SourcePrintPageTests
{
    private static IReadOnlyList<PageEdition> Eds(params PageEdition[] e) => e;

    [Theory]
    [InlineData("123", 123)]
    [InlineData("3.10", 10)]      // volume 3, page 10: the page is used
    [InlineData("2.0001", 1)]
    public void A_resolved_page_is_the_print_page(string page, int expected) =>
        Assert.Equal(expected, BookDisplayViewModel.SourcePrintPage(page, PageEdition.Myanmar, Eds(PageEdition.Myanmar)));

    [Fact]
    public void A_book_with_no_page_markers_opens_at_the_start_page() =>
        Assert.Equal(1, BookDisplayViewModel.SourcePrintPage("*", PageEdition.Myanmar, Eds()));

    [Fact]
    public void A_book_with_markers_only_in_another_numbering_waits() =>
        Assert.Null(BookDisplayViewModel.SourcePrintPage("*", PageEdition.Myanmar, Eds(PageEdition.Vri)));

    [Fact]
    public void A_book_with_the_markers_waits_for_its_page_to_resolve()
    {
        Assert.Null(BookDisplayViewModel.SourcePrintPage("*", PageEdition.Myanmar, Eds(PageEdition.Myanmar)));
        Assert.Null(BookDisplayViewModel.SourcePrintPage("", PageEdition.Myanmar, Eds(PageEdition.Myanmar)));
    }

    [Fact]
    public void Before_the_book_has_been_read_an_unresolved_page_means_not_yet()
    {
        // Editions are null until the XML is read; treating that as "no markers" would open page 1 for every book
        // in the moment before its page resolves.
        Assert.Null(BookDisplayViewModel.SourcePrintPage("*", PageEdition.Myanmar, null));
    }

    [Fact]
    public void The_Sihala_numbering_is_checked_on_its_own()
    {
        // The Sīhaḷa books count in ed="O" (#1100); having Other pages is what matters, not Myanmar.
        Assert.Null(BookDisplayViewModel.SourcePrintPage("*", PageEdition.Other, Eds(PageEdition.Other)));
        Assert.Equal(40, BookDisplayViewModel.SourcePrintPage("40", PageEdition.Other, Eds(PageEdition.Other)));
    }

    [Fact]
    public void An_unparseable_page_opens_nothing() =>
        Assert.Null(BookDisplayViewModel.SourcePrintPage("x.y", PageEdition.Myanmar, Eds(PageEdition.Myanmar)));
}
