using Avalonia.Animation.Easings;
using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;
using ComposeAnimation;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class NavigationDrawerDemo : Window
{
    public NavigationDrawerDemo() { AnimationScope.Initialize(this); InitializeComponent(); }
    private void ToggleTheme(object? sender, RoutedEventArgs e) => RequestedThemeVariant = ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
    private void ToggleDirection(object? sender, RoutedEventArgs e) => FlowDirection = FlowDirection == FlowDirection.LeftToRight ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
    private void ToggleParentInsets(object? sender, RoutedEventArgs e) =>
        InsetsHost.Insets = InsetsHost.Insets.Top == 6 ? new Thickness(32) : new Thickness(8, 6, 12, 10);
    private void ReplaceStates(object? sender, RoutedEventArgs e)
    {
        Modal.State = new DrawerState(DrawerValue.Open);
        Dismissible.State = new DrawerState(DrawerValue.Open);
    }
    private async void ToggleDrawer(object? sender, RoutedEventArgs e)
    {
        var state = (sender as Control)?.Tag as string == "modal" ? Modal.State : Dismissible.State;
        try
        {
            var target = state.TargetValue == DrawerValue.Closed ? DrawerValue.Open : DrawerValue.Closed;
            if (CustomMotion.IsChecked == true)
                await state.AnimateToAsync(target, new TweenSpec<float>(TimeSpan.FromMilliseconds(480), easing: new LinearEasing()));
            else if (target == DrawerValue.Open) await state.OpenAsync();
            else await state.CloseAsync();
        }
        catch (OperationCanceledException) { }
    }
    private void BackProgressChanged(object? sender, Avalonia.Controls.Primitives.RangeBaseValueChangedEventArgs e) =>
        ModalSheet?.TryUpdateBackProgress((float)e.NewValue, RightBackEdge?.IsChecked != true);

    private async void CancelBack(object? sender, RoutedEventArgs e)
    {
        await ModalSheet.CancelBackProgressAsync();
        BackProgress.Value = 0;
    }

    private async void FinishBack(object? sender, RoutedEventArgs e)
    {
        await ModalSheet.CompleteBackProgressAsync();
        BackProgress.Value = 0;
    }

    private void Navigate(object? sender, RoutedEventArgs e)
    {
        if (sender is NavigationDrawerItem item && item.FindAncestorOfType<NavigationDrawer>() is { } drawer)
            foreach (var destination in drawer.GetVisualDescendants().OfType<NavigationDrawerItem>()) destination.IsSelected = ReferenceEquals(destination, item);
    }
}
