using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Xunit;

namespace Material3Expressive.Tests;

public class FrameInteractionSourceTests
{
    [AvaloniaTheory]
    [InlineData("button")]
    [InlineData("toggle")]
    [InlineData("card")]
    [InlineData("chip")]
    [InlineData("icon")]
    [InlineData("fab")]
    public void OnlyThePreviousSourceIsCollectingBetweenFrames(string kind)
    {
        using var clock = new MotionTestClockScope();
        var button = Create(kind);
        var old = new MaterialInteractionSource();
        var replacement = new MaterialInteractionSource();
        SetSource(button, old);
        var window = DialogTests.Show(button);
        try
        {
            var controller = MaterialInteraction.GetOrCreate(button);
            var hover = new MaterialInteractionEvent.HoverEnter();
            old.Emit(hover);
            SetSource(button, replacement);
            Assert.Equal(InteractionState.Hovered, controller.Interaction);
            old.Emit(new MaterialInteractionEvent.HoverExit(hover));
            replacement.Emit(new MaterialInteractionEvent.Press(new Point(10, 10)));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(InteractionState.None, controller.Interaction);
            old.Emit(new MaterialInteractionEvent.HoverEnter());
            Assert.Equal(InteractionState.None, controller.Interaction);
            replacement.Emit(new MaterialInteractionEvent.HoverEnter());
            Assert.Equal(InteractionState.Hovered, controller.Interaction);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("button")]
    [InlineData("card")]
    [InlineData("chip")]
    [InlineData("icon")]
    [InlineData("fab")]
    public void DetachingFromNativeCancelDoesNotInstallThePendingSource(string kind)
    {
        using var clock = new MotionTestClockScope();
        var button = Create(kind);
        var old = new MaterialInteractionSource();
        var replacement = new MaterialInteractionSource();
        SetSource(button, old);
        var host = new Grid { Children = { button } };
        var window = DialogTests.Show(host);
        try
        {
            var events = new List<MaterialInteractionEvent>();
            old.Interaction += interaction =>
            {
                events.Add(interaction);
                if (interaction is MaterialInteractionEvent.CancelPress) host.Children.Remove(button);
            };
            var center = button.TranslatePoint(new Rect(button.Bounds.Size).Center, window)!.Value;
            window.MouseMove(center);
            window.MouseDown(center, MouseButton.Left);
            Assert.Single(events.OfType<MaterialInteractionEvent.Press>());
            SetSource(button, replacement);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
            Assert.Empty(host.Children);
            Assert.Same(Assert.Single(events.OfType<MaterialInteractionEvent.Press>()),
                Assert.Single(events.OfType<MaterialInteractionEvent.CancelPress>()).Start);
            Assert.Same(Assert.Single(events.OfType<MaterialInteractionEvent.HoverEnter>()),
                Assert.Single(events.OfType<MaterialInteractionEvent.HoverExit>()).Start);
            replacement.Emit(new MaterialInteractionEvent.HoverEnter());
            Assert.Equal(InteractionState.None, MaterialInteraction.GetOrCreate(button).Interaction);
        }
        finally { window.Close(); }
    }

    private static Button Create(string kind) => kind switch
    {
        "toggle" => new ToggleButton(),
        "button" => new Button(),
        "card" => new Card { IsClickable = true, Content = new Border { Width = 100, Height = 56 } },
        "chip" => new InputChip { Content = "Chip" },
        "icon" => new IconButton(),
        "fab" => new FloatingActionButton(),
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };

    private static void SetSource(Button owner, MaterialInteractionSource source)
    {
        switch (owner)
        {
            case Card card: card.InteractionSource = source; break;
            case Chip chip: chip.InteractionSource = source; break;
            case IconButton icon: icon.InteractionSource = source; break;
            case FloatingActionButton fab: fab.InteractionSource = source; break;
            default: MaterialButton.SetInteractionSource(owner, source); break;
        }
    }
}
