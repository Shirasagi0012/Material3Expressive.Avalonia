using System;
using System.Linq;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class MainWindow
{
    internal void EnableRailTracing()
    {
        var traces = new WideNavigationRail[] { DemoWideNavigationRail, DemoNavigationRail, DemoHiddenModalRail }
            .Select(rail => new RailLayoutTrace(this, rail)).ToArray();
        Closed += (_, _) =>
        {
            foreach (var trace in traces) trace.Dispose();
        };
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

    private void OnToggleWideRail(object? sender, RoutedEventArgs e) => Toggle(DemoWideNavigationRail);
    private void OnToggleModalRail(object? sender, RoutedEventArgs e) => Toggle(DemoNavigationRail);
    private void OnToggleHiddenRail(object? sender, RoutedEventArgs e) => Toggle(DemoHiddenModalRail);

    private static async void Toggle(WideNavigationRail rail)
    {
        try { await rail.State.ToggleAsync(); }
        catch (OperationCanceledException) { } // A later toggle or window disposal supersedes this operation.
    }

    private void OnWideDestinationClick(object? sender, RoutedEventArgs e) =>
        SelectDestination(DemoWideNavigationRail, sender);

    private void OnModalDestinationClick(object? sender, RoutedEventArgs e) =>
        SelectDestination(DemoNavigationRail, sender);

    private void OnHiddenDestinationClick(object? sender, RoutedEventArgs e) =>
        SelectDestination(DemoHiddenModalRail, sender);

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
}
