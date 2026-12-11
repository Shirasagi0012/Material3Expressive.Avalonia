using Avalonia.Data;
using Avalonia.Markup.Xaml;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens.Comp;

namespace Material3Expressive.Components;

internal enum ButtonElevationVariant { Filled, Tonal, Elevated }

// ButtonDefaults, ToggleButtonDefaults and both SplitButton slots consume the same
// five tokens for each variant. Resolve them at the consuming button, in FromValues order.
internal sealed class ButtonElevationBindingExtension(ButtonElevationVariant variant) : MarkupExtension
{
    public override BindingBase ProvideValue(IServiceProvider serviceProvider)
    {
        MaterialTokenKey<double>[] keys = variant switch
        {
            ButtonElevationVariant.Filled =>
            [
                FilledButton.ContainerElevation, FilledButton.PressedContainerElevation,
                FilledButton.FocusedContainerElevation, FilledButton.HoveredContainerElevation,
                FilledButton.DisabledContainerElevation
            ],
            ButtonElevationVariant.Tonal =>
            [
                TonalButton.ContainerElevation, TonalButton.PressedContainerElevation,
                TonalButton.FocusedContainerElevation, TonalButton.HoveredContainerElevation,
                TonalButton.DisabledContainerElevation
            ],
            ButtonElevationVariant.Elevated =>
            [
                ElevatedButton.ContainerElevation, ElevatedButton.PressedContainerElevation,
                ElevatedButton.FocusedContainerElevation, ElevatedButton.HoveredContainerElevation,
                ElevatedButton.DisabledContainerElevation
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(variant))
        };

        var binding = new MultiBinding { Converter = ButtonElevation.FromValues };
        foreach (var key in keys)
            binding.Bindings.Add(new TokenExtension(key).ProvideValue(serviceProvider));
        return binding;
    }
}
