using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Rendering;
using Xunit;

namespace Material3Expressive.Tests;

public class ButtonLayoutConstraintTests
{
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void NarrowButtonsUsePhysicalOffsetsForContentAndIndication(bool rtl, bool toggle)
    {
        using var clock = new MotionTestClockScope();
        var glyph = new Border { Width = 24, Height = 24 };
        Button button = toggle ? new ToggleButton() : new Button();
        button.Content = glyph;
        button.Width = button.Height = 45;
        button.Padding = default;
        button.FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        var window = DialogTests.Show(button);
        try
        {
            var layout = button.GetVisualDescendants().OfType<ButtonLayout>().Single();
            var surface = Assert.IsType<MaterialSurface>(layout.Child);
            // InteractiveComponentSize: round(3 / 2f) + (-3 / 2) = 1.
            // Arrangement.Center: round((45 - 24) / 2f) = 11.
            Assert.Equal(new Point(1, 1), surface.PhysicalOriginIn(layout));
            Assert.Equal(new Point(12, 12), glyph.PhysicalOriginIn(layout));
            Assert.Equal(rtl, surface.HasMirroredCoordinates());
            surface.Shape = new CutCornerShape();
            Assert.Equal(rtl, surface.HasMirroredCoordinates());
            surface.RenderTransform = new ScaleTransform(-1, 1);
            Assert.Equal(rtl, surface.HasMirroredCoordinates());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("surface")]
    [InlineData("clickable-card")]
    [InlineData("button")]
    [InlineData("toggle")]
    [InlineData("icon")]
    public void PaintAndContentStayInsideTheOwnersEffectiveBounds(string kind)
    {
        using var clock = new MotionTestClockScope();
        Button owner = kind switch
        {
            "surface" => new ClickableSurface(),
            "clickable-card" => new Card { IsClickable = true },
            "toggle" => new ToggleButton(),
            "icon" => new IconButton(),
            _ => new Button()
        };
        owner.Width = 124;
        owner.Height = 68;
        owner.MaxWidth = 94;
        owner.MaxHeight = 53;
        var child = new Border { Width = 20, Height = 12 };
        owner.Content = child;
        var column = new CardColumn { Width = 78, Height = 50, Children = { owner } };
        var window = DialogTests.Show(column);
        try
        {
            var layout = owner.GetVisualDescendants().OfType<ButtonLayout>().First();
            Check(78, 50);
            column.Width = 180;
            column.Height = 90;
            window.UpdateLayout();
            Check(94, 53);
            owner.MaxWidth = owner.MaxHeight = double.PositiveInfinity;
            window.UpdateLayout();
            Check(124, 68);

            void Check(double width, double height)
            {
                var size = new Size(width, height);
                Assert.Equal(size, owner.Bounds.Size);
                Assert.Equal(size, layout.Bounds.Size);
                Assert.Equal(size, layout.Child!.Bounds.Size);
                if (owner is ClickableSurface) Assert.Equal(size, child.Bounds.Size);
            }
        }
        finally { window.Close(); }
    }
}
