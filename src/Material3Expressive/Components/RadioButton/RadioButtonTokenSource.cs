using System.Collections.Frozen;
using Avalonia.Styling;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

public sealed class RadioButtonTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.RadioButton.StateLayerSize] = 40d,
        [Comp.RadioButton.FocusRingCornerRadius] = new Avalonia.CornerRadius(12),
        [Comp.RadioButton.SelectedDotRadius] = 6d,
        [Comp.RadioButton.IndicatorSize] = 20.0,
        [Comp.RadioButton.IndicatorPadding] = new Avalonia.Thickness(2),
        [Comp.RadioButton.ContentPadding] = new Avalonia.Thickness(8, 0, 0, 0),
        [Comp.RadioButton.DotAnimation] = new TokenRef(Sys.Motion.Spring.SpatialFast),
        [Comp.RadioButton.ColorAnimation] = new TokenRef(Sys.Motion.Spring.EffectsDefault),
        [Comp.RadioButton.SelectedColor] = new TokenRef(Sys.Color.Primary),
        [Comp.RadioButton.UnselectedColor] = new TokenRef(Sys.Color.OnSurfaceVariant),
        [Comp.RadioButton.DisabledSelectedColor] = new WithAlpha(Sys.Color.OnSurface, 0.38),
        [Comp.RadioButton.DisabledUnselectedColor] = new WithAlpha(Sys.Color.OnSurface, 0.38),
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) => Values.TryGetValue(key, out value!);
    public event EventHandler? Changed { add { } remove { } }
}
