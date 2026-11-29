// Fixed adaptive-navigation3 ListDetailSceneStrategy.kt, SupportingPaneSceneStrategy.kt
// and ThreePaneScaffoldScene.kt. Apache-2.0.
using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Components;

public enum PaneSceneLayout { ListDetail, Supporting }

/// <summary>Marks an entry as belonging to a role and a group of related destinations.</summary>
public sealed record PaneSceneDestination(Role Role, object? SceneKey = null);

/// <summary>One application-owned back stack entry. Content is created when its pane needs it.</summary>
public sealed record PaneSceneEntry(object ContentKey, Func<Control> CreateContent)
{
    public PaneSceneDestination? ListDetailPane { get; init; }
    public PaneSceneDestination? SupportingPane { get; init; }
    public Func<Control>? DetailPlaceholder { get; init; }
    public double PreferredWidth { get; init; } = double.NaN;
    public double PreferredHeight { get; init; } = double.NaN;
    public double PreferredWidthProportion { get; init; } = double.NaN;
    public double PreferredHeightProportion { get; init; } = double.NaN;
    public EnterTransition? EnterTransition { get; init; }
    public ExitTransition? ExitTransition { get; init; }
    public IFiniteAnimationSpec<Rect>? BoundsAnimationSpec { get; init; }
}

/// <summary>Selects the entries displayed together in a Material adaptive scene.</summary>
public sealed record PaneSceneStrategy(PaneSceneLayout Layout)
{
    public PaneScaffoldDirective Directive { get; init; } = PaneScaffoldDirective.Default;
    public ThreePaneAdaptStrategies AdaptStrategies { get; init; } = Layout == PaneSceneLayout.ListDetail
        ? ThreePaneAdaptStrategies.ListDetail : ThreePaneAdaptStrategies.Supporting;
    public bool ShouldHandleSinglePaneLayout { get; init; }
    public BackNavigationBehavior BackBehavior { get; init; } = BackNavigationBehavior.PopUntilScaffoldValueChange;

    internal PaneSceneDestination? Destination(PaneSceneEntry entry) =>
        Layout == PaneSceneLayout.ListDetail ? entry.ListDetailPane : entry.SupportingPane;

    public ThreePaneScaffoldScene? CalculateScene(IReadOnlyList<PaneSceneEntry> backStack)
    {
        if (backStack.Count == 0 || Destination(backStack[^1]) is not { } last) return null;
        var indices = new List<int>();
        Func<Control>? placeholder = null;
        for (var i = backStack.Count - 1; i >= 0; i--)
        {
            var entry = backStack[i];
            if (Destination(entry) is not { } destination) break;
            if (!Equals(destination.SceneKey, last.SceneKey)) continue;
            indices.Add(i);
            if (Layout == PaneSceneLayout.ListDetail && destination.Role == Role.Secondary)
                placeholder = entry.DetailPlaceholder;
        }
        indices.Reverse();
        var entries = indices.Select(i => backStack[i]).ToImmutableArray();
        var history = entries.Select(entry => new ThreePaneScaffoldDestinationItem<object>(Destination(entry)!.Role, entry.ContentKey)).ToArray();
        ThreePaneScaffoldValue Calculate(int index) => ThreePaneScaffoldValue.Calculate(Directive, AdaptStrategies,
            history.Take(index + 1).Select(item => item.Pane).ToArray());
        var current = Calculate(history.Length - 1);
        var count = Enum.GetValues<Role>().Count(role => current[role] != PaneAdaptedValue.Hidden);
        if (count == 0 || (count == 1 && !ShouldHandleSinglePaneLayout)) return null;

        var relative = ThreePaneNavigation.PreviousIndex(history, BackBehavior, current, Calculate);
        var previousIndex = relative < 0 ? indices[0] - 1 : indices[relative];
        ThreePaneScaffoldValue? previous = null;
        // A foreign scene between two matching entries takes precedence on the way back.
        for (var i = indices.Count - 1; i >= 0; i--)
        {
            if (indices[i] == previousIndex)
            {
                previous = Calculate(relative);
                break;
            }
            if (i > 0 && indices[i - 1] < indices[i] - 1)
            {
                previousIndex = indices[i] - 1;
                break;
            }
        }
        return new(this, last.SceneKey, entries, backStack.Take(previousIndex + 1).ToImmutableArray(),
            backStack.Count - previousIndex - 1, current, previous, placeholder);
    }
}

/// <summary>A snapshot of the chosen scene and the application back stack after one back action.</summary>
public sealed class ThreePaneScaffoldScene
{
    internal ThreePaneScaffoldScene(PaneSceneStrategy strategy, object? key, ImmutableArray<PaneSceneEntry> entries,
        ImmutableArray<PaneSceneEntry> previousEntries, int popCount, ThreePaneScaffoldValue current,
        ThreePaneScaffoldValue? previous, Func<Control>? detailPlaceholder)
    {
        Strategy = strategy;
        Key = key;
        Entries = entries;
        PreviousEntries = previousEntries;
        PopCount = popCount;
        ScaffoldValue = current;
        PreviousScaffoldValue = previous;
        DetailPlaceholder = detailPlaceholder;
    }

    public PaneSceneStrategy Strategy { get; }
    public object? Key { get; }
    public ImmutableArray<PaneSceneEntry> Entries { get; }
    public ImmutableArray<PaneSceneEntry> PreviousEntries { get; }
    public int PopCount { get; }
    public ThreePaneScaffoldValue ScaffoldValue { get; }
    public ThreePaneScaffoldValue? PreviousScaffoldValue { get; }
    internal Func<Control>? DetailPlaceholder { get; }
    public PaneSceneEntry? GetEntry(Role role) => Entries.LastOrDefault(entry => Strategy.Destination(entry)!.Role == role);
}
