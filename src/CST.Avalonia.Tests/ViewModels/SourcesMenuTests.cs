using System.Linq;
using CST;
using CST.Avalonia.ViewModels;
using Xunit;

namespace CST.Avalonia.Tests.ViewModels;

/// <summary>
/// The book toolbar's Sources menu (#1214): one item per source the book has, 1957 first, with the long names
/// the maintainer chose, each carrying the command that opens it. The Links menu is tested in BookLinksTests (#174).
/// </summary>
public class SourcesMenuTests
{
    private static BookDisplayViewModel Open(string fileName)
    {
        ReactiveUiTestInit.Ensure();
        var book = Books.Inst.FirstOrDefault(b => b.FileName == fileName);
        Assert.NotNull(book);
        return new BookDisplayViewModel(book!);
    }

    [Fact]
    public void A_mula_book_lists_1957_then_2010_with_their_long_names()
    {
        var vm = Open("s0101m.mul.xml");

        Assert.True(vm.HasSources);
        Assert.Equal(
            new[] { Sources.SourceType.Burmese1957, Sources.SourceType.Burmese2010 },
            vm.AvailableSources.Select(s => s.SourceType));
        Assert.Equal(
            new[] { "1957 Chaṭṭha Saṅgāyana (Myanmar)", "2010 Chaṭṭha Saṅgāyana (Myanmar)" },
            vm.AvailableSources.Select(s => s.Label));
        Assert.All(vm.AvailableSources, s => Assert.Same(vm.ShowSourceCommand, s.Command));
    }

    [Fact]
    public void An_anna_book_lists_its_one_Myanmar_print()
    {
        var vm = Open("e0704n.nrf.xml");

        Assert.True(vm.HasSources);
        var item = Assert.Single(vm.AvailableSources);
        Assert.Equal(Sources.SourceType.BurmeseAnya, item.SourceType);
        Assert.Equal("Myanmar print", item.Label);
    }

    [Fact]
    public void A_book_without_a_source_has_no_Sources_button()
    {
        var none = Books.Inst.FirstOrDefault(b => Sources.Inst.GetAvailableSources(b.FileName).Count == 0);
        Assert.NotNull(none);

        Assert.False(Open(none!.FileName).HasSources);
    }

    [Fact]
    public void The_Local_API_keeps_the_short_source_names()
    {
        // The menu's long names are for people; /v1/source still takes 1957, 2010, vri and pdf.
        Assert.Equal("1957", Sources.GetSourceLabel(Sources.SourceType.Burmese1957));
        Assert.Equal("2010", Sources.GetSourceLabel(Sources.SourceType.Burmese2010));
        Assert.Equal("PDF", Sources.GetSourceLabel(Sources.SourceType.BurmeseAnya));
    }
}
