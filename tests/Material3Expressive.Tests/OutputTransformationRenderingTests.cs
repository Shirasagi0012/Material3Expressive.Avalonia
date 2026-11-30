using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class OutputTransformationRenderingTests
{
    [AvaloniaFact]
    public void OverlappingStylesInheritPerPropertyAndSelectionKeepsTheShapedWeight()
    {
        var field = new StateTextField
        {
            EditingState = new("abcdef"),
            SelectionForegroundBrush = Brushes.Gold,
            OutputTransformation = buffer =>
            {
                buffer.Insert(0, "[");
                buffer.AddStyle(new() { Foreground = Colors.Red }, 0, 6);
                buffer.AddStyle(new() { FontWeight = FontWeight.Bold }, 2, 6);
                buffer.AddStyle(new() { Foreground = Colors.Green }, 3, 5);
                buffer.AddStyle(new() { FontWeight = FontWeight.Light }, 4, 5);
            }
        };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.Equal("[abcdef", presenter.DisplayedText);
            AssertStyle(presenter, '[', Colors.Red, presenter.FontWeight);
            AssertStyle(presenter, 'b', Colors.Red, FontWeight.Bold);
            AssertStyle(presenter, 'c', Colors.Green, FontWeight.Bold);
            AssertStyle(presenter, 'd', Colors.Green, FontWeight.Light);
            AssertStyle(presenter, 'e', Colors.Red, FontWeight.Bold);
            AssertStyle(presenter, 'f', Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Foreground).Color, presenter.FontWeight);

            field.EditingState.Edit(b => b.Selection = new(4, 2));
            AssertStyle(presenter, 'c', Colors.Gold, FontWeight.Bold);
            AssertStyle(presenter, 'd', Colors.Gold, FontWeight.Light);
            AssertStyle(presenter, 'b', Colors.Red, FontWeight.Bold);
            AssertStyle(presenter, 'e', Colors.Red, FontWeight.Bold);
            Assert.Equal(new TextSelection(5, 3), field.PresentedSelection);
            Assert.Equal("abcdef", field.EditingState.Text);
            field.SelectionForegroundBrush = null;
            AssertStyle(presenter, 'c', Colors.Green, FontWeight.Bold);
            AssertStyle(presenter, 'd', Colors.Green, FontWeight.Light);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SearchPreeditKeepsItsUnderlineAndStylesAtFormattedOffsets()
    {
        var field = new SearchBarInputField
        {
            EditingState = new("az", new(1, 1)),
            OutputTransformation = buffer =>
            {
                buffer.Insert(0, "[");
                buffer.AddStyle(new() { Foreground = Colors.Blue, FontWeight = FontWeight.Bold }, 0, buffer.Length);
            }
        };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            var client = request.Client!;
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            client.SetPreeditText("xy", 2);
            Assert.Equal("[axyz", presenter.DisplayedText);
            AssertStyle(presenter, 'a', Colors.Blue, FontWeight.Bold);
            AssertStyle(presenter, 'x', Colors.Blue, FontWeight.Bold, underline: true);
            AssertStyle(presenter, 'y', Colors.Blue, FontWeight.Bold, underline: true);
            AssertStyle(presenter, 'z', Colors.Blue, FontWeight.Bold);
            Assert.Equal("az", field.EditingState.Text);
            client.SetPreeditText(null);
            Assert.Equal("[az", presenter.DisplayedText);
            AssertStyle(presenter, 'z', Colors.Blue, FontWeight.Bold);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WeightParticipatesInTextMeasurementAndMaskedTextUsesNativeRuns()
    {
        var field = new StateTextField
        {
            EditingState = new("Welcome"),
            OutputTransformation = buffer => buffer.AddStyle(new() { FontWeight = FontWeight.Bold }, 0, buffer.Length)
        };
        var window = DialogTests.Show(field);
        try
        {
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var face = new Typeface(presenter.FontFamily, presenter.FontStyle, FontWeight.Bold, presenter.FontStretch);
            using var expected = new TextLayout(field.Text, face, presenter.FontSize, presenter.Foreground,
                fontFeatures: presenter.FontFeatures, letterSpacing: presenter.LetterSpacing);
            Assert.Equal(expected.Width, presenter.TextLayout.Width, 5);
            field.PasswordChar = '•';
            var runs = presenter.TextLayout.TextLines.SelectMany(line => line.TextRuns).Where(r => r.Text.Length > 0).ToArray();
            Assert.Equal("•••••••", string.Concat(runs.Select(r => r.Text.ToString())));
            Assert.All(runs, run => Assert.Equal(presenter.FontWeight, run.Properties!.Typeface.Weight));
        }
        finally { window.Close(); }
    }

    private static void AssertStyle(SecureTextPresenter presenter, char glyph, Color color, FontWeight weight, bool underline = false)
    {
        var run = Assert.Single(presenter.TextLayout.TextLines.SelectMany(line => line.TextRuns), r => r.Text.Span.Contains(glyph));
        var props = run.Properties!;
        Assert.Equal(color, Assert.IsAssignableFrom<ISolidColorBrush>(props.ForegroundBrush).Color);
        Assert.Equal(weight, props.Typeface.Weight);
        Assert.Equal(underline, props.TextDecorations?.Any(d => d.Location == TextDecorationLocation.Underline) == true);
    }
}
