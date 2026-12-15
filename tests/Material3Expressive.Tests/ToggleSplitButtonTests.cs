using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Xunit;
using Comp = Material3Expressive.Tokens.MaterialTokens.Comp;
using System.ComponentModel;
using Split = Material3Expressive.Components.SplitButton;

namespace Material3Expressive.Tests;

public class ToggleSplitButtonTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void OvershootingCornersStayInsideTheOutlineWithoutStoppingTheSpring(bool cut)
    {
        using var clock = new MotionTestClockScope();
        var button = new ToggleButton { Width = 148, Height = 72, Content = "Choice" };
        MaterialButton.SetShape(button, Corners(152, new(.25, RelativeUnit.Relative), 95, new(3, RelativeUnit.Absolute)));
        ToggleButtonAppearance.SetCheckedShape(button, Corners(7, new(120, RelativeUnit.Absolute), 11, new(.95, RelativeUnit.Relative)));
        var window = Show(button);
        try
        {
            button.Theme = (ControlTheme)window.FindResource("MaterialFilledToggleButtonTheme")!;
            window.SetRenderScaling(4);
            window.UpdateLayout();
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            var surface = Surface(button);
            var crossedZero = false;
            button.IsChecked = true;
            for (var frame = 1; frame <= 40; frame++)
            {
                clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
                if (frame == 3) { button.Width = 96; button.Height = 48; }
                if (frame == 6) { button.Width = 72; button.Height = 104; }
                window.UpdateLayout();
                var progress = surface.CurrentShapeMotion!.Value.Progress;
                if (152 * (1 - progress) + 7 * progress < 0)
                {
                    crossedZero = true;
                    Assert.Equal(0, TopStart());
                    Assert.True(surface.CurrentShapeMotion.Value.IsRunning);
                }
                Assert.InRange(TopStart(), 0, Math.Min(surface.Bounds.Width, surface.Bounds.Height));
            }
            Assert.True(crossedZero);
            Assert.False(surface.CurrentShapeMotion!.Value.IsRunning);
            // 7 and 95% of the shorter side still need to be fitted as a pair.
            Assert.Equal(7 * 72 / (7 + .95 * 72), TopStart(), 4);

            double TopStart() => cut ? ((PathGeometry)surface.ContainerGeometry!).Figures![0].StartPoint.Y
                : surface.EffectiveCornerRadius.TopLeft;
        }
        finally { window.Close(); }

        MaterialShape Corners(double topStart, RelativeScalar topEnd, double bottomEnd, RelativeScalar bottomStart)
        {
            var start = new RelativeScalar(topStart, RelativeUnit.Absolute);
            var end = new RelativeScalar(bottomEnd, RelativeUnit.Absolute);
            return cut
                ? new CutCornerShape { TopStart = start, TopEnd = topEnd, BottomEnd = end, BottomStart = bottomStart }
                : new RoundedCornerShape { TopStart = start, TopEnd = topEnd, BottomEnd = end, BottomStart = bottomStart };
        }
    }

    [AvaloniaTheory]
    [InlineData("Filled")]
    [InlineData("Tonal")]
    [InlineData("Elevated")]
    [InlineData("Outlined")]
    public void CutShapesFollowNativeActivationAndRestoreRoundConfiguration(string variant)
    {
        using var clock = new MotionTestClockScope();
        var button = new ToggleButton { Width = 120, Height = 64, Content = "Choice" };
        MaterialButton.SetShape(button, new CutCornerShape(24));
        MaterialButton.SetPressedShape(button, new CutCornerShape(4));
        ToggleButtonAppearance.SetCheckedShape(button, new CutCornerShape(12));
        var window = DialogTests.Show(new Grid { Children = { button } });
        try
        {
            button.Theme = (ControlTheme)window.FindResource($"Material{variant}ToggleButtonTheme")!;
            window.UpdateLayout(); clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            var surface = button.GetVisualDescendants().OfType<MaterialSurface>().Single();
            double Cut() => ((PathGeometry)surface.ContainerGeometry!).Figures![0].StartPoint.Y;
            Assert.Equal(24, Cut());
            bool? checkedAtClick = null; button.Click += (_, _) => checkedAtClick = button.IsChecked;
            button.Focus(NavigationMethod.Tab);
            window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            for (var i = 0; i < 30; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(4, Cut()); Assert.False(button.IsChecked);
            window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");
            for (var i = 0; i < 30; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.True(checkedAtClick); Assert.Equal(12, Cut());
            MaterialButton.SetShape(button, null);
            for (var i = 0; i < 30; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Null(surface.ContainerGeometry);
            Assert.Equal(ToggleButtonAppearance.GetCheckedCornerRadius(button), surface.EffectiveCornerRadius);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }
    [AvaloniaTheory]
    [InlineData("xsmall", 32, 12, 8)]
    [InlineData("small", 40, 12, 8)]
    [InlineData("medium", 56, 16, 12)]
    [InlineData("large", 96, 28, 16)]
    [InlineData("xlarge", 136, 28, 16)]
    public void ToggleSizes_UseActualTemplateAndThreeShapes(string size, double height, double selected, double pressed)
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ToggleButton { Content = new Border { Width = 32, Height = 16 }, IsChecked = true };
        if (size != "small") toggle.Classes.Add(size);
        var window = Show(toggle);
        Assert.Equal(height, Surface(toggle).Bounds.Height);
        Assert.Equal(selected, ToggleButtonAppearance.GetCheckedCornerRadius(toggle).TopLeft);
        Assert.Equal(pressed, MaterialButton.GetPressedCornerRadius(toggle)!.Value.TopLeft);
        var peer = ControlAutomationPeer.CreatePeerForElement(toggle)!;
        Assert.IsAssignableFrom<IToggleProvider>(peer).Toggle();
        Assert.False(toggle.IsChecked);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("Filled")]
    [InlineData("Tonal")]
    [InlineData("Elevated")]
    [InlineData("Outlined")]
    public void SmallTogglePressedShapeTracksButtonTokenUntilOverridden(string variant)
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ToggleButton();
        var window = Show(toggle);
        try
        {
            toggle.Theme = (ControlTheme)window.FindResource($"Material{variant}ToggleButtonTheme")!;
            window.Resources[Comp.ButtonSmall.PressedContainerShape] = new CornerRadius(11);
            window.UpdateLayout();
            Assert.Equal(new CornerRadius(11), Surface(toggle).PressedCornerRadius);

            toggle.Resources[Comp.ToggleButton.SmallPressedShape] = new CornerRadius(6);
            window.Resources[Comp.ButtonSmall.PressedContainerShape] = new CornerRadius(9);
            Assert.Equal(new CornerRadius(6), Surface(toggle).PressedCornerRadius);
            toggle.Resources.Remove(Comp.ToggleButton.SmallPressedShape);
            Assert.Equal(new CornerRadius(9), Surface(toggle).PressedCornerRadius);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(Key.Enter, true)]
    [InlineData(Key.Space, false)]
    public void NativeToggleInput_PublishesStateBeforeClick(Key key, bool onDown)
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ToggleButton { Content = "Toggle" };
        var window = Show(toggle); var states = new List<bool?>();
        toggle.Click += (_, _) => states.Add(toggle.IsChecked);
        toggle.Focus(NavigationMethod.Tab);
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal(onDown ? 1 : 0, states.Count);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Equal(new bool?[] { true }, states);
        toggle.IsEnabled = false;
        window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
        Assert.Single(states);
        window.Close();
    }

    [AvaloniaTheory]
    [InlineData("Filled", typeof(Comp.FilledButton))]
    [InlineData("Tonal", typeof(Comp.TonalButton))]
    [InlineData("Elevated", typeof(Comp.ElevatedButton))]
    public void ButtonThemesResolveEachElevationFromTheConsumingControl(string variant, Type tokens)
    {
        using var clock = new MotionTestClockScope();
        var button = new Button();
        var toggle = new ToggleButton();
        var leading = new Button();
        var trailing = new ToggleButton();
        var split = new Split { LeadingButton = leading, TrailingButton = trailing };
        var window = Show(new StackPanel { Children = { button, toggle, split } });
        try
        {
            Button[] buttons = [button, toggle, leading, trailing];
            button.Theme = Theme("Button");
            toggle.Theme = Theme("ToggleButton");
            leading.Theme = Theme("SplitButtonLeading");
            trailing.Theme = Theme("SplitButtonTrailing");

            var rest = Key("ContainerElevation");
            window.Resources[rest] = 1d;
            window.Resources[Key("PressedContainerElevation")] = 2d;
            window.Resources[Key("FocusedContainerElevation")] = 3d;
            window.Resources[Key("HoveredContainerElevation")] = 4d;
            window.Resources[Key("DisabledContainerElevation")] = 5d;
            var expected = new ButtonElevation { Default = 1, Pressed = 2, Focused = 3, Hovered = 4, Disabled = 5 };
            window.UpdateLayout();
            Dispatcher.UIThread.RunJobs();
            Assert.All(buttons, b => Assert.Equal(expected, MaterialButton.GetElevation(b)));

            foreach (var (owner, index) in buttons.Select((b, i) => (b, i)))
                owner.Resources.ThemeDictionaries[ThemeVariant.Dark] = new ResourceDictionary { [rest] = 6d + index };
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Dispatcher.UIThread.RunJobs();
            Assert.All(buttons, (b, i) => Assert.Equal(expected with { Default = 6d + i }, MaterialButton.GetElevation(b)));
            window.RequestedThemeVariant = ThemeVariant.Light;
            Dispatcher.UIThread.RunJobs();
            Assert.All(buttons, b => Assert.Equal(expected, MaterialButton.GetElevation(b)));

            MaterialTokenKey<double> Key(string name) =>
                Assert.IsType<MaterialTokenKey<double>>(tokens.GetField(name)?.GetValue(null));
            ControlTheme Theme(string part) =>
                Assert.IsType<ControlTheme>(window.FindResource($"Material{variant}{part}Theme"));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SplitButtons_AreIndependentAndUseTrailingToggle()
    {
        using var clock = new MotionTestClockScope();
        var first = new Button { Content = new Border { Width = 32, Height = 16 } };
        var second = new ToggleButton { Content = new Border { Width = 22, Height = 22 } };
        var split = new Split { LeadingButton = first, TrailingButton = second };
        var window = Show(split);
        first.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonLeadingTheme")!;
        second.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonTrailingTheme")!;
        window.UpdateLayout();
        Assert.Equal(Surface(first).Bounds.Height, Surface(second).Bounds.Height);
        Assert.Equal(40, Surface(first).Bounds.Height);
        Assert.Equal(48, split.Bounds.Height);
        var clicks = 0; first.Click += (_, _) => clicks++;
        Click(window, second); Assert.True(second.IsChecked); Assert.Equal(0, clicks);
        Click(window, first); Assert.Equal(1, clicks); Assert.True(second.IsChecked);
        first.IsEnabled = false; Click(window, second); Assert.False(second.IsChecked);
        // Replacing a slot must detach its prior logical child and retain independent parenting.
        split.TrailingButton = new Button(); window.UpdateLayout();
        Assert.Null(second.Parent);
        window.Close();
    }

    [AvaloniaFact]
    public void ToggleContent_IconColorsAndLifecycleStayInProductTemplate()
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ToggleButton { Content = new Border { Width = 32, Height = 16 } };
        ToggleButtonAppearance.SetIcon(toggle, new Border { Background = Brushes.White });
        ToggleButtonAppearance.SetColors(toggle, new(Colors.Red, Colors.Blue, Colors.Gray, Colors.Black, Colors.Green, Colors.White));
        var window = Show(toggle);
        Assert.Equal(Colors.Red, ((ISolidColorBrush)toggle.Background!).Color);
        Assert.Equal(20, toggle.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().Single(p => p.Name == "PART_IconPresenter").Bounds.Width);
        toggle.IsChecked = true; Assert.Equal(Colors.Green, ((ISolidColorBrush)toggle.Background!).Color);
        toggle.Theme = (ControlTheme)window.FindResource("MaterialOutlinedToggleButtonTheme")!; window.UpdateLayout();
        var root = window.Content;
        window.Content = null;
        window.Content = root; window.UpdateLayout();
        window.Close();
    }

    [AvaloniaFact]
    public void CheckedPaintCommitsOncePerFrameAndRestoresTemplateBindingsOnDetach()
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ToggleButton { Content = "Save" };
        ToggleButtonAppearance.SetColors(toggle,
            new(Colors.Red, Colors.Blue, Colors.Gray, Colors.Black, Colors.Green, Colors.White));
        var window = Show(toggle);
        try
        {
            clock.SendFrame(TimeSpan.Zero);
            var surface = Surface(toggle);
            Color ColorOf(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
            Assert.Equal(Colors.Red, ColorOf(surface.Background));
            Assert.Equal(Colors.Blue, ColorOf(surface.StateLayerBrush));
            toggle.IsChecked = true;
            Assert.True(toggle.IsChecked);
            Assert.Equal(Colors.Green, ColorOf(toggle.Background));
            Assert.Equal(Colors.Red, ColorOf(surface.Background));
            Assert.Equal(Colors.Blue, ColorOf(surface.StateLayerBrush));
            toggle.IsChecked = false;
            toggle.IsChecked = true;
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(Colors.Green, ColorOf(surface.Background));
            Assert.Equal(Colors.White, ColorOf(surface.StateLayerBrush));

            toggle.IsChecked = false;
            Assert.Equal(Colors.Green, ColorOf(surface.Background));
            var root = window.Content;
            window.Content = null;
            Assert.False(surface.IsAnimating(MaterialSurface.BackgroundProperty));
            Assert.False(surface.IsAnimating(MaterialSurface.StateLayerBrushProperty));
            Assert.Equal(0, clock.PendingFrameCount);
            window.Content = root;
            window.UpdateLayout();
            Assert.Equal(Colors.Red, ColorOf(Surface(toggle).Background));
            toggle.Background = Brushes.Orange;
            Assert.Same(Brushes.Orange, Surface(toggle).Background);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void NativeToggleBinding_UsesTwoWayStateAndNullableExtension()
    {
        using var clock = new MotionTestClockScope();
        var state = new ToggleState();
        var toggle = new ToggleButton { Content = "Toggle", IsThreeState = true };
        toggle.Bind(ToggleButton.IsCheckedProperty, new Binding(nameof(ToggleState.Checked)) { Source = state });
        var window = Show(toggle);
        Click(window, toggle); Assert.True(state.Checked);
        state.Checked = null; Assert.Null(toggle.IsChecked);
        var uncheckedColor = ((ISolidColorBrush)toggle.Background!).Color;
        state.Checked = false; Assert.Equal(uncheckedColor, ((ISolidColorBrush)toggle.Background!).Color);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void ToggleStrokeTracksMutableBrushAlphaAndStopsWhenTemplateDisablesAnimation()
    {
        using var clock = new MotionTestClockScope();
        var brush = new SolidColorBrush(Colors.Red, .5);
        var toggle = new ToggleButton
        {
            Content = new Border { Width = 32, Height = 16 },
            BorderBrush = brush, BorderThickness = new Thickness(2)
        };
        var window = Show(toggle);
        try
        {
            toggle.Theme = (ControlTheme)window.FindResource("MaterialOutlinedToggleButtonTheme")!;
            window.UpdateLayout();
            var surface = Surface(toggle);
            var outline = surface.GetVisualChildren().OfType<SurfaceOutline>().Single();
            Color Ink() => Assert.IsAssignableFrom<ISolidColorBrush>(outline.BorderBrush).Color;
            void Frame() => clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(Color.FromArgb(128, 255, 0, 0), Ink());
            brush.Color = Colors.Blue;
            brush.Opacity = .25;
            Assert.Equal(Color.FromArgb(128, 255, 0, 0), Ink());
            for (var i = 0; i < 50; i++) Frame();
            Assert.Equal(Color.FromArgb(64, 0, 0, 255), Ink());
            brush.Color = Colors.Lime;
            Frame(); Frame();
            ButtonSurfaceState.SetAnimateBorder(surface, false);
            Assert.Same(brush, outline.BorderBrush);
            Frame(); Frame();
            Assert.Same(brush, outline.BorderBrush);
            ButtonSurfaceState.SetAnimateBorder(surface, true);
            Assert.Equal(Color.FromArgb(64, 0, 255, 0), Ink());
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void OutlinedToggle_ReattachmentCreatesANewBorderAnimationLifetime()
    {
        using var clock = new MotionTestClockScope();
        var toggle = new ToggleButton { Content = new Border { Width = 32, Height = 16 } };
        var window = Show(toggle);
        toggle.Theme = (ControlTheme)window.FindResource("MaterialOutlinedToggleButtonTheme")!;
        window.UpdateLayout();
        var root = window.Content;
        window.Content = null;
        Assert.Equal(0, clock.PendingFrameCount);
        window.Content = root; window.UpdateLayout();
        var outline = Surface(toggle).GetVisualChildren().OfType<SurfaceOutline>().Single();
        Assert.NotEqual(0, ((ISolidColorBrush)outline.BorderBrush!).Color.A);
        toggle.IsChecked = true;
        clock.SendFrame(clock.Now);
        for (var frame = 0; frame < 25; frame++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(0, ((ISolidColorBrush)outline.BorderBrush!).Color.A);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void SplitSelectionCommitsInkWithoutDeferringTheShapeTarget()
    {
        using var clock = new MotionTestClockScope();
        var trailing = new ToggleButton { Content = new Border { Width = 22, Height = 22 } };
        var split = new Split { LeadingButton = new Button(), TrailingButton = trailing };
        var window = Show(split);
        try
        {
            trailing.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonTrailingTheme")!;
            window.UpdateLayout();
            clock.SendFrame(TimeSpan.Zero);
            var surface = Surface(trailing);
            var original = surface.GetVisualChildren().ToArray();
            trailing.IsChecked = true;
            Assert.True(ButtonSurfaceState.GetIsChecked(surface));
            Assert.Empty(surface.GetVisualChildren().Except(original));
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            var overlay = Assert.Single(surface.GetVisualChildren().Except(original));
            byte InkAlpha() => Assert.IsAssignableFrom<ISolidColorBrush>(overlay.GetValue(Border.BackgroundProperty)).Color.A;
            Assert.True(InkAlpha() > 0);
            trailing.IsChecked = false;
            Assert.False(ButtonSurfaceState.GetIsChecked(surface));
            Assert.True(InkAlpha() > 0);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(0, InkAlpha());
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void SplitInactiveShapeChange_DoesNotCancelTheSelectedAnimation()
    {
        using var clock = new MotionTestClockScope();
        var trailing = new ToggleButton { Content = new Border { Width = 22, Height = 22 } };
        var split = new Split { LeadingButton = new Button(), TrailingButton = trailing };
        var window = Show(split);
        split.LeadingButton.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonLeadingTheme")!;
        trailing.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonTrailingTheme")!;
        window.UpdateLayout();
        trailing.IsChecked = true;
        clock.SendFrame(clock.Now);
        for (var frame = 0; frame < 4; frame++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        trailing.CornerRadius = new CornerRadius(8);
        for (var frame = 0; frame < 25; frame++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(new CornerRadius(20), Surface(trailing).EffectiveCornerRadius);
        trailing.IsChecked = false;
        for (var frame = 0; frame < 30; frame++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
        Assert.Equal(new CornerRadius(8), Surface(trailing).EffectiveCornerRadius);
        window.Close();
        Assert.Equal(0, clock.PendingFrameCount);
    }

    [AvaloniaFact]
    public void SplitConstrainedWidth_PreservesTrailingOverflowAndOpticalOffset()
    {
        using var clock = new MotionTestClockScope();
        var trailing = new ToggleButton { Content = new Border { Height = 22 } };
        var split = new Split { Width = 24, LeadingButton = new Button(), TrailingButton = trailing };
        var window = Show(split);
        split.LeadingButton.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonLeadingTheme")!;
        trailing.Theme = (ControlTheme)window.FindResource("MaterialFilledSplitButtonTrailingTheme")!;
        window.UpdateLayout(); clock.SendFrame(TimeSpan.Zero); window.UpdateLayout();
        Assert.False(split.ClipToBounds); Assert.False(trailing.ClipToBounds);
        Assert.Equal(24, Surface(trailing).Bounds.Width);
        var content = (Border)trailing.Content!;
        Assert.Equal(11, content.TranslatePoint(default, Surface(trailing))!.Value.X);
        window.Close();
    }

    sealed class ToggleState : INotifyPropertyChanged
    {
        bool? value = false;
        public bool? Checked { get => value; set { this.value = value; PropertyChanged?.Invoke(this, new(nameof(Checked))); } }
        public event PropertyChangedEventHandler? PropertyChanged;
    }

    static MaterialSurface Surface(Button button) => button.GetVisualDescendants().OfType<MaterialSurface>().Single();
    static void Click(Window window, Control control)
    {
        var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
        window.MouseDown(point, MouseButton.Left); window.MouseUp(point, MouseButton.Left);
    }
    static MotionTestWindow Show(Control control)
    {
        control.HorizontalAlignment = HorizontalAlignment.Center; control.VerticalAlignment = VerticalAlignment.Center;
        var window = new MotionTestWindow { Width = 420, Height = 220 };
        window.Styles.Add(new MaterialTheme());
        window.Content = new Grid { Children = { control } }; window.Show(); window.UpdateLayout(); return window;
    }
}
