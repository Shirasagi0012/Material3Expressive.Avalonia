using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class PaneScaffoldSandboxContent : UserControl
{
    private readonly ThreePaneScaffoldNavigator<string> _navigator = ThreePaneScaffoldNavigator<string>.ListDetail();

    public PaneScaffoldSandboxContent()
    {
        InitializeComponent();
    }

    private void OnResize(object? sender, SizeChangedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is not { } window)
            return;

        var directive = PaneScaffoldDirective.Calculate(WindowAdaptiveInfo.Calculate(window));
        Mail.Directive = directive;
        _navigator.ScaffoldDirective = directive;
        Mail.ScaffoldState = _navigator.ScaffoldState;
    }

    private async void OpenMessage(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Content: string subject })
            return;

        await _navigator.NavigateToAsync(ThreePaneScaffoldRole.Primary, subject).AllowInterruption();
        ShowDestination();
    }

    private async void GoBack(object? sender, RoutedEventArgs e)
    {
        if (_navigator.CanNavigateBack(BackNavigationBehavior.PopUntilContentChange))
            await _navigator.NavigateBackAsync(BackNavigationBehavior.PopUntilContentChange).AllowInterruption();

        ShowDestination();
    }

    private void ShowDestination()
    {
        var subject = _navigator.CurrentDestination?.ContentKey;
        Subject.Text = subject ?? "Select a message";
        MessageBody.Text = subject switch
        {
            "Studio visit" => "The studio is open on Friday afternoon.",
            "Reading list" => "Your reserved book is ready to collect.",
            _ => string.Empty
        };
        BackButton.IsEnabled = _navigator.CanNavigateBack(BackNavigationBehavior.PopUntilContentChange);
    }
}
