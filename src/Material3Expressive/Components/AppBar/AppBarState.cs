/* Translated from AndroidX AppBar.kt, Copyright The Android Open Source Project.
 * Apache License 2.0. Fixed source: docs/upstream-baseline.json. */
using Avalonia;

namespace Material3Expressive.Components;

// AppBar.kt. The subtraction and division are Float operations in the
// state's own units. In particular the overlap is not abs(content) / range.
internal static class AppBarFractions
{
    internal static float Collapsed(float offset, float limit) => limit != 0 ? offset / limit : 0;

    internal static float Overlapped(float limit, float content, bool atStart) =>
        !atStart && content == 0 ? 1
        : limit != 0 ? 1 - Math.Clamp(limit + MathF.Abs(content), limit, 0) / limit
        : 0;

    internal static bool IsSettled(float fraction) => fraction is < .01f or 1;
    internal static float SnapTarget(float fraction, float limit) => fraction < .5f ? 0 : limit;
}

internal interface IHidingAppBarState
{
    float HeightOffsetLimit { get; }

    float HeightOffset { get; set; }

    float CollapsedFraction { get; }
}

/// <summary>Top bar offsets and velocities use physical pixels, as in Compose.</summary>
public sealed class TopAppBarState : AvaloniaObject, IHidingAppBarState
{
    public static readonly StyledProperty<float> HeightOffsetLimitProperty =
        AvaloniaProperty.Register<TopAppBarState, float>(nameof(HeightOffsetLimit), -float.MaxValue);
    public static readonly StyledProperty<float> HeightOffsetProperty =
        AvaloniaProperty.Register<TopAppBarState, float>(nameof(HeightOffset), coerce: (owner, value) =>
            CoerceOffset(owner, value));
    public static readonly StyledProperty<float> ContentOffsetProperty =
        AvaloniaProperty.Register<TopAppBarState, float>(nameof(ContentOffset));

    public TopAppBarState() : this(-float.MaxValue, 0, 0) { }

    public TopAppBarState(
        float initialHeightOffsetLimit = -float.MaxValue,
        float initialHeightOffset = 0,
        float initialContentOffset = 0)
    {
        HeightOffsetLimit = initialHeightOffsetLimit;
        // The upstream constructor retains the initial offset without coercing it.
        SetValue(HeightOffsetProperty, initialHeightOffset);
        ContentOffset = initialContentOffset;
        _initializing = false;
    }

    private bool _initializing = true;

    private static float CoerceOffset(AvaloniaObject owner, float value)
    {
        var state = (TopAppBarState)owner;
        return state._initializing ? value : Math.Clamp(value, state.HeightOffsetLimit, 0);
    }

    public float HeightOffsetLimit
    {
        get => GetValue(HeightOffsetLimitProperty);
        set => SetValue(HeightOffsetLimitProperty, value);
    }

    public float HeightOffset
    {
        get => GetValue(HeightOffsetProperty);
        set => SetValue(HeightOffsetProperty, value);
    }

    public float ContentOffset
    {
        get => GetValue(ContentOffsetProperty);
        set => SetValue(ContentOffsetProperty, value);
    }

    public float CollapsedFraction => AppBarFractions.Collapsed(HeightOffset, HeightOffsetLimit);

    internal static readonly StyledProperty<bool> IsScrollingContentAtStartProperty =
        AvaloniaProperty.Register<TopAppBarState, bool>(nameof(IsScrollingContentAtStart), true);
    internal bool IsScrollingContentAtStart
    {
        get => GetValue(IsScrollingContentAtStartProperty);
        set => SetValue(IsScrollingContentAtStartProperty, value);
    }
    public float OverlappedFraction =>
        AppBarFractions.Overlapped(HeightOffsetLimit, ContentOffset, IsScrollingContentAtStart);
}

/// <summary>Bottom bar offsets and velocities use physical pixels, as in Compose.</summary>
public sealed class BottomAppBarState : AvaloniaObject, IHidingAppBarState
{
    public static readonly StyledProperty<float> HeightOffsetLimitProperty =
        AvaloniaProperty.Register<BottomAppBarState, float>(nameof(HeightOffsetLimit), -float.MaxValue);
    public static readonly StyledProperty<float> HeightOffsetProperty =
        AvaloniaProperty.Register<BottomAppBarState, float>(nameof(HeightOffset), coerce: (owner, value) =>
            CoerceOffset(owner, value));
    public static readonly StyledProperty<float> ContentOffsetProperty =
        AvaloniaProperty.Register<BottomAppBarState, float>(nameof(ContentOffset));

    public BottomAppBarState() : this(-float.MaxValue, 0, 0) { }

    public BottomAppBarState(
        float initialHeightOffsetLimit = -float.MaxValue,
        float initialHeightOffset = 0,
        float initialContentOffset = 0)
    {
        HeightOffsetLimit = initialHeightOffsetLimit;
        SetValue(HeightOffsetProperty, initialHeightOffset);
        ContentOffset = initialContentOffset;
        _initializing = false;
    }

    private bool _initializing = true;

    private static float CoerceOffset(AvaloniaObject owner, float value)
    {
        var state = (BottomAppBarState)owner;
        return state._initializing ? value : Math.Clamp(value, state.HeightOffsetLimit, 0);
    }

    public float HeightOffsetLimit
    {
        get => GetValue(HeightOffsetLimitProperty);
        set => SetValue(HeightOffsetLimitProperty, value);
    }

    public float HeightOffset
    {
        get => GetValue(HeightOffsetProperty);
        set => SetValue(HeightOffsetProperty, value);
    }

    public float ContentOffset
    {
        get => GetValue(ContentOffsetProperty);
        set => SetValue(ContentOffsetProperty, value);
    }

    public float CollapsedFraction => AppBarFractions.Collapsed(HeightOffset, HeightOffsetLimit);
}
