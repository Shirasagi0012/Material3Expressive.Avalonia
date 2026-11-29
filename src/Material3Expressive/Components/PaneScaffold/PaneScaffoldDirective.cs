// Material3 adaptive layout / PaneScaffoldDirective.kt. Apache-2.0.
using Avalonia;

namespace Material3Expressive.Components;

public enum HingePolicy { AvoidSeparating, AvoidOccluding, AlwaysAvoid, NeverAvoid }

/// <summary>Recommended partition counts, gaps, pane dimensions and hinge exclusions for an adaptive layout.</summary>
public sealed record PaneScaffoldDirective
{
    public static PaneScaffoldDirective Default { get; } = new();
    public int MaxHorizontalPartitions { get; init; } = 1;
    public double HorizontalPartitionSpacerSize { get; init; }
    public int MaxVerticalPartitions { get; init; } = 1;
    public double VerticalPartitionSpacerSize { get; init; }
    public double DefaultPanePreferredWidth { get; init; } = 360;
    public double DefaultPanePreferredHeight { get; init; } = 420;
    public bool ShouldAutoFocusCurrentDestination { get; init; } = true;
    public IReadOnlyList<Rect> ExcludedBounds
    {
        get;
        init => field = Array.AsReadOnly(value.ToArray());
    } = Array.Empty<Rect>();

    public static PaneScaffoldDirective Calculate(WindowAdaptiveInfo info, HingePolicy verticalHingePolicy = HingePolicy.AvoidSeparating)
    {
        var width = info.WindowSizeClass.WidthSizeClass;
        var horizontal = width switch
        {
            WindowWidthSizeClass.Compact or WindowWidthSizeClass.Medium => 1,
            WindowWidthSizeClass.Expanded => 2,
            _ => 3
        };
        var vertical = info.WindowPosture.IsTabletop || (horizontal == 1 && info.WindowSizeClass.HeightSizeClass == WindowHeightSizeClass.Expanded);
        return new PaneScaffoldDirective
        {
            MaxHorizontalPartitions = horizontal,
            HorizontalPartitionSpacerSize = horizontal > 1 ? 24 : 0,
            MaxVerticalPartitions = vertical ? 2 : 1,
            VerticalPartitionSpacerSize = vertical ? 24 : 0,
            DefaultPanePreferredWidth = horizontal == 3 ? 412 : Default.DefaultPanePreferredWidth,
            ExcludedBounds = verticalHingePolicy switch
            {
                HingePolicy.AvoidSeparating => info.WindowPosture.SeparatingVerticalHingeBounds,
                HingePolicy.AvoidOccluding => info.WindowPosture.OccludingVerticalHingeBounds,
                HingePolicy.AlwaysAvoid => info.WindowPosture.AllVerticalHingeBounds,
                _ => []
            }
        };
    }

    public static PaneScaffoldDirective CalculateWithTwoPanesOnMediumWidth(WindowAdaptiveInfo info,
        HingePolicy verticalHingePolicy = HingePolicy.AvoidSeparating)
    {
        var directive = Calculate(info, verticalHingePolicy);
        if (info.WindowSizeClass.WidthSizeClass != WindowWidthSizeClass.Medium) return directive;
        return directive with
        {
            MaxHorizontalPartitions = 2, HorizontalPartitionSpacerSize = 24,
            MaxVerticalPartitions = info.WindowPosture.IsTabletop ? directive.MaxVerticalPartitions : 1,
            VerticalPartitionSpacerSize = info.WindowPosture.IsTabletop ? directive.VerticalPartitionSpacerSize : 0
        };
    }

    // The upstream directive compares layout inputs, excluding the automatic focus request flag.
    public bool Equals(PaneScaffoldDirective? other) => ReferenceEquals(this, other) || other is not null &&
        MaxHorizontalPartitions == other.MaxHorizontalPartitions && HorizontalPartitionSpacerSize == other.HorizontalPartitionSpacerSize &&
        MaxVerticalPartitions == other.MaxVerticalPartitions && VerticalPartitionSpacerSize == other.VerticalPartitionSpacerSize &&
        DefaultPanePreferredWidth == other.DefaultPanePreferredWidth && DefaultPanePreferredHeight == other.DefaultPanePreferredHeight &&
        ExcludedBounds.SequenceEqual(other.ExcludedBounds);

    public override int GetHashCode()
    {
        var hash = new HashCode();
        hash.Add(MaxHorizontalPartitions);
        hash.Add(HorizontalPartitionSpacerSize);
        hash.Add(MaxVerticalPartitions);
        hash.Add(VerticalPartitionSpacerSize);
        hash.Add(DefaultPanePreferredWidth);
        hash.Add(DefaultPanePreferredHeight);
        foreach (var bounds in ExcludedBounds) hash.Add(bounds);
        return hash.ToHashCode();
    }
}
