using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;

using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>Surface and content environment corresponding to DrawerSheet in NavigationDrawer.kt.</summary>
public abstract partial class DrawerSheet : ContentControl
{
    public static readonly StyledProperty<MaterialShape?> ShapeProperty = MaterialSurface.ShapeProperty.AddOwner<DrawerSheet>();
    /// <summary>Explicit outline; null uses the themed CornerRadius.</summary>
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }

    internal static readonly StyledProperty<double> ContainerWidthProperty = AvaloniaProperty.Register<DrawerSheet, double>(nameof(ContainerWidth));
    internal double ContainerWidth { get => GetValue(ContainerWidthProperty); set => SetValue(ContainerWidthProperty, value); }
    public static readonly StyledProperty<Thickness> WindowInsetsProperty = AvaloniaProperty.Register<DrawerSheet, Thickness>(nameof(WindowInsets));
    public static readonly StyledProperty<double> TonalElevationProperty = MaterialSurface.TonalElevationProperty.AddOwner<DrawerSheet>();
    public Thickness WindowInsets { get => GetValue(WindowInsetsProperty); set => SetValue(WindowInsetsProperty, value); }
    public double TonalElevation { get => GetValue(TonalElevationProperty); set => SetValue(TonalElevationProperty, value); }
    protected DrawerSheet() => MaterialWindowInsets.EnsureScope(this);

    protected override Size MeasureOverride(Size availableSize)
    {
        MaterialWindowInsets.Refresh(this);
        return base.MeasureOverride(availableSize);
    }

    internal DrawerState? AnimationState => (this as DismissibleDrawerSheet)?.State;
    private DrawerState? _observedState;
    private MaterialSurface? _surface;
    private DrawerSheetLayout? _layout;
    private Control? _column;
    private TopLevel? _topLevel;
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_surface is not null) _surface.SizeChanged -= LayerResized;
        if (_column is not null) _column.SizeChanged -= LayerResized;
        _surface = e.NameScope.Find<MaterialSurface>("PART_Surface");
        _layout = e.NameScope.Find<DrawerSheetLayout>("PART_Layout");
        _column = e.NameScope.Find<Control>("PART_Column");
        if (_surface is not null) _surface.SizeChanged += LayerResized;
        if (_column is not null) _column.SizeChanged += LayerResized;
        ObserveState(); UpdateScale();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e); ObserveState();
        _topLevel = TopLevel.GetTopLevel(this);
        if (_topLevel is not null) _topLevel.BackRequested += BackRequested;
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_observedState is not null) _observedState.PropertyChanged -= StateChanged;
        _observedState = null;
        ResetBackProgress();
        if (_topLevel is not null) _topLevel.BackRequested -= BackRequested;
        _topLevel = null;
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WindowInsetsProperty) SetValue(MaterialWindowInsets.AppliedInsetsProperty, WindowInsets);
        if (change.Property == DismissibleDrawerSheet.StateProperty) ObserveState();
        if (change.Property == FlowDirectionProperty || change.Property == ContainerWidthProperty || change.Property == BoundsProperty) UpdateScale();
    }
    private void ObserveState()
    {
        if (_observedState == AnimationState || !this.IsAttachedToVisualTree()) return;
        if (_observedState is not null) _observedState.PropertyChanged -= StateChanged;
        ResetBackProgress();
        _observedState = AnimationState;
        if (_observedState is not null) _observedState.PropertyChanged += StateChanged;
        UpdateScale();
    }
    private void LayerResized(object? sender, SizeChangedEventArgs e) => UpdateScale();

    private void StateChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == DrawerState.CurrentValueProperty && AnimationState?.IsClosed == true) ResetBackProgress();
        UpdateScale();
    }
    private void UpdateScale()
    {
        if (_surface is null || _layout is null || _column is null) return;
        var offset = AnimationState?.CurrentOffset ?? 0;
        var overshoot = offset > 0 && ContainerWidth > 0 ? 1f + (float)offset / (float)ContainerWidth : 1f;
        // The overshoot layer is outside the predictive container. Avalonia mirrors logical Start/End.
        _layout.RenderTransformOrigin = new RelativePoint(1, .5, RelativeUnit.Relative);
        _layout.RenderTransform = new ScaleTransform(overshoot, 1);
        var density = (float)LayoutHelper.GetLayoutScale(this);
        (float X, float Y) Scale(Size size)
        {
            var width = (float)size.Width * density;
            var height = (float)size.Height * density;
            return (width == 0 ? 1 : 1 + (_edgeMatches ? _backX : -_backX) / width,
                height == 0 ? 1 : 1 - _backY / height);
        }
        var container = Scale(_surface.Bounds.Size);
        _surface.RenderTransformOrigin = new RelativePoint(0, .5, RelativeUnit.Relative);
        _surface.RenderTransform = new ScaleTransform(container.X, container.Y);
        var column = Scale(_column.Bounds.Size);
        _column.RenderTransformOrigin = new RelativePoint(1, 0, RelativeUnit.Relative);
        _column.RenderTransform = new ScaleTransform((column.X == 0 ? 1 : column.Y / column.X) / overshoot, 1);
    }
    private void BackRequested(object? sender, RoutedEventArgs e)
    {
        if (!e.Handled && AnimationState is { TargetValue: DrawerValue.Open } state && !OverlayBack.HasPriorityOver(this))
        { _ = FinishBackProgressAsync(state); e.Handled = true; }
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new SheetPeer(this);
    private sealed class SheetPeer(DrawerSheet owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
        protected override string? GetNameCore() => base.GetNameCore() is { Length: > 0 } name ? name : OverlayStrings.Get("NavigationMenu");
    }
}

public class PermanentDrawerSheet : DrawerSheet { }
public partial class DismissibleDrawerSheet : DrawerSheet
{
    public static readonly StyledProperty<DrawerState?> StateProperty = AvaloniaProperty.Register<DismissibleDrawerSheet, DrawerState?>(nameof(State));
    /// <summary>Optional state: enables open overshoot compensation and platform back handling.</summary>
    public DrawerState? State { get => GetValue(StateProperty); set => SetValue(StateProperty, value); }
}
public class ModalDrawerSheet : DismissibleDrawerSheet { }

internal sealed class DrawerSheetLayout : Decorator
{
    public static readonly StyledProperty<double> MinimumWidthProperty = AvaloniaProperty.Register<DrawerSheetLayout, double>(nameof(MinimumWidth));
    public double MinimumWidth { get => GetValue(MinimumWidthProperty); set => SetValue(MinimumWidthProperty, value); }
    public static readonly StyledProperty<double> MaximumWidthProperty = AvaloniaProperty.Register<DrawerSheetLayout, double>(nameof(MaximumWidth));
    public double MaximumWidth { get => GetValue(MaximumWidthProperty); set => SetValue(MaximumWidthProperty, value); }
    static DrawerSheetLayout() => AffectsMeasure<DrawerSheetLayout>(MaximumWidthProperty, MinimumWidthProperty);
    protected override Size MeasureOverride(Size availableSize)
    {
        // A preceding Modifier.width supplies fixed incoming constraints, which sizeIn respects.
        var owner = TemplatedParent as DrawerSheet;
        var width = owner is not null && (!double.IsNaN(owner.Width) || owner.MinWidth > MaximumWidth)
            ? availableSize.Width : Math.Min(MaximumWidth, availableSize.Width);
        var presenter = owner?.Presenter;
        var previous = presenter?.DesiredSize;
        Child?.Measure(new Size(width, availableSize.Height));
        // A stretched sheet can keep its arranged bounds across a change in constraints.
        // The presenter still needs to place its top-aligned content at the new size.
        if (presenter is not null && presenter.DesiredSize != previous) presenter.InvalidateArrange();
        var desired = Child?.DesiredSize ?? default;
        return new Size(Math.Clamp(desired.Width, Math.Min(MinimumWidth, width), width), double.IsFinite(availableSize.Height) ? availableSize.Height : desired.Height);
    }
}
