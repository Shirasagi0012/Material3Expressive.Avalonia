using Avalonia.Controls;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Motion;

namespace ControlCatalog.Pages.Foundation;

public partial class MotionPage : UserControl
{
    public static SpringSpec<double> SpatialSpring { get; } = MotionScheme.Expressive.DefaultSpatial.ToAnimationSpec();
    public static SpringSpec<double> EffectsSpring { get; } = MotionScheme.Expressive.DefaultEffects.ToAnimationSpec();

    public MotionPage() => InitializeComponent();
}
