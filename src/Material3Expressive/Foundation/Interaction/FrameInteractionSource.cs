using Avalonia;
using Avalonia.Controls;
using ComposeAnimation;

namespace Material3Expressive.Foundation.Interaction;

// A remembered source is installed with the first composition. Between frames
// the old collector is still live. Replacement drops events sent to the new hot
// stream before the frame and applies only the last choice, including null.
internal sealed class FrameInteractionSource(Control owner, StyledProperty<MaterialInteractionSource?> property,
    Action<MaterialInteractionSource?, MaterialInteractionSource?> change)
{
    private MaterialInteractionSource? _local, _current;
    private IDisposable? _pending;
    private MaterialInteractionSource Requested => owner.GetValue(property) ?? (_local ??= new());

    internal void Attach() => Commit(Requested);
    internal void Detach() => Commit(null);

    internal void Update()
    {
        if (_current is null) return;
        if (ReferenceEquals(Requested, _current))
        {
            _pending?.Dispose();
            _pending = null;
            return;
        }
        _pending ??= AnimationScope.Get(owner).ScheduleFrameCommit(() => Commit(Requested));
    }

    private void Commit(MaterialInteractionSource? source)
    {
        _pending?.Dispose();
        _pending = null;
        if (ReferenceEquals(_current, source)) return;
        var previous = _current;
        _current = source;
        change(previous, source);
    }
}
