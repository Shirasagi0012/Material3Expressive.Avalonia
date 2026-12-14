using Material3Expressive.Foundation.Motion;
using Avalonia.Media;
using Material3Expressive.Foundation.Tokens;

namespace Material3Expressive.Tokens;

public static partial class MaterialTokens
{
    public static partial class Comp
    {
        // SwitchDefaults.defaultSwitchColors, fixed SwitchTokens v0_210.
        public static class Switch
        {
            public static readonly MaterialTokenKey<Avalonia.Size> TrackSize = new("md.comp.switch.track-size");
            public static readonly MaterialTokenKey<double> TrackOutlineWidth = new("md.comp.switch.track-outline-width");
            public static readonly MaterialTokenKey<double> UnselectedHandleWidth = new("md.comp.switch.unselected-handle-width");
            public static readonly MaterialTokenKey<double> SelectedHandleWidth = new("md.comp.switch.selected-handle-width");
            public static readonly MaterialTokenKey<double> PressedHandleWidth = new("md.comp.switch.pressed-handle-width");
            public static readonly MaterialTokenKey<double> StateLayerSize = new("md.comp.switch.state-layer-size");
            public static readonly MaterialTokenKey<Avalonia.Thickness> ContentPadding = new("md.comp.switch.content-padding");
            public static readonly MaterialTokenKey<double> IconSize = new("md.comp.switch.icon-size");
            public static readonly MaterialTokenKey<SpringSpec> ThumbAnimation = new("md.comp.switch.thumb-animation");

            public static readonly MaterialTokenKey<Color> CheckedThumbColor = new("md.comp.switch.checked-thumb-color");
            public static readonly MaterialTokenKey<Color> CheckedTrackColor = new("md.comp.switch.checked-track-color");
            public static readonly MaterialTokenKey<Color> CheckedBorderColor = new("md.comp.switch.checked-border-color");
            public static readonly MaterialTokenKey<Color> CheckedIconColor = new("md.comp.switch.checked-icon-color");
            public static readonly MaterialTokenKey<Color> UncheckedThumbColor = new("md.comp.switch.unchecked-thumb-color");
            public static readonly MaterialTokenKey<Color> UncheckedTrackColor = new("md.comp.switch.unchecked-track-color");
            public static readonly MaterialTokenKey<Color> UncheckedBorderColor = new("md.comp.switch.unchecked-border-color");
            public static readonly MaterialTokenKey<Color> UncheckedIconColor = new("md.comp.switch.unchecked-icon-color");
            public static readonly MaterialTokenKey<Color> DisabledCheckedThumbColor = new("md.comp.switch.disabled-checked-thumb-color");
            public static readonly MaterialTokenKey<Color> DisabledCheckedTrackColor = new("md.comp.switch.disabled-checked-track-color");
            public static readonly MaterialTokenKey<Color> DisabledCheckedBorderColor = new("md.comp.switch.disabled-checked-border-color");
            public static readonly MaterialTokenKey<Color> DisabledCheckedIconColor = new("md.comp.switch.disabled-checked-icon-color");
            public static readonly MaterialTokenKey<Color> DisabledUncheckedThumbColor = new("md.comp.switch.disabled-unchecked-thumb-color");
            public static readonly MaterialTokenKey<Color> DisabledUncheckedTrackColor = new("md.comp.switch.disabled-unchecked-track-color");
            public static readonly MaterialTokenKey<Color> DisabledUncheckedBorderColor = new("md.comp.switch.disabled-unchecked-border-color");
            public static readonly MaterialTokenKey<Color> DisabledUncheckedIconColor = new("md.comp.switch.disabled-unchecked-icon-color");
        }
    }
}
