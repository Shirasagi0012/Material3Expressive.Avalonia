// Fixed ThreePaneScaffoldNavigator.kt / BackNavigationBehavior.kt. Apache-2.0.
using System.ComponentModel;

namespace Material3Expressive.Components;

public enum BackNavigationBehavior { PopLatest, PopUntilScaffoldValueChange, PopUntilCurrentDestinationChange, PopUntilContentChange }
public sealed record ThreePaneScaffoldDestinationItem<T>(ThreePaneScaffoldRole Pane, T? ContentKey = default);

public sealed class ThreePaneScaffoldNavigator<T> : INotifyPropertyChanged
{
    private readonly List<ThreePaneScaffoldDestinationItem<T>> _history;
    private PaneScaffoldDirective _directive;
    private ThreePaneAdaptStrategies _strategies;
    private bool _historyAware;
    private const BackNavigationBehavior DefaultBack = BackNavigationBehavior.PopUntilScaffoldValueChange;
    public event PropertyChangedEventHandler? PropertyChanged;
    public ThreePaneScaffoldDestinationItem<T>? CurrentDestination => _history.LastOrDefault();
    public ThreePaneScaffoldValue ScaffoldValue { get; private set; }
    public MutableThreePaneScaffoldState ScaffoldState { get; }

    public PaneScaffoldDirective ScaffoldDirective
    {
        get => _directive;
        set { if (_directive == value) return; _directive = value; Reconfigure(nameof(ScaffoldDirective)); }
    }
    public ThreePaneAdaptStrategies AdaptStrategies
    {
        get => _strategies;
        set { if (_strategies == value) return; _strategies = value; Reconfigure(nameof(AdaptStrategies)); }
    }
    public bool IsDestinationHistoryAware
    {
        get => _historyAware;
        set { if (_historyAware == value) return; _historyAware = value; Reconfigure(nameof(IsDestinationHistoryAware)); }
    }

    public ThreePaneScaffoldNavigator(PaneScaffoldDirective directive, ThreePaneAdaptStrategies strategies,
        IEnumerable<ThreePaneScaffoldDestinationItem<T>> initialDestinationHistory, bool isDestinationHistoryAware = true)
    {
        (_directive, _strategies, _historyAware) = (directive, strategies, isDestinationHistoryAware);
        _history = initialDestinationHistory.ToList();
        ScaffoldValue = Calculate(_history.Count - 1);
        ScaffoldState = new(ScaffoldValue);
    }

    public static ThreePaneScaffoldNavigator<T> ListDetail(PaneScaffoldDirective? directive = null) =>
        new(directive ?? PaneScaffoldDirective.Default, ThreePaneAdaptStrategies.ListDetail, [new(ThreePaneScaffoldRole.Secondary)]);
    public static ThreePaneScaffoldNavigator<T> Supporting(PaneScaffoldDirective? directive = null) =>
        new(directive ?? PaneScaffoldDirective.Default, ThreePaneAdaptStrategies.Supporting, [new(ThreePaneScaffoldRole.Primary)]);

    public ThreePaneScaffoldDestinationItem<T>[] Save() => _history.ToArray();

    private ThreePaneScaffoldValue Calculate(int index) =>
        index < 0 || !_historyAware
            ? ThreePaneScaffoldValue.Calculate(_directive, _strategies, index >= 0 ? _history[index].Pane : null)
            : ThreePaneScaffoldValue.Calculate(_directive, _strategies, _history.Take(index + 1).Select(d => d.Pane).ToArray());

    private void RefreshValue()
    {
        var value = Calculate(_history.Count - 1);
        var changed = value != ScaffoldValue;
        ScaffoldValue = value;
        if (changed) PropertyChanged?.Invoke(this, new(nameof(ScaffoldValue)));
    }

    private void Reconfigure(string property)
    {
        RefreshValue();
        if (ScaffoldState.TargetState != ScaffoldValue) _ = ScaffoldState.SnapToAsync(ScaffoldValue);
        PropertyChanged?.Invoke(this, new(property));
    }

    private int PreviousIndex(BackNavigationBehavior behavior) =>
        ThreePaneNavigation.PreviousIndex(_history, behavior, ScaffoldValue, Calculate);

    public bool CanNavigateBack(BackNavigationBehavior behavior = DefaultBack) => PreviousIndex(behavior) >= 0;
    public ThreePaneScaffoldValue PeekPreviousScaffoldValue(BackNavigationBehavior behavior = DefaultBack)
    {
        var index = PreviousIndex(behavior);
        return index >= 0 ? Calculate(index) : ScaffoldValue;
    }

    private Task PublishNavigation(CancellationToken token)
    {
        RefreshValue();
        PropertyChanged?.Invoke(this, new(nameof(CurrentDestination)));
        return ScaffoldState.AnimateToAsync(ScaffoldValue, cancellationToken: token);
    }

    public Task NavigateToAsync(ThreePaneScaffoldRole pane, T? contentKey = default, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _history.Add(new(pane, contentKey));
        return PublishNavigation(cancellationToken);
    }

    public async Task<bool> NavigateBackAsync(BackNavigationBehavior behavior = DefaultBack, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var previous = PreviousIndex(behavior);
        _history.RemoveRange(previous + 1, _history.Count - previous - 1);
        await PublishNavigation(cancellationToken);
        return previous >= 0;
    }

    public Task SeekBackAsync(float fraction = 1, BackNavigationBehavior behavior = DefaultBack, CancellationToken cancellationToken = default) =>
        fraction == 0 ? ScaffoldState.AnimateToAsync(ScaffoldValue, cancellationToken: cancellationToken) :
            ScaffoldState.SeekToAsync(fraction, PeekPreviousScaffoldValue(behavior), true, cancellationToken);
}

internal static class ThreePaneNavigation
{
    internal static int PreviousIndex<T>(IReadOnlyList<ThreePaneScaffoldDestinationItem<T>> history,
        BackNavigationBehavior behavior, ThreePaneScaffoldValue value, Func<int, ThreePaneScaffoldValue> calculate)
    {
        for (var i = history.Count - 2; i >= 0; i--)
        {
            var previous = history[i];
            var current = history[^1];
            var matches = behavior switch
            {
                BackNavigationBehavior.PopLatest => true,
                BackNavigationBehavior.PopUntilCurrentDestinationChange => previous.Pane != current.Pane,
                BackNavigationBehavior.PopUntilContentChange => !EqualityComparer<T?>.Default.Equals(previous.ContentKey, current.ContentKey) ||
                    calculate(i) != value,
                BackNavigationBehavior.PopUntilScaffoldValueChange => calculate(i) != value,
                _ => throw new ArgumentOutOfRangeException(nameof(behavior))
            };
            if (matches) return i;
        }
        return -1;
    }
}
