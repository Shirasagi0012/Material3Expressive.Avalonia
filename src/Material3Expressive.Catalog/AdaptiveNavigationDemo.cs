using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class AdaptiveNavigationDemo : Window
{
    public AdaptiveNavigationDemo()
    {
        InitializeComponent();
        TypeOverride.Items.Add("Automatic");
        foreach (var kind in Enum.GetValues<NavigationSuiteType>()) TypeOverride.Items.Add(kind);
        TypeOverride.SelectedIndex = 0;
        TypeOverride.SelectionChanged += (_, _) => UpdateSizeClass();
        SizeChanged += (_, _) => UpdateSizeClass();
        Opened += (_, _) => UpdateSizeClass();
    }

    private void NewMessage(object? sender, RoutedEventArgs e) => Destination.Text = "New message";

    private async void ToggleNavigation(object? sender, RoutedEventArgs e) => await LayoutHost.State.ToggleAsync();

    private void SelectDestination(object? sender, RoutedEventArgs e)
    {
        if (sender is not NavigationSuiteItem selected) return;
        Destination.Text = selected.Label?.ToString();
        foreach (var item in Destinations.Items.OfType<NavigationSuiteItem>()) item.IsSelected = item == selected;
    }

    private void SetNavigationColors(object? sender, RoutedEventArgs e)
    {
        var background = Color.Parse("#DAEEEB");
        Destinations.Colors = sender is CheckBox { IsChecked: true } ? new NavigationSuiteColors(
            ShortNavigationBarContainerColor: background, NavigationBarContainerColor: background,
            WideNavigationRailContainerColor: background, NavigationRailContainerColor: background,
            NavigationDrawerContainerColor: background) : null;
    }

    private void UpdateSizeClass()
    {
        var size = WindowSizeClass.Calculate(this);
        LayoutHost.NavigationSuiteType = TypeOverride.SelectedItem is NavigationSuiteType explicitType
            ? explicitType : NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(size);
        SizeClassLabel.Text = $"{size.WidthSizeClass} width · {size.HeightSizeClass} height";
    }
}
