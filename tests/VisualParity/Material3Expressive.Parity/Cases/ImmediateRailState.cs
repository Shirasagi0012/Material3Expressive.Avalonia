using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

// The page changes its navigation mode immediately. The rail still animates its own layout.
internal sealed class ImmediateRailState(WideNavigationRailValue initial) : IWideNavigationRailState
{
    public WideNavigationRailValue TargetValue { get; private set; } = initial;
    public WideNavigationRailValue CurrentValue => TargetValue;
    public bool IsAnimating => false;
    public event PropertyChangedEventHandler? PropertyChanged;

    public Task ExpandAsync(CancellationToken cancellationToken = default) =>
        SnapToAsync(WideNavigationRailValue.Expanded, cancellationToken);

    public Task CollapseAsync(CancellationToken cancellationToken = default) =>
        SnapToAsync(WideNavigationRailValue.Collapsed, cancellationToken);

    public Task ToggleAsync(CancellationToken cancellationToken = default) =>
        TargetValue == WideNavigationRailValue.Collapsed ? ExpandAsync(cancellationToken) : CollapseAsync(cancellationToken);

    public Task SnapToAsync(WideNavigationRailValue targetValue, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (targetValue != TargetValue)
        {
            TargetValue = targetValue;
            PropertyChanged?.Invoke(this, new(nameof(TargetValue)));
            PropertyChanged?.Invoke(this, new(nameof(CurrentValue)));
        }
        return Task.CompletedTask;
    }
}
