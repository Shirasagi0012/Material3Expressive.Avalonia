using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Components;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity;

public sealed record TextLinkConfig(string Action);

[ParitySuite("text-link")]
public sealed class TextLinkCases
{
    public static IEnumerable<CaseData<TextLinkConfig>> Configurations()
    {
        foreach (var action in new[] { "pointer", "custom", "keyboard", "ellipsis" })
            yield return new(action, "Inline links in a multiline paragraph", new(action));
        foreach (var action in new[] { "custom-hover", "custom-keys", "custom-warm", "custom-first-press" })
            yield return new($"dynamic.{action}", "Styled link focus, hover and independent activations", new(action));
    }

    [ParityScenario("interaction", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var action = writer.Metadata.ReadConfig<TextLinkConfig>().Action;
        await using var host = new AvaloniaHost(writer, 180, 76);
        CaseDefaults.SetColorRoles(host, false, Sys.Color.Primary);
        var first = new TextLink { Inlines = { new Run("read\nmore") } };
        var second = new TextLink { NavigateUri = new Uri("https://example.invalid"), Inlines = { new Run("help") } };
        var text = new MaterialTextBlock { FontFamily = new FontFamily("fonts:Roboto#Roboto"), FontSize = 16,
            LetterSpacing = 0, Foreground = Brushes.Black, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = action == "ellipsis" ? 1 : 3 };
        text.Inlines!.Add(new Run("Start "));
        text.Inlines.Add(first);
        text.Inlines.Add(new Run(" and "));
        text.Inlines.Add(second);
        if (action.StartsWith("custom", StringComparison.Ordinal))
        {
            var theme = new ControlTheme(typeof(TextLink));
            theme.Setters.Add(new Setter(TextLink.ForegroundProperty, Brushes.Blue));
            foreach (var (state, brush) in new[] { (":focus", Brushes.Green), (":pointerover", Brushes.Red), (":pressed", Brushes.Purple) })
            {
                var style = new Style(x => x.Nesting().Class(state));
                style.Setters.Add(new Setter(TextLink.ForegroundProperty, brush));
                theme.Add(style);
            }
            first.Theme = theme;
        }
        var clicks = 0;
        var uriClicks = 0;
        first.Click += (_, _) => clicks++;
        second.Click += (_, _) => uriClicks++;
        var links = new TextLinkHost { Content = text, Width = 150,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        host.Mount(new Grid { Background = Brushes.White, Children = { links } });
        host.Frame(-1000);
        host.Frame(0);
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new("links", "text", null, [
            Measurement.Numeric("actions", clicks, "count", definition: "text-link.action-activations"),
            Measurement.Numeric("uri-actions", uriClicks, "count", definition: "text-link.uri-activations"),
            Measurement.Numeric("lines", text.TextLayout.TextLines.Count, "count", definition: "text.lineCount")])]));
        void Pointer(long time, string op, int x, int y, string id)
        {
            host.AdvanceTo(time);
            host.Input(op, new Point(x, y));
            host.Frame(time);
            Sample(id);
        }
        void KeyInput(long time, Key key, bool down, string id)
        {
            host.AdvanceTo(time);
            if (down) host.Window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
            else host.Window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
            writer.Record(time, "input", id);
            host.Frame(time);
            Sample(id);
        }
        Sample("initial");
        if (action is "custom-warm" or "custom-first-press")
        {
            host.Frame(5000);
            host.Frame(10000);
            Pointer(16000, action == "custom-warm" ? "move" : "down", 46, 8, "first");
            host.Frame(32000);
            Sample("idle");
            Pointer(48000, action == "custom-warm" ? "move" : "up", 46, 8, "next");
            Pointer(64000, "move", 8, 8, "leave");
        }
        else if (action == "custom-hover")
        {
            Pointer(16000, "move", 46, 8, "enter");
            host.Frame(32000);
            Sample("idle");
            Pointer(48000, "move", 47, 8, "inside");
            host.Frame(64000);
            Sample("inside-idle");
            Pointer(80000, "move", 8, 8, "leave");
            Pointer(96000, "move", 46, 8, "reenter");
            host.Frame(112000);
            Sample("reenter-idle");
            Pointer(128000, "down", 46, 8, "press");
            Pointer(144000, "up", 46, 8, "release");
            Pointer(160000, "move", 8, 8, "leave-after-click");
            KeyInput(176000, Key.Tab, true, "tab-down");
            KeyInput(192000, Key.Tab, false, "tab-up");
        }
        else if (action == "custom-keys")
        {
            KeyInput(16000, Key.Tab, true, "tab");
            KeyInput(32000, Key.Tab, false, "focused");
            KeyInput(48000, Key.Enter, true, "enter-down");
            KeyInput(64000, Key.Space, true, "space-down");
            KeyInput(80000, Key.Enter, false, "enter-up");
            KeyInput(96000, Key.Space, false, "space-up");
            Pointer(112000, "move", 46, 8, "move-on-focus");
            host.Frame(128000);
            Sample("hover-focused");
            Pointer(144000, "down", 8, 8, "pointer-mode");
            Pointer(160000, "up", 8, 8, "pointer-up");
        }
        else if (action == "keyboard")
        {
            KeyInput(16000, Key.Tab, true, "tab-down");
            KeyInput(32000, Key.Tab, false, "tab-up");
            KeyInput(48000, Key.Enter, true, "enter-down");
            KeyInput(64000, Key.Enter, false, "enter-up");
            KeyInput(80000, Key.Tab, true, "next-down");
            KeyInput(96000, Key.Tab, false, "next-up");
            KeyInput(112000, Key.Space, true, "space-down");
            KeyInput(128000, Key.Space, false, "space-up");
        }
        else
        {
            Pointer(16000, "move", 46, 8, "hover");
            Pointer(32000, "down", 46, 8, "press");
            Pointer(48000, "up", 46, 8, "release");
            Pointer(64000, "down", 8, 8, "gap-down");
            Pointer(80000, "up", 8, 8, "gap-up");
            Pointer(96000, "down", 16, 26, "continuation-down");
            Pointer(112000, "up", 16, 26, "continuation-up");
            Pointer(128000, "down", 89, 26, "uri-down");
            Pointer(144000, "up", 89, 26, "uri-up");
            host.AdvanceTo(160000);
            links.Width = 50;
            writer.Record(160000, "mutation", "narrow");
            host.Frame(160000);
            Sample("narrow");
        }
    }
}
