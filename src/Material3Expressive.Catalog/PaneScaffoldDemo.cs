using System.Collections.Generic;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ComposeAnimation;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Catalog;

public partial class PaneScaffoldDemo : Window
{
    private readonly List<Role> _mailHistory = [Role.Secondary];
    private readonly List<Role> _tripHistory = [Role.Primary];

    public PaneScaffoldDemo()
    {
        AnimationScope.Initialize(this);
        InitializeComponent();
        Opened += (_, _) => UpdatePanes();
        SizeChanged += (_, _) => UpdatePanes();
        SupportingMode.IsCheckedChanged += (_, _) => UpdatePanes();
        Tabletop.IsCheckedChanged += (_, _) => UpdatePanes();
        Dense.IsCheckedChanged += (_, _) => UpdatePanes();
    }

    private void OpenDetail(object? sender, RoutedEventArgs e)
    {
        Subject.Text = (sender as Button)?.Content?.ToString();
        _mailHistory.Add(Role.Primary);
        UpdatePanes();
    }

    private void ShowExtra(object? sender, RoutedEventArgs e) { _mailHistory.Add(Role.Tertiary); UpdatePanes(); }
    private void ShowSupporting(object? sender, RoutedEventArgs e) { _tripHistory.Add(Role.Secondary); UpdatePanes(); }

    private void Back(object? sender, RoutedEventArgs e)
    {
        var history = SupportingMode.IsChecked == true ? _tripHistory : _mailHistory;
        if (history.Count > 1) history.RemoveAt(history.Count - 1);
        UpdatePanes();
    }

    private void UpdatePanes()
    {
        var info = WindowAdaptiveInfo.Calculate(this, new WindowPosture(Tabletop.IsChecked == true));
        var directive = Dense.IsChecked == true ? PaneScaffoldDirective.CalculateWithTwoPanesOnMediumWidth(info) : PaneScaffoldDirective.Calculate(info);
        Mail.Directive = Trip.Directive = directive;
        Mail.Value = ThreePaneScaffoldValue.Calculate(directive, ThreePaneAdaptStrategies.ListDetail, _mailHistory);
        Trip.Value = ThreePaneScaffoldValue.Calculate(directive, ThreePaneAdaptStrategies.Supporting, _tripHistory);
        Trip.IsVisible = SupportingMode.IsChecked == true;
        Mail.IsVisible = !Trip.IsVisible;
    }
}
