using static Material3Expressive.Parity.Tests.ParityFixture;
using System.Reflection;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Parity.Tests;

public sealed class CaseDefaultsTests
{
    [AvaloniaFact]
    public async Task CaseDefaultsSupplyAllComposeRolesWithoutFallingThroughToMcu()
    {
        var result = await Actual(async writer =>
        {
            await using var host = new AvaloniaHost(writer);
            var resources = host.Window.Resources;
            Assert.False(resources.TryGetResource(Sys.Color.SurfaceContainerHigh, ThemeVariant.Dark, out _));
            CaseDefaults.SetThemeColors(host, true);

            // Query only the window dictionary. Searching its styles would also find MCU defaults.
            MaterialTokenKey<Color>[] extraRoles =
                [Sys.Color.Shadow, Sys.Color.PrimaryDim, Sys.Color.SecondaryDim, Sys.Color.TertiaryDim, Sys.Color.ErrorDim];
            var roles = typeof(Sys.Color).GetFields(BindingFlags.Static | BindingFlags.Public)
                .Select(f => (MaterialTokenKey<Color>)f.GetValue(null)!).Except(extraRoles).ToArray();
            Assert.Equal(48, roles.Length);
            foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                foreach (var role in roles)
                {
                    Assert.True(resources.TryGetResource(role, theme, out var value), role.ToString());
                    if (role == Sys.Color.SurfaceTint)
                        Assert.Same(Sys.Color.Primary, Assert.IsType<TokenRef>(value).Key);
                    else
                        Assert.IsType<Color>(value);
                }
                foreach (var role in extraRoles)
                    Assert.False(resources.TryGetResource(role, theme, out _), role.ToString());
            }
            writer.Submit(new("initial", 0, "fixture", [Point(Measurement.Numeric("roles", roles.Length, "count"))], []));
        });
        Assert.Empty(result.Capture.Errors);
    }

    [AvaloniaFact]
    public async Task CaseDefaultsSwitchDatePickerSurfaceAndRespectExplicitColors()
    {
        var result = await Actual(async writer =>
        {
            await using var host = new AvaloniaHost(writer, 360, 120);
            host.Window.Resources[Sys.Color.Primary] = Colors.Green;
            CaseDefaults.SetThemeColors(host, true);
            var picker = new DatePicker();
            host.Mount(CaseDefaults.Center(picker));
            host.Frame(0);
            Color Background() => Assert.IsAssignableFrom<ISolidColorBrush>(picker.Background).Color;
            Assert.Equal(Color.Parse("#2B2930"), Background());
            CaseDefaults.SetThemeColors(host, false);
            host.Frame(1000);
            Assert.Equal(Color.Parse("#ECE6F0"), Background());

            picker.Resources[Comp.DatePickerModal.ContainerColor] = new TokenRef(Sys.Color.SurfaceTint);
            Assert.Equal(Colors.Green, Background());
            host.Window.Resources[Sys.Color.SurfaceTint] = Colors.Red;
            CaseDefaults.SetThemeColors(host, true);
            host.Frame(2000);
            Assert.Equal(Colors.Red, Background());
            picker.Resources[Sys.Color.SurfaceTint] = Colors.Blue;
            Assert.Equal(Colors.Blue, Background());
            writer.Submit(host.Snapshot("overrides", "fixture", []));
        });
        Assert.Empty(result.Capture.Errors);
    }
}
