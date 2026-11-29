// ThreePaneScaffoldValue.kt, AdaptStrategy.kt and PaneAdaptedValue.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;

namespace Material3Expressive.Components;

public enum ThreePaneScaffoldRole { Primary, Secondary, Tertiary }

public abstract record PaneAdaptedValue
{
    private PaneAdaptedValue() { }
    private sealed record Simple(string Name) : PaneAdaptedValue;
    public static PaneAdaptedValue Hidden { get; } = new Simple(nameof(Hidden));
    public static PaneAdaptedValue Expanded { get; } = new Simple(nameof(Expanded));
    public sealed record Reflowed(ThreePaneScaffoldRole Under) : PaneAdaptedValue;
    /// <summary>Relative alignment in logical start/end coordinates.</summary>
    public sealed record Levitated(RelativePoint Alignment, Control? Scrim = null, DragToResizeState? DragToResizeState = null) : PaneAdaptedValue
    {
        public Levitated(RelativePoint alignment, Control? scrim) : this(alignment, scrim, null) { }
        public void Deconstruct(out RelativePoint alignment, out Control? scrim) => (alignment, scrim) = (Alignment, Scrim);
    }
}

public abstract record PaneAdaptStrategy
{
    private PaneAdaptStrategy() { }
    private sealed record HideStrategy : PaneAdaptStrategy;
    public static PaneAdaptStrategy Hide { get; } = new HideStrategy();
    public sealed record Reflow(ThreePaneScaffoldRole Under) : PaneAdaptStrategy;
    public sealed record Levitate(RelativePoint Alignment, Control? Scrim = null, DragToResizeState? DragToResizeState = null) : PaneAdaptStrategy
    {
        public Levitate() : this(RelativePoint.Center) { }
        public Levitate(RelativePoint alignment, Control? scrim) : this(alignment, scrim, null) { }
        public void Deconstruct(out RelativePoint alignment, out Control? scrim) => (alignment, scrim) = (Alignment, Scrim);
        public PaneAdaptStrategy OnlyIf(bool condition) => condition ? this : Hide;
        public PaneAdaptStrategy OnlyIfSinglePane(PaneScaffoldDirective directive) => OnlyIf(directive.MaxHorizontalPartitions == 1);
    }
}

public sealed record ThreePaneAdaptStrategies(PaneAdaptStrategy Primary, PaneAdaptStrategy Secondary, PaneAdaptStrategy Tertiary)
{
    public static ThreePaneAdaptStrategies ListDetail { get; } = new(PaneAdaptStrategy.Hide, PaneAdaptStrategy.Hide, PaneAdaptStrategy.Hide);
    public static ThreePaneAdaptStrategies Supporting { get; } = ListDetail with { Secondary = new PaneAdaptStrategy.Reflow(ThreePaneScaffoldRole.Primary) };

    public PaneAdaptStrategy this[ThreePaneScaffoldRole role] => role switch
    {
        ThreePaneScaffoldRole.Primary => Primary,
        ThreePaneScaffoldRole.Secondary => Secondary,
        ThreePaneScaffoldRole.Tertiary => Tertiary,
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };
}

public sealed record ThreePaneScaffoldValue(PaneAdaptedValue Primary, PaneAdaptedValue Secondary, PaneAdaptedValue Tertiary)
{
    internal ThreePaneScaffoldRole? CurrentDestination { get; private init; }
    public PaneAdaptedValue this[ThreePaneScaffoldRole role] => role switch
    {
        ThreePaneScaffoldRole.Primary => Primary,
        ThreePaneScaffoldRole.Secondary => Secondary,
        ThreePaneScaffoldRole.Tertiary => Tertiary,
        _ => throw new ArgumentOutOfRangeException(nameof(role))
    };

    public static ThreePaneScaffoldValue Calculate(PaneScaffoldDirective directive, ThreePaneAdaptStrategies strategies,
        ThreePaneScaffoldRole? currentDestination = null) =>
        Calculate(directive, strategies, currentDestination is { } role ? [role] : Array.Empty<ThreePaneScaffoldRole>());

    public static ThreePaneScaffoldValue Calculate(PaneScaffoldDirective directive, ThreePaneAdaptStrategies strategies,
        IReadOnlyList<ThreePaneScaffoldRole> destinationHistory)
    {
        var expandedCount = 0;
        var values = new PaneAdaptedValue?[3];
        var roles = Enum.GetValues<ThreePaneScaffoldRole>();
        var checkReflow = directive.MaxHorizontalPartitions == 1 && directive.MaxVerticalPartitions > 1 &&
            roles.Any(role => strategies[role] is PaneAdaptStrategy.Reflow);
        ThreePaneScaffoldRole? current = destinationHistory.Count > 0 ? destinationHistory[^1] : null;
        if (current is { } top && strategies[top] is PaneAdaptStrategy.Levitate floating)
            values[(int)top] = new PaneAdaptedValue.Levitated(floating.Alignment, floating.Scrim, floating.DragToResizeState);

        foreach (var role in destinationHistory.Reverse().Concat(roles))
        {
            var hasPartition = expandedCount < directive.MaxHorizontalPartitions;
            if (!hasPartition && !checkReflow) break;
            if (values[(int)role] is not null) continue;
            var reflow = checkReflow ? strategies[role] as PaneAdaptStrategy.Reflow : null;
            var anchor = reflow?.Under ?? role;
            // Only reflow requests inspect the anchor's existing value.
            var anchorValue = reflow is null ? null : values[(int)anchor];
            if (anchorValue is null)
            {
                if (strategies[anchor] is PaneAdaptStrategy.Levitate || !hasPartition) continue;
                values[(int)anchor] = PaneAdaptedValue.Expanded;
                expandedCount++;
            }
            else if (anchorValue != PaneAdaptedValue.Expanded) continue;

            if (reflow is not null)
            {
                values[(int)role] = new PaneAdaptedValue.Reflowed(anchor);
                checkReflow = false;
            }
        }
        return new(values[0] ?? PaneAdaptedValue.Hidden, values[1] ?? PaneAdaptedValue.Hidden, values[2] ?? PaneAdaptedValue.Hidden)
            { CurrentDestination = current };
    }

    internal bool IsInteractable(ThreePaneScaffoldRole role) => this[role] != PaneAdaptedValue.Hidden &&
        (this[role] is PaneAdaptedValue.Levitated || !(Primary is PaneAdaptedValue.Levitated { Scrim: not null } ||
            Secondary is PaneAdaptedValue.Levitated { Scrim: not null } || Tertiary is PaneAdaptedValue.Levitated { Scrim: not null }));

    public PaneExpansionStateKey PaneExpansionStateKey =>
        (Primary == PaneAdaptedValue.Expanded, Secondary == PaneAdaptedValue.Expanded, Tertiary == PaneAdaptedValue.Expanded) switch
        {
            (true, true, false) => PaneExpansionStateKey.PrimarySecondary,
            (true, false, true) => PaneExpansionStateKey.PrimaryTertiary,
            (false, true, true) => PaneExpansionStateKey.SecondaryTertiary,
            _ => PaneExpansionStateKey.Default
        };

    // A destination change in the same visible configuration is not a new transition target.
    public bool Equals(ThreePaneScaffoldValue? other) => ReferenceEquals(this, other) ||
        other is not null && Primary == other.Primary && Secondary == other.Secondary && Tertiary == other.Tertiary;
    public override int GetHashCode() => HashCode.Combine(Primary, Secondary, Tertiary);
}
