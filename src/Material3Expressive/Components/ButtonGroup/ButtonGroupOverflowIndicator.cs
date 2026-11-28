// ButtonGroup.kt / ButtonGroupDefaults.OverflowIndicator. Apache-2.0.
using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls.Primitives;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>A filled icon button with a tooltip that toggles the supplied button group's menu.</summary>
public class ButtonGroupOverflowIndicator : TemplatedControl
{
    // The enabled parameter controls the button. Its tooltip can still be hovered.
    protected override bool IsEnabledCore => true;

    public static readonly StyledProperty<ButtonGroupMenuState?> MenuStateProperty =
        AvaloniaProperty.Register<ButtonGroupOverflowIndicator, ButtonGroupMenuState?>(nameof(MenuState));
    public static readonly StyledProperty<string?> DescriptionProperty =
        AvaloniaProperty.Register<ButtonGroupOverflowIndicator, string?>(nameof(Description));
    public static readonly StyledProperty<MaterialShape?> ShapeProperty =
        AvaloniaProperty.Register<ButtonGroupOverflowIndicator, MaterialShape?>(nameof(Shape));
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        IconButton.InteractionSourceProperty.AddOwner<ButtonGroupOverflowIndicator>();
    public static readonly StyledProperty<Color> ContainerColorProperty =
        AvaloniaProperty.Register<ButtonGroupOverflowIndicator, Color>(nameof(ContainerColor));
    public static readonly StyledProperty<Color> ContentColorProperty =
        AvaloniaProperty.Register<ButtonGroupOverflowIndicator, Color>(nameof(ContentColor));
    public static readonly StyledProperty<Color> DisabledContainerColorProperty =
        AvaloniaProperty.Register<ButtonGroupOverflowIndicator, Color>(nameof(DisabledContainerColor));
    public static readonly StyledProperty<Color> DisabledContentColorProperty =
        AvaloniaProperty.Register<ButtonGroupOverflowIndicator, Color>(nameof(DisabledContentColor));

    public ButtonGroupMenuState? MenuState { get => GetValue(MenuStateProperty); set => SetValue(MenuStateProperty, value); }
    /// <summary>Tooltip and accessible name. Null uses the desktop translation for the UI culture.</summary>
    public string? Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }
    public Color ContainerColor { get => GetValue(ContainerColorProperty); set => SetValue(ContainerColorProperty, value); }
    public Color ContentColor { get => GetValue(ContentColorProperty); set => SetValue(ContentColorProperty, value); }
    public Color DisabledContainerColor { get => GetValue(DisabledContainerColorProperty); set => SetValue(DisabledContainerColorProperty, value); }
    public Color DisabledContentColor { get => GetValue(DisabledContentColorProperty); set => SetValue(DisabledContentColorProperty, value); }
}

internal static class ButtonGroupOverflowDescription
{
    // Fixed Core material3/l10n/Translations.kt and ButtonGroupMoreOptions entries.
    private static readonly Dictionary<string, string> Translations = Load();

    private static Dictionary<string, string> Load()
    {
        using var stream = typeof(ButtonGroupOverflowIndicator).Assembly.GetManifestResourceStream(
            "Material3Expressive.Components.ButtonGroup.ButtonGroupMoreOptions.json")!;
        return JsonSerializer.Deserialize<Dictionary<string, string>>(stream)!;
    }

    public static readonly FuncValueConverter<string?, string> Localize = new(description =>
    {
        if (description is not null) return description;
        for (var culture = CultureInfo.CurrentUICulture; culture.Name.Length > 0; culture = culture.Parent)
            if (Translations.TryGetValue(culture.Name, out var value)) return value;
        return Translations["en"];
    });
}
