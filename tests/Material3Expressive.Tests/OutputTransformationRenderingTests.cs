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

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void StyledFallbackUsesTheRequestedFaceAndRestoresRegularOnBothSides(bool setColor)
    {
        // Both fonts are bundled. These accented letters are absent from the primary icon font.
        const string roboto = "avares://MaterialTypography.Roboto/Assets#Roboto";
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialSymbols.Avalonia.Rounded/Assets/MaterialSymbolsRounded.ttf#Material Symbols Rounded, " + roboto),
            EditingState = new("ÀÉÎÜ"),
            OutputTransformation = b => b.AddStyle(new() { FontWeight = FontWeight.Bold, Foreground = setColor ? Colors.Red : null }, 1, 3)
        };
        var window = DialogTests.Show(field);
        try
        {
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var regular = new Typeface(new FontFamily(roboto), presenter.FontStyle, FontWeight.Normal, presenter.FontStretch);
            var bold = new Typeface(regular.FontFamily, regular.Style, FontWeight.Bold, regular.Stretch);
            using var expected = new TextLayout(field.Text, regular, presenter.FontSize, presenter.Foreground,
                letterSpacing: presenter.LetterSpacing, textStyleOverrides:
                [new(1, 2, new GenericTextRunProperties(bold, presenter.FontSize, foregroundBrush: presenter.Foreground))]);
            Assert.Equal(expected.Width, presenter.TextLayout.Width, 5);
            foreach (var (letter, weight) in new[] { ('À', FontWeight.Normal), ('É', FontWeight.Bold), ('Î', FontWeight.Bold), ('Ü', FontWeight.Normal) })
            {
                var run = Assert.Single(presenter.TextLayout.TextLines[0].TextRuns, r => r.Text.Span.Contains(letter));
                Assert.Equal("Roboto", run.Properties!.Typeface.GlyphTypeface.FamilyName);
                Assert.Equal(weight, run.Properties.Typeface.GlyphTypeface.Weight);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void WeightedCombiningMarkRetainsPreeditUnderlineAndTheCommittedDraft()
    {
        var field = new SearchBarInputField
        {
            EditingState = new("Az", new(1, 1)),
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            OutputTransformation = b =>
            {
                var mark = b.ToString().IndexOf('\u0301');
                if (mark >= 0) b.AddStyle(new() { FontWeight = FontWeight.Bold, Foreground = Colors.Red }, mark, mark + 1);
            }
        };
        var window = DialogTests.Show(field);
        try
        {
            field.Focus();
            var request = new TextInputMethodClientRequestedEventArgs { RoutedEvent = InputElement.TextInputMethodClientRequestedEvent };
            field.RaiseEvent(request);
            request.Client!.SetPreeditText("e\u0301", 2);
            var p = field.FindDescendantOfType<SecureTextPresenter>()!;
            var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(p.Foreground).Color;
            Assert.Equal("Ae\u0301z", p.DisplayedText);
            AssertStyle(p, 'e', foreground, p.FontWeight, underline: true);
            AssertStyle(p, '\u0301', Colors.Red, FontWeight.Bold, underline: true);
            AssertStyle(p, 'z', foreground, p.FontWeight);
            Assert.Equal("Az", field.EditingState.Text);
            request.Client.SetPreeditText(null);
            Assert.Equal("Az", p.DisplayedText);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SplitMarkOnAWrappedLineKeepsTheSurrogateOnAnotherLineWhole()
    {
        var field = new StateTextField
        {
            EditingState = new("A😀B\nwrapped text with Ao\u0308Z"),
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            Width = 104,
            OutputTransformation = b =>
            {
                b.AddStyle(new() { FontWeight = FontWeight.Bold }, 2, 3);
                var mark = b.ToString().IndexOf('\u0308');
                b.AddStyle(new() { FontWeight = FontWeight.Bold, Foreground = Colors.Red }, mark, mark + 1);
            }
        };
        var window = DialogTests.Show(field);
        try
        {
            var p = field.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.True(p.TextLayout.TextLines.Count > 2);
            var emoji = Assert.Single(p.TextLayout.TextLines[0].TextRuns, r => r.Text.Span.Contains("😀".AsSpan(), StringComparison.Ordinal));
            Assert.Equal(p.FontWeight, emoji.Properties!.Typeface.Weight);
            AssertStyle(p, '\u0308', Colors.Red, FontWeight.Bold);
            var mark = field.Text!.IndexOf('\u0308');
            var bounds = Assert.Single(p.TextLayout.HitTestTextRange(mark, 1));
            Assert.True(bounds.Y > 0);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void FallbackMarkHasItsOwnGlyphAndDoesNotRecolorTheNextLetter()
    {
        var field = new StateTextField
        {
            FontFamily = new FontFamily("avares://MaterialSymbols.Avalonia.Rounded/Assets/MaterialSymbolsRounded.ttf#Material Symbols Rounded, avares://MaterialTypography.Roboto/Assets#Roboto"),
            EditingState = new("ÀÓ\u0301Ü"),
            OutputTransformation = b => b.AddStyle(new() { FontWeight = FontWeight.Bold, Foreground = Colors.Red }, 2, 3)
        };
        var window = DialogTests.Show(field);
        try
        {
            var p = field.FindDescendantOfType<SecureTextPresenter>()!;
            var baseColor = Assert.IsAssignableFrom<ISolidColorBrush>(p.Foreground).Color;
            AssertStyle(p, 'Ó', baseColor, FontWeight.Normal);
            AssertStyle(p, '\u0301', Colors.Red, FontWeight.Bold);
            AssertStyle(p, 'Ü', baseColor, FontWeight.Normal);
            var mark = Assert.Single(p.TextLayout.TextLines[0].TextRuns.OfType<ShapedTextRun>(), r => r.Text.ToString() == "\u0301");
            Assert.Equal("Roboto", mark.ShapedBuffer.GlyphTypeface.FamilyName);
            Assert.Equal(FontWeight.Bold, mark.ShapedBuffer.GlyphTypeface.Weight);
            Assert.Contains(mark.ShapedBuffer, glyph => glyph.GlyphIndex != 0);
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
