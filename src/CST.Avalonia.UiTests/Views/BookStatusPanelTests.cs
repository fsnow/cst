using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using CST.Avalonia.Controls;
using CST.Avalonia.ViewModels;
using Xunit;

namespace CST.Avalonia.UiTests.Views;

/// <summary>The book status bar's panel, laid out in the headless renderer, which gives every
/// character the same width. (#1181)</summary>
public class BookStatusPanelTests
{
    private const string Path = "Su. Pi./Di. Ni./Silakkhandhavaggapali";
    private const string Title = "Silakkhandhavaggapali";

    private static readonly StatusField[] Fields =
    {
        new("Myanmar: 1.0044", "M 1.0044"), new("Para: 150", "\u00B6150"), new("VRI: 1.0042", "V 1.0042"),
        new("PTS: 1.0047", "P 1.0047"), new("Thai: 1.0061", "T 1.0061"),
    };

    private static (BookStatusPanel Panel, TextBlock Left, TextBlock Right) Build()
    {
        var left = new TextBlock { Margin = new Thickness(8, 0) };
        var right = new TextBlock { Margin = new Thickness(8, 0) };
        var panel = new BookStatusPanel { Fields = Fields, BookPath = Path, BookTitle = Title, LabelsTip = "labels" };
        panel.Children.Add(left);
        panel.Children.Add(right);
        return (panel, left, right);
    }

    private static void LayOut(BookStatusPanel panel, double width)
    {
        panel.Measure(new Size(width, 26));
        panel.Arrange(new Rect(0, 0, width, 26));
    }

    [AvaloniaFact]
    public void Nothing_overlaps_or_leaves_the_bar_at_any_width_and_growing_restores_it_all()
    {
        var (panel, left, right) = Build();
        LayOut(panel, 2000);
        Assert.Equal((StatusBarFit.FullText(Fields), Path), (left.Text, right.Text));
        Assert.Equal("labels", ToolTip.GetTip(left));
        Assert.Null(ToolTip.GetTip(right));

        for (var width = 1200; width >= 40; width -= 7)
        {
            LayOut(panel, width);
            Assert.StartsWith("M", left.Text);
            Assert.True(left.DesiredSize.Width <= width, $"left at {width}");
            Assert.True(left.Bounds.Right <= width + 0.5, $"left inside at {width}");
            if (right.IsVisible)
            {
                Assert.True(left.DesiredSize.Width + right.DesiredSize.Width <= width + 0.5, $"both at {width}");
                Assert.True(left.Bounds.Right <= right.Bounds.Left + 0.5, $"apart at {width}");
                Assert.True(right.Bounds.Right <= width + 0.5, $"right inside at {width}");
            }
            if (left.Text != StatusBarFit.FullText(Fields) || right.Text != Path)
                Assert.Equal(StatusBarFit.FullText(Fields) + "\n" + Path + "\nlabels", ToolTip.GetTip(left));
        }
        Assert.Equal("M 1.0044", left.Text);
        Assert.False(right.IsVisible);

        LayOut(panel, 2000);
        Assert.Equal((StatusBarFit.FullText(Fields), Path), (left.Text, right.Text));
        Assert.True(right.IsVisible);
        Assert.Equal("labels", ToolTip.GetTip(left));
    }

    [AvaloniaFact]
    public void New_page_numbers_reach_the_bar()
    {
        var (panel, left, _) = Build();
        var window = new Window { Width = 1200, Height = 60, Content = panel };
        window.Show();
        try
        {
            panel.Fields = Fields.Skip(1).ToArray();
            window.UpdateLayout();
            Assert.StartsWith("Para: 150", left.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void A_script_change_reaches_the_bar()
    {
        var (panel, left, right) = Build();
        LayOut(panel, 2000);
        panel.BookPath = "New/Path";
        LayOut(panel, 2000);
        Assert.Equal("New/Path", right.Text);

        var titleOnly = left.DesiredSize.Width + 20;
        panel.BookPath = Path;
        panel.BookTitle = "T";
        LayOut(panel, titleOnly + 10);
        Assert.Equal("T", right.Text);
        panel.BookTitle = "U";
        LayOut(panel, titleOnly + 10);
        Assert.Equal("U", right.Text);

        panel.LabelsTip = "new labels";
        LayOut(panel, 2000);
        Assert.Equal("new labels", ToolTip.GetTip(left));
    }

    /// <summary>The book pane above the bar would jump if the bar changed height. (#1181)</summary>
    [AvaloniaFact]
    public void The_bar_keeps_its_height_when_the_title_goes()
    {
        var (panel, _, right) = Build();
        right.Padding = new Thickness(0, 20);   // taller than the references, as a large book font is
        panel.Measure(new Size(2000, double.PositiveInfinity));
        var full = panel.DesiredSize.Height;
        panel.Measure(new Size(100, double.PositiveInfinity));
        Assert.False(right.IsVisible);
        Assert.True(full > 40);
        Assert.Equal(full, panel.DesiredSize.Height);
    }

    /// <summary>Only that the bar is fitted again: the headless renderer gives a character the same width at every
    /// font size, so the outcome can't be seen here.</summary>
    [AvaloniaFact]
    public void A_new_book_font_size_refits_the_bar()
    {
        var (panel, _, right) = Build();
        LayOut(panel, 800);
        Assert.True(panel.IsMeasureValid);
        right.FontSize *= 2;
        Assert.False(panel.IsMeasureValid);
        LayOut(panel, 800);
        right.FontFamily = new global::Avalonia.Media.FontFamily("Other");
        Assert.False(panel.IsMeasureValid);
    }
}
