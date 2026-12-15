// Material3 internal/BackHandler.kt: PredictiveBack.transform, pinned AndroidX and Core.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using ComposeAnimation.Runtime;

namespace Material3Expressive.Foundation.Input;

internal static class PredictiveBack
{
    private static readonly CubicBezierEasing Easing = new(.1f, .1f, 0f, 1f);

    internal static float Transform(float progress)
    {
        if (!float.IsFinite(progress) || progress is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(progress));
        return (float)Easing.Ease(progress);
    }
}
