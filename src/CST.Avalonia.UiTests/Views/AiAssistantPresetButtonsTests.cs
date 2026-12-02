using System.Linq;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.VisualTree;
using CST.Avalonia.UiTests.TestSupport;
using CST.Avalonia.ViewModels;
using CST.Avalonia.Views;
using Xunit;

namespace CST.Avalonia.UiTests.Views;

/// <summary>
/// The Assistant's buttons with and without a book open (#1137). [fsnow, 2026-11-19] "I want an "Ask" button to be
/// available even if no book is open. [...] Other buttons should grey out if no books are open." The four presets
/// say why in a tooltip, "Open a book first.", shown only while no book is open. Asserted on the real panel, so a
/// binding that names the wrong property fails here rather than shipping.
/// </summary>
public class AiAssistantPresetButtonsTests
{
    private static readonly string[] Presets =
        { "assistant.explain", "assistant.translate", "assistant.grammar", "assistant.word-by-word" };

    [AvaloniaFact]
    public void With_no_book_open_the_presets_grey_out_with_a_reason_and_Ask_still_works()
    {
        var vm = new AiAssistantViewModel(null, null, null, null) { Question = "what is a jhāna?" };
        var panel = new AiAssistantPanel { DataContext = vm };
        var window = StyleProbe.Show(panel, ThemeVariant.Light);
        try
        {
            vm.HasOpenBook = false;
            StyleProbe.Pump(window);

            foreach (var id in Presets)
            {
                var button = Button(panel, id);
                Assert.False(button.IsEnabled, id);
                Assert.Equal("Open a book first.", ToolTip.GetTip(button));
                // Avalonia shows no tooltip on a disabled control without this.
                Assert.True(ToolTip.GetShowOnDisabled(button), id);
            }

            Assert.True(Button(panel, "assistant.ask").IsEnabled);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void With_a_book_open_the_presets_are_enabled_and_carry_no_tooltip()
    {
        var vm = new AiAssistantViewModel(null, null, null, null);
        var panel = new AiAssistantPanel { DataContext = vm };
        var window = StyleProbe.Show(panel, ThemeVariant.Light);
        try
        {
            vm.HasOpenBook = false;
            StyleProbe.Pump(window);
            vm.HasOpenBook = true;
            StyleProbe.Pump(window);

            foreach (var id in Presets)
            {
                var button = Button(panel, id);
                Assert.True(button.IsEnabled, id);
                Assert.Null(ToolTip.GetTip(button));
            }
        }
        finally
        {
            window.Close();
        }
    }

    private static Button Button(AiAssistantPanel panel, string automationId) =>
        panel.GetVisualDescendants().OfType<Button>()
            .Single(b => AutomationProperties.GetAutomationId(b) == automationId);
}
