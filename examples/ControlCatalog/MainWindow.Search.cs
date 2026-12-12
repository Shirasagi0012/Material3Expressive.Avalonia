using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ControlCatalog.Controls;
using ControlCatalog.Models;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Tokens;

namespace ControlCatalog;

public partial class MainWindow
{
    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.K && (e.KeyModifiers.HasFlag(KeyModifiers.Control) || e.KeyModifiers.HasFlag(KeyModifiers.Meta)))
        {
            e.Handled = true;
            OpenSearchDialog();
        }
    }

    private void OnOpenSearch(object? sender, RoutedEventArgs e) => OpenSearchDialog();

    private void OpenSearchDialog()
    {
        SearchDialog.IsOpen = true;
        RebuildSearchResults(SearchBox.Text ?? string.Empty);
        Dispatcher.UIThread.Post(() =>
        {
            SearchBox.Focus();
            SearchBox.SelectAll();
        }, DispatcherPriority.Input);
    }

    private void OnCloseSearch(object? sender, RoutedEventArgs e) => SearchDialog.IsOpen = false;

    private void OnDismissSearchDialog(object? sender, DismissRequestedEventArgs e) => SearchDialog.IsOpen = false;

    private void OnSearchTextChanged(object? sender, TextChangedEventArgs e) =>
        RebuildSearchResults(SearchBox.Text ?? string.Empty);

    private void OnSearchBoxKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && SearchResultsPanel.Children.FirstOrDefault() is ClickableSurface { Tag: CatalogNavEntry entry })
        {
            e.Handled = true;
            OpenSearchResult(entry);
        }
    }

    private void OpenSearchResult(CatalogNavEntry entry)
    {
        SearchDialog.IsOpen = false;
        NavigateToEntry(entry.EntryId, entry.AnchorId);
    }

    private void RebuildSearchResults(string query)
    {
        SearchResultsPanel.Children.Clear();
        var matches = _registry.Search(query).Take(16).ToList();

        if (matches.Count == 0)
        {
            var empty = new TextBlock
            {
                Text = "No matching entries.",
                Margin = new Thickness(12, 16),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            empty.BindTokenBrush(TextBlock.ForegroundProperty, MaterialTokens.Sys.Color.OnSurfaceVariant);
            SearchResultsPanel.Children.Add(empty);
            return;
        }

        foreach (var (chapter, entry) in matches)
        {
            var page = _registry.GetPage(entry.PageId);
            var grid = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                ColumnSpacing = 12
            };

            var info = new StackPanel { Spacing = 2 };
            var titleLine = new TextBlock
            {
                Text = $"{entry.Label}  ·  {entry.Summary}",
                FontSize = 14,
                FontWeight = FontWeight.Medium
            };
            var subLine = new TextBlock
            {
                Text = $"{chapter.Title}{(entry.IsSharedEntry ? " · Shared" : "")}{(entry.OpensSandboxWindow ? " · Sandbox" : "")}",
                FontSize = 12
            };
            subLine.BindTokenBrush(TextBlock.ForegroundProperty, MaterialTokens.Sys.Color.OnSurfaceVariant);
            info.Children.Add(titleLine);
            info.Children.Add(subLine);
            grid.Children.Add(info);

            var status = new Border
            {
                CornerRadius = new CornerRadius(999),
                Padding = new Thickness(10, 4),
                VerticalAlignment = VerticalAlignment.Center
            };
            status.BindTokenBrush(
                Border.BackgroundProperty,
                page.IsImplemented ? MaterialTokens.Sys.Color.PrimaryContainer : MaterialTokens.Sys.Color.SurfaceContainerHighest);

            var statusText = new TextBlock
            {
                Text = page.IsImplemented ? "Sample" : "Planned",
                FontSize = 11,
                FontWeight = FontWeight.Medium
            };
            statusText.BindTokenBrush(
                TextBlock.ForegroundProperty,
                page.IsImplemented ? MaterialTokens.Sys.Color.OnPrimaryContainer : MaterialTokens.Sys.Color.OnSurfaceVariant);
            status.Child = statusText;
            Grid.SetColumn(status, 1);
            grid.Children.Add(status);

            var itemButton = new ClickableSurface
            {
                CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 10),
                Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Tag = entry,
                Content = grid
            };
            itemButton.Click += (_, _) => OpenSearchResult(entry);
            SearchResultsPanel.Children.Add(itemButton);
        }
    }
}
