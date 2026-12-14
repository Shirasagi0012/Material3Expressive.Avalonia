using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Motion;

namespace Material3Expressive.Components;

internal sealed class TabStripIndicator : Decorator
{
    public static readonly StyledProperty<SpringSpec> IndicatorAnimationProperty =
        AvaloniaProperty.Register<TabStripIndicator, SpringSpec>(nameof(IndicatorAnimation));

    public SpringSpec IndicatorAnimation
    {
        get => GetValue(IndicatorAnimationProperty);
        set => SetValue(IndicatorAnimationProperty, value);
    }

    private readonly MatrixTransform _transform = new();
    private TabStrip? _owner;
    private AnimationChildScope? _scope;
    private Animatable<Rect>? _bounds;
    private TemplatedControl? _itemIndicator;
    private IDisposable? _itemOpacity;
    private int _index = -1;
    private Rect _target;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (TemplatedParent is not TabStrip owner) return;

        _owner = owner;
        owner.SelectionChanged += OnSelectionChanged;
        LayoutUpdated += OnLayoutUpdated;
        if (Child is { } indicator)
        {
            indicator.RenderTransformOrigin = RelativePoint.TopLeft;
            indicator.RenderTransform = _transform;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        LayoutUpdated -= OnLayoutUpdated;
        if (_owner is { } owner) owner.SelectionChanged -= OnSelectionChanged;
        _owner = null;
        ClearIndicator();
        base.OnDetachedFromVisualTree(e);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        Child?.Measure(new Size(availableSize.Width, double.PositiveInfinity));
        return default;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(0, 0, finalSize.Width, Child.DesiredSize.Height));
        return finalSize;
    }

    private void OnSelectionChanged(object? sender, SelectionChangedEventArgs e)
    {
        if (e.Source == _owner) InvalidateArrange();
    }

    private void OnLayoutUpdated(object? sender, EventArgs e)
    {
        if (_owner is not { } owner || Child is not TemplatedControl { Template: { } template } indicator)
        {
            ClearIndicator();
            return;
        }

        var index = owner.SelectedIndex;
        if (index < 0 || owner.ContainerFromIndex(index) is not TabStripItem { IsSelected: true } item ||
            !TryGetBounds(item, out var target) ||
            indicator.Bounds.Width <= 0 || indicator.Bounds.Height <= 0 ||
            (item.Theme is { } theme && (!item.TryFindResource(typeof(TabStripItem), out var implicitTheme) ||
                                         !ReferenceEquals(theme, implicitTheme))))
        {
            ClearIndicator();
            return;
        }

        var itemIndicator = _itemIndicator;
        if (itemIndicator?.TemplatedParent != item || !itemIndicator.IsAttachedToVisualTree() ||
            !ReferenceEquals(itemIndicator.Template, template))
        {
            itemIndicator = item.GetTemplateDescendants().OfType<TemplatedControl>().FirstOrDefault(part =>
                part.Name == "PART_ItemIndicator" && ReferenceEquals(part.Template, template));
        }
        if (itemIndicator is null)
        {
            ClearIndicator();
            return;
        }

        if (itemIndicator != _itemIndicator)
        {
            _itemOpacity?.Dispose();
            _itemIndicator = itemIndicator;
            // Keep the item's measure contribution while the strip supplies its visual.
            _itemOpacity = itemIndicator.SetValue(OpacityProperty, 0d, BindingPriority.Animation);
        }

        if (_bounds is null)
        {
            _scope = AnimationScope.CreateAttachment(this, "Tab strip indicator");
            _bounds = new Animatable<Rect>(new RectConverter(), target);
            _scope.SubscribeValue(_bounds, UpdateTransform);
        }
        else if (_target != target)
        {
            var animation = IndicatorAnimation;
            if (index != _index && animation.Stiffness > 0 && CanSlide(owner, index, target))
            {
                var spec = new SpringSpec<Rect>(animation.DampingRatio, animation.Stiffness, new Rect(0.1, 0.1, 0, 0));
                var bounds = _bounds;
                var scope = _scope!;
                _ = scope.Launch(async ct => await bounds.AnimateToAsync(scope, target, spec, cancellationToken: ct),
                    "Move tab strip indicator");
            }
            else
            {
                _ = _bounds.SnapToAsync(target, _scope!.Lifetime);
            }
        }

        _index = index;
        _target = target;
        UpdateTransform(_bounds.Value);
        indicator.Opacity = 1;
    }

    private bool CanSlide(TabStrip owner, int index, Rect target)
    {
        // Use the laid-out geometry. A column of tabs can slide vertically. Between
        // rows with side-by-side tabs, jump even when both targets start at the same X.
        if (SharesRow(_target, target)) return true;
        // A horizontal WrapPanel can have one tab per row and look like a column.
        if (owner.ItemsPanelRoot is WrapPanel { Orientation: Orientation.Horizontal }) return false;
        return _target.Left < target.Right && target.Left < _target.Right &&
            !HasRowNeighbor(_index, _target) && !HasRowNeighbor(index, target);

        bool HasRowNeighbor(int position, Rect bounds) =>
            IsRowNeighbor(position - 1, bounds) || IsRowNeighbor(position + 1, bounds);

        bool IsRowNeighbor(int position, Rect bounds) =>
            position >= 0 && TryGetBounds(owner.ContainerFromIndex(position), out var neighbor) && SharesRow(bounds, neighbor);

        static bool SharesRow(Rect first, Rect second) =>
            first.Top < second.Bottom && second.Top < first.Bottom;
    }

    private bool TryGetBounds(Control? item, out Rect bounds)
    {
        if (item is { IsArrangeValid: true, IsEffectivelyVisible: true } &&
            item.TransformToVisual(this) is { } transform)
        {
            bounds = new Rect(item.Bounds.Size).TransformToAABB(transform);
            return bounds.Width > 0 && bounds.Height > 0;
        }

        bounds = default;
        return false;
    }

    private void UpdateTransform(Rect bounds)
    {
        if (Child is not { Bounds.Width: > 0 } indicator) return;

        var width = Math.Max(0, bounds.Width) / indicator.Bounds.Width;
        _transform.Matrix = new Matrix(width, 0, 0, 1, bounds.Left, bounds.Bottom - indicator.Bounds.Height);
    }

    private void ClearIndicator()
    {
        _itemOpacity?.Dispose();
        _itemOpacity = null;
        _itemIndicator = null;
        _scope?.Dispose();
        _scope = null;
        _bounds = null;
        if (Child is { } indicator) indicator.Opacity = 0;
    }
}
