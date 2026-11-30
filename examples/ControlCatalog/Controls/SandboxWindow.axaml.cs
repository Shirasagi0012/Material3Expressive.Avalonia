using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ComposeAnimation;
using ControlCatalog.Services;
using Material3Expressive.Components;

namespace ControlCatalog.Controls;

public partial class SandboxWindow : Window
{
    private readonly CatalogEnvironment _environment;

    public SandboxWindow() : this(new CatalogEnvironment(), "Sandbox")
    {
    }

    public SandboxWindow(CatalogEnvironment environment, string title)
    {
        AnimationScope.Initialize(this);
        InitializeComponent();

        _environment = environment;
        Title = title;

        SyncEnvironment();
        _environment.Changed += OnEnvironmentChanged;
        SizeChanged += (_, _) => UpdateDiagnostics();
        Opened += (_, _) => UpdateDiagnostics();
        Closed += (_, _) => _environment.Changed -= OnEnvironmentChanged;
    }

    protected void SetSandboxContent(Control content)
    {
        SandboxHost.Content = content;
    }

    private void OnEnvironmentChanged(object? sender, EventArgs e) => SyncEnvironment();

    private void SyncEnvironment()
    {
        FlowDirection = _environment.FlowDirection;
        ThemeButton.Symbol = _environment.IsDark
            ? MaterialSymbols.MaterialSymbolCodepoint.LightMode
            : MaterialSymbols.MaterialSymbolCodepoint.DarkMode;
    }

    private void UpdateDiagnostics()
    {
        var info = WindowAdaptiveInfo.Calculate(this);
        var size = info.WindowSizeClass;
        SizeClassReadout.Text = $"{size.WidthSizeClass} width · {size.HeightSizeClass} height";
        DimensionsReadout.Text = $"{Bounds.Width:F0} × {Bounds.Height:F0} DIP";
    }

    private void OnResizeCompact(object? sender, RoutedEventArgs e)
    {
        Width = 412;
        Height = 780;
    }

    private void OnResizeMedium(object? sender, RoutedEventArgs e)
    {
        Width = 720;
        Height = 760;
    }

    private void OnResizeExpanded(object? sender, RoutedEventArgs e)
    {
        Width = 1240;
        Height = 760;
    }

    private void OnToggleRtl(object? sender, RoutedEventArgs e) =>
        _environment.IsRightToLeft = !_environment.IsRightToLeft;

    private void OnToggleTheme(object? sender, RoutedEventArgs e) =>
        _environment.ToggleDarkMode();
}
