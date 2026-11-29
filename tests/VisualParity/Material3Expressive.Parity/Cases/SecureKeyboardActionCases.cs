using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Input.TextInput;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record SecureActionConfig(string Action, string Handler, bool Outlined = false);

[ParitySuite("secure-keyboard-action")]
public sealed class SecureKeyboardActionCases
{
    public static IEnumerable<CaseData<SecureActionConfig>> Configurations()
    {
        foreach (var action in new[] { "Default", "Return", "Go", "Send", "Search", "Done", "Next", "Previous" })
        foreach (var handler in new[] { "none", "replace", "delegate" })
        {
            var id = $"{action.ToLowerInvariant()}.{handler}";
            yield return new(id, "Return key dispatch and keyboard focus", new(action, handler,
                Outlined: handler == "delegate" || action == "Previous"));
        }
    }

    [ParityScenario("keyboard", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<SecureActionConfig>();
        await using var host = new AvaloniaHost(writer, 320, 160, new ManualTimeProvider());
        CaseDefaults.SetThemeColors(host, false);
        host.Window.Resources[Sys.Color.Outline] = Color.Parse("#79747E");
        host.Window.Resources[Sys.Color.SurfaceContainerHighest] = Color.Parse("#E6E0E9");
        var field = new SecureTextField
        {
            CaretBrush = Brushes.Transparent,
            Theme = (ControlTheme)host.Window.FindResource(c.Outlined ? "MaterialOutlinedSecureTextFieldTheme" : "MaterialFilledSecureTextFieldTheme")!
        };
        TextInputOptions.SetReturnKeyType(field, Enum.Parse<TextInputReturnKeyType>(c.Action));
        var before = new Border { Height = 12, Focusable = true };
        var after = new Border { Height = 12, Focusable = true };
        var stack = new StackPanel { Width = 280, VerticalAlignment = VerticalAlignment.Center, Children = { before, field, after } };
        var requests = 0;
        var bubbled = 0;
        if (c.Handler != "none")
            field.KeyboardActionRequested += (_, args) =>
            {
                requests++;
                if (c.Handler == "delegate") args.PerformDefaultAction();
            };
        stack.KeyDown += (_, args) => { if (args.Key == Key.Enter) bubbled++; };
        host.Mount(new Grid { Background = Brushes.White, Children = { stack } });
        host.Frame(0);
        field.Focus();
        host.Draw();
        host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new("field", "secure-field", null, [
            Measurement.Numeric("action-count", requests, "count"), Measurement.Numeric("bubbled-down", bubbled, "count"),
            Measurement.Text("focus", before.IsFocused ? "before" : field.IsFocused ? "field" : after.IsFocused ? "after" : "none", "text"),
            Measurement.Numeric("length", field.Text?.Length ?? 0, "utf16")])]));
        Sample("focused");
        host.AdvanceTo(16000);
        host.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Draw();
        host.Frame(16000);
        Sample("key-down");
        host.AdvanceTo(32000);
        host.Window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        host.Draw();
        host.Frame(32000);
        Sample("key-up");
        for (var time = 48000; time <= 800000; time += 16000) host.Frame(time);
        Sample("settled");
    }
}
