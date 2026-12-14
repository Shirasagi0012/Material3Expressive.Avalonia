using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Foundation.Motion;
using Material3Expressive.Foundation.Typography;
using Material3Expressive.Tokens;

namespace Material3Expressive.Foundation.Tokens;

// Every key is looked up from the consuming host, even when an ancestor supplied
// the reference. A broken nearest definition fails without exposing a value behind it.
internal readonly struct TokenResolver(IResourceHost host, ThemeVariant? theme)
{
    // An application alias should cost the same in a component as in a direct role.
    // Bound both direct redirects and recursive derivations, independently per branch.
    private const int MaxAliases = 4;
    private const int MaxDerivations = 4;

    public static bool TryResolve(IResourceHost host, MaterialTokenKey rootKey, ThemeVariant? theme, out object? value) =>
        new TokenResolver(host, theme).Resolve(rootKey, MaxDerivations, out value);

    private bool Resolve(MaterialTokenKey key, int remaining, out object? value)
    {
        value = null;
        if (remaining < 0) return false;
        for (var aliases = 0; aliases <= MaxAliases; aliases++)
        {
            if (!host.TryFindResource(key, theme, out var candidate))
                return false;

            switch (candidate)
            {
                case TokenRef reference:
                    key = reference.Key; continue;

                case WithAlpha withAlpha:
                    return TryEvaluateWithAlpha(withAlpha, remaining - 1, out value);

                case SpringSpec { IsReady: false }:
                    return false;

                case SpringSpecRef specRef:
                    return TryEvaluateSpringSpec(specRef, remaining - 1, out value);

                case TextStyleRef styleRef:
                    return TryEvaluateTextStyle(styleRef, remaining - 1, out value);

                case TextUnit unit:
                    var factorKey = unit.FontSize ?? MaterialTokens.Sys.TypeScale.FontScale;
                    if (!Resolve(factorKey, remaining - 1, out var factorValue)
                        || factorValue is not double factor || !double.IsFinite(factor) || factor <= 0)
                        return false;
                    var dip = unit.Value * factor;
                    if (!double.IsFinite(dip))
                        return false;
                    value = dip;
                    return true;

                default:
                    value = candidate;
                    return true;
            }
        }

        return false;
    }

    private bool TryEvaluateWithAlpha(WithAlpha withAlpha, int remaining, out object? value)
    {
        value = null;

        if (!Resolve(withAlpha.Color, remaining, out var colorValue) ||
            colorValue is not Color color)
            return false;

        double opacity;
        if (withAlpha.Opacity is { } opacityKey)
        {
            if (!Resolve(opacityKey, remaining, out var opacityValue) ||
                opacityValue is not double literal)
                return false;
            opacity = literal;
        }
        else
        {
            opacity = withAlpha.OpacityValue ?? 1.0;
        }

        if (!double.IsFinite(opacity)) return false;
        var alpha = (byte)Math.Round(Math.Clamp(opacity, 0.0, 1.0) * color.A);
        value = Color.FromArgb(alpha, color.R, color.G, color.B);
        return true;
    }

    private bool TryEvaluateTextStyle(TextStyleRef reference, int remaining, out object? value)
    {
        value = null;
        if (!Resolve(reference.Font, remaining, out var font) || font is not FontFamily family
            || !Resolve(reference.Size, remaining, out var size) || size is not double fontSize
            || !Resolve(reference.Weight, remaining, out var weight) || weight is not FontWeight fontWeight
            || !Resolve(reference.LetterSpacing, remaining, out var tracking) || tracking is not double letterSpacing
            || !Resolve(reference.LineHeight, remaining, out var height) || height is not double lineHeight)
            return false;
        value = new TextStyle
        {
            FontFamily = family, FontSize = fontSize, FontWeight = fontWeight,
            LetterSpacing = letterSpacing, LineHeight = lineHeight,
        };
        return true;
    }

    private bool TryEvaluateSpringSpec(SpringSpecRef specRef, int remaining, out object? value)
    {
        value = null;

        if (!Resolve(specRef.Damping, remaining, out var dampingValue) ||
            dampingValue is not double damping)
            return false;

        if (!Resolve(specRef.Stiffness, remaining, out var stiffnessValue) ||
            stiffnessValue is not double stiffness)
            return false;

        var spring = new SpringSpec(damping, stiffness,
            specRef.VisibilityThreshold ?? SpringSpec.DefaultVisibilityThreshold);
        if (!spring.IsReady) return false;
        value = spring;
        return true;
    }
}
