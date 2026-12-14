using Material3Expressive.Foundation.Motion;
using Avalonia.Media;
using Material3Expressive.Foundation.Tokens;

namespace Material3Expressive.Tokens;

public static partial class MaterialTokens
{
    public static partial class Comp
    {
        // RadioButtonDefaults.defaultRadioButtonColors, fixed RadioButtonTokens v0_117.
        public static class RadioButton
        {
            public static readonly MaterialTokenKey<double> StateLayerSize = new("md.comp.radiobutton.state-layer-size");
            public static readonly MaterialTokenKey<Avalonia.CornerRadius> FocusRingCornerRadius = new("md.comp.radiobutton.focus-ring-corner-radius");
            public static readonly MaterialTokenKey<double> SelectedDotRadius = new("md.comp.radiobutton.selected-dot-radius");
            public static readonly MaterialTokenKey<double> IndicatorSize = new("md.comp.radiobutton.indicator-size");
            public static readonly MaterialTokenKey<Avalonia.Thickness> IndicatorPadding = new("md.comp.radiobutton.indicator-padding");
            public static readonly MaterialTokenKey<Avalonia.Thickness> ContentPadding = new("md.comp.radiobutton.content-padding");
            public static readonly MaterialTokenKey<SpringSpec> DotAnimation = new("md.comp.radiobutton.dot-animation");
            public static readonly MaterialTokenKey<SpringSpec> ColorAnimation = new("md.comp.radiobutton.color-animation");

            public static readonly MaterialTokenKey<Color> SelectedColor = new("md.comp.radio-button.selected-color");
            public static readonly MaterialTokenKey<Color> UnselectedColor = new("md.comp.radio-button.unselected-color");
            public static readonly MaterialTokenKey<Color> DisabledSelectedColor = new("md.comp.radio-button.disabled-selected-color");
            public static readonly MaterialTokenKey<Color> DisabledUnselectedColor = new("md.comp.radio-button.disabled-unselected-color");
        }
    }
}
