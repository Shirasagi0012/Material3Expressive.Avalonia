using Avalonia;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>Chooses a finite rectangle animation from the current and destination bounds.</summary>
/// <remarks>Override Create for geometry-dependent paths. Replacing this policy affects the next
/// target change, not a run already in progress.</remarks>
public class BoundsTransform
{
    public IFiniteAnimationSpec<Rect> Spec { get; set; } = new SpringSpec<Rect>(
        stiffness: Spring.StiffnessMediumLow, visibilityThreshold: VisibilityThresholds.Rect);

    public virtual IFiniteAnimationSpec<Rect> Create(Rect initialBounds, Rect targetBounds) => Spec;
}
