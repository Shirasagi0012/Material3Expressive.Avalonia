using System;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class ScaffoldSamples : StackPanel
{
    private readonly object? _topBar;
    private readonly object? _bottomBar;
    private CancellationTokenSource? _messages;

    public ScaffoldSamples()
    {
        InitializeComponent();
        AddHandler(Button.ClickEvent, BarSelection.OnClick);
        _topBar = DemoScaffold.TopBar;
        _bottomBar = DemoScaffold.BottomBar;
        DetachedFromVisualTree += (_, _) =>
        {
            using var messages = _messages;
            _messages = null;
            messages?.Cancel();
        };
    }

    private void OnScaffoldPositionClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: FabPosition position })
            DemoScaffold.FloatingActionButtonPosition = position;
    }

    private void OnScaffoldBarsClick(object? sender, RoutedEventArgs e)
    {
        var show = DemoScaffold.TopBar is null;
        DemoScaffold.TopBar = show ? _topBar : null;
        DemoScaffold.BottomBar = show ? _bottomBar : null;
    }

    private async void OnScaffoldSnackbarClick(object? sender, RoutedEventArgs e)
    {
        var token = (_messages ??= new()).Token;
        try
        {
            await DemoScaffoldSnackbar.State.ShowSnackbarAsync(
                sender is FloatingActionButton ? "New item created" : "Scaffold positions this message above the FAB",
                withDismissAction: true, cancellationToken: token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
    }

    private async void OnInsetsWideRailClick(object? sender, RoutedEventArgs e) => await DemoInsetsWideRail.State.ToggleAsync();

    private void OnWindowInsetsClick(object? sender, RoutedEventArgs e) =>
        DemoInsetsPadding.Insets = DemoInsetsPadding.Insets.Top == 24 ? new Avalonia.Thickness(32, 48, 40, 36) : new Avalonia.Thickness(12, 24, 20, 16);

    private void OnScaffoldDirectionClick(object? sender, RoutedEventArgs e) =>
        DemoScaffold.FlowDirection = DemoScaffold.FlowDirection == Avalonia.Media.FlowDirection.LeftToRight
            ? Avalonia.Media.FlowDirection.RightToLeft : Avalonia.Media.FlowDirection.LeftToRight;
}
