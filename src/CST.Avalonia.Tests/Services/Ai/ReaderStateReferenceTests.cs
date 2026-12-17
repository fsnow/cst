using CST.Avalonia.Services.Ai;
using CST.Avalonia.ViewModels;
using CST.Navigation;
using Xunit;

namespace CST.Avalonia.Tests.Services.Ai;

/// <summary>
/// Which paragraph a turn is about, and in which section. A printed paragraph number repeats within a book
/// wherever the print restarts its numbering per section, so the number travels with its section, and the two
/// are never taken from different places. (#447 step 2, #649)
/// </summary>
public class ReaderStateReferenceTests
{
    private static NavigationReference.Paragraph Para(NavigationReference r) =>
        Assert.IsType<NavigationReference.Paragraph>(r);

    [Fact]
    public void Without_a_selection_the_scroll_paragraph_and_its_section_are_the_reference()
    {
        var state = new ReaderState("s0501m.mul.xml", 5, null, Section: "kn1_6");

        Assert.Equal(new NavigationReference.Paragraph(5, "kn1_6"), Para(state.Position));
        Assert.Equal(new NavigationReference.Paragraph(5, "kn1_6"), Para(state.PassageReference));
    }

    [Fact]
    public void A_selection_takes_its_own_paragraph_and_section()
    {
        var state = new ReaderState("s0501m.mul.xml", 5, "x",
            SelectionParagraph: 3, Section: "kn1_6", SelectionSection: "kn1_7");

        Assert.Equal(new NavigationReference.Paragraph(3, "kn1_7"), Para(state.PassageReference));
        Assert.Equal(new NavigationReference.Paragraph(5, "kn1_6"), Para(state.Position));   // where the viewport is
    }

    [Fact]
    public void A_selection_paragraph_without_a_section_does_not_borrow_the_scrolls()
    {
        // The scroll's section names where the viewport is, not where the selection is; pairing it with the
        // selection's number could point at a paragraph that exists in neither place.
        var state = new ReaderState("s0501m.mul.xml", 5, "x", SelectionParagraph: 3, Section: "kn1_6");

        Assert.Equal(new NavigationReference.Paragraph(3, null), Para(state.PassageReference));
    }

    [Fact]
    public void An_unstructured_book_has_no_section_and_the_number_stands_alone()
    {
        var state = new ReaderState("e0101n.mul.xml", 12, null);

        Assert.Equal(new NavigationReference.Paragraph(12, null), Para(state.PassageReference));
    }

    // The sub-book of a Multi volume, for Go To paragraph (#596): matched against the book's own book-div ids,
    // not cut at the first underscore, which a book div's id can itself contain ("vin09t_1").
    [Theory]
    [InlineData("an5_3", "an5")]
    [InlineData("an5_3_1", "an5")]
    [InlineData("an5", "an5")]                // a paragraph directly in the book div
    [InlineData("an10_2", "an10")]            // not "an1"
    [InlineData("vin09t_1_1_2", "vin09t_1")]  // the id holds an underscore
    [InlineData("vin09t_10", null)]           // not inside vin09t_1
    [InlineData("other_1", null)]
    [InlineData(null, null)]
    [InlineData("", null)]
    public void The_book_div_of_a_section_is_the_book_id_it_extends(string? section, string? expected)
    {
        var bookDivs = new[] { "an1", "an5", "an10", "vin09t_1", "vin09t_2" };
        Assert.Equal(expected, BookDisplayViewModel.BookDivOf(section, bookDivs));
    }
}
