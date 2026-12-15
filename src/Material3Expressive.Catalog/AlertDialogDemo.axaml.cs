using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Catalog;

public partial class AlertDialogDemo : Window
{
    public AlertDialogDemo() { InitializeComponent(); }
    private void OnOpenAlert(object? sender, RoutedEventArgs e) => Alert.IsOpen = true;
    private void OnOpenCompact(object? sender, RoutedEventArgs e) => Compact.IsOpen = true;
    private void OnCloseCompact(object? sender, RoutedEventArgs e) => Compact.IsOpen = false;
    private OverlayBackGesture? _preview;

    private void OnOpenBasic(object? sender, RoutedEventArgs e)
    {
        ResetPreview();
        Basic.IsOpen = true;
    }

    private void OnCloseBasic(object? sender, RoutedEventArgs e)
    {
        ResetPreview();
        Basic.IsOpen = false;
    }

    private void OnBackProgressChanged(object? sender, RangeBaseValueChangedEventArgs e)
    {
        if (e.NewValue == 0) { _preview?.Cancel(); _preview = null; return; }
        if (_preview is null && !OverlayBackGesture.TryBegin(this, out _preview)) return;
        if (!_preview.Update((float)e.NewValue)) ResetPreview();
    }

    private void OnResetPreview(object? sender, RoutedEventArgs e) => ResetPreview();

    private void ResetPreview()
    {
        _preview?.Dispose();
        _preview = null;
        BackProgress.Value = 0;
    }

    private void OnCommitPreview(object? sender, RoutedEventArgs e)
    {
        if (_preview is null && !OverlayBackGesture.TryBegin(this, out _preview)) return;
        _preview.Commit();
        ResetPreview();
    }
    private void OnConfirm(object? sender, RoutedEventArgs e) { Result.Text = "Record deleted"; Alert.IsOpen = false; }
    private void OnCancel(object? sender, RoutedEventArgs e) { Result.Text = "Record kept"; Alert.IsOpen = false; }
    private void OnDismissRequested(object? sender, DismissRequestedEventArgs e)
    {
        Result.Text = $"Dismissed by {e.Reason}";
        ((Dialog)sender!).IsOpen = false;
        if (sender == Basic) ResetPreview();
    }
}
