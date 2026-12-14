// Fixed Compose Material3 ExpressiveMotionTokens.kt and StandardMotionTokens.kt.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
namespace Material3Expressive.Foundation.Motion;

/// <summary>Spring data for the baseline tokens and for components outside a Material theme.</summary>
public static class MotionScheme
{
    /// <summary>The default for Material3Expressive themes and unthemed fallbacks.</summary>
    public static class Expressive
    {
        public static SpringSpec DefaultSpatial { get; } = new(0.8, 380);
        public static SpringSpec FastSpatial { get; } = new(0.6, 800);
        public static SpringSpec SlowSpatial { get; } = new(0.8, 200);
        public static SpringSpec DefaultEffects { get; } = new(1.0, 1600);
        public static SpringSpec FastEffects { get; } = new(1.0, 3800);
        public static SpringSpec SlowEffects { get; } = new(1.0, 800);
    }

    /// <summary>The default for Compose MaterialTheme without an explicit motion scheme.</summary>
    public static class Standard
    {
        public static SpringSpec DefaultSpatial { get; } = new(0.9, 700);
        public static SpringSpec FastSpatial { get; } = new(0.9, 1400);
        public static SpringSpec SlowSpatial { get; } = new(0.9, 300);
        public static SpringSpec DefaultEffects { get; } = new(1.0, 1600);
        public static SpringSpec FastEffects { get; } = new(1.0, 3800);
        public static SpringSpec SlowEffects { get; } = new(1.0, 800);
    }
}
