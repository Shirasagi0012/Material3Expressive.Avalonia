using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Catalog;

public partial class TabRowDemo : Window
{
    public TabRowDemo()
    {
        InitializeComponent();
        Placement.ItemsSource = Enum.GetValues<Dock>();
        Placement.SelectedItem = Dock.Top;
        AlbumTabs.ScrollState!.InteractionSource.Interaction += interaction =>
            AlbumDragStatus.Text = interaction switch
            {
                MaterialInteractionEvent.DragStart => "Dragging albums",
                MaterialInteractionEvent.DragStop => "Drag released",
                MaterialInteractionEvent.DragCancel => "Drag cancelled",
                _ => AlbumDragStatus.Text
            };
    }
    private void OnScrollToStart(object? sender, RoutedEventArgs e) => AlbumTabs.ScrollState!.ScrollTo(0);
    private async void OnNextViewport(object? sender, RoutedEventArgs e)
    {
        var state = AlbumTabs.ScrollState!;
        try { await state.AnimateScrollByAsync(state.ViewportSize, AnimationScope.Get(AlbumTabs)); }
        catch (OperationCanceledException) { }
    }

    private async void OnStopScroll(object? sender, RoutedEventArgs e) =>
        await AlbumTabs.ScrollState!.StopScrollAsync(ComposeAnimation.Runtime.MutatePriority.PreventUserInput);

    private async void OnScrollToEnd(object? sender, RoutedEventArgs e)
    {
        var state = AlbumTabs.ScrollState!;
        await state.AnimateScrollToAsync(state.MaxValue, AnimationScope.Get(AlbumTabs));
    }

    private void OnTabClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Tab tab || tab.FindAncestorOfType<TabRow>() is not { } row) return;
        row.SelectedIndex = row.Items.IndexOf(tab);
        foreach (var item in row.Items.OfType<Tab>()) item.IsSelected = ReferenceEquals(item, tab);
    }
    private void OnChangeLabel(object? sender, RoutedEventArgs e)
    {
        var label = ChangingLabel.Text == "Inbox" ? "Unread messages" : "Inbox";
        ChangingLabel.Text = label;
        ChangingNativeTab.Header = label;
    }
}
