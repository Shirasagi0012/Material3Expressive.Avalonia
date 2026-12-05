using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class AppBarSandboxContent : UserControl
{
    public AppBarSandboxContent()
    {
        InitializeComponent();
        ScrollMode.SelectionChanged += ChangeScrollMode;
    }

    private void ChangeScrollMode(object? sender, SelectionChangedEventArgs e)
    {
        if (ScrollMode.SelectedItem is ComboBoxItem { Tag: TopAppBarScrollMode mode })
        {
            TopBehavior.Mode = mode;
            ResetTrail();
        }
    }

    private void ResetTrail()
    {
        Trail.ScrollToHome();
        TopBehavior.State.HeightOffset = 0;
        TopBehavior.State.ContentOffset = 0;
        BottomBehavior.State.HeightOffset = 0;
        BottomBehavior.State.ContentOffset = 0;
    }

    private void GoToFirst(object? sender, RoutedEventArgs e) => ResetTrail();

    private void GoToLast(object? sender, RoutedEventArgs e) => Trail.ScrollToEnd();
}
