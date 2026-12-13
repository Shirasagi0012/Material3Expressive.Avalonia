// Portions translated from AndroidX TextFieldImpl.kt / OutlinedTextField.kt.
// Copyright The Android Open Source Project. Apache-2.0.
// Baseline: docs/upstream-baseline.json. Native TextBox owns all editing state.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using MotionSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

// One template-local owner of decoration layout, transition state and rendering.
// The order of measurement and placement follows Inside/CutoutTextFieldLayout.
internal sealed partial class TextFieldLayout : Panel
{
    private TextBox? _owner;
    private ContentPresenter _label = null!, _leading = null!, _trailing = null!, _prefix = null!, _suffix = null!, _supporting = null!, _placeholder = null!;
    private ContentPresenter _expandedLabelStyle = null!, _floatingLabelStyle = null!;
    private TextFieldDecoration? _decoration;
    private Border _editor = null!;
    private TextPresenter _text = null!;
    private Transition<TextFieldPhase>? _transition;
    private Transition<TextFieldPhase>.TransitionAnimationState<float>? _labelProgress, _placeholderAlpha, _affixAlpha;
    private Animatable<Color>? _labelColor;
    private TextFieldContainerMotion? _containerMotion;
    private AnimationChildScope? _attachScope;
    private bool _pending, _pendingIndicatorUpdate;
    private double _cutoutTop, _aboveHeight, _supportingHeight, _containerHeight;
    private double _editorHeight;
    private Thickness _padding;
    private Rect _containerBounds, _cutout;
    private IDisposable? _nameBinding, _helpBinding;

    internal float LabelProgress => _labelProgress?.Value ?? LabelTarget;
    internal float IndicatorThickness => _containerMotion?.Thickness ?? ThicknessTarget;
    internal Color PaintedLabelColor => _labelColor?.Value ?? ColorOf(LabelBrush);
    internal Rect ContainerBounds => _containerBounds;
    internal Rect CutoutBounds => _cutout;
    private bool HasLabel => _owner is { } o && MaterialTextField.GetLabel(o) != null;
    private TextFieldLabelPosition Position => _owner is { } o ? MaterialTextField.GetLabelPosition(o) : TextFieldLabelPosition.Inside;
    private bool Cutout => Position == TextFieldLabelPosition.Cutout && HasLabel;
    private bool Above => Position == TextFieldLabelPosition.Above && HasLabel;
    private bool SingleLine => _owner?.AcceptsReturn != true;
    private bool Outlined => _owner is { } o && MaterialTextField.GetOutlined(o);
    private bool Empty => string.IsNullOrEmpty(_owner is StateTextField editor ? editor.PresentedText : _owner?.Text);
    private TextFieldPhase Phase => _sourceFocused
        ? TextFieldPhase.Focused
        : Empty ? TextFieldPhase.UnfocusedEmpty : TextFieldPhase.UnfocusedNotEmpty;
    private bool ShowExpandedLabel => HasLabel && !Above && !MaterialTextField.GetAlwaysMinimizeLabel(_owner!);
    private float LabelTarget => Phase.LabelProgress(ShowExpandedLabel);
    private float ThicknessTarget => _owner is not { } owner ? 0f :
        (float)((Outlined ? _sourceFocused : _indicatorFocused) && owner.IsEffectivelyEnabled
            ? MaterialTextField.GetFocusedIndicatorThickness(owner)
            : MaterialTextField.GetUnfocusedIndicatorThickness(owner));
    private double Scale => LayoutHelper.GetLayoutScale(this);
    private double Round(double value) => MathUtils.RoundToInt(value * Scale) / Scale;
    private double Lerp(double a, double b, double progress) => Round(a + (b - a) * progress);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _owner = (TextBox)TemplatedParent!;
        _decoration = (TextFieldDecoration)Children.Single(c => c.Name == "Decoration");
        _label = (ContentPresenter)Children.Single(c => c.Name == "Label");
        _expandedLabelStyle = (ContentPresenter)Children.Single(c => c.Name == "ExpandedLabelStyle");
        _floatingLabelStyle = (ContentPresenter)Children.Single(c => c.Name == "FloatingLabelStyle");
        _leading = (ContentPresenter)Children.Single(c => c.Name == "Leading");
        _trailing = (ContentPresenter)Children.Single(c => c.Name == "Trailing");
        _prefix = (ContentPresenter)Children.Single(c => c.Name == "Prefix");
        _suffix = (ContentPresenter)Children.Single(c => c.Name == "Suffix");
        _supporting = (ContentPresenter)Children.Single(c => c.Name == "Supporting");
        _placeholder = (ContentPresenter)Children.Single(c => c.Name == "Placeholder");
        _editor = (Border)Children.Single(c => c.Name == "Editor");
        _text = (TextPresenter)((ScrollViewer)_editor.Child!).Content!;
        _owner.PropertyChanged += OwnerChanged;
        _text.PropertyChanged += PresenterChanged;
        foreach (var slot in new[] { _leading, _trailing, _prefix, _suffix, _supporting, _placeholder })
            slot.PropertyChanged += SlotChanged;
        _expandedLabelStyle.PropertyChanged += LabelEndpointChanged;
        _floatingLabelStyle.PropertyChanged += LabelEndpointChanged;
        // Style priority preserves application-provided accessibility metadata.

        UpdateAccessibility();
        var motion = _attachScope = AnimationScope.Get(this).CreateChild("TextField");
        var transition = _transition = new Transition<TextFieldPhase>(Phase, "TextFieldInputState");
        _labelProgress = transition.AnimateValue(new FloatConverter(), p => p.LabelProgress(ShowExpandedLabel),
            _ => Spring(SpatialAnimation!.Value), "Label");
        _placeholderAlpha = transition.AnimateValue(new FloatConverter(), p => p.PlaceholderOpacity(ShowExpandedLabel),
            segment => Spring(segment.InitialState.PlaceholderAnimationTo(segment.TargetState,
                FastEffectsAnimation!.Value, SlowEffectsAnimation!.Value)), "Placeholder");
        _affixAlpha = transition.AnimateValue(new FloatConverter(), p => p.AffixOpacity(ShowExpandedLabel),
            _ => Spring(FastEffectsAnimation!.Value), "PrefixSuffix");
        _ = motion.Launch(ct => transition.RunAsync(motion, ct), "TextField phase");

        static SpringSpec<float> Spring(MotionSpring spec) => new(spec.DampingRatio, spec.Stiffness, .01f);

        _labelColor = new Animatable<Color>(new ColorConverter(), ColorOf(LabelBrush), default);
        _containerMotion = new TextFieldContainerMotion(motion, _owner.IsEffectivelyEnabled, ThicknessTarget,
            ContainerBrush, IndicatorBrush, () => InvalidateDecoration());
        motion.SubscribeValue(_labelProgress, _ => UpdateSlots());
        motion.SubscribeValue(_placeholderAlpha, _ => UpdateSlots());
        motion.SubscribeValue(_affixAlpha, _ => UpdateSlots());
        motion.SubscribeValue(_labelColor, _ => UpdateSlots());
        AttachInteractions();
        UpdateSlots();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        // Release icon controls so a replacement template (e.g. a Theme change) can host them;
        // UpdateSlots assigns them again on attach.
        if (_leading != null) { _leading.Content = null; _leading.ContentTemplate = null; }
        if (_trailing != null) { _trailing.Content = null; _trailing.ContentTemplate = null; }
        _pending = false;
        _pendingIndicatorUpdate = false;
        _attachScope?.Dispose(); _attachScope = null;
        _transition?.Dispose(); _transition = null;
        _labelProgress = _placeholderAlpha = _affixAlpha = null;
        if (_owner != null) _owner.PropertyChanged -= OwnerChanged;
        DetachInteractions();
        if (_text != null) _text.PropertyChanged -= PresenterChanged;
        foreach (var slot in new[] { _leading, _trailing, _prefix, _suffix, _supporting, _placeholder })
            if (slot is not null) slot.PropertyChanged -= SlotChanged;
        _label.ClearValue(MaterialTextField.LabelMinimizedProgressProperty);
        _expandedLabelStyle.PropertyChanged -= LabelEndpointChanged;
        _floatingLabelStyle.PropertyChanged -= LabelEndpointChanged;
        _nameBinding?.Dispose(); _helpBinding?.Dispose();
        _nameBinding = _helpBinding = null;
        _owner = null;
        _containerMotion = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void PresenterChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TextPresenter.PreeditTextProperty) UpdateSlots();
    }

    private void SlotChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ContentPresenter.ContentProperty || e.Property == ContentPresenter.ContentTemplateProperty) UpdateSlots();
    }

    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == MaterialTextField.ShapeProperty || e.Property == TextBox.CornerRadiusProperty) InvalidateDecoration();
        if (e.Property == MaterialTextField.InteractionSourceProperty) ReplaceInteractionSource();
        if (e.Property == InputElement.IsEffectivelyEnabledProperty && _owner?.IsEffectivelyEnabled == false)
        {
            EndNativePress(cancelled: true);
            EndNativeFocus();
        }
        if (e.Property == InputElement.IsEffectivelyEnabledProperty || e.Property == MaterialTextField.IsErrorProperty ||
            e.Property == MaterialTextField.FocusedIndicatorThicknessProperty || e.Property == MaterialTextField.UnfocusedIndicatorThicknessProperty)
        {
            if (_owner is { } owner && !Outlined) TextFieldThemeDefaults.SetIndicatorFocused(owner, _indicatorFocused);
            _pendingIndicatorUpdate = true;
        }
        // Enabled changes keep the common AndroidX transition alive. The fixed Core desktop
        // context-menu branch instead rebuilds decoration; README records the maintainer's choice.
        if (e.Property == MaterialTextField.IsErrorProperty || e.Property == MaterialTextField.ErrorMessageProperty ||
            e.Property == MaterialTextField.SupportingTextProperty || e.Property == MaterialTextField.LabelProperty || e.Property == DataValidationErrors.HasErrorsProperty) UpdateAccessibility();
        UpdateSlots();
        Retarget();
    }

    private void UpdateAccessibility()
    {
        if (_owner == null) return;
        _nameBinding?.Dispose();
        _nameBinding = _owner.SetValue(AutomationProperties.NameProperty, MaterialTextField.GetLabel(_owner) as string, BindingPriority.Style);
        _helpBinding?.Dispose();
        var help = MaterialTextField.GetIsError(_owner) || DataValidationErrors.GetHasErrors(_owner)
            ? MaterialTextField.GetErrorMessage(_owner) : MaterialTextField.GetSupportingText(_owner) as string;
        _helpBinding = _owner.SetValue(AutomationProperties.HelpTextProperty, help, BindingPriority.Style);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (_owner == null || (e.Property != ContainerBrushProperty && e.Property != IndicatorBrushProperty &&
            e.Property != LabelBrushProperty && e.Property != LargeTextStyleProperty && e.Property != SmallTextStyleProperty &&
            e.Property != DefaultMinimumWidthProperty && e.Property != DefaultMinimumHeightProperty &&
            e.Property != DefaultMinimizedLabelLineHeightProperty &&
            e.Property != SupportingPaddingProperty && e.Property != IconAdjacentPaddingReductionProperty &&
            e.Property != AffixSpacingProperty && e.Property != AboveLabelPaddingProperty &&
            e.Property != ExpandedLabelMinHeightProperty && e.Property != CollapsedLabelMinHeightProperty &&
            e.Property != SpatialAnimationProperty && e.Property != FastEffectsAnimationProperty &&
            e.Property != SlowEffectsAnimationProperty && e.Property != FlowDirectionProperty)) return;
        if (e.Property == IndicatorBrushProperty || e.Property == SpatialAnimationProperty || e.Property == FastEffectsAnimationProperty)
            _pendingIndicatorUpdate = true;
        UpdateSlots(); Retarget(); InvalidateMeasure(); InvalidateDecoration();
    }

    private void UpdateSlots()
    {
        if (_owner == null || _label == null) return;
        _label.IsVisible = HasLabel;
        _label.SetValue(MaterialTextField.LabelMinimizedProgressProperty, HasLabel ? LabelProgress : 1f);
        var leadingIcon = MaterialTextField.GetLeadingIcon(_owner);
        var leadingIconTemplate = MaterialTextField.GetLeadingIconTemplate(_owner);
        var useLeadingIcon = leadingIcon is not null || leadingIconTemplate is not null;
        _leading.Content = useLeadingIcon ? leadingIcon : _owner.InnerLeftContent;
        _leading.ContentTemplate = useLeadingIcon ? leadingIconTemplate : null;
        var trailingIcon = MaterialTextField.GetTrailingIcon(_owner);
        var trailingIconTemplate = MaterialTextField.GetTrailingIconTemplate(_owner);
        var useTrailingIcon = trailingIcon is not null || trailingIconTemplate is not null;
        _trailing.Content = useTrailingIcon ? trailingIcon : _owner.InnerRightContent;
        _trailing.ContentTemplate = useTrailingIcon ? trailingIconTemplate : null;
        _placeholder.SetCurrentValue(ContentPresenter.ContentProperty, MaterialTextField.GetPlaceholder(_owner) ?? _owner.PlaceholderText);
        TextFieldLabelPresenter.ApplyStyle(_label, _expandedLabelStyle, _floatingLabelStyle, LabelProgress, PaintedLabelColor);
        _leading.IsVisible = _leading.Content != null || _leading.ContentTemplate != null;
        _trailing.IsVisible = _trailing.Content != null || _trailing.ContentTemplate != null;
        _supporting.IsVisible = _supporting.Content != null;
        var affix = Math.Clamp(_affixAlpha?.Value ?? Phase.AffixOpacity(ShowExpandedLabel), 0, 1);
        _prefix.IsVisible = _prefix.Content != null && affix > 0;
        _suffix.IsVisible = _suffix.Content != null && affix > 0;
        _prefix.Opacity = _suffix.Opacity = affix;
        var placeholder = Math.Clamp(_placeholderAlpha?.Value ?? 0, 0, 1);
        _placeholder.IsVisible = (_placeholder.Content != null) && Empty && string.IsNullOrEmpty(_text?.PreeditText) && placeholder > 0;
        _placeholder.Opacity = placeholder;
        InvalidateMeasure(); InvalidateDecoration();
    }

    private void LabelEndpointChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (TextFieldLabelPresenter.IsEndpointProperty(e.Property))
            UpdateSlots();
    }

    internal double MinimizedLabelLineHeight =>
        TextFieldLabelPresenter.GetMinimizedLineHeight(_floatingLabelStyle, DefaultMinimizedLabelLineHeight);

    private void InvalidateDecoration(Size? size = null)
    {
        if (_owner is not { } owner || _decoration is not { } decoration) return;
        decoration.Update(_containerBounds, _cutout, size ?? Bounds.Size, Outlined,
            _containerMotion?.Background(ContainerBrush), _containerMotion?.Indicator(IndicatorBrush),
            IndicatorThickness, owner.CornerRadius, MaterialTextField.GetShape(owner));
    }
    private static Color ColorOf(IBrush? brush) => (brush as ISolidColorBrush)?.Color ?? Colors.Transparent;

    private void Retarget()
    {
        if (!this.IsAttachedToVisualTree() || _pending || _attachScope is not { } motion
            || motion.Lifetime.IsCancellationRequested) return;
        _pending = true;
        _ = motion.Launch(async ct =>
        {
            if (!await motion.WaitForNextFrameAsync(ct)) return; _pending = false;
            if (_owner is null || _transition is not { } transition) return;
            if (SpatialAnimation is not { } spatial || FastEffectsAnimation is not { } fast || SlowEffectsAnimation is null) return;
            // Node parameters arrive during recomposition; interaction collection below is
            // immediate. Keep this update separate from IndicatorLineNode's focus collector.
            if (_pendingIndicatorUpdate) { _pendingIndicatorUpdate = false; RetargetFilledIndicator(); }
            var phase = Phase;
            var idleColorChange = transition.TargetState == phase && _labelProgress!.IsFinished && !_labelColor!.IsRunning;
            if (transition.TargetState != phase) transition.UpdateTarget(phase);
            else if (_labelProgress!.TargetValue != phase.LabelProgress(ShowExpandedLabel))
                transition.RefreshAnimations();
            _containerMotion?.Update(Outlined, _owner.IsEffectivelyEnabled, ThicknessTarget,
                ContainerBrush, IndicatorBrush, spatial, fast);
            var labelColor = ColorOf(LabelBrush);
            if (_labelColor!.TargetValue != labelColor)
                _ = motion.Launch(async token =>
                {
                    if (idleColorChange && !await motion.WaitForNextFrameAsync(token)) return;
                    if (!token.IsCancellationRequested)
                        await _labelColor.AnimateToAsync(motion, labelColor, new SpringSpec<Color>(fast.DampingRatio, fast.Stiffness), cancellationToken: token);
                }, "TextField label color");
        }, "TextField targets");
    }

    // Filled TextField.kt::IndicatorLineNode invalidates directly from its interaction collector;
    // it is not a child of the label's Transition or Outlined's animateBorderStrokeAsState.
    private void RetargetFilledIndicator()
    {
        if (Outlined || _owner is not { } owner || _attachScope is not { } scope ||
            scope.Lifetime.IsCancellationRequested ||
            SpatialAnimation is not { } spatial || FastEffectsAnimation is not { } effects) return;
        if (TextFieldThemeDefaults.GetIndicatorFocused(owner) != _indicatorFocused)
            TextFieldThemeDefaults.SetIndicatorFocused(owner, _indicatorFocused);
        _containerMotion?.UpdateFilledIndicator(owner.IsEffectivelyEnabled, ThicknessTarget, IndicatorBrush, spatial, effects);
    }

    protected override Size MeasureOverride(Size available)
    {
        if (_owner == null) return base.MeasureOverride(available);
        // Keep spatial overshoot for placement, but never extrapolate typography or measured size.
        var p = Math.Clamp(LabelProgress, 0f, 1f);
        _cutoutTop = Cutout ? Round(MinimizedLabelLineHeight / 2) : 0;
        var maxHeight = Math.Max(0, available.Height - _cutoutTop);
        _padding = _owner.Padding;
        var top = Round(_padding.Top); var bottom = Round(_padding.Bottom);
        var start = Round(_padding.Left); var end = Round(_padding.Right);
        // Logical start/end padding; icons include their 48-DIP minimum interactive slot.
        var startPad = _leading.IsVisible ? Math.Max(0, start - IconAdjacentPaddingReduction) : start;
        var endPad = _trailing.IsVisible ? Math.Max(0, end - IconAdjacentPaddingReduction) : end;
        // Avalonia mirrors the visual subtree for RTL; all coordinates here remain logical.
        Thickness Insets(double s, double t, double e, double b) => new(s, t, e, b);
        _prefix.Padding = Insets(startPad, 0, AffixSpacing, 0); _suffix.Padding = Insets(AffixSpacing, 0, endPad, 0);
        _editor.Padding = _placeholder.Padding = Insets(_prefix.IsVisible ? 0 : startPad, 0, _suffix.IsVisible ? 0 : endPad, 0);
        _label.Padding = Above ? AboveLabelPadding : Cutout ? default : Insets(startPad, 0, endPad, 0);
        _supporting.Padding = SupportingPadding;
        // TextFieldImpl.textFieldLabelMinHeight: fixed MinTextLineHeight / MinFocusedLabelLineHeight,
        // distinct from the effective text line height and minimized-label geometry reservation.
        _label.MinHeight = Lerp(ExpandedLabelMinHeight, CollapsedLabelMinHeight, p);
        var occupied = 0d; var occupiedY = 0d;
        void Measure(Control child, double width, double height)
        {
            child.Measure(new Size(Math.Max(0, width), Math.Max(0, height)));
        }
        foreach (var child in new Control[] { _leading, _trailing, _prefix, _suffix })
        {
            Measure(child, available.Width - occupied, maxHeight);
            occupied += child.DesiredSize.Width; occupiedY = Math.Max(occupiedY, child.DesiredSize.Height);
        }
        var minWidth = double.IsNaN(_owner.Width) ? Math.Min(_owner.MinWidth > 0 ? _owner.MinWidth : DefaultMinimumWidth, available.Width) : available.Width;
        Measure(_label, Above ? minWidth : available.Width - (Cutout ? Lerp(occupied + start + end, start + end, p) : occupied), maxHeight - bottom);
        var labelIntrinsic = Above ? _label.DesiredSize.Height : 0;
        Measure(_supporting, minWidth, maxHeight);
        var supportingIntrinsic = _supporting.DesiredSize.Height;
        var labelHeight = _label.DesiredSize.Height;
        var effectiveTop = Cutout ? Math.Max(top, labelHeight / 2) : top + (HasLabel ? labelHeight : 0);
        Measure(_editor, available.Width - occupied, maxHeight - effectiveTop - bottom - supportingIntrinsic);
        Measure(_placeholder, available.Width - occupied, maxHeight - effectiveTop - bottom - supportingIntrinsic);
        _editorHeight = _editor.DesiredSize.Height;
        if (_owner is StateTextField field && field.GetSingleLineViewportHeight(_text) is { } firstLine)
        {
            // Only replace the native paragraph contribution. Larger explicit editor chrome
            // or a custom minimum can still determine the slot height.
            var nativeLine = Math.Ceiling(_text.TextLayout.Height * Scale) / Scale;
            var minimum = _editorHeight > Math.Max(_editor.MinHeight, nativeLine) ? _editorHeight : _editor.MinHeight;
            _editorHeight = Math.Min(Math.Max(0, maxHeight - effectiveTop - bottom - supportingIntrinsic), Math.Max(minimum, firstLine));
        }
        occupiedY = Math.Max(occupiedY, Math.Max(_editorHeight, _placeholder.DesiredSize.Height) + effectiveTop + bottom);
        var affixWidth = _prefix.DesiredSize.Width + _suffix.DesiredSize.Width;
        var middleWidth = Math.Max(Math.Max(_editor.DesiredSize.Width, _placeholder.DesiredSize.Width) + affixWidth,
            Cutout ? Lerp(_label.DesiredSize.Width, 0, p) : _label.DesiredSize.Width);
        var width = _leading.DesiredSize.Width + middleWidth + _trailing.DesiredSize.Width;
        if (Cutout) width = Math.Max(width, Round((_label.DesiredSize.Width + start + end) * p));
        width = Math.Min(available.Width, Math.Max(minWidth, width));
        if (Above) Measure(_label, width, labelIntrinsic);
        Measure(_supporting, width, maxHeight - occupiedY);
        _aboveHeight = Above ? _label.DesiredSize.Height : 0;
        _supportingHeight = _supporting.DesiredSize.Height;
        var inputHeight = new[] { _editorHeight, _placeholder.DesiredSize.Height, _prefix.DesiredSize.Height, _suffix.DesiredSize.Height,
            Above ? 0 : Lerp(labelHeight, 0, p) }.Max();
        // Inside's non-overlapped label contribution uses EmphasizedAccelerate, not label progress directly.
        var labelContribution = HasLabel && !Above && !Cutout
            ? Math.Max(Round(MinimizedLabelLineHeight), Lerp(0, labelHeight, new CubicBezierEasing(0.3, 0, 0.8, 0.15).Ease(p))) : 0;
        var actualTop = Cutout ? Lerp(top, Math.Max(top, labelHeight / 2), p) : top + labelContribution;
        _containerHeight = Math.Max(Math.Max(_leading.DesiredSize.Height, _trailing.DesiredSize.Height), Round(actualTop + inputHeight + bottom));
        var minHeight = _owner.MinHeight > 0 ? _owner.MinHeight : DefaultMinimumHeight;
        var total = Math.Max(minHeight, _aboveHeight + _containerHeight + _supportingHeight);
        total = Math.Min(maxHeight, total);
        return new Size(width, Math.Max(0, total + _cutoutTop));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_owner == null) return base.ArrangeOverride(finalSize);
        var width = finalSize.Width; var p = LabelProgress;
        var yOffset = _cutoutTop + _aboveHeight;
        var height = Math.Max(0, finalSize.Height - yOffset - _supportingHeight);
        _containerBounds = new Rect(0, yOffset, width, height);
        var leading = _leading.DesiredSize.Width; var trailing = _trailing.DesiredSize.Width;
        var top = Round(_padding.Top);
        double Center(double item) => Round((height - item) / 2);
        void Place(Control child, double x, double y, double? w = null, double? h = null)
        {
            var size = child.DesiredSize;
            var cw = Math.Max(0, w ?? size.Width); var ch = Math.Max(0, h ?? size.Height);
            child.Arrange(new Rect(x, y, cw, ch));
        }
        double Align(TextFieldLabelAlignment alignment, double item, double space) => alignment switch
        {
            TextFieldLabelAlignment.Center => Round((space - item) / 2),
            TextFieldLabelAlignment.End => space - item,
            _ => 0,
        };
        Place(_leading, 0, yOffset + Center(_leading.DesiredSize.Height));
        Place(_trailing, width - trailing, yOffset + Center(_trailing.DesiredSize.Height));
        var labelWidth = _label.DesiredSize.Width; var labelHeight = _label.DesiredSize.Height;
        var startPad = Round(_padding.Left); var endPad = Round(_padding.Right);
        var startX = Align(MaterialTextField.GetExpandedLabelAlignment(_owner), labelWidth, width - leading - trailing) + leading;
        var endX = Align(MaterialTextField.GetMinimizedLabelAlignment(_owner), labelWidth, width - leading - trailing) + leading;
        if (Above) startX = endX = Align(MaterialTextField.GetMinimizedLabelAlignment(_owner), labelWidth, width);
        if (Cutout)
        {
            var lp = _leading.IsVisible ? leading + Math.Max(0, startPad - IconAdjacentPaddingReduction) : startPad;
            var tp = _trailing.IsVisible ? trailing + Math.Max(0, endPad - IconAdjacentPaddingReduction) : endPad;
            startX = Align(MaterialTextField.GetExpandedLabelAlignment(_owner), labelWidth, width - lp - tp) + lp;
            endX = Align(MaterialTextField.GetMinimizedLabelAlignment(_owner), labelWidth, width - startPad - endPad) + startPad;
        }
        // Keep measurement stable during overshoot, but round both placement steps
        // using the upstream label box: align the box, then center its wrapped content.
        var placementHeight = labelHeight;
        var contentOffset = 0d;
        if (!Above && p is < 0 or > 1 && _label.Child is { } content)
        {
            var childHeight = content.DesiredSize.Height;
            placementHeight = Math.Max(childHeight, Lerp(ExpandedLabelMinHeight, CollapsedLabelMinHeight, p));
            contentOffset = Round((placementHeight - childHeight) / 2) - Round((labelHeight - childHeight) / 2);
        }
        var startY = Above ? 0 : SingleLine ? Center(placementHeight) : top + (Cutout ? 0 : Round(MinimizedLabelLineHeight / 2));
        var endY = Above ? 0 : Cutout ? -Math.Truncate(placementHeight * Scale / 2) / Scale : top;
        Place(_label, Lerp(startX, endX, p), _cutoutTop + Lerp(startY, endY, p) + contentOffset);
        double TextY(Control child) => yOffset + (HasLabel && !Cutout ? top + (Above ? 0 : placementHeight) :
            Math.Max(SingleLine ? Center(child == _editor ? _editorHeight : child.DesiredSize.Height) : top, Cutout ? placementHeight / 2 : 0));
        Place(_prefix, leading, TextY(_prefix));
        var inputX = leading + _prefix.DesiredSize.Width;
        var inputWidth = width - inputX - trailing - _suffix.DesiredSize.Width;
        Place(_editor, inputX, TextY(_editor), inputWidth, Math.Min(_editorHeight, _editor.DesiredSize.Height));
        Place(_placeholder, inputX, TextY(_placeholder), inputWidth);
        Place(_suffix, width - trailing - _suffix.DesiredSize.Width, TextY(_suffix));
        Place(_supporting, 0, yOffset + height, width);
        var cutoutProgress = Math.Clamp(p, 0f, 1f);
        var cutWidth = labelWidth * cutoutProgress;
        var cutLeft = Align(MaterialTextField.GetMinimizedLabelAlignment(_owner), Round(cutWidth), width - startPad - endPad) + startPad - 4;
        _cutout = Cutout && cutWidth > 0 ? new Rect(Math.Max(0, cutLeft), yOffset - labelHeight * cutoutProgress / 2,
            Math.Max(0, Math.Min(width, cutLeft + cutWidth + 8) - Math.Max(0, cutLeft)), labelHeight * cutoutProgress) : default;
        InvalidateDecoration(finalSize);
        _decoration?.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
