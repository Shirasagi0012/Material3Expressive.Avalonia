using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Styling;
using Avalonia.Threading;
using Material3Expressive.Baseline;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using MaterialColorUtilities.DynamicColors;
using MaterialColorUtilities.HCT;
using MaterialColorUtilities.Scheme;
using MaterialColorUtilities.Utils;
using Xunit;

namespace Material3Expressive.Tests;

/// <summary>
/// End-to-end coverage for {m3:Token}'s MultiBinding bridge: initial resolution, ThemeVariant
/// switching, live intermediate-override propagation (R2'), the Setter.Value path, template
/// priority handling, and miss → UnsetValue fallback (design doc §5.7 / §8.1).
/// </summary>
public class TokenBindingTests
{
    private static readonly MaterialTokenKey<Color> CompColor = new("md.comp.test-widget.container-color");

    private static Color SchemeColor(bool isDark, Func<DynamicScheme, ArgbColor> pick)
    {
        var scheme = new SchemeTonalSpot(
            Hct.From(new ArgbColor(0xFF6750A4u)),
            isDark, 0.0, ColorSpec.SpecVersion.Spec2026, DynamicScheme.DefaultPlatform);
        var argb = pick(scheme);
        return Color.FromArgb(argb.Alpha, argb.Red, argb.Green, argb.Blue);
    }

    private static Window ShowWindow(ColorScheme scheme, TestTokenSource extras, out Button button)
    {
        var theme = new MaterialResource { Children = { scheme, extras } };
        var resources = new ResourceDictionary();
        resources.MergedDictionaries.Add(theme);

        button = new Button();
        var window = new MotionTestWindow()
        {
            Content = button,
            Resources = resources,
            RequestedThemeVariant = ThemeVariant.Light,
        };
        window.Show();
        return window;
    }

    private static void BindToken(AvaloniaObject target, AvaloniaProperty property, MaterialTokenKey key) =>
        target.Bind(property, new TokenExtension(key).ProvideValue(new StubServiceProvider()));

    private static Color BackgroundColorOf(Button button) =>
        Assert.IsType<ImmutableSolidColorBrush>(button.Background).Color;

    [AvaloniaFact]
    public void ScalarThickness_UsesTheTargetTypeAndFollowsTheLiveAlias()
    {
        var width = new MaterialTokenKey<double>("test.stroke");
        var alias = new MaterialTokenKey<double>("test.stroke-alias");
        var padding = new MaterialTokenKey<Thickness>("test.padding");
        var extras = new TestTokenSource();
        extras.Set(width, 1.25d);
        extras.Set(alias, new TokenRef(width));
        extras.Set(padding, new Thickness(1, 2, 3, 4));
        var window = ShowWindow(new ColorScheme(), extras, out var button);
        try
        {
            BindToken(button, Button.BorderThicknessProperty, alias);
            BindToken(button, Button.MinWidthProperty, alias);
            BindToken(button, Button.PaddingProperty, padding);
            Assert.Equal(new Thickness(1.25), button.BorderThickness);
            Assert.Equal(1.25, button.MinWidth);
            Assert.Equal(new Thickness(1, 2, 3, 4), button.Padding);
            button.Resources[width] = 3d;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new Thickness(3), button.BorderThickness);
            Assert.Equal(3, button.MinWidth);
            button.Resources.Remove(width);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new Thickness(1.25), button.BorderThickness);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LocalDimensionsRequireAllValuesAndResolveAliasesAtTheConsumer()
    {
        var width = new MaterialTokenKey<double>("test.width");
        var inset = new MaterialTokenKey<double>("test.inset");
        var alias = new MaterialTokenKey<double>("test.inset-alias");
        var extras = new TestTokenSource();
        extras.Set(width, 70d);
        extras.Set(alias, new TokenRef(inset));
        var window = ShowWindow(new ColorScheme(), extras, out var button);
        try
        {
            LocalTokenBinding.BindDimension(button, Button.WidthProperty, values => values[0] - 2 * values[1], width, alias);
            Assert.True(double.IsNaN(button.Width));
            button.Resources[inset] = "4";
            Dispatcher.UIThread.RunJobs();
            Assert.True(double.IsNaN(button.Width));

            button.Resources[inset] = 4d;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(62, button.Width);
            extras.Set(width, 80d);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(72, button.Width);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void WithAlphaRejectsNonFiniteLiteralsAndRecoversFromLiveOverrides(double invalid)
    {
        var opacity = new MaterialTokenKey<double>("test.local.opacity");
        var color = MaterialTokens.Sys.Color.Primary;
        var extras = new TestTokenSource();
        extras.Set(opacity, .5);
        extras.Set(CompColor, new WithAlpha(color, opacity));
        var window = ShowWindow(new ColorScheme(), extras, out var button);
        try
        {
            button.Resources[color] = Color.FromArgb(180, 12, 23, 34);
            BindToken(button, Button.TagProperty, CompColor);
            Assert.Equal(Color.FromArgb(90, 12, 23, 34), button.Tag);

            button.Resources[opacity] = invalid;
            Dispatcher.UIThread.RunJobs();
            Assert.Null(button.Tag);
            button.Resources[opacity] = 1.5;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Color.FromArgb(180, 12, 23, 34), button.Tag);

            button.Resources[CompColor] = new WithAlpha(color, invalid);
            Dispatcher.UIThread.RunJobs();
            Assert.Null(button.Tag);
            button.Resources[CompColor] = new WithAlpha(color, -1);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Color.FromArgb(0, 12, 23, 34), button.Tag);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Token_ResolvesSchemeColor_AsImmutableBrush()
    {
        ShowWindow(new ColorScheme(), new TestTokenSource(), out var button);

        BindToken(button, TemplatedControl.BackgroundProperty, MaterialTokens.Sys.Color.Primary);

        Assert.Equal(SchemeColor(false, static s => s.Primary), BackgroundColorOf(button));
    }

    [AvaloniaFact]
    public void Token_ThemeVariantSwitch_ReResolves()
    {
        var window = ShowWindow(new ColorScheme(), new TestTokenSource(), out var button);
        BindToken(button, TemplatedControl.BackgroundProperty, MaterialTokens.Sys.Color.Primary);
        Assert.Equal(SchemeColor(false, static s => s.Primary), BackgroundColorOf(button));

        window.RequestedThemeVariant = ThemeVariant.Dark;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(SchemeColor(true, static s => s.Primary), BackgroundColorOf(button));
    }

    [AvaloniaFact]
    public void Token_IntermediateOverride_LiveUpdate_WithoutRootEntryChanging()
    {
        // R2' load-bearing test: the root entry (CompColor → TokenRef(Sys.Color.Primary)) sits at
        // window level and never changes identity; overriding the intermediate key in an inner
        // scope must re-run resolution and republish. This pins the "converter re-runs even when
        // the DynamicResource trigger's own value is unchanged" behavior the bridge relies on.
        var extras = new TestTokenSource();
        extras.Set(CompColor, new TokenRef(MaterialTokens.Sys.Color.Primary));
        ShowWindow(new ColorScheme(), extras, out var button);
        BindToken(button, TemplatedControl.BackgroundProperty, CompColor);
        Assert.Equal(SchemeColor(false, static s => s.Primary), BackgroundColorOf(button));

        var inner = new TestTokenSource();
        var innerTheme = new MaterialResource { Children = { inner } };
        var innerResources = new ResourceDictionary();
        innerResources.MergedDictionaries.Add(innerTheme);
        button.Resources = innerResources;
        Dispatcher.UIThread.RunJobs();
        Assert.Equal(SchemeColor(false, static s => s.Primary), BackgroundColorOf(button));

        inner.Set(MaterialTokens.Sys.Color.Primary, Colors.LimeGreen);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(Colors.LimeGreen, BackgroundColorOf(button));
    }

    [AvaloniaFact]
    public void Token_InSetterValue_AppliesAtStylePriority_AndFollowsTheme()
    {
        var window = ShowWindow(new ColorScheme(), new TestTokenSource(), out var button);
        var style = new Style(static x => x.OfType<Button>())
        {
            Setters =
            {
                new Setter(
                    TemplatedControl.BackgroundProperty,
                    new TokenExtension(MaterialTokens.Sys.Color.Secondary).ProvideValue(new StubServiceProvider())),
            },
        };
        window.Styles.Add(style);
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(SchemeColor(false, static s => s.Secondary), BackgroundColorOf(button));

        window.RequestedThemeVariant = ThemeVariant.Dark;
        Dispatcher.UIThread.RunJobs();

        Assert.Equal(SchemeColor(true, static s => s.Secondary), BackgroundColorOf(button));
    }

    [AvaloniaFact]
    public void Token_SeedChange_BroadcastsToBindings()
    {
        var scheme = new ColorScheme();
        ShowWindow(scheme, new TestTokenSource(), out var button);
        BindToken(button, TemplatedControl.BackgroundProperty, MaterialTokens.Sys.Color.Primary);
        Assert.Equal(SchemeColor(false, static s => s.Primary), BackgroundColorOf(button));

        scheme.Seed = Color.FromRgb(0x66, 0xCC, 0xFF);
        Dispatcher.UIThread.RunJobs();

        var expected = new SchemeTonalSpot(
            Hct.From(new ArgbColor(0xFF66CCFFu)),
            false, 0.0, ColorSpec.SpecVersion.Spec2026, DynamicScheme.DefaultPlatform).Primary;
        Assert.Equal(
            Color.FromArgb(expected.Alpha, expected.Red, expected.Green, expected.Blue),
            BackgroundColorOf(button));
    }

    [AvaloniaFact]
    public void Token_MissingKey_LeavesPropertyUnset()
    {
        ShowWindow(new ColorScheme(), new TestTokenSource(), out var button);

        BindToken(button, TemplatedControl.BackgroundProperty, new MaterialTokenKey<Color>("md.comp.nonexistent.color"));

        Assert.Null(button.Background);
    }

    [Fact]
    public void Token_TemplateContext_SetsTemplatePriority()
    {
        var inTemplate = Assert.IsType<MultiBinding>(
            new TokenExtension(MaterialTokens.Sys.Color.Primary).ProvideValue(new StubServiceProvider(inTemplate: true)));
        Assert.Equal(BindingPriority.Template, inTemplate.Priority);

        var plain = Assert.IsType<MultiBinding>(
            new TokenExtension(MaterialTokens.Sys.Color.Primary).ProvideValue(new StubServiceProvider()));
        Assert.Equal(BindingPriority.LocalValue, plain.Priority);
    }
}
