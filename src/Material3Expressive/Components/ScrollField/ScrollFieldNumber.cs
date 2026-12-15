using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;
using Avalonia.Rendering.SceneGraph;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Typography;
using MotionSpring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

// ScrollFieldDefaults.Item uses FastSpatial for color and typography metrics.
/// <summary>The animated, localized numeric item used by <see cref="ScrollField"/>.</summary>
public sealed class ScrollFieldNumber : MaterialTextBlock
{
    internal bool IsAnimatingSelection => _selection?.IsRunning == true;
    protected override Type StyleKeyOverride => typeof(ScrollFieldNumber);
    public static readonly StyledProperty<int> IndexProperty = AvaloniaProperty.Register<ScrollFieldNumber, int>(nameof(Index));
    public static readonly StyledProperty<bool> IsSelectedProperty = AvaloniaProperty.Register<ScrollFieldNumber, bool>(nameof(IsSelected));
    public static readonly StyledProperty<Color> SelectedContentColorProperty = ScrollField.SelectedContentColorProperty.AddOwner<ScrollFieldNumber>();
    public static readonly StyledProperty<Color> DisabledSelectedContentColorProperty = ScrollField.DisabledSelectedContentColorProperty.AddOwner<ScrollFieldNumber>();
    public static readonly StyledProperty<Color> UnselectedContentColorProperty = ScrollField.UnselectedContentColorProperty.AddOwner<ScrollFieldNumber>();
    public static readonly StyledProperty<Color> DisabledUnselectedContentColorProperty = ScrollField.DisabledUnselectedContentColorProperty.AddOwner<ScrollFieldNumber>();
    internal static readonly StyledProperty<TextStyle?> UnselectedStyleProperty = AvaloniaProperty.Register<ScrollFieldNumber, TextStyle?>(nameof(UnselectedStyle));
    internal static readonly StyledProperty<TextStyle?> SelectedStyleProperty = AvaloniaProperty.Register<ScrollFieldNumber, TextStyle?>(nameof(SelectedStyle));
    internal static readonly StyledProperty<MotionSpring?> SelectionAnimationProperty = AvaloniaProperty.Register<ScrollFieldNumber, MotionSpring?>(nameof(SelectionAnimation));
    public int Index { get => GetValue(IndexProperty); set => SetValue(IndexProperty, value); }
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }
    public Color SelectedContentColor { get => GetValue(SelectedContentColorProperty); set => SetValue(SelectedContentColorProperty, value); }
    public Color DisabledSelectedContentColor { get => GetValue(DisabledSelectedContentColorProperty); set => SetValue(DisabledSelectedContentColorProperty, value); }
    public Color UnselectedContentColor { get => GetValue(UnselectedContentColorProperty); set => SetValue(UnselectedContentColorProperty, value); }
    public Color DisabledUnselectedContentColor { get => GetValue(DisabledUnselectedContentColorProperty); set => SetValue(DisabledUnselectedContentColorProperty, value); }
    internal TextStyle? UnselectedStyle { get => GetValue(UnselectedStyleProperty); set => SetValue(UnselectedStyleProperty, value); }
    internal TextStyle? SelectedStyle { get => GetValue(SelectedStyleProperty); set => SetValue(SelectedStyleProperty, value); }
    internal MotionSpring? SelectionAnimation { get => GetValue(SelectionAnimationProperty); set => SetValue(SelectionAnimationProperty, value); }
    private Color TargetColor => IsEffectivelyEnabled
        ? IsSelected ? SelectedContentColor : UnselectedContentColor
        : IsSelected ? DisabledSelectedContentColor : DisabledUnselectedContentColor;
    private AnimatedState<float>? _selection;
    private AnimatedState<Color>? _color;
    internal float? ActiveSelectionFraction => _selection is { IsRunning: true } selection ? selection.Value : null;
    private AnimationChildScope? _motion;
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Text = Format(Index, 2);
        var motion = _motion = AnimationScope.CreateAttachment(this, "Scroll field number");
        _selection = AnimatedState.Create(motion, IsSelected ? 1f : 0f, AnimationCommitPhase.AfterFrame, AnimationInterruptionMode.Restart);
        _color = AnimatedState.Create(motion, TargetColor,
            AnimationCommitPhase.AfterFrame, AnimationInterruptionMode.Restart);
        _selection.ValueChanged += _ => ApplyStyle();
        motion.BindAnimatedValue(this, ForegroundProperty, _color, static value => (IBrush)new SolidColorBrush(value));
        Update();
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _motion?.Dispose(); _motion = null;
        _styleContribution?.Dispose(); _styleContribution = null;
        _selection = null; _color = null;
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IndexProperty) Text = Format(Index, 2);
        if (change.Property == IsSelectedProperty || change.Property == SelectedContentColorProperty || change.Property == UnselectedContentColorProperty ||
            change.Property == IsEffectivelyEnabledProperty || change.Property == DisabledSelectedContentColorProperty ||
            change.Property == DisabledUnselectedContentColorProperty || change.Property == UnselectedStyleProperty || change.Property == SelectedStyleProperty || change.Property == SelectionAnimationProperty) Update();
    }
    internal void Update()
    {
        if (_selection is null || _color is null) return;
        if (SelectionAnimation is { IsReady: true, DampingRatio: > 0 } spec)
        {
            _selection.UpdateTarget(IsSelected ? 1 : 0, new SpringSpec<float>(spec.DampingRatio, spec.Stiffness, .01f));
            _color.UpdateTarget(TargetColor, new SpringSpec<Color>(spec.DampingRatio, spec.Stiffness));
        }
        ApplyStyle();
    }
    private void ApplyStyle()
    {
        if (_selection is null || UnselectedStyle is not { } from || SelectedStyle is not { } to) return;
        var p = Math.Clamp(_selection.Value, 0, 1);
        var discrete = p < .5 ? from : to;
        // FontWeight.lerp uses the clamped Float fraction, widened before
        // multiplying the integer delta. The font collection chooses the face.
        var start = (int)(from.FontWeight ?? FontWeight.Normal);
        var end = (int)(to.FontWeight ?? FontWeight.Normal);
        var weight = MathUtils.LerpRoundToInt(start, end, p);
        // MaterialText.Style is an aggregate animation contribution, not a replacement
        // for the caller's underlying typography. Dispose it on detach.
        var style = discrete with
        {
            FontSize = Lerp(from.FontSize, to.FontSize),
            LetterSpacing = Lerp(from.LetterSpacing, to.LetterSpacing),
            LineHeight = Lerp(from.LineHeight, to.LineHeight),
            FontWeight = (FontWeight)Math.Clamp(weight, 1, 1000)
        };
        // Replace the contribution before disposing it so frames cannot reset the weight.
        var previous = _styleContribution;
        _styleContribution = SetValue(MaterialText.StyleProperty, style, BindingPriority.Animation);
        previous?.Dispose();
        double? Lerp(double? a, double? b) => a is { } x && b is { } y && double.IsFinite(x) && double.IsFinite(y)
            ? (1 - p) * (float)x + p * (float)y : p < .5 ? a : b;
    }
    private IDisposable? _styleContribution;

    internal double? NumberBaseline { get; private set; }
    private NumberLineBounds? _lineBounds;

    protected override Size MeasureOverride(Size availableSize)
    {
        var measured = base.MeasureOverride(availableSize);
        NumberBaseline = null;
        // Only the default single-line number uses Material's Center / Trim.None.
        // Preserve native layout for custom content and local typography overrides.
        if (Text is not { Length: > 0 } text || Padding != default || LineSpacing != 0 ||
            MaterialText.GetStyle(this) is not { } style || style.LineHeight != LineHeight ||
            style.FontSize != FontSize || !Equals(style.FontFamily, FontFamily) ||
            TextLayout.TextLines is not [{ TextRuns: [ShapedTextRun run, ..] } line] ||
            run.Length != text.Length) return measured;
        foreach (var ch in text)
            if (!char.IsDigit(ch)) return measured;

        var face = new Typeface(FontFamily, FontStyle, FontWeight, FontStretch).GlyphTypeface;
        if (!SkiaTypefaceMetrics.For(face).TryMeasureCenteredLine(line, FontSize, LineHeight,
            LayoutHelper.GetLayoutScale(this), out var height, out var baseline)) return measured;
        NumberBaseline = baseline;
        return new Size(measured.Width, height);
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        if (NumberBaseline is { } baseline && TextLayout.TextLines is [{ HasCollapsed: false } line])
        {
            // Avalonia.Skia measures GlyphRunImpl.Bounds at the logical font size. With
            // display scaling, hinted ink can extend past that dirty rectangle on reversal.
            if (Background is null)
            {
                var bounds = new Rect(origin, Bounds.Size);
                if (_lineBounds?.Bounds != bounds) _lineBounds = new NumberLineBounds(bounds);
                context.Custom(_lineBounds);
            }
            origin = new Point(origin.X, origin.Y + baseline - line.Baseline);
        }
        base.RenderTextLayout(context, origin);
    }

    // Contribute the line box to retained drawing bounds without drawing or adding a hit area.
    private sealed class NumberLineBounds(Rect bounds) : ICustomDrawOperation
    {
        public Rect Bounds { get; } = bounds;
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Render(ImmediateDrawingContext context) { }
        public void Dispose() { }
    }

    internal static string Format(int index, int minimumDigits) => DateTimeStrings.FormatNumber(index, minimumDigits);
}
