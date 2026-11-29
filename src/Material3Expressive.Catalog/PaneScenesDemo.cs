using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using ComposeAnimation;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Catalog;

public sealed class PaneScenesDemo : Window
{
    private readonly List<PaneSceneEntry> _stack = [];
    private readonly PaneSceneHost _host = new() { PaneExpansionDragHandle = new PaneExpansionDragHandle() };
    private readonly Button _back = new() { Content = "Back" };
    private readonly CheckBox _supporting = new() { Content = "Supporting layout" };

    public PaneScenesDemo()
    {
        Title = "Adaptive navigation scenes";
        Width = 960;
        Height = 540;
        AnimationScope.Initialize(this);
        var preview = ActionButton("Preview back", () => _host.TryUpdateBackProgress(.75f));
        var cancel = new Button { Content = "Cancel preview" };
        cancel.Click += (_, _) => _host.TryCancelBackProgress();
        var toolbar = new WrapPanel { Children = { _back, preview, cancel, _supporting } };
        DockPanel.SetDock(toolbar, Dock.Top);
        Content = new DockPanel { Margin = new Thickness(16), Children = { toolbar, _host } };
        _stack.Add(new("inbox", () => new StackPanel { Spacing = 8, Children =
        {
            new TextBlock { Text = "Inbox", FontSize = 24 },
            ActionButton("Train itinerary", () => OpenMessage("Train itinerary")),
            ActionButton("Lunch invitation", () => OpenMessage("Lunch invitation"))
        } })
        {
            ListDetailPane = new(Role.Secondary), SupportingPane = new(Role.Primary),
            DetailPlaceholder = () => new TextBlock { Text = "Select a message" }, PreferredWidth = 260
        });
        _host.PopEntryRequested += (_, _) =>
        {
            _stack.RemoveAt(_stack.Count - 1);
            ShowScene();
        };
        _back.Click += (_, _) => _host.TryCompleteBack();
        _supporting.IsCheckedChanged += (_, _) => ShowScene();
        SizeChanged += (_, _) => ShowScene();
        Opened += (_, _) => ShowScene();
    }

    private static Button ActionButton(string label, Action action)
    {
        var button = new Button { Content = label };
        button.Click += (_, _) => action();
        return button;
    }

    private void OpenMessage(string subject)
    {
        _stack.Add(new(subject, () => new StackPanel { Spacing = 8, Children =
        {
            new TextBlock { Text = subject, FontSize = 24 },
            ActionButton("View sender", () =>
            {
                _stack.Add(new("sender", () => new TextBlock { Text = "Travel desk", FontSize = 24 })
                    { ListDetailPane = new(Role.Tertiary), SupportingPane = new(Role.Tertiary), PreferredWidthProportion = .25 });
                ShowScene();
            })
        } }) { ListDetailPane = new(Role.Primary), SupportingPane = new(Role.Secondary) });
        ShowScene();
    }

    private void ShowScene()
    {
        var layout = _supporting.IsChecked == true ? PaneSceneLayout.Supporting : PaneSceneLayout.ListDetail;
        var strategy = new PaneSceneStrategy(layout)
        {
            Directive = PaneScaffoldDirective.Calculate(WindowAdaptiveInfo.Calculate(this)),
            ShouldHandleSinglePaneLayout = true,
            BackBehavior = BackNavigationBehavior.PopUntilContentChange
        };
        _host.Scene = strategy.CalculateScene(_stack);
        _back.IsEnabled = _host.Scene?.PreviousScaffoldValue is not null;
    }
}
