using Avalonia;
using Avalonia.Controls;
using ComposeAnimation;

namespace Material3Expressive.Foundation.Interaction;

// A remembered source is installed with the first composition. Between frames
// the old collector is still live. Replacement drops events sent to the new hot
// stream before the frame and applies only the last choice, including null.
internal sealed class FrameInteractionSource(Control owner, StyledProperty<MaterialInteractionSource?> property,
    Action<MaterialInteractionEvent>? collect, Action<MaterialInteractionController> replaced)
{
    private readonly MaterialInteractionController _controller = MaterialInteraction.GetOrCreate(owner);
    private MaterialInteractionSource? _local, _current;
    private IDisposable? _pending;
    private MaterialInteractionSource Requested => owner.GetValue(property) ?? (_local ??= new());

    internal void Attach()
    {
        if (_current is null) Connect();
    }

    private void Connect()
    {
        _current = Requested;
        _current.Interaction += collect;
        _controller.ConnectSource(_current);
    }

    internal void Detach()
    {
        _pending?.Dispose();
        _pending = null;
        if (_current is not { } previous) return;
        _current = null;
        previous.Interaction -= collect;
        _controller.ConnectSource(null);
    }

    internal void Update()
    {
        if (_current is null) return;
        if (ReferenceEquals(Requested, _current))
        {
            _pending?.Dispose();
            _pending = null;
            return;
        }
        if (TopLevel.GetTopLevel(owner) is not null)
            _pending ??= owner.ScheduleFrameCommit(Commit);
    }

    private void Commit()
    {
        _pending = null;
        if (_current is not { } previous || ReferenceEquals(previous, Requested)) return;

        // The old collector must see native cancellations. They can remove
        // the control or replace its template, ending this binding entirely.
        _controller.ConnectSource(null);
        if (!ReferenceEquals(previous, _current)) return;
        previous.Interaction -= collect;
        Connect();
        replaced(_controller);
    }
}
