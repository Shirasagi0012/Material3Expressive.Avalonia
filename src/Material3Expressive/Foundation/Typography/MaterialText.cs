using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Data;

namespace Material3Expressive.Foundation.Typography;

/// <summary>
/// Applies an aggregate <see cref="TextStyle" /> to Avalonia's native text properties.
/// </summary>
/// <remarks>
/// Every specified field is written to the matching inherited native property (TextElement.FontFamily,
/// FontSize, FontWeight, FontStyle, FontStretch, LetterSpacing, FontFeatures, Foreground and
/// TextBlock.LineHeight, TextAlignment, TextDecorations) on the element itself. Avalonia's property inheritance then
/// carries the values to everything below it, including content a ContentPresenter hosts for its owner
/// (a presenter is its child's inheritance parent). Unspecified fields write nothing, so the inherited
/// value shows through: a per-field merge with the ancestors, as Compose's ProvideTextStyle does.
/// The values are Style-priority bindings on the element itself, so nothing is restyled: local values,
/// template values and style triggers win over them, and they win over control themes. Among plain
/// styles on the same element, styles applied after the projection was created win (see INTERNALS).
/// </remarks>
public sealed class MaterialText : AvaloniaObject
{
    private MaterialText() { }

    public static readonly AttachedProperty<TextStyle?> StyleProperty =
        AvaloniaProperty.RegisterAttached<MaterialText, StyledElement, TextStyle?>("Style");

    // The aggregate itself is local. Its height and the line-height policy travel
    // together through the same inheritance chain, including ContentPresenter.
    internal static readonly AttachedProperty<double> ProjectedLineHeightProperty =
        AvaloniaProperty.RegisterAttached<MaterialText, StyledElement, double>(
            "ProjectedLineHeight", double.NaN, inherits: true);

    public static readonly AttachedProperty<LineHeightStyle?> LineHeightStyleProperty =
        AvaloniaProperty.RegisterAttached<MaterialText, StyledElement, LineHeightStyle?>("LineHeightStyle", inherits: true);

    public static LineHeightStyle? GetLineHeightStyle(StyledElement element) => element.GetValue(LineHeightStyleProperty);
    public static void SetLineHeightStyle(StyledElement element, LineHeightStyle? value) => element.SetValue(LineHeightStyleProperty, value);

    public static readonly AttachedProperty<TextShadow?> ShadowProperty =
        AvaloniaProperty.RegisterAttached<MaterialText, StyledElement, TextShadow?>("Shadow", inherits: true);

    public static TextShadow? GetShadow(StyledElement element) => element.GetValue(ShadowProperty);
    public static void SetShadow(StyledElement element, TextShadow? value) => element.SetValue(ShadowProperty, value);

    public static readonly AttachedProperty<TextOptions?> TextOptionsProperty =
        AvaloniaProperty.RegisterAttached<MaterialText, StyledElement, TextOptions?>("TextOptions", inherits: true);

    public static TextOptions? GetTextOptions(StyledElement element) => element.GetValue(TextOptionsProperty);
    public static void SetTextOptions(StyledElement element, TextOptions? value) => element.SetValue(TextOptionsProperty, value);

    private static readonly AttachedProperty<TextOptions?> NativeOptionsProperty =
        AvaloniaProperty.RegisterAttached<MaterialText, Visual, TextOptions?>("NativeOptions");

    private static readonly AttachedProperty<Projection?> ProjectionProperty =
        AvaloniaProperty.RegisterAttached<MaterialText, StyledElement, Projection?>("Projection");

#pragma warning disable CS0618
    static MaterialText()
    {
        StyleProperty.Changed.AddClassHandler<StyledElement>((owner, _) => Project(owner));
        TextOptionsProperty.Changed.AddClassHandler<TextBlock>(ApplyTextOptions);
        TextOptionsProperty.Changed.AddClassHandler<TextBox>(ApplyTextOptions);
        TextOptionsProperty.Changed.AddClassHandler<TextPresenter>(ApplyTextOptions);
    }

    public static TextStyle? GetStyle(StyledElement element) => element.GetValue(StyleProperty);
    public static void SetStyle(StyledElement element, TextStyle? value) => element.SetValue(StyleProperty, value);

    // Visual.TextOptions has no property store. Skia merges outer options first,
    // so an editor needs its native mode on both the host and the glyph presenter.
    // Restore only the fields that are still ours when an override is withdrawn.
    private static void ApplyTextOptions(Visual owner, AvaloniaPropertyChangedEventArgs change)
    {
        var current = TextOptions.GetTextOptions(owner);
        var native = current;
        if (owner.GetValue(NativeOptionsProperty) is { } saved && change.GetOldValue<TextOptions?>() is { } old)
        {
            var applied = old.MergeWith(saved);
            native = new TextOptions
            {
                TextRenderingMode = current.TextRenderingMode == applied.TextRenderingMode ? saved.TextRenderingMode : current.TextRenderingMode,
                TextHintingMode = current.TextHintingMode == applied.TextHintingMode ? saved.TextHintingMode : current.TextHintingMode,
                BaselinePixelAlignment = current.BaselinePixelAlignment == applied.BaselinePixelAlignment
                    ? saved.BaselinePixelAlignment : current.BaselinePixelAlignment,
            };
        }
        if (GetTextOptions(owner) is { } options)
        {
            owner.SetValue(NativeOptionsProperty, native);
            TextOptions.SetTextOptions(owner, options.MergeWith(native));
        }
        else
        {
            owner.ClearValue(NativeOptionsProperty);
            TextOptions.SetTextOptions(owner, native);
        }
    }

    private static void Project(StyledElement owner)
    {
        var style = owner.GetValue(StyleProperty);
#pragma warning restore CS0618

        var projection = owner.GetValue(ProjectionProperty);
        if (projection is null)
        {
            if (style is null)
                return;
            projection = new Projection(owner);
            owner.SetValue(ProjectionProperty, projection);
        }
        projection.Publish(style);
    }

    // One Style-priority binding per specified native property. A value update flows through the
    // existing binding, so it keeps its place among the element's style values: a style applied to
    // the element after the binding (an application or class style) keeps winning across updates.
    // An unspecified field has no binding at all (a binding that yields no value would reset the
    // property to its default instead of exposing the inherited value).
    private static readonly (AvaloniaProperty Property, Func<TextStyle, object?> Read)[] Fields =
    [
        (TextElement.FontFamilyProperty, s => s.FontFamily),
        (TextElement.FontSizeProperty, s => s.FontSize),
        (TextElement.FontWeightProperty, s => s.FontWeight),
        (TextElement.FontStyleProperty, s => s.FontStyle),
        (TextElement.FontStretchProperty, s => s.FontStretch),
        (TextElement.LetterSpacingProperty, s => s.LetterSpacing),
        (ShadowProperty, s => s.Shadow),
        (TextOptionsProperty, s => s.TextOptions),
        (Inline.TextDecorationsProperty, s => s.TextDecorations),
        (TextElement.FontFeaturesProperty, s => s.FontFeatures),
        (TextBlock.LineHeightProperty, s => s.LineHeight),
        (ProjectedLineHeightProperty, s => s.LineHeight),
        (LineHeightStyleProperty, s => s.LineHeightStyle),
        (TextBlock.TextAlignmentProperty, s => s.TextAlignment),
        (TextElement.ForegroundProperty, s => s.Foreground),
    ];

    internal static bool Projects(AvaloniaProperty property)
    {
        foreach (var field in Fields)
            if (field.Property == property) return true;
        return false;
    }

    private sealed class Projection(StyledElement owner)
    {
        private readonly Value?[] _values = new Value?[Fields.Length];

        public void Publish(TextStyle? style)
        {
            for (var i = 0; i < Fields.Length; i++)
            {
                var field = Fields[i];
                if (style is not null && field.Read(style) is { } value)
                    (_values[i] ??= new Value(owner, field.Property)).Publish(value);
                else
                    _values[i]?.Publish(null);
            }
        }
    }

    private sealed class Value(StyledElement owner, AvaloniaProperty property) : IObservable<object?>
    {
        private IObserver<object?>? _observer;
        private IDisposable? _binding;
        private object? _current;

        public void Publish(object? value)
        {
            if (value is null)
            {
                _binding?.Dispose();
                _binding = null;
                _current = null;
                return;
            }
            if (Equals(value, _current) && _binding is not null)
                return;
            _current = value;
            if (_binding is null)
                _binding = owner.Bind(property, this, BindingPriority.Style);
            else
                _observer?.OnNext(value);
        }

        public IDisposable Subscribe(IObserver<object?> observer)
        {
            _observer = observer;
            observer.OnNext(_current);
            return new Unsubscriber(this, observer);
        }

        private sealed class Unsubscriber(Value owner, IObserver<object?> observer) : IDisposable
        {
            public void Dispose()
            {
                if (ReferenceEquals(owner._observer, observer))
                    owner._observer = null;
            }
        }
    }
}
