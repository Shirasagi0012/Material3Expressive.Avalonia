using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using ComposeAnimation;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Catalog;

public partial class SearchBarDemo : Window
{
    private static readonly string[] Components = ["Button", "Card", "DatePicker", "DockedSearchBar", "ListItem", "NavigationRail", "Slider", "TextField", "TimeScroll"];
    public SearchBarDemo()
    {
        AnimationScope.Initialize(this);
        InitializeComponent();
        var source = new MaterialInteractionSource();
        Query.InteractionSource = source;
        source.Interaction += interaction => InputInteraction.Text = $"输入交互：{interaction.GetType().Name}";
        UpdateResults();
        UpdateDestinations();
    }
    private void QueryChanged(object? sender, TextChangedEventArgs e)
    {
        if (Results is not null) UpdateResults();
    }
    private void UpdateResults()
    {
        Results.Children.Clear();
        foreach (var name in Components.Where(name => name.Contains(Query.Text ?? "", StringComparison.OrdinalIgnoreCase)))
        {
            Results.Children.Add(SearchDemoContent.Suggestion(name, Select));
        }
        if (Results.Children.Count == 0) Results.Children.Add(new TextBlock { Text = "没有匹配的组件", Margin = new(16) });
    }
    private void Select(string name)
    {
        Query.EditingState.SetTextAndPlaceCursorAtEnd(name);
        Status.Text = $"已选择：{name}";
        Search.IsExpanded = false;
    }
    private void SearchSubmitted(object? sender, RoutedEventArgs e) => Select(Query.Text ?? "");
    private void OpenSearch(object? sender, RoutedEventArgs e) => Search.IsExpanded = true;
    private void CollapseSearch(object? sender, RoutedEventArgs e) => Search.IsExpanded = false;
    private void PreviewInlineBack(object? sender, RoutedEventArgs e)
    {
        InlineSearch.TryUpdateBackProgress(0, true, 50);
        InlineSearch.TryUpdateBackProgress(.6f, true, 140);
    }
    private async void CancelInlineBack(object? sender, RoutedEventArgs e) => await InlineSearch.CancelBackProgressAsync();
    private void CompleteInlineBack(object? sender, RoutedEventArgs e) => InlineSearch.CompleteBackProgress();
    private void OpenInlineSearch(object? sender, RoutedEventArgs e) => InlineToggle.IsChecked = true;
    private void CloseInlineSearch(object? sender, RoutedEventArgs e) => InlineToggle.IsChecked = false;
    private void DestinationQueryChanged(object? sender, TextChangedEventArgs e)
    {
        if (Destinations is not null) UpdateDestinations();
    }
    private void UpdateDestinations()
    {
        Destinations.Children.Clear();
        foreach (var city in new[] { "Kyoto", "Lisbon" }.Where(city =>
                     city.Contains(DestinationQuery.Text ?? "", StringComparison.OrdinalIgnoreCase)))
            Destinations.Children.Add(SearchDemoContent.Suggestion(city, SelectDestination, "Recent destination"));
    }
    private void SelectDestination(string city)
    {
        DestinationQuery.EditingState.SetTextAndPlaceCursorAtEnd(city);
        InlineToggle.IsChecked = false;
    }
    private void DestinationSubmitted(object? sender, RoutedEventArgs e) => SelectDestination(DestinationQuery.Text ?? "");
    private void ToggleExpanded(object? sender, RoutedEventArgs e) => Search.IsExpanded = !Search.IsExpanded;
    private void ToggleTheme(object? sender, RoutedEventArgs e) => RequestedThemeVariant = ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
    private void ToggleDirection(object? sender, RoutedEventArgs e) => FlowDirection = FlowDirection == FlowDirection.LeftToRight ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}
