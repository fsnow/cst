using System.Linq;
using Xunit;

namespace CST.Avalonia.Tests.Models;

/// <summary>
/// A book's Index is its position in the book list and is stored, so a new book can only be appended. Its place in
/// the book tree comes from DisplayOrder instead: e0814n (Suttamālā, Index 217) is shown after e0804n (Dhātumālā).
/// </summary>
public class BookDisplayOrderTests
{
    private static readonly CST.Books Books = CST.Books.Inst;

    [Fact]
    public void Suttamala_keeps_its_number_and_is_shown_after_the_Dhatumala()
    {
        var order = Books.InDisplayOrder.Select(b => b.FileName).ToList();

        Assert.Equal(217, Books["e0814n.nrf.xml"].Index);
        Assert.Equal(order.IndexOf("e0804n.nrf.xml") + 1, order.IndexOf("e0814n.nrf.xml"));
        Assert.Equal("e0805n.nrf.xml", order[order.IndexOf("e0814n.nrf.xml") + 1]);
    }

    [Fact]
    public void Display_order_holds_every_book_once_and_numbers_them_by_position()
    {
        var display = Books.InDisplayOrder;

        Assert.Equal(Books.Count, display.Count);
        Assert.Equal(Books.Count, display.Select(b => b.FileName).Distinct().Count());
        for (int i = 0; i < display.Count; i++)
            Assert.Equal(i, display[i].DisplayOrder);
    }

    [Fact]
    public void Index_order_is_unchanged()
    {
        int i = 0;
        foreach (var book in Books)
        {
            Assert.Equal(i, book.Index);
            Assert.Same(book, Books[i]);
            i++;
        }
    }

    [Fact]
    public void Books_that_are_not_moved_keep_their_Index_order()
    {
        // Only the books in Books.cs's DisplayAfter table change place; the rest stay in Index order. Read from the
        // table, so that a new entry (e0813n2) needs no change here.
        var moved = CST.Books.DisplayAfter.Keys.ToList();
        Assert.Contains("e0814n.nrf.xml", moved);

        var byIndex = Books.Where(b => !moved.Contains(b.FileName)).Select(b => b.FileName);
        var byDisplay = Books.InDisplayOrder.Where(b => !moved.Contains(b.FileName)).Select(b => b.FileName);
        Assert.Equal(byIndex, byDisplay);
    }
}
