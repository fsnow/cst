using System.Linq;
using CST;
using CST.Avalonia.Models;
using CST.Avalonia.Services;
using CST.Avalonia.ViewModels;
using CST.Conversion;
using Moq;
using Xunit;

namespace CST.Avalonia.Tests.Models;

/// <summary>
/// A file that holds several works (#1065) is named by the work in its tab, in Recents, and counted once in the
/// Open Book dialog's folder counts.
/// </summary>
public sealed class BookWorkTitleTests
{
    private static Book TwoWorks() => new()
    {
        Index = 7, FileName = "w.xml", LongNavPath = "Folder/Whole",
        Works = new[] { new BookWork("Folder/First", "w_1"), new BookWork("Folder/Second", "w_2") },
    };

    [Theory]
    [InlineData("w_1", "w_1")]
    [InlineData("w_2", "w_2")]
    [InlineData("w_2_3_1", "w_2")]
    [InlineData("para12_w_2", "w_2")]
    [InlineData("w_10", null)]      // not inside w_1
    [InlineData("other", null)]
    [InlineData(null, null)]
    public void WorkAt_finds_the_work_an_anchor_is_in(string? anchor, string? expected) =>
        Assert.Equal(expected, TwoWorks().WorkAt(anchor)?.DivId);

    [Fact]
    public void A_book_without_works_has_no_work_and_keeps_its_title()
    {
        var book = new Book { FileName = "b.xml", LongNavPath = "Folder/Book" };
        Assert.Null(book.WorkAt("b_1"));
        Assert.Equal("Book", book.TitleOf(null));
    }

    [Fact]
    public void A_work_is_titled_by_the_last_segment_of_its_path()
    {
        var book = TwoWorks();
        Assert.Equal("Second", book.TitleOf(book.WorkAt("w_2_1")));
        Assert.Equal("Whole", book.TitleOf(null));
    }

    private static RecentBooksService Recents()
    {
        var state = new ApplicationState();
        state.Preferences.MaxRecentBooks = 10;
        var mock = new Mock<IApplicationStateService>();
        mock.SetupGet(s => s.Current).Returns(state);
        return new RecentBooksService(mock.Object);
    }

    [Fact]
    public void Two_works_of_one_file_are_two_recent_entries_named_by_the_work()
    {
        var svc = Recents();
        var book = TwoWorks();
        svc.Record(book, "w_1");
        svc.Record(book, "w_2");
        svc.Record(book, "w_1");   // promoted, not duplicated

        Assert.Equal(new[] { "w_1", "w_2" }, svc.Items.Select(i => i.WorkDivId));
        Assert.Equal(new[] { "First", "Second" }, svc.Items.Select(i => i.DisplayName));
        Assert.Equal("Second", RecentBooksService.DisplayName(book, Script.Devanagari, "w_2"));
    }

    [Fact]
    public void A_book_opened_outside_its_works_is_recorded_as_its_first_work()
    {
        var svc = Recents();
        svc.Record(TwoWorks());
        Assert.Equal("w_1", svc.Items.Single().WorkDivId);
        Assert.Equal("First", svc.Items.Single().DisplayName);
    }

    [Fact]
    public void An_entry_saved_without_a_work_merges_with_the_first_work()
    {
        var svc = Recents();
        var book = TwoWorks();
        ((System.Collections.Generic.List<RecentBookItem>)svc.Items).Add(
            new RecentBookItem { BookIndex = 7, BookFileName = "w.xml", DisplayName = "Whole" });   // before #1065
        svc.Record(book, "w_1");

        Assert.Equal("w_1", svc.Items.Single().WorkDivId);
        Assert.Equal("First", RecentBooksService.DisplayName(book, Script.Devanagari, null));
    }

    private static BookTreeNode Leaf(Book book) =>
        new() { NodeType = BookTreeNodeType.Book, CstBook = book };

    [Fact]
    public void A_folder_counts_a_file_with_several_entries_once()
    {
        var folder = new BookTreeNode { NodeType = BookTreeNodeType.Category };
        var works = TwoWorks();
        folder.Children.Add(Leaf(works));
        folder.Children.Add(Leaf(works));
        folder.Children.Add(Leaf(new Book { Index = 8, FileName = "x.xml" }));
        var root = new BookTreeNode { NodeType = BookTreeNodeType.Category };
        root.Children.Add(folder);

        OpenBookDialogViewModel.CalculateChildCountRecursive(root);

        Assert.Equal(2, folder.BookCount);
        Assert.Equal(2, root.BookCount);
    }

    [Fact]
    public void The_real_tree_counts_add_up_to_the_number_of_books()
    {
        var distinct = CST.Books.Inst.TreeEntries.Select(e => e.Book.Index).Distinct().Count();
        Assert.Equal(CST.Books.Inst.Count, distinct);
        Assert.True(CST.Books.Inst.TreeEntries.Count > CST.Books.Inst.Count);   // the premise: some files have several entries
    }
}
