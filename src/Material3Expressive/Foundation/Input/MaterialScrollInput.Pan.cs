using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Material3Expressive.Foundation.Input;

/// <summary>Phase of a trackpad scroll with an explicit end. Cancel never releases a fling.</summary>
public enum PanPhase { Begin, Update, End, Cancel }

/// <summary>Physical scroll displacement in DIP, positive toward the right or bottom,
/// and the input device's monotonic timestamp in milliseconds.</summary>
public readonly record struct PanSample(Vector Delta, ulong Timestamp);

public static partial class MaterialScrollInput
{
    internal static readonly RoutedEvent<PanEventArgs> PanEvent = RoutedEvent.Register<PanEventArgs>(
        "Pan", RoutingStrategies.Tunnel | RoutingStrategies.Bubble, typeof(MaterialScrollInput));

    internal sealed class PanEventArgs(int id, PanPhase phase, PanSample sample, IReadOnlyList<PanSample>? history)
        : RoutedEventArgs(PanEvent)
    {
        internal int Id => id;
        internal PanPhase Phase => phase;
        internal PanSample Sample => sample;
        internal IReadOnlyList<PanSample>? History => history;
    }

    /// <summary>Route a platform pan starting at the hit control. Keep the same target and id
    /// until End or Cancel. History contains preceding displacements, oldest first. Return true
    /// if a Material scroller accepted the input. Do not also forward the same input as wheel
    /// events or synthesize inertial deltas after End.</summary>
    public static bool RaisePan(Control target, int id, PanPhase phase, PanSample sample,
        IReadOnlyList<PanSample>? history = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (!Enum.IsDefined(phase)) throw new ArgumentOutOfRangeException(nameof(phase));
        var args = new PanEventArgs(id, phase, sample, history);
        target.RaiseEvent(args);
        return args.Handled;
    }
}
