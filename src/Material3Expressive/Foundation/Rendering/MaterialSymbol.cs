using Avalonia;
using MaterialSymbols.Avalonia;

namespace Material3Expressive.Foundation.Rendering;

/// <summary>
/// The Material 3 Expressive symbol control: the MaterialSymbols.Avalonia module's
/// <see cref="MaterialSymbols.Avalonia.MaterialSymbol"/>, defaulting to the Rounded family —
/// Material 3 Expressive's first-party icon style.
/// </summary>
/// <remarks>
/// The control, the variable-font render stack and the axis-resolution behaviour all live in the
/// MaterialSymbols.Avalonia module; this subclass uses the slot's <see cref="MaterialSymbol.DefaultSizeProperty"/>
/// for measurement and defaults to <see cref="IconStyle.Rounded"/>. The Rounded family still has to be registered — call
/// <c>UseRoundedSymbols()</c> on the <c>AppBuilder</c> during application setup.
/// </remarks>
public class MaterialSymbol : MaterialSymbols.Avalonia.MaterialSymbol
{
    /// <summary>Inheritable slot hint. Auto (NaN) lets the symbol use its theme size.</summary>
    public static readonly AttachedProperty<double> DefaultSizeProperty =
        AvaloniaProperty.RegisterAttached<MaterialSymbol, StyledElement, double>(
            "DefaultSize", double.NaN, inherits: true,
            validate: value => double.IsNaN(value) || double.IsFinite(value) && value >= 0);

    internal static readonly StyledProperty<double> StandaloneSizeProperty =
        AvaloniaProperty.Register<MaterialSymbol, double>(nameof(StandaloneSize), 24d);
    internal double StandaloneSize { get => GetValue(StandaloneSizeProperty); set => SetValue(StandaloneSizeProperty, value); }

    static MaterialSymbol()
    {
        StyleProperty.OverrideMetadata<MaterialSymbol>(
            new StyledPropertyMetadata<IconStyle>(IconStyle.Rounded));
        AffectsMeasure<MaterialSymbol>(DefaultSizeProperty, StandaloneSizeProperty);
    }

    /// <summary>Returns the effective hint, resolving an automatic slot to the symbol's theme size.</summary>
    public static double GetDefaultSize(StyledElement element)
    {
        // The default must be distinct from a slot explicitly setting 24 DIP.
        // Both installing and clearing that hint must trigger a new measure.
        var hint = element.GetValue(DefaultSizeProperty);
        if (!double.IsNaN(hint)) return hint;
        return element is MaterialSymbol symbol ? symbol.StandaloneSize : DefaultSize;
    }

    public static void SetDefaultSize(StyledElement element, double value) => element.SetValue(DefaultSizeProperty, value);

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = GetDefaultSize(this);
        var side = Math.Min(Math.Min(availableSize.Width, availableSize.Height), size);
        return new Size(side, side);
    }
}
