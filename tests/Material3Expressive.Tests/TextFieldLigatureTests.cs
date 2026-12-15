using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldLigatureTests
{
    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MaskedLigatureDeletionKeepsTheOtherInputScalars(bool paired, bool filtered)
    {
        using var clock = new MotionTestClockScope();
        var state = paired ? new TextFieldState("😀B", new TextSelection(0, 0)) : new TextFieldState("AB");
        var field = new SecureTextField { EditingState = state, TextObfuscationMode = TextObfuscationMode.RevealLastTyped, PasswordChar = paired ? 'i' : 'f' };
        if (filtered) field.InputTransformation = TextFieldInputTransformation.MaxLength(10);
        MaterialText.SetStyle(field, null);
        field.FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto");
        field.FontSize = 16;
        field.LetterSpacing = 0;
        var window = DialogTests.Show(field, 120, width: 320);
        try
        {
            window.SetRenderScaling(4);
            field.Focus();
            window.KeyTextInput(paired ? "f" : "i");
            window.UpdateLayout();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            Assert.Equal(paired ? "fii" : "ffi", presenter.DisplayedText);
            var line = Assert.Single(presenter.TextLayout.TextLines);
            // Keep the actual ligature. Splitting it into separate glyphs would change the width.
            Assert.Equal(paired ? 12.7578125 : 13.65625, line.Width);
            var next = line.GetNextCaretCharacterHit(new(1));
            Assert.Equal(paired ? 3 : 2, next.FirstCharacterIndex + next.TrailingLength);
            var near = line.GetCharacterHitFromDistance(5);
            Assert.Equal(1, near.FirstCharacterIndex + near.TrailingLength);
            var far = line.GetCharacterHitFromDistance(8);
            Assert.Equal(paired ? 3 : 2, far.FirstCharacterIndex + far.TrailingLength);
            Assert.Equal(paired ? "fiii" : "ffi", string.Concat(line.TextRuns.Select(r => r.Text.ToString())));
            var position = paired ? 0 : 1;
            state.Edit(b => b.Selection = new(position, position));
            window.UpdateLayout();
            window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            window.KeyRelease(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            Assert.Equal(paired ? "😀B" : "Ai", state.Text);
            Assert.Equal(new TextSelection(position, position), state.Selection);
            field.Undo();
            Assert.Equal(paired ? "f😀B" : "ABi", state.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void AClickAndDeleteInsideOneGlyphRemoveOnlyTheTargetLetter(bool prefix, bool secure)
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("office");
        TextBox field = secure
            ? new SecureTextField { EditingState = state, TextObfuscationMode = TextObfuscationMode.Visible }
            : new StateTextField { EditingState = state, OutputTransformation = prefix ? b => b.Insert(0, "$") : null };
        MaterialText.SetStyle(field, null);
        field.FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto");
        field.FontSize = 16;
        field.LetterSpacing = 0;
        var window = DialogTests.Show(field, 120, width: 320);
        try
        {
            window.SetRenderScaling(4);
            field.Focus();
            state.Edit(b => b.Selection = new(1, 1));
            window.UpdateLayout();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            // Captured on the pinned desktop reference. Replacing the ligature with
            // separate glyphs to obtain stops would change the width and the rendering.
            Assert.Equal(prefix ? 48.6328125 : 39.640625, presenter.TextLayout.TextLines[0].Width);
            Press(Key.Right, PhysicalKey.ArrowRight);
            Check(2, prefix ? 22.66927146911621 : 13.677083969116211);
            Press(Key.Right, PhysicalKey.ArrowRight);
            Check(3, prefix ? 27.221355438232422 : 18.229167938232422);
            Press(Key.Left, PhysicalKey.ArrowLeft);
            Check(2, prefix ? 22.66927146911621 : 13.677083969116211);
            state.Edit(b => b.PlaceCursorAtEnd());
            window.UpdateLayout();
            var pointer = presenter.TranslatePoint(new Point(prefix ? 24 : 15, presenter.CursorRectangle.Center.Y), window)!.Value;
            window.MouseDown(pointer, MouseButton.Left);
            window.MouseUp(pointer, MouseButton.Left);
            Check(2, prefix ? 22.66927146911621 : 13.677083969116211);
            Press(Key.Delete, PhysicalKey.Delete);
            Assert.Equal("ofice", state.Text);
            Check(2, prefix ? 22.55078125 : 13.55859375);
            state.UndoState.Undo();
            Assert.Equal("office", field.Text);
            Check(2, prefix ? 22.66927146911621 : 13.677083969116211);
            state.UndoState.Redo();
            Assert.Equal("ofice", field.Text);
            Check(2, prefix ? 22.55078125 : 13.55859375);

            void Press(Key key, PhysicalKey physical)
            {
                window.KeyPress(key, RawInputModifiers.None, physical, null);
                window.KeyRelease(key, RawInputModifiers.None, physical, null);
            }

            void Check(int offset, double x)
            {
                window.UpdateLayout();
                Assert.Equal(new TextSelection(offset, offset), state.Selection);
                Assert.Equal(x, presenter.CursorRectangle.X);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void StopsAlsoApplyToAnInteriorLineAndCombiningMarksStayTogether(bool formatted)
    {
        using var clock = new MotionTestClockScope();
        var state = new TextFieldState("one\noffice\ne\u0301");
        var field = new StateTextField
        {
            EditingState = state, FontSize = 16, LetterSpacing = 0,
            FontFamily = new FontFamily("avares://MaterialTypography.Roboto/Assets#Roboto"),
            OutputTransformation = formatted ? b => b.Insert(0, "$") : null
        };
        var window = DialogTests.Show(field, 200, width: 320);
        try
        {
            field.Focus();
            window.UpdateLayout();
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var lines = presenter.TextLayout.TextLines;
            Assert.Equal(3, lines.Count);
            var hit = lines[1].GetNextCaretCharacterHit(new(5));
            Assert.Equal(6, hit.FirstCharacterIndex + hit.TrailingLength);
            hit = lines[2].GetNextCaretCharacterHit(new(11));
            Assert.Equal(13, hit.FirstCharacterIndex + hit.TrailingLength);
            state.Edit(b => b.Selection = new(6, 6));
            window.KeyPress(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            window.KeyRelease(Key.Delete, RawInputModifiers.None, PhysicalKey.Delete, null);
            Assert.Equal("one\nofice\ne\u0301", state.Text);
        }
        finally { window.Close(); }
    }
}
