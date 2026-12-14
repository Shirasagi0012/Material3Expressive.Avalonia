using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class OutputSelectionForegroundTests
{
    [AvaloniaFact]
    public void ExplicitSelectionForegroundKeepsNativeCoverageOfAnUnsplitCombiningGlyph()
    {
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            FontSize = 40,
            Foreground = Brushes.Black,
            // EditorTextLine now paints the caret and selection background in the same Draw call.
            // Isolate foreground coverage. TextFieldEditingPaintTests checks both overlays separately.
            SelectionBrush = Brushes.Transparent,
            CaretBrush = Brushes.Transparent,
            SelectionForegroundBrush = Brushes.Gold,
            EditingState = new("e\u0301")
        };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var nativePlain = Draw(0, 0);
            var nativeGold = Draw(0, 2);
            Assert.False(nativePlain.SequenceEqual(nativeGold));
            // Native shaping assigns this entire glyph to the run starting at its base.
            Assert.Equal(nativeGold, Draw(0, 1));
            Assert.Equal(nativePlain, Draw(1, 2));

            field.OutputTransformation = buffer =>
                buffer.AddStyle(new() { Foreground = Colors.Red }, 1, 2);
            var styled = Draw(0, 0);
            Assert.False(nativePlain.SequenceEqual(styled));
            Assert.Equal(nativeGold, Draw(0, 1));
            Assert.Equal(styled, Draw(1, 2));
            Assert.Equal(nativeGold, Draw(0, 2));
            Assert.Equal(nativeGold, Draw(2, 0));
            Assert.Equal(styled, Draw(2, 2));

            field.SelectionForegroundBrush = null;
            Assert.Equal(styled, Draw(0, 2));

            int[] Draw(int start, int end)
            {
                field.EditingState.Edit(buffer => buffer.Selection = new(start, end));
                window.UpdateLayout();
                return OutputClusterForegroundTests.DrawPixels(presenter);
            }
        }
        finally { window.Close(); }
    }
}
