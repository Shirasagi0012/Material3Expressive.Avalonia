/* Menu.kt: MenuArrangement and selected-leading-icon AnimatedVisibility.
 * Copyright 2025-2026 The Android Open Source Project; Apache-2.0. */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using MaterialSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

// Compose Box(defaultMinSize) does not propagate its minimum to its content. Avalonia's
// ContentPresenter uses its own DesiredSize (including MinWidth) when arranging even
// non-stretched content, so small icons need their measured child size here.
internal sealed class DropdownMenuSlotPresenter : ContentPresenter
{
    public static readonly StyledProperty<double> PreferredMinWidthProperty =
        AvaloniaProperty.Register<DropdownMenuSlotPresenter, double>(nameof(PreferredMinWidth));
    public double PreferredMinWidth { get => GetValue(PreferredMinWidthProperty); set => SetValue(PreferredMinWidthProperty, value); }
    static DropdownMenuSlotPresenter() => AffectsMeasure<DropdownMenuSlotPresenter>(PreferredMinWidthProperty);

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        return new(Math.Min(availableSize.Width, Math.Max(PreferredMinWidth, size.Width)), size.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (Child is { } child)
        {
            var size = child.DesiredSize.Constrain(finalSize);
            var x = HorizontalContentAlignment == HorizontalAlignment.Center ? (finalSize.Width - size.Width) / 2 : 0;
            child.Arrange(new Rect(new Point(x, 0), size));
        }
        return finalSize;
    }
}

internal sealed class DropdownMenuItemLayout : Panel
{
    // Native exposed baseline items use the same weighted text column as DropdownMenuItem.
    public static readonly StyledProperty<double> BaselineSpacingProperty =
        AvaloniaProperty.Register<DropdownMenuItemLayout, double>(nameof(BaselineSpacing));
    public double BaselineSpacing { get => GetValue(BaselineSpacingProperty); set => SetValue(BaselineSpacingProperty, value); }
    static DropdownMenuItemLayout()
    {
        AffectsArrange<DropdownMenuItemLayout>(FlowDirectionProperty);
        AffectsMeasure<DropdownMenuItemLayout>(BaselineSpacingProperty);
    }
    private DropdownMenuItem? _owner;
    internal void SetOwner(DropdownMenuItem? owner) { _owner = owner; Refresh(); }
    internal void Refresh()
    {
        if (Children.Count != 3) return;
        if (Children[0] is DropdownMenuLeadingIcon icon) icon.Update(_owner);
        Children[2].IsVisible = _owner?.HasTrailing == true;
        InvalidateMeasure();
    }
    private (double Leading, double Trailing) SlotSpacing(Control leading, Control trailing) =>
        _owner is { } owner
            ? (owner.HasLeading || owner.IsExpressive && owner.HasSelectedLeading ? owner.LeadingSpacing : 0,
               owner.HasTrailing ? owner.TrailingSpacing : 0)
            : (leading.IsVisible ? BaselineSpacing : 0, trailing.IsVisible ? BaselineSpacing : 0);

    private Control[] ArrangedChildren => Children.Where((_, i) => i == 1
        || i == 0 && (_owner!.HasLeading || _owner.HasSelectedLeading)
        || i == 2 && _owner!.HasTrailing).ToArray();
    protected override Size MeasureOverride(Size availableSize)
    {
        var owner = _owner;
        if (Children.Count != 3 || owner is null && TemplatedParent is not ComboBoxItem) return default;
        if (owner is { IsExpressive: true, HorizontalArrangement: { } arrangement })
        {
            var density = LayoutHelper.GetLayoutScale(this);
            var spacing = MathUtils.DipToPx(arrangement.Spacing, density) / density;
            var occupied = 0d;
            var lastSpace = 0d;
            var height = 0d;
            var children = ArrangedChildren;
            foreach (var child in children)
            {
                var childAvailable = availableSize.Width - occupied;
                child.Measure(new Size(Math.Max(0, childAvailable), availableSize.Height));
                lastSpace = Math.Min(spacing, Math.Max(0, childAvailable - child.DesiredSize.Width));
                occupied += child.DesiredSize.Width + lastSpace;
                height = Math.Max(height, child.DesiredSize.Height);
            }
            occupied -= lastSpace;
            if (children[0] is DropdownMenuLeadingIcon animatedIcon && this.FindAncestorOfType<DropdownMenuPresenter>() is not null)
                occupied += animatedIcon.IntrinsicWidth - animatedIcon.DesiredSize.Width;
            return new Size(Math.Max(0, occupied), height);
        }
        var leading = Children[0]; var text = Children[1]; var trailing = Children[2];
        var (leadingSpace, trailingSpace) = SlotSpacing(leading, trailing);
        leading.Measure(availableSize);
        if (owner?.IsExpressive == true)
        {
            // RowColumnMeasurePolicy measures each unweighted child before reserving
            // the following spacing, clamped to the width still available. Reserving
            // both spaces up front incorrectly narrows the label when the tail is zero.
            leadingSpace = Math.Min(leadingSpace, Math.Max(0, availableSize.Width - leading.DesiredSize.Width));
            var remaining = Math.Max(0, availableSize.Width - leading.DesiredSize.Width - leadingSpace);
            text.Measure(new(remaining, availableSize.Height));
            trailingSpace = Math.Min(trailingSpace, Math.Max(0, remaining - text.DesiredSize.Width));
            trailing.Measure(new(Math.Max(0, remaining - text.DesiredSize.Width - trailingSpace), availableSize.Height));
        }
        else
        {
            // The label padding belongs to the weighted child. Both unweighted icons measure first.
            var remaining = Math.Max(0, availableSize.Width - leading.DesiredSize.Width);
            trailing.Measure(new(remaining, availableSize.Height));
            text.Measure(new(Math.Max(0, remaining - trailing.DesiredSize.Width - leadingSpace - trailingSpace), availableSize.Height));
        }
        // Menu's Column.width(IntrinsicSize.Max) queries AnimatedVisibility's full
        // content width, while Row placement uses its animated width. Avalonia has
        // no intrinsic pass, so propagate that width through the popup's measure.
        var intrinsicLeading = leading is DropdownMenuLeadingIcon icon && this.FindAncestorOfType<DropdownMenuPresenter>() is not null
            ? icon.IntrinsicWidth : leading.DesiredSize.Width;
        return new(intrinsicLeading + text.DesiredSize.Width + trailing.DesiredSize.Width + leadingSpace + trailingSpace,
            Math.Max(text.DesiredSize.Height, Math.Max(leading.DesiredSize.Height, trailing.DesiredSize.Height)));
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        var owner = _owner;
        if (Children.Count != 3 || owner is null && TemplatedParent is not ComboBoxItem) return finalSize;
        if (owner is { IsExpressive: true, HorizontalArrangement: { } arrangement })
        {
            var density = LayoutHelper.GetLayoutScale(this);
            var children = ArrangedChildren;
            var sizes = children.Select(child => MathUtils.DipToPx(child.DesiredSize.Width, density)).ToArray();
            var total = MathUtils.DipToPx(finalSize.Width, density);
            var positions = new int[children.Length];
            arrangement.Arrange(density, total, sizes, FlowDirection, positions);
            for (var i = 0; i < children.Length; i++)
            {
                var child = children[i];
                var x = FlowDirection == FlowDirection.RightToLeft ? total - positions[i] - sizes[i] : positions[i];
                child.Arrange(new Rect(x / density, MathUtils.RoundToInt((finalSize.Height - child.DesiredSize.Height) * density / 2) / density,
                    sizes[i] / density, child.DesiredSize.Height));
            }
            return finalSize;
        }
        var leading = Children[0]; var text = Children[1]; var trailing = Children[2];
        var (leadingSpace, trailingSpace) = SlotSpacing(leading, trailing);
        // PaddingNode places the label relative to its weighted box. Placeable.placeRelative
        // treats a zero-width parent as LTR even in RTL, while Avalonia mirrors the entire row.
        var weightedWidth = Math.Max(0, finalSize.Width - leading.DesiredSize.Width - trailing.DesiredSize.Width);
        var zeroWidthRtl = owner?.IsExpressive != true && weightedWidth == 0 && FlowDirection == FlowDirection.RightToLeft;
        var labelX = leading.DesiredSize.Width + (zeroWidthRtl ? -leadingSpace : leadingSpace);
        var labelWidth = owner?.IsExpressive == true ? text.DesiredSize.Width
            : Math.Max(0, weightedWidth - leadingSpace - trailingSpace);
        Place(leading, 0, leading.DesiredSize.Width);
        Place(text, labelX, labelWidth);
        Place(trailing, finalSize.Width - trailing.DesiredSize.Width, trailing.DesiredSize.Width);
        return finalSize;
        void Place(Control child, double x, double width) => child.Arrange(new Rect(x,
            (finalSize.Height - child.DesiredSize.Height) / 2, width, child.DesiredSize.Height));
    }
}

internal sealed class DropdownMenuLeadingIcon : Decorator
{
    public static readonly StyledProperty<IDataTemplate?> NativeSelectedIconTemplateProperty = AvaloniaProperty.Register<DropdownMenuLeadingIcon, IDataTemplate?>(nameof(NativeSelectedIconTemplate));
    public IDataTemplate? NativeSelectedIconTemplate { get => GetValue(NativeSelectedIconTemplateProperty); set => SetValue(NativeSelectedIconTemplateProperty, value); }
    public static readonly StyledProperty<MaterialSpring?> SizeAnimationProperty = AvaloniaProperty.Register<DropdownMenuLeadingIcon, MaterialSpring?>(nameof(SizeAnimation));
    public static readonly StyledProperty<MaterialSpring?> AlphaAnimationProperty = AvaloniaProperty.Register<DropdownMenuLeadingIcon, MaterialSpring?>(nameof(AlphaAnimation));
    public MaterialSpring? SizeAnimation { get => GetValue(SizeAnimationProperty); set => SetValue(SizeAnimationProperty, value); }
    public MaterialSpring? AlphaAnimation { get => GetValue(AlphaAnimationProperty); set => SetValue(AlphaAnimationProperty, value); }
    private DropdownMenuItem? _owner;
    private Control? _nativeOwner;
    private AnimationChildScope? _animationScope;
    private Transition<bool>? _transition;
    private IDisposable? _opacityBinding;
    private Transition<bool>.TransitionAnimationState<float>? _width;
    private bool _visible, _animated, _updatePending;
    private double _fullWidth;
    internal double IntrinsicWidth => _animated
        ? _transition is { } transition && (transition.CurrentState || transition.TargetState || transition.IsRunning)
            ? _fullWidth / LayoutHelper.GetLayoutScale(this) : 0
        : DesiredSize.Width;
    private ContentPresenter? Presenter => Child as ContentPresenter;

    internal void Update(DropdownMenuItem? owner)
    {
        _owner = owner;
        Refresh();
    }
    private void Refresh()
    {
        if (Presenter is not { } presenter) return;
        if (_owner is null && _nativeOwner is null)
        { Stop(); presenter.Content = null; presenter.ContentTemplate = null; presenter.UpdateChild(); return; }
        var expressive = _owner?.IsExpressive ?? true;
        object? leading, selectedLeading;
        IDataTemplate? leadingTemplate, selectedTemplate;
        bool selected;
        if (_owner is { } standalone)
        {
            (leading, leadingTemplate) = (standalone.LeadingIcon, standalone.LeadingIconTemplate);
            (selectedLeading, selectedTemplate) = (standalone.SelectedLeadingIcon, standalone.SelectedLeadingIconTemplate);
            selected = standalone.Selected;
        }
        else if (_nativeOwner is ComboBoxItem option)
        {
            (leading, leadingTemplate) = (MenuAppearance.GetLeadingIcon(option), MenuAppearance.GetLeadingIconTemplate(option));
            selectedLeading = MenuAppearance.GetSelectedLeadingIcon(option);
            selectedTemplate = MenuAppearance.GetSelectedLeadingIconTemplate(option);
            if (selectedLeading is null && selectedTemplate is null && MenuAppearance.GetShowDefaultSelectionIndicator(option))
                selectedTemplate = NativeSelectedIconTemplate;
            selected = option.IsSelected;
        }
        else
        {
            var item = (MenuItem)_nativeOwner!;
            (leading, leadingTemplate) = (item.Icon, null);
            (selectedLeading, selectedTemplate) = (null, item.ToggleType != MenuItemToggleType.None ? NativeSelectedIconTemplate : null);
            selected = item.IsChecked;
        }
        var hasLeading = leading is not null || leadingTemplate is not null;
        var hasSelected = selectedLeading is not null || selectedTemplate is not null;
        var selectedIcon = expressive && hasSelected && selected;
        _animated = expressive && !hasLeading && hasSelected;
        // Retain the selected icon through its exit, exactly as AnimatedVisibility does.
        var retained = _transition is { } running && (running.CurrentState || running.TargetState || running.IsRunning);
        var showSelected = selectedIcon || _animated && retained;
        presenter.Content = showSelected ? selectedLeading : leading;
        presenter.ContentTemplate = showSelected ? selectedTemplate : leadingTemplate;
        presenter.UpdateChild();
        var visible = hasLeading || expressive && hasSelected && selected;
        IsVisible = hasLeading || expressive && hasSelected;
        if (!_animated)
        { Stop(); _visible = visible; }
        else if (_transition is null && this.IsAttachedToVisualTree() && SizeAnimation is not null && AlphaAnimation is not null)
        {
            var scope = _animationScope = AnimationScope.Get(this).CreateChild("Menu leading icon");
            _visible = visible;
            presenter.Measure(Size.Infinity);
            _fullWidth = MathUtils.DipToPx(presenter.DesiredSize.Width, LayoutHelper.GetLayoutScale(this));
            _transition = new Transition<bool>(visible, "Menu leading icon");
            _transition.PropertyChanged += (_, _) =>
            {
                if (_transition is { CurrentState: false, TargetState: false, IsRunning: false })
                { presenter.Content = null; presenter.ContentTemplate = null; presenter.UpdateChild(); }
                InvalidateIntrinsicMeasure();
            };
            _width = _transition.AnimateValue(new PixelWidthConverter(), WidthTarget,
                // MotionScheme.fastSpatialSpec<IntSize>() leaves visibilityThreshold null.
                // Its vector spring uses .01 pixels, not IntSize.VisibilityThreshold (1).
                _ => new SpringSpec<float>(SizeAnimation.Value.DampingRatio, SizeAnimation.Value.Stiffness));
            var alpha = _transition.AnimateValue(new FloatConverter(), show => show ? 1f : 0f,
                _ => new SpringSpec<float>(AlphaAnimation.Value.DampingRatio, AlphaAnimation.Value.Stiffness, .01f));
            scope.SubscribeValue(_width, _ => InvalidateMeasure());
            _opacityBinding = Bind(OpacityProperty, new Binding(nameof(alpha.Value))
            {
                Source = alpha, Priority = BindingPriority.Animation,
                Converter = new FuncValueConverter<float, double>(value => Math.Clamp(value, 0, 1))
            });
            var transition = _transition;
            _ = scope.Launch(ct => transition.RunAsync(scope, ct));
        }
        else if (_transition is not null && _visible != visible)
        {
            _visible = visible;
            if (!_updatePending && this.IsAttachedToVisualTree() && _animationScope is { } active
                && !active.Lifetime.IsCancellationRequested)
            {
                _updatePending = true;
                // AnimatedVisibility observes selected in composition; its newly started
                // animation first receives a frame in the following broadcast batch.
                _ = active.Launch(async ct =>
                {
                    if (!await active.WaitForNextFrameAsync(ct)) return;
                    _updatePending = false;
                    // A Get scope ends at the drain, not at detach: Stop may already have run.
                    if (_transition is not { } transition) return;
                    transition.UpdateTarget(_visible);
                    InvalidateIntrinsicMeasure();
                });
            }
        }
        InvalidateMeasure();
    }
    private float WidthTarget(bool show) => show ? (float)_fullWidth : 0;
    private void InvalidateIntrinsicMeasure()
    {
        InvalidateMeasure();
        // The animation can still measure zero when its full intrinsic width changes.
        // Avalonia normally remeasures a parent only when DesiredSize changes.
        (this.GetVisualParent() as Layoutable)?.InvalidateMeasure();
    }
    private void Stop()
    {
        var transition = _transition;
        _transition = null; _width = null; _updatePending = false;
        // Adding a regular icon removes AnimatedVisibility from the upstream composition.
        // Its frame loop, queued target and subscriptions must end before static content takes over.
        _animationScope?.Dispose(); _animationScope = null;
        transition?.Dispose();
        _opacityBinding?.Dispose(); _opacityBinding = null;
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _nativeOwner = TemplatedParent is MenuItem or ComboBoxItem ? (Control)TemplatedParent : null;
        if (_nativeOwner is not null) _nativeOwner.PropertyChanged += NativePropertyChanged;
        Refresh();
        AnimationScope.AddScopeChangedHandler(this, ScopeRebuilt);
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_nativeOwner is not null) _nativeOwner.PropertyChanged -= NativePropertyChanged;
        AnimationScope.RemoveScopeChangedHandler(this, ScopeRebuilt);
        _nativeOwner = null;
        Stop(); base.OnDetachedFromVisualTree(e);
    }
    private void ScopeRebuilt(object? sender, AnimationScopeChangedEventArgs e)
    {
        if (e.NewScope is not { } scope || !this.IsAttachedToVisualTree() || _transition is not { } transition) return;
        _animationScope?.Dispose();
        var motion = _animationScope = scope.CreateChild("Menu leading icon");
        _updatePending = false;
        if (_width is { } width) motion.SubscribeValue(width, _ => InvalidateMeasure());
        transition.UpdateTarget(_visible);
        _ = motion.Launch(ct => transition.RunAsync(motion, ct));
    }
    private void NativePropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == MenuItem.IsCheckedProperty || change.Property == MenuItem.IconProperty || change.Property == MenuItem.ToggleTypeProperty
            || change.Property == ComboBoxItem.IsSelectedProperty || change.Property == MenuAppearance.LeadingIconProperty
            || change.Property == MenuAppearance.LeadingIconTemplateProperty || change.Property == MenuAppearance.SelectedLeadingIconProperty
            || change.Property == MenuAppearance.SelectedLeadingIconTemplateProperty || change.Property == MenuAppearance.ShowDefaultSelectionIndicatorProperty)
            Refresh();
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // The icon is assigned by Refresh, so no TemplateBinding will release it
        // when Avalonia removes this template and another presenter needs it.
        if (change.Property == TemplatedParentProperty && change.OldValue is MenuItem
            && change.NewValue is null && Presenter is { } presenter)
        {
            presenter.Content = null;
            presenter.ContentTemplate = null;
            presenter.UpdateChild();
        }
        if (change.Property == SizeAnimationProperty || change.Property == AlphaAnimationProperty || change.Property == NativeSelectedIconTemplateProperty) Refresh();
    }
    protected override Size MeasureOverride(Size availableSize)
    {
        Child?.Measure(availableSize);
        var size = Child?.DesiredSize ?? default;
        var density = LayoutHelper.GetLayoutScale(this);
        var fullWidth = MathUtils.DipToPx(size.Width, density);
        if (_fullWidth != fullWidth)
        {
            _fullWidth = fullWidth;
            if (SizeAnimation is { } spec)
                _width?.Update(WidthTarget, _ => new SpringSpec<float>(spec.DampingRatio, spec.Stiffness));
        }
        return new(_animated && _width is not null ? Math.Max(0, _width.Value) / density : _visible ? size.Width : 0, size.Height);
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        var fullWidth = _fullWidth / LayoutHelper.GetLayoutScale(this);
        // EnterExitTransition measures Alignment.End with LayoutDirection.Ltr even
        // in RTL. Counter the inherited mirror so the reveal stays at physical right.
        Child?.Arrange(new Rect(_animated && FlowDirection != FlowDirection.RightToLeft ? finalSize.Width - fullWidth : 0, 0,
            _animated ? fullWidth : finalSize.Width, finalSize.Height));
        return finalSize;
    }
    private sealed class PixelWidthConverter : ITwoWayConverter<float>
    {
        public int Dimension => 1;
        public void To(float value, Span<double> destination) => destination[0] = value;
        public float From(ReadOnlySpan<double> vector) => MathUtils.RoundToInt((float)vector[0]);
    }
}
