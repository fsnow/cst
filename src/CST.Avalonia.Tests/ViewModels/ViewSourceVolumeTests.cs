using System;
using System.Collections.Generic;
using CST.Avalonia.ViewModels;
using Xunit;

namespace CST.Avalonia.Tests.ViewModels;

/// <summary>
/// View Source in a book whose page numbers start over in each volume (#546): it carries the page's volume to the
/// PDF pane, which opens that volume's PDF, or a placeholder page in a volume that has no scan. The placeholder was an agent's choice; asked whether to grey
/// the button out instead: [fsnow, 2026-12-13] "Let's leave it. I don't have a strong feeling about it."
/// </summary>
public class ViewSourceVolumeTests
{
    public ViewSourceVolumeTests() => ReactiveUiTestInit.Ensure();

    private static (BookDisplayViewModel Vm, Func<bool> Can, List<(int? Volume, int Page)> Opened) Open(string book)
    {
        var vm = new BookDisplayViewModel(Books.Inst[book]);
        var can = false;
        vm.ShowSourceCommand.CanExecute.Subscribe(v => can = v);
        var opened = new List<(int?, int)>();
        vm.OpenPdfRequested += (_, _, volume, _, page) => opened.Add((volume, page));
        return (vm, () => can, opened);
    }

    [Theory]
    [InlineData("2.0050", 2, 50)]
    [InlineData("1.0120", 1, 120)]
    [InlineData("120", null, 120)]
    public void The_pages_volume_goes_to_the_PDF_pane(string page, int? volume, int printPage)
    {
        var (vm, can, opened) = Open("vin01a.att.xml");
        vm.MyanmarPage = page;
        Assert.True(can());
        vm.RequestShowSource(secondary: false);
        Assert.Equal(new[] { (volume, printPage) }, opened);
    }

    [Fact]
    public void A_volume_with_no_scan_still_opens_the_pane_with_its_volume()
    {
        // e1007n's part 2: the pane shows a placeholder page.
        var (vm, can, opened) = Open("e1007n.nrf.xml");
        vm.MyanmarPage = "2.0010";
        Assert.True(can());
        vm.RequestShowSource(secondary: false);
        Assert.Equal(new[] { ((int?)2, 10) }, opened);
    }

    [Fact]
    public void A_request_made_before_the_page_resolves_opens_once_it_does()
    {
        var (vm, _, opened) = Open("vin01a.att.xml");
        vm.RequestShowSource(secondary: false);
        Assert.Empty(opened);
        vm.MyanmarPage = "2.0050";
        global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
        Assert.Equal(new[] { ((int?)2, 50) }, opened);
    }

    [Theory]
    [InlineData("2.0120", 2)]
    [InlineData("0.0001", 0)]
    [InlineData("120", null)]
    [InlineData("*", null)]
    [InlineData("", null)]
    [InlineData("x.12", null)]
    public void The_volume_is_read_from_the_page(string page, int? volume) =>
        Assert.Equal(volume, BookDisplayViewModel.SourceVolume(page));
}
