using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class MainWindow
{
    private static readonly bool TraceWideRailLayout = false;

    private void InitializeRailDiagnostics()
    {
        if (!TraceWideRailLayout) return;
        var trace = new RailLayoutTrace(this, DemoWideNavigationRail, DemoNavigationRail, DemoHiddenModalRail);
        Closed += (_, _) => trace.Dispose();
    }

    private void OnBarDestinationClick(object? sender, RoutedEventArgs e)
    {
        if (sender is NavigationBarItem destination && destination.FindAncestorOfType<NavigationBar>() is { } bar)
            foreach (var item in bar.Items.OfType<NavigationBarItem>())
                item.IsSelected = ReferenceEquals(item, destination);
    }

    private void OnShortBarDestinationClick(object? sender, RoutedEventArgs e)
    {
        if (sender is ShortNavigationBarItem destination && destination.FindAncestorOfType<ShortNavigationBar>() is { } bar)
            foreach (var item in bar.Items.OfType<ShortNavigationBarItem>())
                item.IsSelected = ReferenceEquals(item, destination);
    }

    private void OnCustomRailArrangement(object? sender, RoutedEventArgs e)
    {
        var arrangement = DemoWideNavigationRail.Arrangement is FooterRailArrangement
            ? NavigationRailArrangement.Top : new FooterRailArrangement();
        DemoWideNavigationRail.Arrangement = arrangement;
        DemoHiddenModalRail.Arrangement = arrangement;
    }

    private sealed record FooterRailArrangement : NavigationRailArrangement
    {
        public override void Arrange(double density, int totalSize, ReadOnlySpan<int> sizes, Span<int> positions)
        {
            var top = 0;
            for (var index = 0; index < sizes.Length; index++)
            {
                positions[index] = index == sizes.Length - 1 ? Math.Max(top, totalSize - sizes[index]) : top;
                top += sizes[index];
            }
        }
    }

    private async void OnToggleWideRail(object? sender, RoutedEventArgs e)
    {
        try { await DemoWideNavigationRail.State.ToggleAsync(); }
        catch (OperationCanceledException) { } // A later toggle or window disposal supersedes this operation.
    }

    private void OnWideDestinationClick(object? sender, RoutedEventArgs e) =>
        SelectDestination(DemoWideNavigationRail, sender);

    private void OnModalDestinationClick(object? sender, RoutedEventArgs e) =>
        SelectDestination(DemoNavigationRail.Items.Contains(sender) ? DemoNavigationRail : DemoHiddenModalRail, sender);

    private static void SelectDestination(WideNavigationRail rail, object? destination)
    {
        foreach (var item in rail.Items.OfType<WideNavigationRailItem>())
            item.IsSelected = ReferenceEquals(item, destination);
    }

    private void OnModalRailInsets(object? sender, RoutedEventArgs e)
    {
        var consumed = Material3Expressive.Foundation.Rendering.MaterialWindowInsets.GetConsumeInsets(DemoHiddenModalRail);
        Material3Expressive.Foundation.Rendering.MaterialWindowInsets.SetConsumeInsets(DemoHiddenModalRail,
            consumed.Left == 0 ? new Avalonia.Thickness(30) : default);
    }

    private async void OnToggleModalRail(object? sender, RoutedEventArgs e)
    {
        var rail = (sender as Control)?.Tag as string == "hidden" ? DemoHiddenModalRail : DemoNavigationRail;
        try { await rail.State.ToggleAsync(); }
        catch (OperationCanceledException) { }
    }
}
