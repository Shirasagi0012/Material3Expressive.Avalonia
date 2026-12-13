using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Interaction;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialShapeTests
{
    [AvaloniaTheory]
    [InlineData(FlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft)]
    public void CapturedShapeKeepsItsLogicalUnitsAndCurvesWhenTheSourceChanges(FlowDirection direction)
    {
        var percent = new RelativeScalar(.42, RelativeUnit.Relative);
        var cut = new CutCornerShape(12) { TopStart = percent };
        var round = new RoundedCornerShape(12) { TopEnd = percent };
        var polygon = new RoundedPolygonShape(MaterialShapes.MaterialShapeCatalog.Fan, 16);
        foreach (var shape in new MaterialShape[] { cut, round, polygon })
        {
            var smaller = new Size(40.75, 31);
            var larger = new Size(140.5, 83);
            var before = shape.CreateOutline(smaller, direction, 1.25);
            var after = shape.CreateOutline(larger, direction, 1.25);
            var writer = shape.CaptureOutline(direction, 1.25)!;
            switch (shape)
            {
                case CutCornerShape: cut.TopStart = new(0, RelativeUnit.Absolute); break;
                case RoundedCornerShape: round.TopEnd = new(0, RelativeUnit.Absolute); break;
                case RoundedPolygonShape: polygon.StartAngle = 90; break;
            }
            Assert.NotEqual(before.ToString(), shape.CreateOutline(smaller, direction, 1.25).ToString());
            foreach (var (size, expected) in new[] { (smaller, before), (larger, after) })
            {
                var outline = new PathGeometry { FillRule = expected.FillRule };
                using (var path = outline.Open()) writer(path, new Rect(size));
                Assert.Equal(expected.ToString(), outline.ToString());
            }
        }
    }

    [AvaloniaFact]
    public void PolygonOutlineCentersWithoutNormalizingOrMirroringItsSource()
    {
        var polygon = new MaterialShapes.RoundedPolygon(vertices: [new(2, 3), new(4, 3), new(2, 4)]);
        var shape = new RoundedPolygonShape(polygon);
        var before = shape.CreateOutline(new Size(90, 40), FlowDirection.LeftToRight, 4);
        using var physical = ShapeGeometry.ToSkiaPath(before);
        Assert.Equal(-45, physical.Bounds.Left, 3);
        Assert.Equal(135, physical.Bounds.Right, 3);
        Assert.Equal(0, physical.Bounds.Top, 3);
        Assert.Equal(40, physical.Bounds.Bottom, 3);
        var copy = shape.CreateOutline(new Size(90, 40), FlowDirection.RightToLeft, 1);
        Assert.Equal(before.ToString(), copy.ToString());
        copy.Figures!.RemoveAt(0);
        Assert.NotEmpty(before.Figures!);
        shape.StartAngle = 90;
        var rotated = shape.CreateOutline(new Size(90, 40), FlowDirection.LeftToRight, 1);
        Assert.NotEqual(before.ToString(), rotated.ToString());
        using var centered = ShapeGeometry.ToSkiaPath(rotated);
        Assert.Equal(45, centered.Bounds.MidX, 3);
        Assert.Equal(20, centered.Bounds.MidY, 3);
    }

    [AvaloniaFact]
    public void SharedPolygonUpdatesMountedSurfacesAtTheirIndependentSizes()
    {
        var shape = new RoundedPolygonShape(MaterialShapes.MaterialShapeCatalog.Fan);
        var left = new MaterialSurface { Shape = shape, Width = 80, Height = 40 };
        var right = new MaterialSurface { Shape = shape, Width = 40, Height = 80 };
        var root = new StackPanel { Orientation = Orientation.Horizontal, Children = { left, right } };
        var window = DialogTests.Show(root);
        try
        {
            window.UpdateLayout();
            var first = left.ContainerGeometry!;
            var second = right.ContainerGeometry!;
            shape.Polygon = MaterialShapes.MaterialShapeCatalog.Flower;
            Assert.NotSame(first, left.ContainerGeometry);
            Assert.NotSame(second, right.ContainerGeometry);
            Assert.NotEqual(left.ContainerGeometry!.Bounds.Size, right.ContainerGeometry!.Bounds.Size);
            root.Children.Remove(left);
            var detached = left.ContainerGeometry;
            shape.StartAngle = -33;
            Assert.Same(detached, left.ContainerGeometry);
            Assert.Equal(new Size(40, 80), right.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectableChipExplicitShapeKeepsItsOutlineAcrossSelectionAndRestoresMorphWhenCleared(bool input)
    {
        using var clock = new MotionTestClockScope();
        SelectableChip chip = input ? new InputChip() : new FilterChip();
        chip.Width = 120; chip.Height = 48; chip.Content = "Choice";
        chip.Shape = new CutCornerShape(12);
        var source = chip.InteractionSource = new MaterialInteractionSource();
        var window = DialogTests.Show(new Grid { Children = { chip } });
        try
        {
            window.UpdateLayout();
            var surface = chip.GetVisualDescendants().OfType<MaterialSurface>().Single();
            var outline = surface.ContainerGeometry!.ToString();
            chip.IsSelected = true;
            var press = new MaterialInteractionEvent.Press(new(60, 24)); source.Emit(press);
            for (var i = 0; i < 30; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(outline, surface.ContainerGeometry!.ToString());
            Assert.True(chip.IsSelected);
            source.Emit(new MaterialInteractionEvent.Release(press));
            chip.Shape = null;
            for (var i = 0; i < 30; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Null(surface.ContainerGeometry);
            Assert.Equal(surface.Bounds.Height / 2, surface.EffectiveCornerRadius.TopLeft);
            chip.IsSelected = false;
            for (var i = 0; i < 30; i++) clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Assert.Equal(CornerShape.FromMaterialShape(chip.Shapes!.Shape)!.Resolve(surface.Bounds.Size).TopLeft, surface.EffectiveCornerRadius.TopLeft);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);
    }
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CutsNormalizeEachLogicalSideAndResolvePercentAtCurrentSize(bool rtl)
    {
        var shape = new CutCornerShape
        {
            TopStart = new(60, RelativeUnit.Absolute), BottomStart = new(20, RelativeUnit.Absolute),
            TopEnd = new(.25, RelativeUnit.Relative), BottomEnd = new(.5, RelativeUnit.Relative)
        };
        var direction = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var outline = shape.CreateOutline(new Size(100, 40), direction, 4);
        Assert.Equal(new Point(0, rtl ? 10 : 30), outline.Figures![0].StartPoint);
        var smaller = shape.CreateOutline(new Size(100, 20), direction, 4);
        Assert.Equal(new Point(0, rtl ? 5 : 15), smaller.Figures![0].StartPoint);
        Assert.Throws<ArgumentException>(() => shape.TopStart = new(-1, RelativeUnit.Absolute));
        Assert.Throws<ArgumentException>(() => shape.BottomEnd = new(1.1, RelativeUnit.Relative));
    }

    [AvaloniaTheory]
    [InlineData("surface")]
    [InlineData("click")]
    [InlineData("select")]
    [InlineData("toggle")]
    [InlineData("card")]
    [InlineData("elevated")]
    [InlineData("outlined")]
    [InlineData("assist")]
    [InlineData("suggestion")]
    [InlineData("filter")]
    [InlineData("input")]
    public void ShapeUpdatesFlowThroughRealTemplatesAndReleaseOldSubscriptions(string kind)
    {
        var shape = new CutCornerShape(20);
        Control control = kind switch
        {
            "surface" => new MaterialSurface { Shape = shape, Child = new Border() },
            "click" => new ClickableSurface { Shape = shape, Content = new Border() },
            "select" => new SelectableSurface { Shape = shape, Content = new Border() },
            "toggle" => new ToggleableSurface { Shape = shape, Content = new Border() },
            "elevated" => new ElevatedCard { Shape = shape, Content = new Border() },
            "outlined" => new OutlinedCard { Shape = shape, Content = new Border() },
            "assist" => new AssistChip { Shape = shape, Content = new Border() },
            "suggestion" => new SuggestionChip { Shape = shape, Content = new Border() },
            "filter" => new FilterChip { Shape = shape, Content = new Border() },
            "input" => new InputChip { Shape = shape, Content = new Border() },
            _ => new Card { Shape = shape, IsClickable = true, Content = new Border() }
        };
        control.Width = 120; control.Height = 64;
        var parent = new Grid { Children = { control } };
        var window = DialogTests.Show(parent);
        try
        {
            window.UpdateLayout();
            var surface = control as MaterialSurface ?? control.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Same(shape, surface.Shape);
            Assert.False(surface.ContainerGeometry!.FillContains(new Point(1, 1)));
            Assert.True(surface.ContainerGeometry.FillContains(new Point(60, 32)));
            var bounds = surface.Child!.Bounds;
            shape.TopStart = new(0, RelativeUnit.Absolute);
            Assert.True(surface.ContainerGeometry.FillContains(new Point(1, 1)));
            Assert.Equal(bounds, surface.Child.Bounds);
            var replacement = new CutCornerShape(5);
            surface.Shape = replacement;
            var geometry = surface.ContainerGeometry;
            shape.TopStart = new(30, RelativeUnit.Absolute);
            Assert.Same(geometry, surface.ContainerGeometry);
            parent.Children.Clear();
            replacement.TopStart = new(15, RelativeUnit.Absolute);
            Assert.Same(geometry, surface.ContainerGeometry);
            parent.Children.Add(control); window.UpdateLayout();
            Assert.NotSame(geometry, surface.ContainerGeometry);
            surface.Shape = null; surface.CornerRadius = new(0);
            Assert.Null(surface.ContainerGeometry);
            Assert.Equal(bounds, surface.Child.Bounds);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CustomPathTransformFillRuleAndContentClipShareOneSnapshot()
    {
        var surface = new MaterialSurface { Shape = new HoleShape(), Width = 100, Height = 60,
            Child = new Border { Background = Brushes.Blue }, HorizontalAlignment = HorizontalAlignment.Left };
        var window = DialogTests.Show(surface);
        try
        {
            window.UpdateLayout();
            var geometry = Assert.IsType<PathGeometry>(surface.ContainerGeometry);
            Assert.False(geometry.FillContains(new Point(50, 30)));
            Assert.True(geometry.FillContains(new Point(10, 10)));
            Assert.Same(geometry, surface.GetVisualChildren().OfType<Border>().Single().Clip);
            surface.FlowDirection = FlowDirection.RightToLeft;
            Assert.False(surface.ContainerGeometry!.FillContains(new Point(50, 30)));
        }
        finally { window.Close(); }
    }

    private sealed class HoleShape : MaterialShape
    {
        public override PathGeometry CreateOutline(Size size, FlowDirection layoutDirection, double density) =>
            PathGeometry.Parse("F0 M0,0 L100,0 L100,60 L0,60 Z M40,20 L60,20 L60,40 L40,40 Z");
    }

    [AvaloniaFact]
    public void CutCornerRejectsMouseOutsideOutlineButKeepsCenterActivation()
    {
        var surface = new ClickableSurface { Shape = new CutCornerShape(24), Width = 120, Height = 64,
            Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var window = DialogTests.Show(surface);
        var clicks = 0; surface.Click += (_, _) => clicks++;
        try
        {
            window.UpdateLayout();
            using var frame = window.CaptureRenderedFrame();
            var origin = surface.TranslatePoint(default, window)!.Value;
            window.MouseDown(origin + new Vector(1, 1), MouseButton.Left);
            window.MouseUp(origin + new Vector(1, 1), MouseButton.Left);
            Assert.Equal(0, clicks);
            window.MouseDown(origin + new Vector(60, 32), MouseButton.Left);
            window.MouseUp(origin + new Vector(60, 32), MouseButton.Left);
            Assert.Equal(1, clicks);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CutToggleHoverAnimationKeepsOutlineStableAndClicksReliable()
    {
        using var clock = new MotionTestClockScope();
        var button = new ToggleButton
        {
            Content = "Cut toggle",
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        MaterialButton.SetShape(button, new CutCornerShape
        {
            TopStart = new(16, RelativeUnit.Absolute),
            BottomEnd = new(16, RelativeUnit.Absolute),
        });
        ToggleButtonAppearance.SetCheckedShape(button, new RoundedCornerShape(new RelativeScalar(0.25, RelativeUnit.Relative)));
        MaterialButton.SetPressedShape(button, new CutCornerShape(4));

        var window = new MotionTestWindow { Width = 320, Height = 200 };
        window.Styles.Add((Avalonia.Styling.Styles)AvaloniaXamlLoader.Load(new Uri("avares://Material3Expressive/MaterialTheme.axaml")));
        button.Theme = (ControlTheme)window.FindResource("MaterialOutlinedToggleButtonTheme")!;
        window.Content = new StackPanel { Background = Brushes.Transparent, Children = { button } };
        window.Show();
        window.UpdateLayout();
        using (window.CaptureRenderedFrame()) { }

        var surface = button.GetVisualDescendants().OfType<MaterialSurface>().Single();
        var text = button.GetVisualDescendants().OfType<TextBlock>().Single();
        var textBounds = new Rect(text.TranslatePoint(default, surface)!.Value, text.Bounds.Size);
        var localPoint = new Point(surface.Bounds.Width - 10, surface.Bounds.Height - 16);
        Assert.False(textBounds.Contains(localPoint));
        Assert.True(surface.ContainerGeometry!.FillContains(localPoint));
        var windowPoint = surface.TranslatePoint(localPoint, window)!.Value;

        var entered = 0;
        var exited = 0;
        var clicks = 0;
        button.PointerEntered += (_, _) => entered++;
        button.PointerExited += (_, _) => exited++;
        button.Click += (_, _) => clicks++;

        var initialGeometry = surface.ContainerGeometry;
        window.MouseMove(windowPoint);
        for (var i = 0; i < 20; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            using (window.CaptureRenderedFrame()) { }
        }

        Assert.Equal(1, entered);
        Assert.Equal(0, exited);
        Assert.True(button.IsPointerOver);
        Assert.Same(initialGeometry, surface.ContainerGeometry);

        for (var i = 0; i < 10; i++)
        {
            window.MouseDown(windowPoint, MouseButton.Left);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.MouseUp(windowPoint, MouseButton.Left);
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            using (window.CaptureRenderedFrame()) { }
        }

        Assert.Equal(10, clicks);
        Assert.Equal(0, exited);
    }

    [AvaloniaFact]
    public void CutCornerMorphFramesRemainHitTestableBeforeCompositorCommit()
    {
        using var clock = new MotionTestClockScope();
        var button = new Button
        {
            Content = "Cut",
            Width = 140,
            Height = 48,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };
        MaterialButton.SetShape(button, new CutCornerShape(16));
        MaterialButton.SetPressedShape(button, new CutCornerShape(4));

        var backdrop = new StackPanel { Background = Brushes.Transparent, Children = { button } };
        var window = new MotionTestWindow { Width = 320, Height = 200 };
        window.Styles.Add((Avalonia.Styling.Styles)AvaloniaXamlLoader.Load(new Uri("avares://Material3Expressive/MaterialTheme.axaml")));
        window.Content = backdrop;
        window.Show();
        window.UpdateLayout();
        using (window.CaptureRenderedFrame()) { }

        var surface = button.GetVisualDescendants().OfType<MaterialSurface>().Single();
        var text = button.GetVisualDescendants().OfType<TextBlock>().Single();
        var textBounds = new Rect(text.TranslatePoint(default, surface)!.Value, text.Bounds.Size);
        var localPoint = new Point(12, surface.Bounds.Height / 2);
        Assert.False(textBounds.Contains(localPoint));
        Assert.True(surface.ContainerGeometry!.FillContains(localPoint));
        var windowPoint = surface.TranslatePoint(localPoint, window)!.Value;

        var exited = 0;
        var clicks = 0;
        button.PointerExited += (_, _) => exited++;
        button.Click += (_, _) => clicks++;

        window.MouseMove(windowPoint);
        window.MouseDown(windowPoint, MouseButton.Left);

        var previousGeometry = surface.ContainerGeometry;
        var geometryUpdates = 0;
        for (var i = 0; i < 15; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            if (!ReferenceEquals(previousGeometry, surface.ContainerGeometry))
            {
                geometryUpdates++;
                previousGeometry = surface.ContainerGeometry;
            }
            // Hit-test immediately after the UI-thread geometry replacement, before any extra
            // compositor frame commit, ensuring newly created PathGeometry never falls through.
            var hit = window.InputHitTest(windowPoint) as Visual;
            Assert.NotNull(hit);
            Assert.True(ReferenceEquals(hit, button) || hit.FindAncestorOfType<Button>() == button);
        }

        Assert.True(geometryUpdates > 0);
        Assert.Equal(0, exited);

        window.MouseUp(windowPoint, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(1, clicks);
    }

    [AvaloniaFact]
    public void SurfaceCustomHitTestMatchesBackgroundNullAndRtlOutline()
    {
        var backdrop = new Border { Background = Brushes.Red, Width = 120, Height = 64 };
        var nullBgCut = new MaterialSurface
        {
            Shape = new CutCornerShape(24),
            Background = null,
            Width = 120,
            Height = 64,
        };
        var host = new Grid { Width = 120, Height = 64, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        host.Children.Add(backdrop);
        host.Children.Add(nullBgCut);

        var rtlCut = new MaterialSurface
        {
            Shape = new CutCornerShape { TopStart = new(24, RelativeUnit.Absolute) },
            Background = Brushes.Blue,
            FlowDirection = FlowDirection.RightToLeft,
            Width = 120,
            Height = 64,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var rounded = new MaterialSurface
        {
            CornerRadius = new(24),
            Background = Brushes.Green,
            Width = 120,
            Height = 64,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
        };

        var root = new StackPanel { Children = { host, rtlCut, rounded } };
        var window = DialogTests.Show(root);
        try
        {
            window.UpdateLayout();
            using (window.CaptureRenderedFrame()) { }

            var hostOrigin = host.TranslatePoint(default, window)!.Value;
            Assert.Same(backdrop, window.InputHitTest(hostOrigin + new Vector(60, 32)));

            // In RTL, TopStart=24 cuts the physical top-right corner while keeping physical top-left intact.
            var rtlTopLeft = rtlCut.TranslatePoint(new Point(rtlCut.Bounds.Width - 1, 1), window)!.Value;
            var rtlTopRight = rtlCut.TranslatePoint(new Point(1, 1), window)!.Value;
            Assert.Same(rtlCut, window.InputHitTest(rtlTopLeft));
            Assert.NotSame(rtlCut, window.InputHitTest(rtlTopRight));

            var roundedOrigin = rounded.TranslatePoint(default, window)!.Value;
            Assert.NotSame(rounded, window.InputHitTest(roundedOrigin + new Vector(1, 1)));
            Assert.Same(rounded, window.InputHitTest(roundedOrigin + new Vector(60, 32)));
        }
        finally { window.Close(); }
    }
}
