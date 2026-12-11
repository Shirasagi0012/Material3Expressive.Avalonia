// AndroidX internal/TextFieldImpl.kt, InputPhase and Transition<InputPhase>.
// Copyright The Android Open Source Project. Apache-2.0. Baseline: docs/upstream-baseline.json.
using Material3Expressive.Foundation.Motion;

namespace Material3Expressive.Components;

internal enum TextFieldPhase
{
    UnfocusedEmpty,
    Focused,
    UnfocusedNotEmpty,
}

internal static class TextFieldTransition
{
    internal static float LabelProgress(this TextFieldPhase phase, bool showExpandedLabel) =>
        phase == TextFieldPhase.UnfocusedEmpty && showExpandedLabel ? 0f : 1f;

    internal static float PlaceholderOpacity(this TextFieldPhase phase, bool showExpandedLabel) =>
        phase == TextFieldPhase.Focused || phase == TextFieldPhase.UnfocusedEmpty && !showExpandedLabel ? 1f : 0f;

    internal static SpringSpec PlaceholderAnimationTo(this TextFieldPhase from, TextFieldPhase to,
        SpringSpec fast, SpringSpec slow) => (from, to) switch
    {
        (TextFieldPhase.UnfocusedEmpty, TextFieldPhase.Focused) or
        (TextFieldPhase.UnfocusedNotEmpty, TextFieldPhase.UnfocusedEmpty) => slow,
        _ => fast,
    };

    internal static float AffixOpacity(this TextFieldPhase phase, bool showExpandedLabel) =>
        phase == TextFieldPhase.UnfocusedEmpty && showExpandedLabel ? 0f : 1f;
}
