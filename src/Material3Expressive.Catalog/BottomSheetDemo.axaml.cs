using System;
using System.Threading.Tasks;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ComposeAnimation;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class BottomSheetDemo : Window
{
    public string[] Destinations { get; } = Enumerable.Range(1, 18).Select(index => $"Destination {index}").ToArray();
    public BottomSheetDemo() { AnimationScope.Initialize(this); InitializeComponent(); DataContext = this; }
    private async void OnShow(object? sender, RoutedEventArgs e) => await Run(Sheet.State.ShowAsync());
    private async void OnExpand(object? sender, RoutedEventArgs e) => await Run(Sheet.State.ExpandAsync());
    private async void OnPartial(object? sender, RoutedEventArgs e) => await Run(Sheet.State.PartialExpandAsync());
    private async void OnHide(object? sender, RoutedEventArgs e) => await Run(Sheet.State.HideAsync());
    private void OnPreviewBack(object? sender, RoutedEventArgs e) =>
        Status.Text = Sheet.TryUpdateBackProgress(.65f) ? "Back gesture at 65%" : "Show the sheet to preview back";
    private async void OnCancelBack(object? sender, RoutedEventArgs e) => await Run(Sheet.CancelBackProgressAsync());
    private async void OnCompleteBack(object? sender, RoutedEventArgs e) => await Run(Sheet.CompleteBackProgressAsync());
    private void OnDismissed(object? sender, RoutedEventArgs e) => Status.Text = "Dismiss requested";
    private void OnAnchorPolicyChanged(object? sender, RoutedEventArgs e)
    {
        if (Sheet is null) return;
        var value = Sheet.State.CurrentValue;
        Sheet.State = sender is CheckBox { IsChecked: true } ? SheetState.CreateLegacy(initialValue: value) : new SheetState(value);
    }
    private void OnShortContent(object? sender, RoutedEventArgs e)
    { if (SheetContent is not null) SheetContent.Height = sender is CheckBox { IsChecked: true } ? 180 : 400; }
    private async Task Run(Task action)
    {
        try { await action; Status.Text = $"Settled: {Sheet.State.CurrentValue}"; }
        catch (OperationCanceledException) { /* A replacement action, drag or unload cancels this operation. */ }
    }
}
