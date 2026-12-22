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
    public void A_mula_book_lists_1957_2010_then_2014_with_their_long_names()
    {
        var vm = Open("s0101m.mul.xml");

        Assert.True(vm.HasSources);
        Assert.Equal(
            new[] { Sources.SourceType.Burmese1957, Sources.SourceType.Burmese2010, Sources.SourceType.Burmese2014 },
            vm.AvailableSources.Select(s => s.SourceType));
        Assert.Equal(
            new[] { "1957 Chaṭṭha Saṅgāyana (Myanmar)", "2010 Chaṭṭha Saṅgāyana (Myanmar)", "2014-2016 Chaṭṭha Saṅgāyana (Myanmar)" },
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
    public void An_atthakatha_in_the_2024_edition_lists_it_after_1957()
    {
        var vm = Open("s0103a.att.xml");

        Assert.Equal(
            new[] { "1957 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)", "2024-2025 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)" },
            vm.AvailableSources.Select(s => s.Label));

        // Read from the PDF's text layer (2026-12-22): print 1 is PDF 10, print 251, the book's last page, PDF 260.
        var source = Sources.Inst.GetSource("s0103a.att.xml", Sources.SourceType.Burmese2024)!;
        Assert.Equal(10, source.PdfPageFor(1));
        Assert.Equal(260, source.PdfPageFor(251));
    }

    [Fact]
    public void A_book_with_several_editions_names_the_edition_in_the_PDF_tab_title()
    {
        // The 1957 and 2024 PDFs have the same file name (#1255).
        Assert.Equal("x (1957) - Page 9", PdfDisplayViewModel.LoadedTitle("x", 9, "s0103a.att.xml", Sources.SourceType.Burmese1957));
        Assert.Equal("x (2024) - Page 10", PdfDisplayViewModel.LoadedTitle("x", 10, "s0103a.att.xml", Sources.SourceType.Burmese2024));
        Assert.Equal("x - Page 2", PdfDisplayViewModel.LoadedTitle("x", 2, "e0704n.nrf.xml", Sources.SourceType.BurmeseAnya));
        Assert.Equal("x - Page 2", PdfDisplayViewModel.LoadedTitle("x", 2, null, Sources.SourceType.Burmese1957));
    }

    [Theory]
    [InlineData(Sources.SourceType.Burmese1957, "01 - Burmese-CST/1957 edition/")]
    [InlineData(Sources.SourceType.Burmese2010, "01 - Burmese-CST/2010 edition/")]
    [InlineData(Sources.SourceType.Burmese2014, "01 - Burmese-CST/2014-2016 edition/")]
    [InlineData(Sources.SourceType.Burmese2024, "01 - Burmese-CST/2024-2025 edition/")]
    [InlineData(Sources.SourceType.BurmeseAnya, "01 - Burmese-CST/Anya/")]
    public void Every_PDF_of_an_edition_is_in_that_editions_folder(Sources.SourceType edition, string folder)
    {
        // The editions share file names, so a mapping with the wrong folder opens another edition's PDF (#1255).
        var wrong = Books.Inst
            .Select(b => (b.FileName, Source: Sources.Inst.GetSource(b.FileName, edition)))
            .Where(x => x.Source != null)
            .SelectMany(x => x.Source!.AllPdfs.Select(p => (x.FileName, p.Path)))
            .Where(x => !x.Path.StartsWith(folder, System.StringComparison.Ordinal));

        Assert.Empty(wrong);
    }

    [Theory]
    [InlineData(Sources.SourceType.Burmese2014, "1957 edition/[123] - ", 61, 40)]
    [InlineData(Sources.SourceType.Burmese2024, "1957 edition/4 - ", 47, 47)]
    public void A_newer_edition_pairs_books_volumes_and_PDFs_as_1957_does(
        Sources.SourceType edition, string folders1957, int books, int pdfs)
    {
        // The newer editions keep the 1957 volumes and file names (#1255).
        static string[] Pdfs(Sources.Source s) => s.Volumes
            .Select(v => $"{v.Key}: {System.IO.Path.GetFileName(v.Value!.Path)}")
            .Prepend(System.IO.Path.GetFileName(s.Path)).ToArray();

        var mapped = Books.Inst
            .Select(b => (b.FileName, Old: Sources.Inst.GetSource(b.FileName, Sources.SourceType.Burmese1957)))
            .Where(x => x.Old != null && System.Text.RegularExpressions.Regex.IsMatch(x.Old.Path, folders1957))
            .ToList();

        Assert.Equal(books, mapped.Count);
        Assert.All(mapped, x =>
        {
            var source = Sources.Inst.GetSource(x.FileName, edition);
            Assert.True(source != null, $"{x.FileName} has no {edition} PDF");
            Assert.Equal(Pdfs(x.Old!), Pdfs(source!));
        });
        Assert.Equal(pdfs, mapped.SelectMany(x => Sources.Inst.GetSource(x.FileName, edition)!.AllPdfs)
            .Select(p => p.Path).Distinct().Count());
    }

    [Fact]
    public void Every_edition_has_one_row_in_the_table()
    {
        // The order here is the order of the Sources menu (#1255).
        Assert.Equal(
            new[]
            {
                Sources.SourceType.Burmese1957, Sources.SourceType.Burmese2010, Sources.SourceType.Burmese2014,
                Sources.SourceType.Burmese2024, Sources.SourceType.VriPrint, Sources.SourceType.BurmeseAnya,
            },
            Sources.AllSourceTypes);
        Assert.Equal(System.Enum.GetValues<Sources.SourceType>().OrderBy(t => t), Sources.AllSourceTypes.OrderBy(t => t));
        Assert.All(Sources.AllSourceTypes, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(Sources.GetSourceMenuLabel(t)));
            Assert.False(string.IsNullOrWhiteSpace(Sources.GetSourcePaneTitle(t)));
            // A short name finds its own edition, so no two editions share one.
            Assert.Equal(t, Sources.FindSourceType(Sources.GetSourceLabel(t).ToLowerInvariant()));
        });
        Assert.Null(Sources.FindSourceType("1999"));
    }

    [Fact]
    public void Every_edition_is_named_in_the_API_documentation()
    {
        var assembly = typeof(CST.Avalonia.Services.LocalApi.SourceService).Assembly;
        using var stream = assembly.GetManifestResourceStream(
            assembly.GetManifestResourceNames().Single(n => n.EndsWith("llms.txt")))!;
        var docs = new System.IO.StreamReader(stream).ReadToEnd();
        var mcp = string.Join(" ", assembly.GetTypes()
            .Where(t => t.Name == "SourceMcpTool")
            .SelectMany(t => t.GetMethods())
            .SelectMany(m => m.GetParameters())
            .SelectMany(p => p.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false))
            .Cast<System.ComponentModel.DescriptionAttribute>().Select(d => d.Description));

        Assert.All(Sources.AllSourceTypes, t =>
        {
            var name = Sources.GetSourceLabel(t).ToLowerInvariant();
            Assert.Contains($"`{name}`", docs);
            Assert.Contains($"'{name}'", mcp);
        });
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
