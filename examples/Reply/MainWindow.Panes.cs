using System.ComponentModel;
using Avalonia;
using Avalonia.Layout;
using ComposeAnimation;
using Material3Expressive.Components;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Reply;

public partial class MainWindow
{
    private readonly PaneExpansionState _equalSplit = new();

    public WindowPosture Posture
    {
        get;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (field == value) return;
            field = value;
            UpdatePanes();
        }
    } = WindowPosture.Flat;

    private void InitializePanes()
    {
        _equalSplit.SetFirstPaneProportion(.5f);
        var edges = new PaneMarginRuler { UsePlatformInsets = true, UseSoftwareKeyboardInset = true };
        ThreePaneScaffold.SetPaneMarginRulers(ListPane, edges);
        ThreePaneScaffold.SetPaneMarginRulers(DetailPane, edges);
        SizeChanged += (_, _) => UpdatePanes();
        UpdatePanes();
    }

    private void OnMailboxChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(ReplyViewModel.DetailOpen)) UpdatePanes();
        if (change.PropertyName == nameof(ReplyViewModel.OpenedEmail)) ThreadScroll.Offset = default;
    }

    private void UpdatePanes()
    {
        var info = WindowAdaptiveInfo.Calculate(this, Posture);
        var width = info.WindowSizeClass.WidthSizeClass;
        BottomNavigation.IsVisible = width == WindowWidthSizeClass.Compact;
        MobileCompose.IsVisible = BottomNavigation.IsVisible && !Mailbox.DetailOpen;
        Rail.IsVisible = width is WindowWidthSizeClass.Medium or WindowWidthSizeClass.Expanded;
        DesktopDrawer.IsVisible = width >= WindowWidthSizeClass.Large;

        // ReplyApp.kt permits a second pane on medium widths in book or separating postures.
        var hinge = Posture.Hinges.FirstOrDefault(h => h.IsSeparating || h.IsOccluding || h.IsVertical && !h.IsFlat);
        var stack = !hinge.IsVertical && (Posture.IsTabletop || hinge.IsSeparating || hinge.IsOccluding);
        var paired = width >= WindowWidthSizeClass.Expanded ||
                     width == WindowWidthSizeClass.Medium && (hinge.IsVertical || stack);
        var rows = paired && stack;
        var directive = new PaneScaffoldDirective
        {
            ExcludedBounds = hinge.IsVertical ? [hinge.Bounds] : [],
            MaxHorizontalPartitions = paired && !rows ? 2 : 1,
            HorizontalPartitionSpacerSize = paired && !rows ? 16 : 0,
            MaxVerticalPartitions = rows ? 2 : 1,
            VerticalPartitionSpacerSize = rows ? Math.Max(16, hinge.Bounds.Height) : 0,
            ShouldAutoFocusCurrentDestination = false
        };
        var strategies = rows
            ? ThreePaneAdaptStrategies.ListDetail with { Primary = new PaneAdaptStrategy.Reflow(Role.Secondary) }
            : ThreePaneAdaptStrategies.ListDetail;
        var destination = !paired && Mailbox.DetailOpen ? Role.Primary : Role.Secondary;
        var target = ThreePaneScaffoldValue.Calculate(directive, strategies, destination);
        var avoid = rows && (hinge.IsSeparating || hinge.IsOccluding);
        ThreePaneScaffold.SetPaneMargins(ListPane, avoid ? new Thickness(0, 0, 0, Math.Max(0, ClientSize.Height - hinge.Bounds.Y)) : default);
        ThreePaneScaffold.SetPaneMargins(DetailPane, avoid ? new Thickness(0, Math.Max(0, hinge.Bounds.Bottom), 0, 0) : default);
        DetailAppBar.TitleHorizontalAlignment = paired ? HorizontalAlignment.Left : HorizontalAlignment.Center;
        BackButton.IsVisible = !paired;
        // Split the remaining pixels once. A fixed split would take precedence over the hinge.
        MailPanes.PaneExpansionState = directive.ExcludedBounds.Count == 0 ? _equalSplit : null;
        MailPanes.Directive = directive;
        if (MailPanes.ScaffoldState is not { } state)
            MailPanes.ScaffoldState = new MutableThreePaneScaffoldState(target);
        else if (state.TargetState != target)
        {
            if (!IsLoaded || AnimationScope.GetDurationScale(this) == 0)
                _ = state.SnapToAsync(target);
            else
                _ = state.AnimateToAsync(target);
        }
    }
}
