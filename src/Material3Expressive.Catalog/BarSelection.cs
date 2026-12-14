using System.Linq;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

// Only change the bar that contains the clicked destination.
internal static class BarSelection
{
    internal static void OnClick(object? sender, RoutedEventArgs e)
    {
        if (e.Source is NavigationBarItem item && item.FindAncestorOfType<NavigationBar>() is { } bar)
            foreach (var other in bar.Items.OfType<NavigationBarItem>())
                other.IsSelected = ReferenceEquals(item, other);
        else if (e.Source is ShortNavigationBarItem shortItem && shortItem.FindAncestorOfType<ShortNavigationBar>() is { } shortBar)
            foreach (var other in shortBar.Items.OfType<ShortNavigationBarItem>())
                other.IsSelected = ReferenceEquals(shortItem, other);
    }
}
