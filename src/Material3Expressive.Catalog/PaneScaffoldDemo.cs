using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Catalog;

public partial class PaneScaffoldDemo : Window
{
    private readonly ThreePaneScaffoldNavigator<string> _mail = ThreePaneScaffoldNavigator<string>.ListDetail();
    private readonly ThreePaneScaffoldNavigator<string> _trip = ThreePaneScaffoldNavigator<string>.Supporting();

    private readonly DragToResizeState _senderSize = new(DockedEdge.Bottom, 64, 320);
    private readonly LevitatedPaneScrim _senderScrim = new();
    private readonly PaneExpansionAnchor _reading = PaneExpansionAnchor.FromStart(220);
    private readonly PaneExpansionAnchor _balanced = new PaneExpansionAnchor.Proportion(.5f);

    public PaneScaffoldDemo()
    {
        InitializeComponent();
        var windowEdges = new PaneMarginRuler { UsePlatformInsets = true, UseSoftwareKeyboardInset = true };
        var preview = new PaneMarginRuler();
        foreach (var pane in new[] { Mail.ListPane, Mail.DetailPane, Mail.ExtraPane, Trip.MainPane, Trip.SupportingPane })
            ThreePaneScaffold.SetPaneMarginRulers(pane!, windowEdges, preview);
        SafeEdges.IsCheckedChanged += (_, _) =>
        {
            if (SafeEdges.IsChecked == true) preview.SetInsets(this, new Thickness(48, 0, 32, 32));
            else preview.ClearInsets(this);
        };
        _senderScrim.DismissAction = async () =>
        {
            await _mail.NavigateBackAsync(BackNavigationBehavior.PopLatest);
            UpdatePanes();
        };
        FloatingSender.IsCheckedChanged += (_, _) =>
        {
            _mail.AdaptStrategies = FloatingSender.IsChecked == true
                ? ThreePaneAdaptStrategies.ListDetail with { Tertiary = new PaneAdaptStrategy.Levitate(new RelativePoint(.5, 1, RelativeUnit.Relative), _senderScrim, _senderSize) }
                : ThreePaneAdaptStrategies.ListDetail;
            UpdatePanes();
        };
        Mail.ScaffoldState = _mail.ScaffoldState;
        Trip.ScaffoldState = _trip.ScaffoldState;
        Mail.PaneExpansionState = new PaneExpansionState([_reading, _balanced], trackPanePair: true);
        Trip.PaneExpansionState = new PaneExpansionState([_reading, _balanced], trackPanePair: true);
        ((PaneExpansionDragHandle)Mail.PaneExpansionDragHandle!).Semantics = new("Reading pane divider",
            ActionLabel: "Balance reading panes", OnClick: () =>
            {
                _ = Mail.PaneExpansionState.AnimateToAsync(_balanced);
                return true;
            });
        Opened += (_, _) => UpdatePanes();
        SizeChanged += (_, _) => UpdatePanes();
        SupportingMode.IsCheckedChanged += (_, _) => UpdatePanes();
        Tabletop.IsCheckedChanged += (_, _) => UpdatePanes();
        Dense.IsCheckedChanged += (_, _) => UpdatePanes();
    }

    private async void OpenDetail(object? sender, RoutedEventArgs e)
    {
        Subject.Text = (sender as Button)?.Content?.ToString();
        await _mail.NavigateToAsync(Role.Primary, Subject.Text);
        UpdatePanes();
    }

    private async void ShowExtra(object? sender, RoutedEventArgs e) { await _mail.NavigateToAsync(Role.Tertiary, "Sender"); UpdatePanes(); }
    private async void ShowSupporting(object? sender, RoutedEventArgs e) { await _trip.NavigateToAsync(Role.Secondary, "Connections"); UpdatePanes(); }

    private PaneExpansionState ActiveExpansion => (SupportingMode.IsChecked == true ? Trip.PaneExpansionState : Mail.PaneExpansionState)!;
    private async void MoveDivider(object? sender, RoutedEventArgs e)
    {
        var state = ActiveExpansion;
        await state.AnimateToAsync(state.CurrentAnchor == _reading ? _balanced : _reading);
    }
    private void NarrowFirst(object? sender, RoutedEventArgs e) => ActiveExpansion.SetFirstPaneProportion(.32f);
    private void ResetSize(object? sender, RoutedEventArgs e) => ActiveExpansion.Clear();

    private async void Back(object? sender, RoutedEventArgs e)
    {
        var navigator = SupportingMode.IsChecked == true ? _trip : _mail;
        await navigator.NavigateBackAsync(BackNavigationBehavior.PopUntilContentChange);
        if (_mail.CurrentDestination is { Pane: Role.Primary, ContentKey: { } subject }) Subject.Text = subject;
        UpdatePanes();
    }

    private void UpdatePanes()
    {
        var info = WindowAdaptiveInfo.Calculate(this, new WindowPosture(Tabletop.IsChecked == true));
        var directive = Dense.IsChecked == true ? PaneScaffoldDirective.CalculateWithTwoPanesOnMediumWidth(info) : PaneScaffoldDirective.Calculate(info);
        Mail.Directive = Trip.Directive = directive;
        _mail.ScaffoldDirective = _trip.ScaffoldDirective = directive;
        BackButton.IsEnabled = (SupportingMode.IsChecked == true ? _trip : _mail).CanNavigateBack(BackNavigationBehavior.PopUntilContentChange);
        Trip.IsVisible = SupportingMode.IsChecked == true;
        Mail.IsVisible = !Trip.IsVisible;
    }
}
