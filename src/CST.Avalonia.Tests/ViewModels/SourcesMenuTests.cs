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
            new[] { "1957 Chaṭṭha Saṅgāyana (Myanmar)", "2010 Chaṭṭha Saṅgāyana (Myanmar)", "2015 Chaṭṭha Saṅgāyana (Myanmar)" },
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

    [Theory]
    [InlineData("e0101n.mul.xml", 7, "1. Visuddhimagga-1.pdf", "1957", "2025")]
    [InlineData("e0102n.mul.xml", 6, "2. Visuddhimagga-2.pdf", "1957", "2025")]
    [InlineData("e0103n.att.xml", 8, "3. Visuddhimagga-Mahāṭīkā-1.pdf", "1960")]
    [InlineData("e0104n.att.xml", 8, "4. Visuddhimagga-Mahāṭīkā-2.pdf", "1960")]
    [InlineData("e0105n.nrf.xml", 2, "5. Visuddhimagga-Nidānakathā.pdf", "1960")]
    public void A_Visuddhimagga_book_lists_its_older_print_first_by_year(string file, int startPage, string pdf, params string[] years)
    {
        var vm = Open(file);

        Assert.Equal(years.Select(y => y + " Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)"), vm.AvailableSources.Select(s => s.Label));
        var older = Sources.Inst.GetSource(file, vm.AvailableSources[0].SourceType)!;
        Assert.Equal("01 - Burmese-CST/Anya/1. Visuddhimagga/" + pdf, older.Path);
        Assert.Equal(startPage, older.PageStart);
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
            new[] { "1957 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)", "2024 Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)" },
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
        // The PDF's own year, not the edition's short name (#1279).
        Assert.Equal("x (2025) - Page 5", PdfDisplayViewModel.LoadedTitle("x", 5, "vin05t.nrf.xml", Sources.SourceType.Burmese2024));
        Assert.Equal("x - Page 2", PdfDisplayViewModel.LoadedTitle("x", 2, "e0704n.nrf.xml", Sources.SourceType.BurmeseAnya));
        Assert.Equal("x - Page 2", PdfDisplayViewModel.LoadedTitle("x", 2, null, Sources.SourceType.Burmese1957));
    }

    [Theory]
    [InlineData(Sources.SourceType.Burmese1957, "01 - Burmese-CST/1957 edition/")]
    [InlineData(Sources.SourceType.Burmese1960, "01 - Burmese-CST/Anya/1. Visuddhimagga/")]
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
            .Where(x => !x.Path.StartsWith(folder, System.StringComparison.Ordinal))
            // The 1957 Visuddhimagga is in the Anya folder (#1279).
            .Where(x => !(edition == Sources.SourceType.Burmese1957 && x.FileName is "e0101n.mul.xml" or "e0102n.mul.xml"
                && x.Path.StartsWith("01 - Burmese-CST/Anya/1. Visuddhimagga/", System.StringComparison.Ordinal)));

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

    [Theory]
    [InlineData("vin02m2.mul.xml", Sources.SourceType.Burmese2014, 2022)]
    [InlineData("s0103m.mul.xml", Sources.SourceType.Burmese2014, 2015)]
    [InlineData("s0202m.mul.xml", Sources.SourceType.Burmese2014, 2016)]   // two title pages, 2014 and 2016
    [InlineData("abh03m11.mul.xml", Sources.SourceType.Burmese2014, 2015)]
    [InlineData("vin01a.att.xml", Sources.SourceType.Burmese2024, 2024)]
    [InlineData("s0513a3.att.xml", Sources.SourceType.Burmese2024, 2024)]
    [InlineData("s0513a4.att.xml", Sources.SourceType.Burmese2024, 2025)]
    [InlineData("s0514a3.att.xml", Sources.SourceType.Burmese2024, 2024)]
    public void A_PDF_of_an_edition_printed_over_several_years_shows_its_own_year(string file, Sources.SourceType edition, int year)
    {
        // Read from the title pages and printer's lines (#1279).
        Assert.Equal($"{year} Cha\u1E6D\u1E6Dha Sa\u1E45g\u0101yana (Myanmar)", Sources.GetSourceMenuLabel(file, edition));
        Assert.Equal(year.ToString(), Sources.GetSourceTabLabel(file, edition));
        Assert.Equal($"Burmese {year}", Sources.GetSourcePaneTitle(file, edition));
    }

    [Fact]
    public void Every_PDF_of_an_edition_printed_over_several_years_has_a_year()
    {
        static string Years(Sources.SourceType edition) => string.Join(", ", Books.Inst
            .Select(b => Sources.Inst.GetSource(b.FileName, edition)).Where(s => s != null)
            .SelectMany(s => s!.AllPdfs).DistinctBy(p => p.Path)
            .GroupBy(p => p.PrintYear).OrderBy(g => g.Key).Select(g => $"{g.Key?.ToString() ?? "none"}: {g.Count()}"));

        Assert.Equal("2015: 26, 2016: 13, 2022: 1", Years(Sources.SourceType.Burmese2014));
        Assert.Equal("2024: 32, 2025: 19", Years(Sources.SourceType.Burmese2024));
    }

    [Theory]
    // With the totals above, naming the smaller groups pins every PDF's year.
    [InlineData(Sources.SourceType.Burmese2014, 2022, "Mahāvaggapāḷi")]
    [InlineData(Sources.SourceType.Burmese2014, 2016,
        "Mūlapaṇṇāsapāḷi", "Majjhimapaṇṇāsapāḷi", "Uparipaṇṇāsapāḷi", "Mahāvaggasaṃyuttapāḷi",
        "Khuddakapāṭha-Dhammapada-Udāna-Itivuttaka-Suttanipātapāḷi", "Apadānapāḷi–1",
        "Apadānapāḷi–2- Buddhavaṃsa- Cariyāpiṭakapāḷi", "Jātakapāḷi-1", "Jātakapāḷi-2", "Mahāniddesapāḷi",
        "Cūḷaniddesapāḷi", "Netti-Peṭakopadesapāḷi", "Milindapañhapāḷi")]
    [InlineData(Sources.SourceType.Burmese2024, 2025,
        "Vinayasaṅgahaṭṭhakathā", "Suttanipāta-aṭṭhakathā - 1", "Suttanipāta-aṭṭhakathā - 2", "Vimānavatthu-aṭṭhakathā",
        "Petavatthu-aṭṭhakathā", "Theragāthā-aṭṭhakathā-1", "Theragāthā-aṭṭhakathā-2", "Therīgāthā-aṭṭhakathā",
        "Apadāna-aṭṭhakathā-1", "Apadāna-aṭṭhakathā-2", "Buddhavaṃsa-aṭṭhakathā", "Cariyāpiṭaka-aṭṭhakathā",
        "Jātaka-aṭṭhakathā-4", "Jātaka-aṭṭhakathā-5", "Jātaka-aṭṭhakathā-6", "Mahāniddesa-aṭṭhakathā",
        "Cūḷaniddesa-aṭṭhakathā Netti-aṭṭhakathā", "Visuddhimagga-1", "Visuddhimagga-2")]
    public void The_PDFs_of_a_year_are_the_ones_whose_title_page_or_printers_line_has_it(
        Sources.SourceType edition, int year, params string[] pdfs)
    {
        var found = Books.Inst
            .Select(b => Sources.Inst.GetSource(b.FileName, edition)).Where(s => s != null)
            .SelectMany(s => s!.AllPdfs).Where(p => p.PrintYear == year)
            .Select(p => p.Path).Distinct().Select(p => System.IO.Path.GetFileNameWithoutExtension(p));

        Assert.Equal(pdfs.OrderBy(p => p, System.StringComparer.Ordinal), found.OrderBy(p => p, System.StringComparer.Ordinal));
    }

    [Fact]
    public void The_volumes_of_a_book_are_of_one_year()
    {
        // The menu has one item for all of them, so it can show only one year (#1279).
        Assert.All(Books.Inst, b => Assert.All(Sources.AllSourceTypes, t =>
        {
            if (Sources.Inst.GetSource(b.FileName, t) is { } source)
                Assert.Single(source.AllPdfs.Select(p => p.PrintYear).Distinct());
        }));
    }

    [Fact]
    public void Every_edition_has_one_row_in_the_table()
    {
        // The order here is the order of the Sources menu (#1255).
        Assert.Equal(
            new[]
            {
                Sources.SourceType.Burmese1957, Sources.SourceType.Burmese1960, Sources.SourceType.Burmese2010,
                Sources.SourceType.Burmese2014, Sources.SourceType.Burmese2024, Sources.SourceType.VriPrint, Sources.SourceType.BurmeseAnya,
            },
            Sources.AllSourceTypes);
        Assert.Equal(System.Enum.GetValues<Sources.SourceType>().OrderBy(t => t), Sources.AllSourceTypes.OrderBy(t => t));
        Assert.All(Sources.AllSourceTypes, t =>
        {
            Assert.False(string.IsNullOrWhiteSpace(Sources.GetSourceMenuLabel(string.Empty, t)));
            Assert.False(string.IsNullOrWhiteSpace(Sources.GetSourcePaneTitle(string.Empty, t)));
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
        Assert.Equal("2014", Sources.GetSourceLabel(Sources.SourceType.Burmese2014));
        Assert.Equal("2024", Sources.GetSourceLabel(Sources.SourceType.Burmese2024));
    }
}
