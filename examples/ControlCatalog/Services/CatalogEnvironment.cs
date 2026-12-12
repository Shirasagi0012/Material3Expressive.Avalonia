using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Baseline;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using MaterialColorUtilities.DynamicColors;

namespace ControlCatalog.Services;

public sealed record SeedPreset(string Name, Color Color);

public sealed class CatalogEnvironment
{
    public static readonly Color DefaultSeed = Color.FromRgb(0x67, 0x50, 0xA4);

    public static readonly IReadOnlyList<SeedPreset> SeedPresets =
    [
        new("Baseline Purple", DefaultSeed),
        new("Expressive Teal", Color.Parse("#006A6A")),
        new("Coral Terracotta", Color.Parse("#C04B27")),
        new("Cobalt Blue", Color.Parse("#2B59C3")),
        new("Forest Moss", Color.Parse("#3B6A28")),
        new("Magenta Rose", Color.Parse("#A83279"))
    ];

    internal static readonly IReadOnlyList<(string Label, double Level)> ContrastPresets =
        [("Standard", 0.0), ("Medium", 0.5), ("High", 1.0)];

    private readonly ColorScheme _colorScheme = new();
    private readonly CompactDensityTokenSource _compactDensity = new();
    private Application? _application;
    private MaterialResource? _resource;
    private bool _isCompactDensity;
    private FlowDirection _flowDirection = FlowDirection.LeftToRight;

    public event EventHandler? Changed;

    public ThemeVariant ThemeVariant
    {
        get => _application?.RequestedThemeVariant ?? ThemeVariant.Dark;
        set
        {
            if (_application is null || _application.RequestedThemeVariant == value)
                return;

            _application.RequestedThemeVariant = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsDark => ThemeVariant == ThemeVariant.Dark;

    public Color SeedColor
    {
        get => _colorScheme.Seed;
        set
        {
            if (_colorScheme.Seed == value)
                return;

            _colorScheme.Seed = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public Variant ColorVariant
    {
        get => _colorScheme.Variant;
        set
        {
            if (_colorScheme.Variant == value)
                return;

            _colorScheme.Variant = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public double ContrastLevel
    {
        get => _colorScheme.ContrastLevel;
        set
        {
            var clamped = Math.Clamp(value, -1.0, 1.0);
            if (Math.Abs(_colorScheme.ContrastLevel - clamped) < 0.001)
                return;

            _colorScheme.ContrastLevel = clamped;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsCompactDensity
    {
        get => _isCompactDensity;
        set
        {
            if (_isCompactDensity == value)
                return;

            _isCompactDensity = value;
            SyncResourceSources();
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public FlowDirection FlowDirection
    {
        get => _flowDirection;
        set
        {
            if (_flowDirection == value)
                return;

            _flowDirection = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public bool IsRightToLeft
    {
        get => FlowDirection == FlowDirection.RightToLeft;
        set => FlowDirection = value ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    }

    public void Attach(Application application, MaterialResource resource)
    {
        _application = application;
        _resource = resource;
        SyncResourceSources();
    }

    public void ToggleDarkMode() =>
        ThemeVariant = IsDark ? ThemeVariant.Light : ThemeVariant.Dark;

    public void ResetDefaults()
    {
        _colorScheme.Seed = DefaultSeed;
        _colorScheme.Variant = Variant.TonalSpot;
        _colorScheme.ContrastLevel = 0.0;
        _isCompactDensity = false;
        _flowDirection = FlowDirection.LeftToRight;
        if (_application is not null)
            _application.RequestedThemeVariant = ThemeVariant.Dark;
        SyncResourceSources();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void SyncResourceSources()
    {
        if (_resource is null)
            return;

        if (!_resource.Children.Contains(_colorScheme))
            _resource.Children.Add(_colorScheme);

        var hasCompact = _resource.Children.Contains(_compactDensity);
        if (_isCompactDensity && !hasCompact)
            _resource.Children.Add(_compactDensity);
        else if (!_isCompactDensity && hasCompact)
            _resource.Children.Remove(_compactDensity);
    }
}
