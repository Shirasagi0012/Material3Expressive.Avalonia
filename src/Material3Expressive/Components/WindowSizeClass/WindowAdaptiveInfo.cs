// Fixed Material3 adaptive WindowAdaptiveInfo.kt, WindowSizeClassHelper.kt and Posture.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;

namespace Material3Expressive.Components;

/// <summary>Bounds are expressed in the window's client coordinates, in DIP.</summary>
public readonly record struct HingeInfo(Rect Bounds, bool IsFlat, bool IsVertical, bool IsSeparating, bool IsOccluding);

public sealed record WindowPosture
{
    public static WindowPosture Flat { get; } = new();
    public bool IsTabletop { get; }
    public IReadOnlyList<HingeInfo> Hinges { get; }

    public WindowPosture(bool isTabletop = false, IEnumerable<HingeInfo>? hinges = null)
    {
        IsTabletop = isTabletop;
        Hinges = Array.AsReadOnly(hinges?.ToArray() ?? []);
    }

    public IReadOnlyList<Rect> SeparatingVerticalHingeBounds => BoundsOf(h => h.IsVertical && h.IsSeparating);
    public IReadOnlyList<Rect> OccludingVerticalHingeBounds => BoundsOf(h => h.IsVertical && h.IsOccluding);
    public IReadOnlyList<Rect> AllVerticalHingeBounds => BoundsOf(h => h.IsVertical);
    public IReadOnlyList<Rect> SeparatingHorizontalHingeBounds => BoundsOf(h => !h.IsVertical && h.IsSeparating);
    public IReadOnlyList<Rect> OccludingHorizontalHingeBounds => BoundsOf(h => !h.IsVertical && h.IsOccluding);
    public IReadOnlyList<Rect> AllHorizontalHingeBounds => BoundsOf(h => !h.IsVertical);

    private Rect[] BoundsOf(Func<HingeInfo, bool> predicate) => Hinges.Where(predicate).Select(h => h.Bounds).ToArray();

    public bool Equals(WindowPosture? other) => ReferenceEquals(this, other) ||
        other is not null && IsTabletop == other.IsTabletop && Hinges.SequenceEqual(other.Hinges);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(IsTabletop);
        foreach (var hinge in Hinges) hash.Add(hinge);
        return hash.ToHashCode();
    }
}

/// <summary>Adaptive window classification and folding posture. Desktop windows default to a flat posture.</summary>
public sealed record WindowAdaptiveInfo(WindowSizeClass WindowSizeClass, WindowPosture WindowPosture)
{
    public static WindowAdaptiveInfo Calculate(TopLevel window, WindowPosture? posture = null, bool supportLargeWidths = true) =>
        CalculateFromSize(window.ClientSize, posture, supportLargeWidths);

    public static WindowAdaptiveInfo CalculateFromSize(Size size, WindowPosture? posture = null, bool supportLargeWidths = true) =>
        new(WindowSizeClass.CalculateFromSize(size, supportLargeWidths ? WindowSizeClass.AdaptiveWidths : null),
            posture ?? Components.WindowPosture.Flat);
}
