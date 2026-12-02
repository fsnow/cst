using System;
using System.Linq;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CST.Avalonia.UiTests.TestSupport;
using CST.Avalonia.ViewModels;
using CST.Avalonia.Views;
using Xunit;

namespace CST.Avalonia.UiTests.Views;

/// <summary>
/// The Assistant's question box (#1063). [fsnow] "I think we should have a multi-line input and support
/// shift+enter", and "also make the box multi-line and expandable". Keys are pressed for real through the headless
/// window, so the tests cover the routing (key bindings, tunnel handler, the TextBox's own Enter handling) and not
/// just the handler in isolation.
/// </summary>
public class AiAssistantQuestionBoxTests
{
    [AvaloniaFact]
    public void Shift_Enter_inserts_a_line_break_and_does_not_send()
    {
        var (window, box, vm) = Show();
        try
        {
            var asked = CountAsks(vm);
            Type(window, box, "first");
            window.KeyPress(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null);
            window.KeyTextInput("second");
            StyleProbe.Pump(window);

            Assert.Equal("first" + box.NewLine + "second", box.Text);
            Assert.Equal(box.Text, vm.Question);
            Assert.Equal(0, asked());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void Enter_sends_and_types_no_line_break()
    {
        var (window, box, vm) = Show();
        try
        {
            var asked = CountAsks(vm);
            Type(window, box, "a question");
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            StyleProbe.Pump(window);

            Assert.Equal(1, asked());
            Assert.DoesNotContain('\n', box.Text ?? "");
            Assert.DoesNotContain('\r', box.Text ?? "");
        }
        finally
        {
            window.Close();
        }
    }

    // Enter with a modifier other than Shift did nothing under the old KeyBinding (it matched plain Enter only);
    // with AcceptsReturn on, the TextBox would now type a line break for it unless the handler stops it.
    [AvaloniaTheory]
    [InlineData(RawInputModifiers.Control)]
    [InlineData(RawInputModifiers.Alt)]
    [InlineData(RawInputModifiers.Meta)]
    public void Enter_with_another_modifier_neither_sends_nor_types_a_line_break(RawInputModifiers modifiers)
    {
        var (window, box, vm) = Show();
        try
        {
            var asked = CountAsks(vm);
            Type(window, box, "text");
            window.KeyPress(Key.Enter, modifiers, PhysicalKey.Enter, null);
            StyleProbe.Pump(window);

            Assert.Equal("text", box.Text);
            Assert.Equal(0, asked());
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_box_accepts_returns_and_its_cap_is_a_share_of_the_space_it_shares_with_the_transcript()
    {
        var (window, box, _) = Show(height: 1000);
        try
        {
            Assert.True(box.AcceptsReturn);
            var transcript = Transcript(window);
            var shared = transcript.Bounds.Height + box.Bounds.Height;
            Assert.Equal(shared * AiAssistantPanel.QuestionBoxHeightShare, box.MaxHeight, 1);
            Assert.True(box.MaxHeight > 90, "A tall panel must give the box more room than the old fixed cap.");
        }
        finally
        {
            window.Close();
        }
    }

    // [fsnow] chose "Share of the space left": with the box full, the transcript keeps most of the space the two
    // share. A share of the whole panel left it 89 px of a 400 px panel; this asserts the transcript keeps at
    // least (1 - share) of the shared space on a short panel and a tall one.
    [AvaloniaTheory]
    [InlineData(400)]
    [InlineData(800)]
    public void A_full_box_leaves_the_transcript_most_of_the_space(double height)
    {
        var (window, box, _) = Show(height: height);
        try
        {
            Type(window, box, "one");
            for (var i = 0; i < 60; i++)
            {
                window.KeyPress(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null);
                window.KeyTextInput("line");
            }
            StyleProbe.Pump(window);

            var transcript = Transcript(window).Bounds.Height;
            var shared = transcript + box.Bounds.Height;
            Assert.True(box.Bounds.Height >= AiAssistantPanel.QuestionBoxMinCap - 0.5, "The full box should reach at least the floor.");
            if (shared * AiAssistantPanel.QuestionBoxHeightShare > AiAssistantPanel.QuestionBoxMinCap)
                Assert.True(transcript >= shared * (1 - AiAssistantPanel.QuestionBoxHeightShare) - 1,
                    $"Transcript {transcript} of {shared} shared.");
        }
        finally
        {
            window.Close();
        }
    }

    // Shrinking a tall panel must bring the cap back down to the floor. Starting tall matters: the XAML's own
    // MaxHeight equals the floor, so a panel that starts short would pass with no size handler at all.
    [AvaloniaFact]
    public void Shrinking_the_panel_lowers_the_cap_to_the_floor()
    {
        var (window, box, _) = Show(height: 1000);
        try
        {
            Assert.True(box.MaxHeight > AiAssistantPanel.QuestionBoxMinCap);
            window.Height = 150;
            StyleProbe.Pump(window);
            Assert.Equal(AiAssistantPanel.QuestionBoxMinCap, box.MaxHeight);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void The_box_grows_with_its_lines_and_stops_at_the_cap()
    {
        var (window, box, _) = Show(height: 1000);
        try
        {
            Type(window, box, "one");
            var oneLine = box.Bounds.Height;

            for (var i = 0; i < 60; i++)
            {
                window.KeyPress(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null);
                window.KeyTextInput("line");
            }
            StyleProbe.Pump(window);

            Assert.True(box.Bounds.Height > oneLine * 3, $"The box did not grow: {oneLine} -> {box.Bounds.Height}.");
            Assert.True(box.Bounds.Height <= box.MaxHeight + 0.5, $"The box outgrew its cap: {box.Bounds.Height} > {box.MaxHeight}.");
        }
        finally
        {
            window.Close();
        }
    }

    // The Ask button is disabled for a box holding only whitespace (CanAskQuestion); Enter must agree with it.
    // Shift+Enter makes such a box easy to produce.
    [AvaloniaFact]
    public void Enter_on_a_box_holding_only_line_breaks_sends_nothing()
    {
        var (window, box, vm) = Show();
        try
        {
            var asked = CountAsks(vm);
            box.Focus();
            StyleProbe.Pump(window);
            window.KeyPress(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null);
            window.KeyPress(Key.Enter, RawInputModifiers.Shift, PhysicalKey.Enter, null);
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            StyleProbe.Pump(window);

            Assert.False(vm.CanAskQuestion);
            Assert.Equal(0, asked());
            Assert.Equal(box.NewLine + box.NewLine, box.Text);
        }
        finally
        {
            window.Close();
        }
    }

    private static (Window Window, TextBox Box, AiAssistantViewModel Vm) Show(double height = 640)
    {
        var vm = new AiAssistantViewModel(null, null, null, null);
        var panel = new AiAssistantPanel { DataContext = vm };
        var window = StyleProbe.Show(panel, ThemeVariant.Light, height: height);
        StyleProbe.Pump(window);
        var box = panel.GetVisualDescendants().OfType<TextBox>()
            .Single(b => AutomationProperties.GetAutomationId(b) == "assistant.question");
        return (window, box, vm);
    }

    private static ScrollViewer Transcript(Window window) =>
        ((AiAssistantPanel)window.Content!).FindControl<ScrollViewer>("Transcript")!;

    private static void Type(Window window, TextBox box, string text)
    {
        box.Focus();
        StyleProbe.Pump(window);
        window.KeyTextInput(text);
        StyleProbe.Pump(window);
        Assert.Equal(text, box.Text);
    }

    private static Func<int> CountAsks(AiAssistantViewModel vm)
    {
        var count = 0;
        vm.AskQuestionCommand.IsExecuting.Subscribe(executing => { if (executing) count++; });
        return () => count;
    }
}
