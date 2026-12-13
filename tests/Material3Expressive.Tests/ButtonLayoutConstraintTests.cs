using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class ButtonLayoutConstraintTests
{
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
