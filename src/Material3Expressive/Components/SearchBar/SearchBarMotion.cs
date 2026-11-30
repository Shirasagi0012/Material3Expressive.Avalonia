using System.Globalization;
using Avalonia;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Layout;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Motion;

namespace Material3Expressive.Components;

internal sealed class SearchBarMotion(bool entering) : IMultiValueConverter
{
    public static IValueConverter GapPadding { get; } = new FuncValueConverter<double, Thickness>(gap => new Thickness(0, gap, 0, 0));
    public static IMultiValueConverter ResultsVisible { get; } = new FuncMultiValueConverter<object?, bool>(values =>
    {
        var items = values.ToArray();
        return items.Length == 2 && items[0] is float progress && progress > .1f && items[1] is SearchBarValue.Expanded;
    });
    public static IMultiValueConverter Present { get; } = new FuncMultiValueConverter<object?, object?>(
        values => { var items = values.ToArray(); return items.Length == 2 && items[0] is true ? items[1] : null; });
    public static IMultiValueConverter Enter { get; } = new SearchBarMotion(true);
    public static IMultiValueConverter Exit { get; } = new SearchBarMotion(false);
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count != 3 || values[0] is not TimeSpan duration || values[1] is not TimeSpan delay || values[2] is not DockedSearchBar owner ||
            duration < TimeSpan.Zero || delay < TimeSpan.Zero) return BindingOperations.DoNothing;
        var easing = entering ? new CubicBezierEasing(.05, .7, .1, 1) : new CubicBezierEasing(0, 1, 0, 1);
        // expandVertically / shrinkVertically use the default Bottom alignment upstream.
        // Reuse the same transition engine so reversal retains its active effects and velocity.
        var size = new DockedSizeSpec(new TweenSpec<float>(duration, delay, easing), owner);
        return entering
            ? new FadeIn { Spec = new TweenSpec<double>(duration, delay, easing) }
                + new ExpandVertically { Spec = size }
            : (object)(new FadeOut { Spec = new TweenSpec<double>(duration, delay, easing) }
                + new ShrinkVertically { Spec = size });
    }

    // Compose animates IntSize; each sampled height is rounded in physical pixels before layout.
    private sealed class DockedSizeSpec(IFiniteAnimationSpec<float> source, DockedSearchBar owner) : IFiniteAnimationSpec<Size>
    {
        public IVectorizedFiniteAnimationSpec Vectorize(ITwoWayConverter<Size> converter) =>
            new PixelVectorAnimation(source, LayoutHelper.GetLayoutScale(owner));
    }
}
