using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CST.Avalonia.Services;
using CST.Avalonia.Services.Presentation;
using CST.Avalonia.ViewModels;
using CST.Conversion;
using Dock.Model.Core;
using Dock.Model.Mvvm.Controls;
using Xunit;

namespace CST.Avalonia.Tests.Services.LocalApiSource;

/// <summary>
/// Tabs addressed by windowId (#1190). [fsnow, 2026-12-05] "Is it possible to send back a window ID to the caller,
/// then have the caller send back that window ID, optionally, to navigate to a new book or page in the same
/// window", and "This would also allow me to set up a side by side layout and you could independently navigate
/// within the two windows."
/// </summary>
public class WindowIdTabTests
{
    private sealed class TestDockFactory : CstDockFactory
    {
        internal override IEnumerable<IDock> GetFloatingLayouts() => Enumerable.Empty<IDock>();
    }

    public WindowIdTabTests() => ReactiveUiTestInit.Ensure();

    private static (TestDockFactory Factory, DocumentDock Documents, List<BookDisplayViewModel> Books) Make(int books)
    {
        var documents = new DocumentDock { Id = "Documents", VisibleDockables = new ObservableCollection<IDockable>() };
        var root = new RootDock { Id = "MainRoot", VisibleDockables = new ObservableCollection<IDockable> { documents } };
        documents.Owner = root;
        var factory = new TestDockFactory { _context = root };
        for (var i = 0; i < books; i++)
            factory.OpenBook(CST.Books.Inst[i], anchor: null, bookScript: null,
                windowId: $"Book_{i}_window_test_{System.Guid.NewGuid():N}");
        var opened = documents.VisibleDockables!.OfType<BookDisplayViewModel>().ToList();
        foreach (var book in opened) book.Owner = documents;   // Dock sets this when it initialises a layout
        return (factory, documents, opened);
    }

    [Fact]
    public void An_open_reports_the_id_of_the_tab_it_added()
    {
        var (factory, _, books) = Make(2);
        Assert.Equal(books[1].Id, factory.LastOpenedDocumentId);
        Assert.Same(books[0], factory.FindBookTab(books[0].Id));
        Assert.Null(factory.FindPdfTab(books[0].Id));
    }

    [Fact]
    public void Another_book_replaces_the_tab_in_the_same_place()
    {
        var (factory, documents, books) = Make(3);
        var other = CST.Books.Inst[10];

        var replacement = factory.ReplaceBook(books[1], other, anchor: null, bookScript: null,
            searchTerms: null, searchPositions: null, hitIndex: null);

        Assert.NotNull(replacement);
        Assert.Equal(other.FileName, replacement!.Book.FileName);
        Assert.NotEqual(books[1].Id, replacement.Id);
        Assert.Equal(new IDockable[] { books[0], replacement, books[2] }, documents.VisibleDockables!.ToArray());
        Assert.Same(replacement, documents.ActiveDockable);
        Assert.Null(factory.FindBookTab(books[1].Id));
    }

    [Fact]
    public void The_listing_names_every_tab_and_the_one_in_front()
    {
        var (factory, documents, books) = Make(2);
        documents.ActiveDockable = books[0];
        var tabs = factory.OpenTabs();
        Assert.Equal(books.Select(b => b.Id), tabs.Select(t => t.Tab.Id));
        Assert.Equal(new[] { true, false }, tabs.Select(t => t.Front));
        Assert.All(tabs, t => Assert.False(t.Floating));
    }

    [Fact]
    public void Showing_a_tab_brings_it_to_the_front_of_its_dock()
    {
        var (factory, documents, books) = Make(2);
        documents.ActiveDockable = books[1];
        factory.ShowTab(books[0]);
        Assert.Same(books[0], documents.ActiveDockable);
    }

    private static PresentationRequest Request(string file, IReadOnlyList<string>? terms = null) =>
        new() { Book = CST.Books.Inst[file], SearchTerms = terms };

    [Fact]
    public void Another_place_in_the_same_book_moves_the_tab_in_place()
    {
        var req = Request("s0101m.mul.xml");
        Assert.True(PresentationPlanner.CanMoveInPlace("s0101m.mul.xml", Script.Latin, req,
            new PresentationPlan(false, "V1.0010", null, null)));
        var sameScript = req with { Script = Script.Latin };
        Assert.True(PresentationPlanner.CanMoveInPlace("s0101m.mul.xml", Script.Latin, sameScript,
            new PresentationPlan(false, "V1.0010", null, null)));
    }

    [Fact]
    public void Another_script_replaces_the_tab()
    {
        // A script change reloads the book, which restores its old position over an in-place move.
        var req = Request("s0101m.mul.xml") with { Script = Script.Devanagari };
        Assert.False(PresentationPlanner.CanMoveInPlace("s0101m.mul.xml", Script.Latin, req,
            new PresentationPlan(false, "V1.0010", null, null)));
    }

    [Fact]
    public void A_queued_anchor_replaces_any_other_pending_move_and_tells_the_view()
    {
        var (_, _, books) = Make(1);
        var tab = books[0];
        int raised = 0;
        tab.AnchorNavigationQueued += () => raised++;

        tab.QueueAnchorNavigation("V1.0010");

        Assert.Equal(1, raised);
        Assert.True(tab.HasPendingAnchorNavigation);
        Assert.Null(tab.TakePendingPositionToken());
        Assert.Null(tab.TakePendingHitNavigation());
        Assert.Equal("V1.0010", tab.TakePendingAnchorNavigation());
        Assert.False(tab.HasPendingAnchorNavigation);
    }

    [Fact]
    public void Another_book_or_highlights_or_a_hit_replace_the_tab()
    {
        Assert.False(PresentationPlanner.CanMoveInPlace("s0101m.mul.xml", Script.Latin, Request("s0102m.mul.xml"),
            new PresentationPlan(false, null, null, null)));
        Assert.False(PresentationPlanner.CanMoveInPlace("s0101m.mul.xml", Script.Latin,
            Request("s0101m.mul.xml", new[] { "x" }), new PresentationPlan(true, null, null, null)));
        Assert.False(PresentationPlanner.CanMoveInPlace("s0101m.mul.xml", Script.Latin, Request("s0101m.mul.xml"),
            new PresentationPlan(false, null, 2, null)));
    }
}
