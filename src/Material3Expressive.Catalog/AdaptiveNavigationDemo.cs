using System;
using System.Linq;
using Avalonia.Controls;
using ComposeAnimation;
using Avalonia.Interactivity;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class AdaptiveNavigationDemo : Window
{
    public AdaptiveNavigationDemo()
    {
        AnimationScope.Initialize(this);
        InitializeComponent();
        TypeOverride.Items.Add("Automatic");
        foreach (var kind in Enum.GetValues<NavigationSuiteType>()) TypeOverride.Items.Add(kind);
        TypeOverride.SelectedIndex = 0;
        TypeOverride.SelectionChanged += (_, _) => UpdateSizeClass();
        SizeChanged += (_, _) => UpdateSizeClass();
        Opened += (_, _) => UpdateSizeClass();
    }

    private void ChangeVariant(object? sender, RoutedEventArgs e) =>
        LayoutHost.Variant = sender is CheckBox { IsChecked: true } ? NavigationSuiteVariant.Classic : NavigationSuiteVariant.Expressive;

    private void NewMessage(object? sender, RoutedEventArgs e) => Destination.Text = "New message";

    private async void ToggleNavigation(object? sender, RoutedEventArgs e) => await LayoutHost.State.ToggleAsync();

    private void SelectDestination(object? sender, RoutedEventArgs e)
    {
        if (sender is not NavigationSuiteItem selected) return;
        Destination.Text = selected.Label?.ToString();
        foreach (var item in LayoutHost.NavigationItems.OfType<NavigationSuiteItem>()) item.IsSelected = item == selected;
    }

    private void SetNavigationColors(object? sender, RoutedEventArgs e)
    {
        var background = Color.Parse("#DAEEEB");
        LayoutHost.NavigationColors = sender is CheckBox { IsChecked: true } ? new NavigationSuiteColors(
            ShortNavigationBarContainerColor: background, NavigationBarContainerColor: background,
            WideNavigationRailContainerColor: background, NavigationRailContainerColor: background,
            NavigationDrawerContainerColor: background) : null;
    }

    private void ChangePosture(object? sender, RoutedEventArgs e) => UpdateSizeClass();

    private void UpdateSizeClass()
    {
        var info = WindowAdaptiveInfo.Calculate(this, Tabletop.IsChecked == true ? new WindowPosture(isTabletop: true) : null);
        var size = info.WindowSizeClass;
        var directive = PaneScaffoldDirective.Calculate(info);
        LayoutHost.WindowPosture = info.WindowPosture;
        LayoutHost.NavigationSuiteType = TypeOverride.SelectedItem as NavigationSuiteType?;
        SizeClassLabel.Text = $"{size.WidthSizeClass} width · {size.HeightSizeClass} height · {directive.MaxHorizontalPartitions} × {directive.MaxVerticalPartitions} partitions";
    }
}
