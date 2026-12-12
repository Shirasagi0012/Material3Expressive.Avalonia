using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using ControlCatalog.Services;
using Material3Expressive.Components;
using MaterialColorUtilities.DynamicColors;

namespace ControlCatalog.Pages.Foundation;

public partial class ThemeAndColorPage : UserControl
{
    private readonly CatalogEnvironment _environment;
    private bool _syncing;

    public ThemeAndColorPage() : this(new CatalogEnvironment()) { }

    public ThemeAndColorPage(CatalogPageContext context) : this(context.Environment) { }

    private ThemeAndColorPage(CatalogEnvironment environment)
    {
        _environment = environment;
        InitializeComponent();
        foreach (var (label, level) in CatalogEnvironment.ContrastPresets)
        {
            var chip = new FilterChip { Content = label, Tag = level };
            chip.Click += OnContrastChanged;
            ContrastChipsPanel.Children.Add(chip);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _environment.Changed += OnEnvironmentChanged;
        SyncSettings();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _environment.Changed -= OnEnvironmentChanged;
        base.OnDetachedFromVisualTree(e);
    }

    private void OnEnvironmentChanged(object? sender, EventArgs e) => SyncSettings();

    private void SyncSettings()
    {
        _syncing = true;
        try
        {
            SeedPicker.SelectedItem = CatalogEnvironment.SeedPresets.FirstOrDefault(preset => preset.Color == _environment.SeedColor);
            GlobalCompactCheck.IsChecked = _environment.IsCompactDensity;

            foreach (var chip in VariantChipsPanel.Children.OfType<FilterChip>())
                chip.IsSelected = Equals(chip.Tag, _environment.ColorVariant);

            foreach (var chip in ContrastChipsPanel.Children.OfType<FilterChip>())
                chip.IsSelected = Equals(chip.Tag, _environment.ContrastLevel);
        }
        finally
        {
            _syncing = false;
        }
    }

    private void OnSeedChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (!_syncing && SeedPicker.SelectedItem is SeedPreset seed)
            _environment.SeedColor = seed.Color;
    }

    private void OnVariantChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is FilterChip { Tag: Variant variant })
            _environment.ColorVariant = variant;
    }

    private void OnContrastChanged(object? sender, RoutedEventArgs e)
    {
        if (sender is FilterChip { Tag: double contrast })
            _environment.ContrastLevel = contrast;
    }

    private void OnToggleGlobalCompact(object? sender, RoutedEventArgs e)
    {
        if (!_syncing)
            _environment.IsCompactDensity = GlobalCompactCheck.IsChecked == true;
    }

    private void OnToggleTheme(object? sender, RoutedEventArgs e) => _environment.ToggleDarkMode();

    private void OnToggleRtl(object? sender, RoutedEventArgs e) => _environment.IsRightToLeft = !_environment.IsRightToLeft;

    private void OnResetDefaults(object? sender, RoutedEventArgs e) => _environment.ResetDefaults();
}
