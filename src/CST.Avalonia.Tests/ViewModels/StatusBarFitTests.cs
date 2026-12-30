using System;
using System.Collections.Generic;
using System.Linq;
using CST.Avalonia.ViewModels;
using CST.Navigation;
using Xunit;

namespace CST.Avalonia.Tests.ViewModels;

/// <summary>What a book's status bar shows as it gets narrower (#1181). Every character is one unit wide here.</summary>
public class StatusBarFitTests
{
    private const string Path = "Su. Pi./D\u012b. Ni./S\u012blakkhandha";
    private const string Title = "S\u012blakkhandha";

    private static readonly IReadOnlyList<StatusField> Fields = PageNumbering.StatusFields(
        new[] { PageEdition.Vri, PageEdition.Myanmar, PageEdition.Pts, PageEdition.Thai },
        e => e switch { PageEdition.Myanmar => "1.44", PageEdition.Vri => "1.42", PageEdition.Pts => "1.47", _ => "1.61" },
        "150");

    private const string Full = "Myanmar: 1.44   Para: 150   VRI: 1.42   PTS: 1.47   Thai: 1.61";
    private const string Short = "M 1.44   \u00B6150   V 1.42   P 1.47   T 1.61";

    private static StatusBarText At(double width, IReadOnlyList<StatusField>? fields = null) =>
        StatusBarFit.Choose(fields ?? Fields, Path, Title, width, s => s.Length, s => s.Length);

    [Fact]
    public void Each_step_is_used_from_the_width_it_fits_down_to_the_width_the_next_one_does()
    {
        var everything = Full.Length + Path.Length;
        Assert.Equal(new StatusBarText(Full, Path, false, false), At(double.PositiveInfinity));
        Assert.Equal(new StatusBarText(Full, Path, false, false), At(everything));

        Assert.Equal(new StatusBarText(Full, Title, false, true), At(everything - 1));
        Assert.Equal(new StatusBarText(Full, Title, false, true), At(Full.Length + Title.Length));

        Assert.Equal(new StatusBarText(Short, Title, false, true), At(Full.Length + Title.Length - 1));
        Assert.Equal(new StatusBarText(Short, Title, false, true), At(Short.Length + Title.Length));

        Assert.Equal(new StatusBarText(Short, Title, true, true), At(Short.Length + Title.Length - 1));
        Assert.Equal(new StatusBarText(Short, Title, true, true), At(Short.Length + 5));   // four letters and the ellipsis

        Assert.Equal(new StatusBarText(Short, "", false, true), At(Short.Length + 4));
        Assert.Equal(new StatusBarText(Short, "", false, true), At(Short.Length));
    }

    /// <summary>Four letters of the name itself, not of the nikaya before it.</summary>
    [Fact]
    public void A_shared_title_is_never_cut_down_to_its_nikaya()
    {
        const string shared = "D\u012b. Ni./Mah\u0101vaggap\u0101\u1e37i";
        StatusBarText Cut(double width) =>
            StatusBarFit.Choose(Fields, "Su. Pi./" + shared, shared, width, s => s.Length, s => s.Length);
        var fewest = Short.Length + "D\u012b. Ni./Mah\u0101\u2026".Length;
        Assert.Equal(new StatusBarText(Short, shared, true, true), Cut(fewest));
        Assert.Equal(new StatusBarText(Short, "", false, true), Cut(fewest - 1));
    }

    [Fact]
    public void The_full_book_names_the_work_where_the_path_does_not()
    {
        Assert.Equal(Path, StatusBarFit.FullBook(Path, Title));
        Assert.Equal(Path + "\nWork", StatusBarFit.FullBook(Path, "Work"));
    }

    [Fact]
    public void References_drop_from_the_right_end_and_Myanmar_stays()
    {
        var lefts = Enumerable.Range(0, Short.Length).Reverse().Select(w => At(w).Left).Distinct();
        Assert.Equal(new[]
        {
            "M 1.44   \u00B6150   V 1.42   P 1.47",
            "M 1.44   \u00B6150   V 1.42",
            "M 1.44   \u00B6150",
            "M 1.44",
        }, lefts);
    }

    [Fact]
    public void A_book_without_Myanmar_pages_keeps_the_first_reference_it_has()
    {
        var fields = PageNumbering.StatusFields(new[] { PageEdition.Other }, _ => "1.2", "7");
        Assert.Equal("\u00B67", At(1, fields).Left);
    }

    /// <summary>A book the app numbers has "*" for its paragraph, so its verse is the reference to keep. (#1193)</summary>
    [Fact]
    public void The_apps_verse_number_outlasts_an_unnumbered_paragraph()
    {
        var fields = PageNumbering.StatusFields(Array.Empty<PageEdition>(), _ => "*", "*", verse: "312");
        Assert.Equal("\u00B6*   Verse 312", At(15, fields).Left);
        Assert.Equal("Verse 312", At(12, fields).Left);
    }

    [Fact]
    public void Every_books_status_names_are_shorter_than_its_path_or_equal_and_tell_books_apart()
    {
        var books = Books.Inst.ToList();
        Assert.All(books, b => Assert.True(b.ShortNavPath.Length < b.LongNavPath.Length, b.FileName));
        Assert.All(books, b => Assert.EndsWith("/" + b.TitleOf(null), b.ShortNavPath));
        Assert.Empty(books.GroupBy(b => b.DistinctTitleOf(null)).Where(g => g.Count() > 1).Select(g => g.Key));
        Assert.Equal(8, books.Count(b => b.SharesTitle));
    }

    [Theory]
    [InlineData("s0102m.mul.xml", "\u0926\u0940\u0970 \u0928\u093F\u0970/\u092E\u0939\u093E\u0935\u0917\u094D\u0917\u092A\u093E\u0933\u093F")]
    [InlineData("s0101m.mul.xml", "\u0938\u0940\u0932\u0915\u094D\u0916\u0928\u094D\u0927\u0935\u0917\u094D\u0917\u092A\u093E\u0933\u093F")]
    public void A_title_two_books_share_keeps_its_nikaya(string file, string expected) =>
        Assert.Equal(expected, Books.Inst.Single(b => b.FileName == file).DistinctTitleOf(null));
}
