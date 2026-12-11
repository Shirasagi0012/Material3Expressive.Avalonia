using Material3Expressive.Components;
using Material3Expressive.Foundation.Motion;
using Xunit;
using static Material3Expressive.Components.TextFieldPhase;

namespace Material3Expressive.Tests;

public class TextFieldTransitionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void CommonDecorationTargetsDependOnPhaseAndExpandedLabel(bool showExpandedLabel)
    {
        var empty = showExpandedLabel ? 0f : 1f;
        Assert.Equal((empty, empty, empty), Targets(UnfocusedEmpty));
        Assert.Equal((1f, 1f, 1f), Targets(Focused));
        Assert.Equal((1f, 0f, 1f), Targets(UnfocusedNotEmpty));

        (float Label, float Placeholder, float Affix) Targets(TextFieldPhase phase) =>
            (phase.LabelProgress(showExpandedLabel), phase.PlaceholderOpacity(showExpandedLabel),
                phase.AffixOpacity(showExpandedLabel));
    }

    [Fact]
    public void OnlyTwoDirectedTransitionsUseSlowPlaceholderEffects()
    {
        var fast = new SpringSpec(1, 1000);
        var slow = new SpringSpec(1, 100);
        Assert.Equal((fast, slow, fast), From(UnfocusedEmpty));
        Assert.Equal((fast, fast, fast), From(Focused));
        Assert.Equal((slow, fast, fast), From(UnfocusedNotEmpty));

        (SpringSpec Empty, SpringSpec Focus, SpringSpec NotEmpty) From(TextFieldPhase phase) =>
            (phase.PlaceholderAnimationTo(UnfocusedEmpty, fast, slow),
                phase.PlaceholderAnimationTo(Focused, fast, slow),
                phase.PlaceholderAnimationTo(UnfocusedNotEmpty, fast, slow));
    }
}
