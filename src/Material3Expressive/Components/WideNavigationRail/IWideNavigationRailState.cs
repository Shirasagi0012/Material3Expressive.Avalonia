using System.ComponentModel;

namespace Material3Expressive.Components;

/// <summary>Hoisted expansion state for a wide or modal wide navigation rail.</summary>
/// <remarks>Publish property changes on the UI thread. The rail lays out its items for
/// TargetValue. External implementations own their motion and observe caller cancellation.</remarks>
public interface IWideNavigationRailState : INotifyPropertyChanged
{
    WideNavigationRailValue CurrentValue { get; }
    WideNavigationRailValue TargetValue { get; }
    bool IsAnimating { get; }
    Task ExpandAsync(CancellationToken cancellationToken = default);
    Task CollapseAsync(CancellationToken cancellationToken = default);
    Task ToggleAsync(CancellationToken cancellationToken = default);
    Task SnapToAsync(WideNavigationRailValue targetValue, CancellationToken cancellationToken = default);
}
