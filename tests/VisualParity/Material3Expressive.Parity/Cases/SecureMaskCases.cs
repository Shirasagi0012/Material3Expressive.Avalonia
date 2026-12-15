using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record SecureMaskConfig(string Mask, bool Reveal, bool InsertFirst = false);

[ParitySuite("secure-mask")]
public sealed class SecureMaskCases
{
    public static IEnumerable<CaseData<SecureMaskConfig>> Configurations()
    {
        yield return new("ligature", "Two masks and the last typed letter form ffi", new("f", true));
        yield return new("paired-ligature", "The second half of fi masks a supplementary scalar", new("i", true, true));
        yield return new("bidi", "RTL masks with the last typed LTR letter", new("א", true));
        yield return new("paired-mask", "Repeated Latin masks over a surrogate pair", new("f", false));
        yield return new("fallback", "Joined Arabic masks over a surrogate pair", new("م", false));
        yield return new("bullet", "Default mask over a surrogate pair", new("•", false));
    }

    [ParityScenario("navigation", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<SecureMaskConfig>();
        await using var host = new AvaloniaHost(writer, 360, 144, new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess));
        CaseDefaults.SetThemeColors(host, false);
        CaseDefaults.SetColorRoles(host, false, Sys.Color.SurfaceContainerHighest, Sys.Color.Outline);
        var state = c.InsertFirst
            ? new TextFieldState("😀B", new TextSelection(0, 0))
            : new TextFieldState(c.Reveal ? "AB" : "A😀B");
        var field = new SecureTextField
        {
            EditingState = state,
            Theme = (ControlTheme)host.Window.FindResource("MaterialFilledSecureTextFieldTheme")!,
            PasswordChar = c.Mask.Single(),
            TextObfuscationMode = c.Reveal ? TextObfuscationMode.RevealLastTyped : TextObfuscationMode.Hidden,
            Width = 280,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            CaretBrush = Brushes.Transparent
        };
        MaterialText.SetStyle(field, null);
        field.FontFamily = new FontFamily("fonts:Roboto#Roboto");
        field.FontSize = 16;
        field.LineHeight = 24;
        field.LetterSpacing = 0;
        field.Foreground = Brushes.Black;
        host.Mount(new Grid { Children = { field } });
        host.Frame(0);
        field.Focus();
        host.Frame(0);
        host.AdvanceTo(16000);
        if (c.Reveal) host.Window.KeyTextInput(c.InsertFirst ? "f" : "i");
        Sample("input", 16000);
        if (c.InsertFirst)
        {
            host.AdvanceTo(32000);
            state.Edit(b => b.Selection = new(0, 1));
            Sample("direct-selection", 32000);
            host.AdvanceTo(48000);
            state.Edit(b => b.Selection = new(0, 0));
            Sample("direct-start", 48000);
            Press("delete", 64000, Key.Delete, PhysicalKey.Delete);
            return;
        }
        Press("left-1", 32000, Key.Left, PhysicalKey.ArrowLeft);
        Press("left-2", 48000, Key.Left, PhysicalKey.ArrowLeft);
        Press("right", 64000, Key.Right, PhysicalKey.ArrowRight);
        host.AdvanceTo(80000);
        state.Edit(b => b.Selection = new(0, 1));
        Sample("first-mask", 80000);
        host.AdvanceTo(96000);
        state.Edit(b => b.Selection = new(1, 1));
        Sample("before-delete", 96000);
        Press("delete", 112000, Key.Delete, PhysicalKey.Delete);

        void Press(string id, long time, Key key, PhysicalKey physical)
        {
            host.AdvanceTo(time);
            host.Window.KeyPress(key, RawInputModifiers.None, physical, null);
            host.Window.KeyRelease(key, RawInputModifiers.None, physical, null);
            Sample(id, time);
        }

        void Sample(string id, long time)
        {
            host.Frame(time);
            var presenter = field.FindDescendantOfType<SecureTextPresenter>()!;
            var line = presenter.TextLayout.TextLines.Single();
            var clip = presenter.GetVisualAncestors().Prepend(presenter).First(v => v.ClipToBounds);
            var clipTop = clip.TranslatePoint(default, host.Window)!.Value.Y;
            var metrics = ((EditorTextLine)line).MeasuredLine ?? throw new InvalidOperationException("Expected a standalone line style.");
            if (state.Selection.Start != field.SelectionStart || state.Selection.End != field.SelectionEnd)
                throw new InvalidOperationException("Secure selection and editing state diverged.");
            writer.Submit(host.Snapshot(id, id, [new("field", "secure-field", null, [
                Measurement.Text("display", presenter.DisplayedText, "text", "secure-field.displayed-text"),
                Measurement.Numeric("length", state.Text.Length, "utf16", definition: "secure-field.input-length"),
                Measurement.Numeric("rawStart", state.Selection.Start, "utf16"),
                Measurement.Numeric("rawEnd", state.Selection.End, "utf16"),
                Measurement.Numeric("lineWidth", line.WidthIncludingTrailingWhitespace, "dip", definition: "text.advance-width"),
                Measurement.Numeric("baseline", line.Baseline, "dip", definition: "text.first-baseline"),
                // The paragraph may be taller than the constrained layout box.
                Measurement.Numeric("paragraphHeight", presenter.TextLayout.Height, "dip", definition: "text.paragraph-height"),
                Measurement.Numeric("height", presenter.Bounds.Height, "dip", definition: "text.layout-height"),
                Measurement.Numeric("lineBottom", metrics.LineEdges(host.Window.RenderScaling).Bottom, "dip", definition: "text.line-bottom"),
                Measurement.Numeric("clipTop", clipTop, "dip", "scene", "geometry", "editor.viewport.top"),
                Measurement.Numeric("clipBottom", clipTop + clip.Bounds.Height, "dip", "scene", "geometry", "editor.viewport.bottom"),
                Measurement.Numeric("caretX", presenter.CursorRectangle.X, "dip", definition: "text.caret-left")])]));
        }
    }
}
