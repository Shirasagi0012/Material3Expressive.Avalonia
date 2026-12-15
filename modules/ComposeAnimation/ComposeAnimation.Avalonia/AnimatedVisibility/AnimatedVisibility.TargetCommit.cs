using Avalonia;

namespace ComposeAnimation;

public partial class AnimatedVisibility
{
    public static readonly StyledProperty<AnimationCommitPhase> TargetCommitPhaseProperty =
        AvaloniaProperty.Register<AnimatedVisibility, AnimationCommitPhase>(nameof(TargetCommitPhase));

    /// <summary>Controls commits of the local Visible target. External Source transitions retain their own timing.</summary>
    public AnimationCommitPhase TargetCommitPhase
    {
        get => GetValue(TargetCommitPhaseProperty);
        set => SetValue(TargetCommitPhaseProperty, value);
    }

    private FrameTarget<bool>? _targetCommit;

    // Returns true while the requested local target belongs to a future frame commit.
    private bool UpdateVisibleTarget()
    {
        if (Source is not null || _visibilityConnection is not { } connection)
        { _targetCommit?.Cancel(); return false; }
        if (TargetCommitPhase != AnimationCommitPhase.AfterFrame || !_attached || !IsVisible)
        {
            _targetCommit?.Cancel();
            connection.Transition.UpdateTarget(Visible);
            return false;
        }
        if (connection.Transition.TargetState == Visible && _targetCommit?.Captured != true)
        { _targetCommit?.Cancel(); return false; }

        _targetCommit ??= new(CommitVisible, RejectTarget);
        _targetCommit.Schedule(AnimationScope.Get(this), Visible);
        SetAndRaise(IsIdleProperty, ref _isIdle, false);
        return true;
    }

    private void CommitVisible(bool visible)
    {
        _visibilityConnection!.Transition.UpdateTarget(visible);
        SynchronizePresentation();
    }

    private void RejectTarget(Exception error, bool report)
    {
        _failed = true;
        DisconnectVisibilitySource();
        if (report) AnimationScope.ReportError(this, error);
    }
}
