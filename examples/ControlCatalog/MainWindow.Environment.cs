using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using ControlCatalog.Controls;
using ControlCatalog.Services;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Tokens;
using MaterialColorUtilities.DynamicColors;
using MaterialSymbols;

namespace ControlCatalog;

public partial class MainWindow
{
    private bool _syncingEnvControls;

    private void BuildEnvironmentDialogControls()
    {
        EnvSeedSwatchesPanel.Children.Clear();
        foreach (var preset in CatalogEnvironment.SeedPresets)
        {
            var swatch = new ClickableSurface
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Background = new SolidColorBrush(preset.Color),
                BorderThickness = new Thickness(2),
                Tag = preset.Color,
                [ToolTip.TipProperty] = preset.Name
            };
            swatch.Click += (_, _) => _environment.SeedColor = preset.Color;
            EnvSeedSwatchesPanel.Children.Add(swatch);
        }

        EnvVariantChipsPanel.Children.Clear();
        Variant[] variants = [Variant.TonalSpot, Variant.Vibrant, Variant.Expressive, Variant.Content, Variant.Neutral];
        foreach (var variant in variants)
        {
            var chip = new FilterChip { Content = variant.ToString(), Tag = variant };
            chip.Click += (_, _) => _environment.ColorVariant = variant;
            EnvVariantChipsPanel.Children.Add(chip);
        }

        EnvContrastChipsPanel.Children.Clear();
        foreach (var (label, level) in CatalogEnvironment.ContrastPresets)
        {
            var chip = new FilterChip { Content = label, Tag = level };
            chip.Click += (_, _) => _environment.ContrastLevel = level;
            EnvContrastChipsPanel.Children.Add(chip);
        }
    }

    private void OnEnvironmentChanged(object? sender, EventArgs e) => SyncEnvironment();

    private void SyncEnvironment()
    {
        _syncingEnvControls = true;
        try
        {
            FlowDirection = _environment.FlowDirection;
            ThemeToggleButton.Symbol = _environment.IsDark ? MaterialSymbolCodepoint.LightMode : MaterialSymbolCodepoint.DarkMode;
            EnvDarkSwitch.IsChecked = _environment.IsDark;
            EnvCompactSwitch.IsChecked = _environment.IsCompactDensity;
            EnvRtlSwitch.IsChecked = _environment.IsRightToLeft;

            foreach (var swatch in EnvSeedSwatchesPanel.Children.OfType<ClickableSurface>())
            {
                var selected = swatch.Tag is Color c && c == _environment.SeedColor;
                if (selected)
                    swatch.BindTokenBrush(ClickableSurface.BorderBrushProperty, MaterialTokens.Sys.Color.OnSurface);
                else
                    swatch.ClearTokenBrush(ClickableSurface.BorderBrushProperty, Brushes.Transparent);
            }

            foreach (var chip in EnvVariantChipsPanel.Children.OfType<FilterChip>())
                chip.IsSelected = chip.Tag is Variant v && v == _environment.ColorVariant;

            foreach (var chip in EnvContrastChipsPanel.Children.OfType<FilterChip>())
                chip.IsSelected = chip.Tag is double d && Math.Abs(d - _environment.ContrastLevel) < 0.01;
        }
        finally
        {
            _syncingEnvControls = false;
        }
    }

    private void OnToggleTheme(object? sender, RoutedEventArgs e) => _environment.ToggleDarkMode();

    private void OnOpenEnvironment(object? sender, RoutedEventArgs e) => EnvDialog.IsOpen = true;

    private void OnCloseEnvironment(object? sender, RoutedEventArgs e) => EnvDialog.IsOpen = false;

    private void OnDismissEnvDialog(object? sender, DismissRequestedEventArgs e) => EnvDialog.IsOpen = false;

    private void OnEnvDarkSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (_syncingEnvControls)
            return;

        _environment.ThemeVariant = EnvDarkSwitch.IsChecked == true
            ? Avalonia.Styling.ThemeVariant.Dark
            : Avalonia.Styling.ThemeVariant.Light;
    }

    private void OnEnvCompactSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (_syncingEnvControls)
            return;

        _environment.IsCompactDensity = EnvCompactSwitch.IsChecked == true;
    }

    private void OnEnvRtlSwitchChanged(object? sender, RoutedEventArgs e)
    {
        if (_syncingEnvControls)
            return;

        _environment.IsRightToLeft = EnvRtlSwitch.IsChecked == true;
    }

    private void OnResetEnvironment(object? sender, RoutedEventArgs e) => _environment.ResetDefaults();
}
