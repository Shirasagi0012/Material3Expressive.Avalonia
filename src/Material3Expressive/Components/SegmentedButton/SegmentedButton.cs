using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>Single-choice selectable or multi-choice toggleable segment, with external selection.</summary>
public sealed class SegmentedButton : Button
{
    public static readonly StyledProperty<MaterialShape?> ShapeProperty = AvaloniaProperty.Register<SegmentedButton, MaterialShape?>(nameof(Shape));
    /// <summary>An explicit outline, overriding the row's default corners. Null restores CornerRadius.</summary>
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.Register<SegmentedButton, MaterialInteractionSource?>(nameof(InteractionSource));
    /// <summary>The shared input/feedback stream. Null uses a component-local source.</summary>
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }
    public static readonly StyledProperty<bool> IsSelectedProperty = AvaloniaProperty.Register<SegmentedButton, bool>(nameof(IsSelected));
    public static readonly StyledProperty<bool> ShowSelectionIconProperty = AvaloniaProperty.Register<SegmentedButton, bool>(nameof(ShowSelectionIcon), true);
    public static readonly StyledProperty<object?> ActiveIconProperty = AvaloniaProperty.Register<SegmentedButton, object?>(nameof(ActiveIcon));
    public static readonly StyledProperty<object?> InactiveIconProperty = AvaloniaProperty.Register<SegmentedButton, object?>(nameof(InactiveIcon));
    public static readonly StyledProperty<IDataTemplate?> ActiveIconTemplateProperty = AvaloniaProperty.Register<SegmentedButton, IDataTemplate?>(nameof(ActiveIconTemplate));
    public static readonly StyledProperty<IDataTemplate?> InactiveIconTemplateProperty = AvaloniaProperty.Register<SegmentedButton, IDataTemplate?>(nameof(InactiveIconTemplate));
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }
    public bool ShowSelectionIcon { get => GetValue(ShowSelectionIconProperty); set => SetValue(ShowSelectionIconProperty, value); }
    /// <summary>Null uses the default vector checkmark.</summary>
    public object? ActiveIcon { get => GetValue(ActiveIconProperty); set => SetValue(ActiveIconProperty, value); }
    public object? InactiveIcon { get => GetValue(InactiveIconProperty); set => SetValue(InactiveIconProperty, value); }
    public IDataTemplate? ActiveIconTemplate { get => GetValue(ActiveIconTemplateProperty); set => SetValue(ActiveIconTemplateProperty, value); }
    public IDataTemplate? InactiveIconTemplate { get => GetValue(InactiveIconTemplateProperty); set => SetValue(InactiveIconTemplateProperty, value); }
    internal static readonly StyledProperty<CornerRadius> RowCornerRadiusProperty = AvaloniaProperty.Register<SegmentedButton, CornerRadius>(nameof(RowCornerRadius));
    internal CornerRadius RowCornerRadius { get => GetValue(RowCornerRadiusProperty); set => SetValue(RowCornerRadiusProperty, value); }
    private SegmentedButtonContentLayout? _layout;
    private SegmentedButtonIcon? _icon;
    private MaterialSurface? _surface;
    private Key? _activationKey;
    private bool _suppressKeyboardClick;
    private readonly MaterialInteractionSource _localSource = new();
    private MaterialInteractionSource? _source;
    private int _interactionCount;
    internal SegmentedButtonRow? Row => this.GetVisualAncestors().OfType<SegmentedButtonRow>().FirstOrDefault();
    public SegmentedButton()
    {
        LostFocus += (_, _) => _activationKey = null;
    }
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        _layout?.Stop(); _icon?.Stop();
        if (_surface is not null) _surface.PropertyChanged -= SurfaceChanged;
        base.OnApplyTemplate(e);
        _layout = e.NameScope.Find<SegmentedButtonContentLayout>("PART_Layout");
        _icon = e.NameScope.Find<SegmentedButtonIcon>("PART_Icon");
        _surface = e.NameScope.Find<MaterialSurface>("PART_Container");
        if (_surface is not null) _surface.PropertyChanged += SurfaceChanged;
        UpdateSurfaceCorners();
        Refresh();
    }
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        (ControlAutomationPeer.FromElement(this) as SegmentPeer)?.SetSelectionRow(Row as SingleChoiceSegmentedButtonRow);
        ConnectSource(); Refresh();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        (ControlAutomationPeer.FromElement(this) as SegmentPeer)?.SetSelectionRow(null);
        _activationKey = null;
        MaterialInteraction.GetOrCreate(this).ConnectSource(null);
        if (_source is not null) _source.Interaction -= ReceiveInteraction;
        _source = null; _interactionCount = 0;
        RefreshZIndex();
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == InteractionSourceProperty) ConnectSource();
        if (change.Property == IsSelectedProperty)
        {
            PseudoClasses.Set(":selected", IsSelected);
            (ControlAutomationPeer.FromElement(this) as SegmentPeer)?.SelectionChanged(change.GetOldValue<bool>(), IsSelected);
        }
        if (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled) _activationKey = null;
        if (change.Property == TemplateProperty)
        {
            _layout?.Stop(); _icon?.Stop(); _layout = null; _icon = null;
            if (_surface is not null) _surface.PropertyChanged -= SurfaceChanged;
            _surface = null;
        }
        if (change.Property == CornerRadiusProperty) UpdateSurfaceCorners();
        if (change.Property == IsSelectedProperty || change.Property == IsEffectivelyEnabledProperty
            || change.Property == ActiveIconProperty || change.Property == InactiveIconProperty || change.Property == ShowSelectionIconProperty
            || change.Property == ActiveIconTemplateProperty || change.Property == InactiveIconTemplateProperty || change.Property == FlowDirectionProperty) Refresh();
        if (change.Property == IsSelectedProperty || change.Property == ContentProperty || change.Property == ContentTemplateProperty
            || change.Property == ActiveIconProperty || change.Property == InactiveIconProperty || change.Property == ShowSelectionIconProperty
            || change.Property == ActiveIconTemplateProperty || change.Property == InactiveIconTemplateProperty || change.Property == PaddingProperty)
            Row?.InvalidateItemsLayout();
    }
    private void SurfaceChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == BoundsProperty) UpdateSurfaceCorners();
    }
    private void UpdateSurfaceCorners()
    {
        if (_surface is null) return;
        // CornerBasedShape normalizes each vertical pair against min(width,height).
        // Avalonia's asymmetric Border corners instead normalize against the axes.
        var c = CornerRadius; var extent = (float)Math.Min(_surface.Bounds.Width, _surface.Bounds.Height);
        var left = (float)(c.TopLeft + c.BottomLeft); var right = (float)(c.TopRight + c.BottomRight);
        var leftScale = left > extent ? extent / left : 1f; var rightScale = right > extent ? extent / right : 1f;
        _surface.CornerRadius = new((float)c.TopLeft * leftScale, (float)c.TopRight * rightScale,
            (float)c.BottomRight * rightScale, (float)c.BottomLeft * leftScale);
    }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        // Compose's desktop clickable invokes on release for both activation keys.
        if (e.Key is Key.Space or Key.Enter && IsFocused && IsEffectivelyEnabled)
        {
            _activationKey ??= e.Key; _suppressKeyboardClick = true;
            try { base.OnKeyDown(new KeyEventArgs { Key = Key.Space, KeyModifiers = e.KeyModifiers, Source = this }); }
            finally { _suppressKeyboardClick = false; }
            e.Handled = true; return;
        }
        base.OnKeyDown(e);
    }
    protected override void OnKeyUp(KeyEventArgs e)
    {
        if (e.Key is Key.Space or Key.Enter)
        {
            var invoke = _activationKey == e.Key && IsFocused && IsEffectivelyEnabled;
            _activationKey = null; _suppressKeyboardClick = true;
            try { base.OnKeyUp(new KeyEventArgs { Key = Key.Space, KeyModifiers = e.KeyModifiers, Source = this }); }
            finally { _suppressKeyboardClick = false; }
            e.Handled = true;
            if (invoke) OnClick();
            return;
        }
        base.OnKeyUp(e);
    }
    protected override void OnClick() { if (!_suppressKeyboardClick) base.OnClick(); }
    private void Refresh()
    {
        RefreshZIndex();
    }
    private void RefreshZIndex()
    {
        var z = (IsSelected ? 5 : 0) + _interactionCount;
        // ItemsControl can wrap templated data in a ContentPresenter. The sibling is the drawing layer.
        if (this.GetVisualParent() is Avalonia.Controls.Presenters.ContentPresenter presenter) presenter.ZIndex = z;
        else ZIndex = z;
    }

    private void ConnectSource()
    {
        if (!this.IsAttachedToVisualTree()) return;
        var source = InteractionSource ?? _localSource;
        if (ReferenceEquals(source, _source)) return;
        var replacing = _source is not null;
        var controller = MaterialInteraction.GetOrCreate(this);
        controller.ConnectSource(null);
        if (_source is not null) _source.Interaction -= ReceiveInteraction;
        _source = source;
        // SegmentedButton.kt remembers the counter outside LaunchedEffect(source). Preserve it
        // across source replacement; unlike collectIsPressedAsState there is no local start list.
        source.Interaction += ReceiveInteraction;
        controller.ConnectSource(source);
        if (replacing) controller.ResetSourceIndication();
    }

    private void ReceiveInteraction(MaterialInteractionEvent interaction)
    {
        // Deliberately a signed event count, not aggregate flags or an identity set. The fixed
        // upstream also decrements unmatched ends; hover and drag do not affect stacking order.
        switch (interaction)
        {
            case MaterialInteractionEvent.Press or MaterialInteractionEvent.Focus: _interactionCount++; break;
            case MaterialInteractionEvent.Release or MaterialInteractionEvent.CancelPress or MaterialInteractionEvent.Unfocus:
                _interactionCount--; break;
            default: return;
        }
        RefreshZIndex();
    }
    internal Size IntrinsicSize(double height)
    {
        ApplyTemplate();
        return _layout?.IntrinsicSize(height, Padding) ?? default;
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new SegmentPeer(this);

    private sealed class SegmentPeer(SegmentedButton owner) : ButtonAutomationPeer(owner), ISelectionItemProvider, IToggleProvider
    {
        private SingleChoiceSegmentedButtonRow? _selectionRow = owner.Row as SingleChoiceSegmentedButtonRow;

        internal void SetSelectionRow(SingleChoiceSegmentedButtonRow? row)
        {
            if (ReferenceEquals(_selectionRow, row)) return;
            var previous = _selectionRow;
            _selectionRow = row;
            RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.SelectionContainerProperty,
                Container(previous), Container(row));
        }

        private static ISelectionProvider? Container(SingleChoiceSegmentedButtonRow? row) =>
            row is null ? null : ControlAutomationPeer.CreatePeerForElement(row)?.GetProvider<ISelectionProvider>();

        internal void SelectionChanged(bool previous, bool selected)
        {
            if (_selectionRow is not null)
                RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, previous, selected);
            else
                RaisePropertyChangedEvent(TogglePatternIdentifiers.ToggleStateProperty,
                    previous ? ToggleState.On : ToggleState.Off, selected ? ToggleState.On : ToggleState.Off);
        }

        protected override AutomationControlType GetAutomationControlTypeCore() => _selectionRow is null
            ? AutomationControlType.CheckBox : AutomationControlType.RadioButton;

        protected override object? GetProviderCore(Type type)
        {
            if (type == typeof(ISelectionItemProvider)) return _selectionRow is null ? null : this;
            if (type == typeof(IToggleProvider)) return _selectionRow is null ? this : null;
            return base.GetProviderCore(type);
        }

        private void RequireSelection()
        {
            if (_selectionRow is null) throw new NotSupportedException();
        }

        private void RequireToggle()
        {
            if (_selectionRow is not null) throw new NotSupportedException();
        }

        public bool IsSelected { get { RequireSelection(); return owner.IsSelected; } }
        public ISelectionProvider? SelectionContainer { get { RequireSelection(); return Container(_selectionRow); } }
        public void Select() { RequireSelection(); Invoke(); }
        public void AddToSelection() => Select();
        public void RemoveFromSelection() { RequireSelection(); EnsureEnabled(); }

        public ToggleState ToggleState { get { RequireToggle(); return owner.IsSelected ? ToggleState.On : ToggleState.Off; } }
        public void Toggle() { RequireToggle(); Invoke(); }
    }
}
