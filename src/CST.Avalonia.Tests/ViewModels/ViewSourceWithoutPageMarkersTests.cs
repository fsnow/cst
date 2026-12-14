using System;
using System.Collections.Generic;
using CST.Avalonia.ViewModels;
using CST.Navigation;
using Xunit;

namespace CST.Avalonia.Tests.ViewModels;

/// <summary>
/// The View Source wiring for a book with no page markers (#1179): the button and Cmd+E must react when the book's
/// page editions become known, because for such a book no page value ever changes. [fsnow, 2026-12-03] "View Source
/// opens the PDF at its start page instead of greying out". The Suttamālā (e0814n) is mapped to its PDF and has no
/// page markers yet; the editions are given here as the book load reports them, through
/// <see cref="BookDisplayViewModel.EditionsRead"/>.
/// </summary>
public class ViewSourceWithoutPageMarkersTests
{
    public ViewSourceWithoutPageMarkersTests() => ReactiveUiTestInit.Ensure();

    private static BookDisplayViewModel Suttamala() => new(Books.Inst["e0814n.nrf.xml"]);

    private static Func<bool> CanShowSource(BookDisplayViewModel vm)
    {
        var can = false;
        vm.ShowSourceCommand.CanExecute.Subscribe(v => can = v);
        return () => can;
    }

    [Fact]
    public void The_button_turns_on_once_the_book_is_read_and_opens_the_start_page()
    {
        var vm = Suttamala();
        var can = CanShowSource(vm);
        var opened = new List<int>();
        vm.OpenPdfRequested += (_, _, _, _, page) => opened.Add(page);

        Assert.False(can());              // not read yet: the page may still resolve

        vm.EditionsRead(Array.Empty<PageEdition>());
        Assert.True(can());

        vm.RequestShowSource(secondary: false);
        Assert.Equal(new[] { 1 }, opened);
    }

    [Fact]
    public void A_book_whose_markers_are_in_its_PDFs_numbering_still_waits_for_its_page()
    {
        var vm = Suttamala();
        var can = CanShowSource(vm);
        var opened = new List<int>();
        vm.OpenPdfRequested += (_, _, _, _, page) => opened.Add(page);

        vm.EditionsRead(new[] { PageEdition.Myanmar });   // markers, page not resolved yet
        vm.RequestShowSource(secondary: false);

        Assert.False(can());
        Assert.Empty(opened);
    }
}
