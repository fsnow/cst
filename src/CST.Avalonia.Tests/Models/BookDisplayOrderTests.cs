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
        // A key names a book's file, or one of its works as "file#div".
        var moved = CST.Books.DisplayAfter.Keys.Select(k => k.Split('#')[0]).ToList();
        Assert.Contains("e0814n.nrf.xml", moved);

        var byIndex = Books.Where(b => !moved.Contains(b.FileName)).Select(b => b.FileName);
        var byDisplay = Books.InDisplayOrder.Where(b => !moved.Contains(b.FileName)).Select(b => b.FileName);
        Assert.Equal(byIndex, byDisplay);
    }

    // --- Works: one tree entry per work in a file that holds several (#1065) ---------------------------------

    [Fact]
    public void The_Vinaya_tika_folder_shows_each_work_in_the_agreed_order()
    {
        // Agreed 2026-12-16: the Samantapāsādikā's ṭīkās, then each other text with its commentary and ṭīkās.
        var folder = Books.TreeEntries.Where(e => e.NavPath.StartsWith("\u091f\u0940\u0915\u093e/\u0935\u093f\u0928\u092f"))
            .Select(e => e.Key).ToArray();
        Assert.Equal(new[]
        {
            "vin01t1.tik.xml", "vin01t2.tik.xml", "vin02t.tik.xml", "vin06t.nrf.xml", "vin07t.nrf.xml", "vin12t.nrf.xml",
            "vin04t.nrf.xml#vin04t_1", "vin04t.nrf.xml#vin04t_2", "vin04t.nrf.xml#vin04t_3",
            "vin09t.nrf.xml#vin09t_1", "vin09t.nrf.xml#vin09t_2",
            "vin05t.nrf.xml", "vin08t.nrf.xml",
            "vin10t.nrf.xml#vin10t_1", "vin11t.nrf.xml#vin11t_1", "vin10t.nrf.xml#vin10t_2", "vin11t.nrf.xml#vin11t_2",
            "vin13t.nrf.xml#vin13t_1", "vin13t.nrf.xml#vin13t_2", "vin13t.nrf.xml#vin13t_3",
            "vin13t.nrf.xml#vin13t_4", "vin13t.nrf.xml#vin13t_5",
        }, folder);
    }

    [Fact]
    public void Every_book_has_an_entry_and_a_work_stays_in_its_books_folder()
    {
        var entries = Books.TreeEntries;
        Assert.Equal(entries.Count, entries.Select(e => e.Key).Distinct().Count());
        Assert.Equal(entries.Count, entries.Select(e => e.NavPath).Distinct().Count());
        foreach (var book in Books)
            Assert.Contains(entries, e => e.Book == book);
        foreach (var e in entries.Where(e => e.DivId != null))
        {
            var folder = e.Book.LongNavPath[..e.Book.LongNavPath.LastIndexOf('/')];
            Assert.StartsWith(folder + "/", e.NavPath);
            Assert.NotEmpty(e.Book.Works!);
        }
        // A book without works is one entry, at its own path.
        Assert.Contains(entries, e => e.Key == "vin05t.nrf.xml" && e.NavPath == Books["vin05t.nrf.xml"].LongNavPath);
    }

    [Fact]
    public void A_book_is_listed_where_its_first_entry_is_shown()
    {
        var display = Books.InDisplayOrder.Select(b => b.FileName).ToList();
        // vin09t's first work follows vin04t's last, so vin09t is listed right after vin04t; vin12t follows vin07t.
        Assert.Equal(display.IndexOf("vin04t.nrf.xml") + 1, display.IndexOf("vin09t.nrf.xml"));
        Assert.Equal(display.IndexOf("vin07t.nrf.xml") + 1, display.IndexOf("vin12t.nrf.xml"));
    }
}
