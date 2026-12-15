// Button.kt and BaselineButtonTokens.kt at the fixed Material3 baseline.
// Copyright The Android Open Source Project. Licensed under Apache-2.0.
using Avalonia;

namespace Material3Expressive.Components;

/// <summary>Padding for the single-shape Button overloads. Expressive sizes have separate token defaults.</summary>
public static class ButtonDefaults
{
    private const double Vertical = 8;
    private const double Leading = 24;
    private const double Trailing = 24;
    private const double TextHorizontal = 12;

    public static Thickness ContentPadding => new(Leading, Vertical, Trailing, Vertical);
    public static Thickness ButtonWithIconContentPadding => new(16, Vertical, Trailing, Vertical);
    public static Thickness TextButtonContentPadding => new(TextHorizontal, Vertical);
    public static Thickness TextButtonWithIconContentPadding => new(TextHorizontal, Vertical, 16, Vertical);
}
