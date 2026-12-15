using System.Diagnostics.CodeAnalysis;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Fonts;

namespace MaterialTypography.Roboto;

public class RobotoFontCollection : EmbeddedFontCollection
{
    public const string CollectionUri = "fonts:Roboto";
    public const string FamilyUri = "fonts:Roboto#Roboto";
    
    public RobotoFontCollection() : base(new Uri(CollectionUri, UriKind.Absolute), new Uri("avares://MaterialTypography.Roboto/Assets", UriKind.Absolute))
    {
    }

    public override bool TryGetGlyphTypeface(string familyName, FontStyle style, FontWeight weight,
        FontStretch stretch, [NotNullWhen(true)] out GlyphTypeface? glyphTypeface)
    {
        // Fixed Compose FontMatcher.kt for the three packaged static faces.
        // Avalonia's nearest-match search can otherwise turn weight 499 into Bold.
        if (string.Equals(familyName, "Roboto", StringComparison.OrdinalIgnoreCase))
            weight = (int)weight switch
            {
                <= 400 => FontWeight.Normal,
                <= 500 => FontWeight.Medium,
                _ => FontWeight.Bold
            };
        return base.TryGetGlyphTypeface(familyName, style, weight, stretch, out glyphTypeface);
    }
}

public static class AppBuilderExtensions
{
    public static AppBuilder WithRobotoFont(this AppBuilder builder)
        => builder.ConfigureFonts(manager =>
        {
            manager.AddFontCollection(new RobotoFontCollection());
        });
}
