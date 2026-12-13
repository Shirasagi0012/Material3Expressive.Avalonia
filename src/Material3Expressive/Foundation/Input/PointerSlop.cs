// Fixed desktop ComposeSceneMediator and Foundation DragGestureDetector.kt. Apache-2.0.
using Avalonia.Input;

namespace Material3Expressive.Foundation.Input;

internal static class PointerSlop
{
    internal const float Touch = 18;
    internal static float For(PointerType type) => type == PointerType.Mouse ? .125f : Touch;

    // One-axis detectors start on equality, even though the first remaining delta is zero.
    // Return the signed distance removed from the first move in the caller's units.
    internal static bool TryCross(PointerType type, double displacement, out double consumed, double density = 1)
    {
        var distance = For(type) * density;
        consumed = Math.CopySign(distance, displacement);
        return Math.Abs(displacement) >= distance;
    }
}
