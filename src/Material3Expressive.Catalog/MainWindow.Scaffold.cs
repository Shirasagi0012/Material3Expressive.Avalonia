using System;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class MainWindow
{
    private object? _scaffoldTopBar;
    private object? _scaffoldBottomBar;
    private readonly CancellationTokenSource _scaffoldSnackbarRequests = new();

    private void InitializeScaffold()
    {
        _scaffoldTopBar = DemoScaffold.TopBar;
        _scaffoldBottomBar = DemoScaffold.BottomBar;
        Closed += (_, _) =>
        {
            _scaffoldSnackbarRequests.Cancel();
            _scaffoldSnackbarRequests.Dispose();
        };
    }

    private void OnScaffoldPositionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string position } && Enum.TryParse<FabPosition>(position, out var value))
            DemoScaffold.FloatingActionButtonPosition = value;
    }

    private void OnScaffoldBarsClick(object? sender, RoutedEventArgs e)
    {
        var show = DemoScaffold.TopBar is null;
        DemoScaffold.TopBar = show ? _scaffoldTopBar : null;
        DemoScaffold.BottomBar = show ? _scaffoldBottomBar : null;
    }

    private async void OnScaffoldSnackbarClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            await DemoScaffoldSnackbar.State.ShowSnackbarAsync(
                sender is FloatingActionButton ? "New item created" : "Scaffold positions this message above the FAB",
                withDismissAction: true, cancellationToken: _scaffoldSnackbarRequests.Token);
        }
        catch (OperationCanceledException) when (_scaffoldSnackbarRequests.IsCancellationRequested) { }
    }

    private async void OnInsetsWideRailClick(object? sender, RoutedEventArgs e) => await DemoInsetsWideRail.State.ToggleAsync();

    private void OnWindowInsetsClick(object? sender, RoutedEventArgs e) =>
        DemoInsetsPadding.Insets = DemoInsetsPadding.Insets.Top == 24 ? new Avalonia.Thickness(32, 48, 40, 36) : new Avalonia.Thickness(12, 24, 20, 16);

    private void OnScaffoldDirectionClick(object? sender, RoutedEventArgs e) =>
        DemoScaffold.FlowDirection = DemoScaffold.FlowDirection == Avalonia.Media.FlowDirection.LeftToRight
            ? Avalonia.Media.FlowDirection.RightToLeft : Avalonia.Media.FlowDirection.LeftToRight;
}
