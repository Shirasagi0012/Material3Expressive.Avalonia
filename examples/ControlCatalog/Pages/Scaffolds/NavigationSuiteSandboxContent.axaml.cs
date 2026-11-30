using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Controls;
using ControlCatalog.Services;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public sealed class NavigationSuiteSandboxWindow : SandboxWindow
{
    public NavigationSuiteSandboxWindow(CatalogEnvironment environment)
        : base(environment, "NavigationSuite Sandbox")
    {
        var content = new NavigationSuiteSandboxContent(this);
        SetSandboxContent(content);
    }
}

public partial class NavigationSuiteSandboxContent : UserControl
{
    private readonly Window? _hostWindow;

    public NavigationSuiteSandboxContent()
    {
        InitializeComponent();
    }

    public NavigationSuiteSandboxContent(Window hostWindow) : this()
    {
        _hostWindow = hostWindow;

        TypeOverrideCombo.Items.Add("Automatic");
        foreach (var kind in Enum.GetValues<NavigationSuiteType>())
            TypeOverrideCombo.Items.Add(kind);

        TypeOverrideCombo.SelectedIndex = 0;
        TypeOverrideCombo.SelectionChanged += (_, _) => UpdateAdaptiveState();

        _hostWindow.SizeChanged += OnHostResized;
        _hostWindow.Opened += OnHostOpened;
        _hostWindow.Closed += OnHostClosed;
    }

    private void OnHostResized(object? sender, SizeChangedEventArgs e) => UpdateAdaptiveState();

    private void OnHostOpened(object? sender, EventArgs e) => UpdateAdaptiveState();

    private void OnHostClosed(object? sender, EventArgs e)
    {
        if (_hostWindow is null)
            return;

        _hostWindow.SizeChanged -= OnHostResized;
        _hostWindow.Opened -= OnHostOpened;
        _hostWindow.Closed -= OnHostClosed;
    }

    private void OnSelectDestination(object? sender, RoutedEventArgs e)
    {
        if (sender is not NavigationSuiteItem selected)
            return;

        DraftPanel.IsVisible = false;
        DestinationTitle.Text = selected.Label?.ToString() ?? string.Empty;
        foreach (var item in LayoutHost.NavigationItems.OfType<NavigationSuiteItem>())
            item.IsSelected = item == selected;
    }

    private void OnCompose(object? sender, RoutedEventArgs e)
    {
        DraftPanel.IsVisible = true;
        Draft.Focus();
    }

    private void KeepDraft(object? sender, RoutedEventArgs e) => DraftPanel.IsVisible = false;

    private void OnToggleVariant(object? sender, RoutedEventArgs e)
    {
        LayoutHost.Variant = ClassicVariantCheck.IsChecked == true
            ? NavigationSuiteVariant.Classic
            : NavigationSuiteVariant.Expressive;
        UpdateAdaptiveState();
    }

    private void OnTogglePosture(object? sender, RoutedEventArgs e) => UpdateAdaptiveState();

    private async void OnToggleNavigation(object? sender, RoutedEventArgs e) =>
        await LayoutHost.State.ToggleAsync().AllowInterruption();

    private void UpdateAdaptiveState()
    {
        if (_hostWindow is null)
            return;

        var posture = TabletopPostureCheck.IsChecked == true ? new WindowPosture(isTabletop: true) : null;
        var info = WindowAdaptiveInfo.Calculate(_hostWindow, posture);

        LayoutHost.WindowPosture = info.WindowPosture;
        LayoutHost.NavigationSuiteType = TypeOverrideCombo.SelectedItem as NavigationSuiteType?;

        var layout = LayoutHost.NavigationSuiteType ?? (LayoutHost.Variant == NavigationSuiteVariant.Classic
            ? NavigationSuiteScaffoldDefaults.CalculateFromAdaptiveInfo(info)
            : NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(info));
        LayoutReadout.Text = $"Current layout: {layout}";
    }
}
