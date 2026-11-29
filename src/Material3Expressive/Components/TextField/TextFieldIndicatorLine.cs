using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>The four indicator colors consumed by the filled field modifier.</summary>
public sealed record TextFieldIndicatorColors(Color Focused, Color Unfocused, Color Error, Color Disabled);

/// <summary>Draws the Material filled field indicator over content using its interaction source.</summary>
public sealed class TextFieldIndicatorLine : ContentControl
{
    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        TextFieldContainer.InteractionSourceProperty.AddOwner<TextFieldIndicatorLine>();
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }

    public static readonly StyledProperty<MaterialShape?> ShapeProperty =
        TextFieldContainer.ShapeProperty.AddOwner<TextFieldIndicatorLine>();
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }

    public static readonly StyledProperty<bool> IsErrorProperty =
        TextFieldContainer.IsErrorProperty.AddOwner<TextFieldIndicatorLine>();
    public bool IsError { get => GetValue(IsErrorProperty); set => SetValue(IsErrorProperty, value); }

    public static readonly StyledProperty<double> FocusedIndicatorThicknessProperty =
        TextFieldContainer.FocusedIndicatorThicknessProperty.AddOwner<TextFieldIndicatorLine>();
    public double FocusedIndicatorThickness { get => GetValue(FocusedIndicatorThicknessProperty); set => SetValue(FocusedIndicatorThicknessProperty, value); }

    public static readonly StyledProperty<double> UnfocusedIndicatorThicknessProperty =
        TextFieldContainer.UnfocusedIndicatorThicknessProperty.AddOwner<TextFieldIndicatorLine>();
    public double UnfocusedIndicatorThickness { get => GetValue(UnfocusedIndicatorThicknessProperty); set => SetValue(UnfocusedIndicatorThicknessProperty, value); }

    public static readonly StyledProperty<TextFieldIndicatorColors?> ColorsProperty =
        AvaloniaProperty.Register<TextFieldIndicatorLine, TextFieldIndicatorColors?>(nameof(Colors));
    public TextFieldIndicatorColors? Colors { get => GetValue(ColorsProperty); set => SetValue(ColorsProperty, value); }

    /// <summary>Controls the enabled colors and width of the line independently of the content.</summary>
    public static readonly StyledProperty<bool> IsIndicatorEnabledProperty = AvaloniaProperty.Register<TextFieldIndicatorLine, bool>(nameof(IsIndicatorEnabled), true);
    public bool IsIndicatorEnabled { get => GetValue(IsIndicatorEnabledProperty); set => SetValue(IsIndicatorEnabledProperty, value); }
}
