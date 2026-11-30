using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using ControlCatalog.Controls;
using ControlCatalog.Models;
using ControlCatalog.Services;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using MaterialColorUtilities.DynamicColors;

namespace ControlCatalog.Pages.Foundation;

public partial class ThemeAndColorPage : UserControl
{
    private readonly CatalogEnvironment _environment;
    private bool _syncing;

    public ThemeAndColorPage() : this(new CatalogEnvironment())
    {
    }

    public ThemeAndColorPage(CatalogPageContext context) : this(context.Environment)
    {
    }

    private ThemeAndColorPage(CatalogEnvironment environment)
    {
        _environment = environment;
        InitializeComponent();

        BuildControls();
        BuildColorSwatches();
        SyncState();

        _environment.Changed += OnEnvironmentChanged;
        DetachedFromVisualTree += (_, _) => _environment.Changed -= OnEnvironmentChanged;
    }

    private void BuildControls()
    {
        foreach (var preset in CatalogEnvironment.SeedPresets)
        {
            var button = new ClickableSurface
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(12, 8),
                BorderThickness = new Thickness(2),
                Tag = preset.Color,
                Content = new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    Spacing = 8,
                    Children =
                    {
                        new Border
                        {
                            Width = 18,
                            Height = 18,
                            CornerRadius = new CornerRadius(9),
                            Background = new SolidColorBrush(preset.Color),
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = preset.Name,
                            FontSize = 13,
                            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center
                        }
                    }
                }
            };
            button.BindTokenBrush(ClickableSurface.BackgroundProperty, MaterialTokens.Sys.Color.SurfaceContainerHigh);
            var seed = preset.Color;
            button.Click += (_, _) => _environment.SeedColor = seed;
            SeedSwatchesPanel.Children.Add(button);
        }

        Variant[] variants =
        [
            Variant.TonalSpot,
            Variant.Vibrant,
            Variant.Expressive,
            Variant.Content,
            Variant.Fidelity,
            Variant.Neutral,
            Variant.Monochrome
        ];

        foreach (var variant in variants)
        {
            var chip = new FilterChip { Content = variant.ToString(), Tag = variant };
            var v = variant;
            chip.Click += (_, _) => _environment.ColorVariant = v;
            VariantChipsPanel.Children.Add(chip);
        }

        (string Label, double Value)[] contrasts =
        [
            ("Standard", 0.0),
            ("Medium", 0.5),
            ("High", 1.0)
        ];

        foreach (var (label, level) in contrasts)
        {
            var chip = new FilterChip { Content = label, Tag = level };
            var c = level;
            chip.Click += (_, _) => _environment.ContrastLevel = c;
            ContrastChipsPanel.Children.Add(chip);
        }
    }

    private void BuildColorSwatches()
    {
        (string Name, MaterialTokenKey<Color> Bg, MaterialTokenKey<Color> Fg)[] accents =
        [
            ("Primary", MaterialTokens.Sys.Color.Primary, MaterialTokens.Sys.Color.OnPrimary),
            ("PrimaryContainer", MaterialTokens.Sys.Color.PrimaryContainer, MaterialTokens.Sys.Color.OnPrimaryContainer),
            ("Secondary", MaterialTokens.Sys.Color.Secondary, MaterialTokens.Sys.Color.OnSecondary),
            ("SecondaryContainer", MaterialTokens.Sys.Color.SecondaryContainer, MaterialTokens.Sys.Color.OnSecondaryContainer),
            ("Tertiary", MaterialTokens.Sys.Color.Tertiary, MaterialTokens.Sys.Color.OnTertiary),
            ("TertiaryContainer", MaterialTokens.Sys.Color.TertiaryContainer, MaterialTokens.Sys.Color.OnTertiaryContainer),
            ("Error", MaterialTokens.Sys.Color.Error, MaterialTokens.Sys.Color.OnError),
            ("ErrorContainer", MaterialTokens.Sys.Color.ErrorContainer, MaterialTokens.Sys.Color.OnErrorContainer)
        ];

        foreach (var (name, bg, fg) in accents)
            AccentSwatchesPanel.Children.Add(CreateSwatchCard(name, bg, fg));

        (string Name, MaterialTokenKey<Color> Bg, MaterialTokenKey<Color> Fg)[] surfaces =
        [
            ("SurfaceContainerLowest", MaterialTokens.Sys.Color.SurfaceContainerLowest, MaterialTokens.Sys.Color.OnSurface),
            ("SurfaceContainerLow", MaterialTokens.Sys.Color.SurfaceContainerLow, MaterialTokens.Sys.Color.OnSurface),
            ("SurfaceContainer", MaterialTokens.Sys.Color.SurfaceContainer, MaterialTokens.Sys.Color.OnSurface),
            ("SurfaceContainerHigh", MaterialTokens.Sys.Color.SurfaceContainerHigh, MaterialTokens.Sys.Color.OnSurface),
            ("SurfaceContainerHighest", MaterialTokens.Sys.Color.SurfaceContainerHighest, MaterialTokens.Sys.Color.OnSurface)
        ];

        foreach (var (name, bg, fg) in surfaces)
            SurfaceSwatchesPanel.Children.Add(CreateSwatchCard(name, bg, fg));
    }

    private static Border CreateSwatchCard(string name, MaterialTokenKey<Color> bg, MaterialTokenKey<Color> fg)
    {
        var label = new TextBlock
        {
            Text = name,
            FontSize = 12,
            FontWeight = FontWeight.Medium,
            TextWrapping = TextWrapping.Wrap
        };
        label.BindTokenBrush(TextBlock.ForegroundProperty, fg);

        var card = new Border
        {
            Width = 176,
            Height = 64,
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 12),
            BorderThickness = new Thickness(1),
            Child = label
        };
        card.BindTokenBrush(Border.BackgroundProperty, bg);
        card.BindTokenBrush(Border.BorderBrushProperty, MaterialTokens.Sys.Color.OutlineVariant);
        return card;
    }

    private void OnEnvironmentChanged(object? sender, EventArgs e) => SyncState();

    private void SyncState()
    {
        _syncing = true;
        try
        {
            GlobalCompactCheck.IsChecked = _environment.IsCompactDensity;

            foreach (var button in SeedSwatchesPanel.Children.OfType<ClickableSurface>())
            {
                if (button.Tag is Color c && c == _environment.SeedColor)
                    button.BindTokenBrush(ClickableSurface.BorderBrushProperty, MaterialTokens.Sys.Color.Primary);
                else
                    button.ClearTokenBrush(ClickableSurface.BorderBrushProperty, Brushes.Transparent);
            }

            foreach (var chip in VariantChipsPanel.Children.OfType<FilterChip>())
                chip.IsSelected = chip.Tag is Variant v && v == _environment.ColorVariant;

            foreach (var chip in ContrastChipsPanel.Children.OfType<FilterChip>())
                chip.IsSelected = chip.Tag is double d && Math.Abs(d - _environment.ContrastLevel) < 0.01;
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnToggleTheme(object? sender, RoutedEventArgs e) => _environment.ToggleDarkMode();

    private void OnToggleRtl(object? sender, RoutedEventArgs e) =>
        _environment.IsRightToLeft = !_environment.IsRightToLeft;

    private void OnResetDefaults(object? sender, RoutedEventArgs e) => _environment.ResetDefaults();

    private void OnToggleGlobalCompact(object? sender, RoutedEventArgs e)
    {
        if (!_syncing)
            _environment.IsCompactDensity = GlobalCompactCheck.IsChecked == true;
    }
}
