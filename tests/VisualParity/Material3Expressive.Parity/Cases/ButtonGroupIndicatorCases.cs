using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Sys = Material3Expressive.Tokens.MaterialTokens.Sys;

namespace Material3Expressive.Parity;

public sealed record ButtonGroupIndicatorConfig(bool Enabled, bool Customized, string Culture,
    string Font = "Roboto", string? UnlocalizedFallbackFor = null);

[ParitySuite("button-group-indicator")]
public sealed class ButtonGroupIndicatorCases
{
    public static IEnumerable<CaseData<ButtonGroupIndicatorConfig>> Configurations()
    {
        yield return new("dynamic.default", "Default filled indicator and menu toggle", new(true, false, "en-US"));
        yield return new("dynamic.disabled", "Disabled button retains its description tooltip", new(false, false, "en-US"));
        yield return new("dynamic.cut", "Cut shape and explicit filled colors", new(true, true, "en-US"));
        yield return new("dynamic.disabled-cut", "Disabled custom colors and localized tooltip", new(false, true, "zh-TW"));
        yield return new("dynamic.disabled-cut.unlocalized-fallback", "Traditional Chinese tooltip with desktop Skia fallback",
            new(false, true, "zh-TW", UnlocalizedFallbackFor: "更"));
    }

    [ParityScenario("interaction", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<ButtonGroupIndicatorConfig>();
        var previous = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(config.Culture);
        try
        {
            await using var host = new AvaloniaHost(writer, 200, 144, new ManualTimeProvider(Dispatcher.UIThread.VerifyAccess));
            CaseDefaults.SetThemeColors(host, false);
            var family = $"fonts:{config.Font}#{config.Font}";
            if (config.UnlocalizedFallbackFor is { } sample)
            {
                // Fixed SkikoParagraphBuilder does not pass the UI locale into Skia.
                // Keep the native locale-sensitive case and isolate only fallback choice here.
                using var fallback = SkiaSharp.SKFontManager.Default.MatchCharacter(null,
                    SkiaSharp.SKFontStyle.Normal, [""], char.ConvertToUtf32(sample, 0))
                    ?? throw new InvalidOperationException($"No system fallback for {sample}.");
                family += $", {fallback.FamilyName}";
            }
            host.Window.Resources[Sys.TypeScale.BodySmall.Font] = new FontFamily(family);
            CaseDefaults.SetColorRoles(host, false, Sys.Color.InverseSurface, Sys.Color.InverseOnSurface);
            var state = new ButtonGroupMenuState();
            var indicator = new ButtonGroupOverflowIndicator { MenuState = state, IsEnabled = config.Enabled };
            if (config.Customized)
            {
                indicator.Shape = new CutCornerShape { TopStart = new(12, RelativeUnit.Absolute), BottomEnd = new(6, RelativeUnit.Absolute) };
                indicator.ContainerColor = Colors.Navy;
                indicator.ContentColor = Colors.Yellow;
                indicator.DisabledContainerColor = Colors.Maroon;
                indicator.DisabledContentColor = Colors.Aqua;
            }
            var root = new Canvas { Background = Brushes.White, Children = { indicator } };
            Canvas.SetLeft(indicator, 76);
            Canvas.SetTop(indicator, 60);
            host.Mount(root);
            host.Frame(0);
            var button = indicator.GetVisualDescendants().OfType<IconButton>().Single();
            for (long time = 16000; time <= 1280000; time += 16000)
            {
                host.AdvanceTo(time);
                var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), host.Window)!.Value;
                switch (time)
                {
                    case 32000: host.Input("move", center); break;
                    case 400000: case 896000: host.Input("down", center); break;
                    case 480000: case 912000: host.Input("up", center); break;
                    case 496000: case 928000: host.Input("move", new(4, 4)); break;
                }
                host.Frame(time);
                if (time is 16000 or 320000 or 464000 or 512000 or 864000 or 1280000)
                    writer.Submit(host.Snapshot($"frame-{time}", $"frame-{time}", [
                        new("indicator", "button", null, AvaloniaMeasurements.Geometry(button, host.Window)
                            .Where(m => m.Name is "box" or "size")
                            .Append(Measurement.Text("name", AutomationProperties.GetName(button)!))
                            .Append(Measurement.Flag("showing", state.IsShowing, definition: "button-group.menu.showing")).ToArray())]));
            }
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }
}
