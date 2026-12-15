using Avalonia;

namespace ComposeAnimation.Runtime;

// A spring may cross the opposite edge. Keep the animation unconstrained,
// but only give non-negative slots to layout.
internal static class LayoutBounds
{
    private static bool Finite(Rect rect) =>
        double.IsFinite(rect.Left) && double.IsFinite(rect.Top) &&
        double.IsFinite(rect.Right) && double.IsFinite(rect.Bottom) &&
        double.IsFinite(rect.Width) && double.IsFinite(rect.Height);

    public static void CheckTarget(Rect target)
    {
        if (!Finite(target) || target.Width < 0 || target.Height < 0)
        {
            throw new ArgumentException("A layout target must be finite with non-negative dimensions.", nameof(target));
        }
    }

    public static void CheckSample(Rect sample)
    {
        if (!Finite(sample))
        {
            throw new InvalidOperationException("The bounds animation produced a non-finite sample.");
        }
    }

    public static Rect Display(Rect sample)
    {
        CheckSample(sample);
        return new Rect(sample.Position, new Size(Math.Max(0, sample.Width), Math.Max(0, sample.Height)));
    }
}
