using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

[ParitySuite("pane-focus")]
public sealed class PaneFocusCases
{
    public sealed record Config;
    public static IEnumerable<CaseData<Config>> Configurations()
    {
        yield return new("levitated", "Tab traversal while a pane covers its sibling", new());
    }

    [ParityScenario("tab", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        await using var host = new AvaloniaHost(writer, 300, 148);
        // Match the plain Box.focusable() markers. Only the focus traversal is under test.
        Border Target(IBrush brush) => new() { Background = brush, Focusable = true, FocusAdorner = null };
        var before = Target(Brushes.Blue);
        var after = Target(Brushes.Red);
        before.Height = after.Height = 24;
        var background = Target(Brushes.Green);
        var overlay = Target(Brushes.Gray);
        var open = new ThreePaneScaffoldValue(PaneAdaptedValue.Expanded,
            new PaneAdaptedValue.Levitated(RelativePoint.Center, new Border()), PaneAdaptedValue.Hidden);
        var state = new MutableThreePaneScaffoldState(open);
        var panes = new ListDetailPaneScaffold
        {
            Height = 100, ScaffoldState = state, DetailPane = new AnimatedPane { Child = background },
            ListPane = new AnimatedPane { Child = overlay }
        };
        host.Mount(new StackPanel { Children = { before, panes, after } });
        host.Frame(0);
        for (var step = 1; step <= 7; step++)
        {
            var time = step * 16000L;
            host.AdvanceTo(time);
            if (step == 1) before.Focus();
            else if (step == 6) await state.SnapToAsync(open with { Secondary = PaneAdaptedValue.Hidden });
            else
            {
                var modifiers = step is 4 or 5 ? RawInputModifiers.Shift : RawInputModifiers.None;
                host.Window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, null);
                host.Window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, null);
            }
            host.Frame(time);
            var targets = new[] { before, background, overlay, after };
            writer.Submit(host.Snapshot($"step-{step}", $"step-{step}", [new("focus", "keyboard", null,
                [Measurement.Numeric("focused", Array.FindIndex(targets, target => target.IsFocused), "index")])]));
        }
    }
}
