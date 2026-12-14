using Avalonia.Controls;
using ComposeAnimation;

namespace Material3Expressive.Foundation.Motion;

/// <summary>One clock for a hoisted state, independent of each view's own effects.</summary>
internal sealed class StateAnimationHost(string label, bool allowWindowTransfer = false)
{
    // During detach a consumer's visual ancestors may already have gone away.
    // Keep the window it joined, and retain the current clock while any of its views remain.
    private readonly Dictionary<Control, TopLevel> _windows = [];
    internal IReadOnlyCollection<Control> Consumers => _windows.Keys;
    internal Control? Primary { get; private set; }
    internal AnimationChildScope? Scope { get; private set; }

    internal void Attach(Control owner)
    {
        var window = TopLevel.GetTopLevel(owner) ??
            throw new InvalidOperationException($"{label} needs a mounted consumer.");
        if (!allowWindowTransfer && Scope is not null && Scope.Host != window)
            throw new InvalidOperationException($"{label} requires a single window clock.");
        if (_windows.ContainsKey(owner)) return;
        Scope ??= AnimationScope.GetRoot(window).CreateChild(label);
        Primary ??= owner;
        _windows.Add(owner, window);
    }

    /// <returns>True when the previous window's last consumer left and its clock was released.</returns>
    internal bool Detach(Control owner)
    {
        if (!_windows.Remove(owner, out var window) || Primary != owner) return false;
        Primary = _windows.FirstOrDefault(pair => pair.Value == window).Key;
        if (Primary is not null) return false;

        var previous = Scope!;
        var next = _windows.FirstOrDefault();
        Primary = next.Key;
        Scope = Primary is null ? null : AnimationScope.GetRoot(next.Value).CreateChild(label);
        previous.Dispose();
        return true;
    }
}
