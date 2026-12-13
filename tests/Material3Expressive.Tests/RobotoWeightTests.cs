using Avalonia.Headless.XUnit;
using Avalonia.Media;
using MaterialTypography.Roboto;
using Xunit;

namespace Material3Expressive.Tests;

public class RobotoWeightTests
{
    [AvaloniaFact]
    public void EmbeddedFacesFollowComposeFontMatcherAcrossTheAnimatedRange()
    {
        using var collection = new RobotoFontCollection();
        // FontMatcher.kt searches upwards to 500 for 401..499 and upwards
        // from the requested weight for 501..699. These are physical faces.
        foreach (var (request, expected) in new[]
        {
            (400, 400), (401, 500), (450, 500), (499, 500), (500, 500),
            (501, 700), (600, 700), (700, 700), (900, 700), (300, 400)
        })
        {
            Assert.True(collection.TryGetGlyphTypeface("Roboto", FontStyle.Normal, (FontWeight)request,
                FontStretch.Normal, out var face));
            Assert.Equal(expected, (int)face.Weight);
        }
    }
}
