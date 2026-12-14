using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

public enum ComboBoxMenuVariant { Expressive, Baseline }

/// <summary>Material decoration for a native ComboBox. Selection, text matching and keys stay native.</summary>
public static class MaterialComboBox
{
    /// <summary>Optional field container shape. A null value uses CornerRadius from the native field.</summary>
    public static readonly AttachedProperty<MaterialShape?> ShapeProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, MaterialShape?>("Shape", typeof(MaterialComboBox));
    public static MaterialShape? GetShape(ComboBox owner) => owner.GetValue(ShapeProperty);
    public static void SetShape(ComboBox owner, MaterialShape? value) => owner.SetValue(ShapeProperty, value);

    public static readonly AttachedProperty<ComboBoxMenuVariant> MenuVariantProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, ComboBoxMenuVariant>("MenuVariant", typeof(MaterialComboBox), ComboBoxMenuVariant.Expressive);
    public static ComboBoxMenuVariant GetMenuVariant(ComboBox owner) => owner.GetValue(MenuVariantProperty);
    public static void SetMenuVariant(ComboBox owner, ComboBoxMenuVariant value) => owner.SetValue(MenuVariantProperty, value);

    public static readonly AttachedProperty<MaterialShape?> MenuShapeProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, MaterialShape?>("MenuShape", typeof(MaterialComboBox));
    public static MaterialShape? GetMenuShape(ComboBox owner) => owner.GetValue(MenuShapeProperty);
    public static void SetMenuShape(ComboBox owner, MaterialShape? value) => owner.SetValue(MenuShapeProperty, value);

    public static readonly AttachedProperty<IBrush?> MenuBackgroundProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IBrush?>("MenuBackground", typeof(MaterialComboBox));
    public static IBrush? GetMenuBackground(ComboBox owner) => owner.GetValue(MenuBackgroundProperty);
    public static void SetMenuBackground(ComboBox owner, IBrush? value) => owner.SetValue(MenuBackgroundProperty, value);

    public static readonly AttachedProperty<IBrush?> MenuBorderBrushProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IBrush?>("MenuBorderBrush", typeof(MaterialComboBox));
    public static IBrush? GetMenuBorderBrush(ComboBox owner) => owner.GetValue(MenuBorderBrushProperty);
    public static void SetMenuBorderBrush(ComboBox owner, IBrush? value) => owner.SetValue(MenuBorderBrushProperty, value);

    public static readonly AttachedProperty<Thickness> MenuBorderThicknessProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, Thickness>("MenuBorderThickness", typeof(MaterialComboBox));
    public static Thickness GetMenuBorderThickness(ComboBox owner) => owner.GetValue(MenuBorderThicknessProperty);
    public static void SetMenuBorderThickness(ComboBox owner, Thickness value) => owner.SetValue(MenuBorderThicknessProperty, value);

    public static readonly AttachedProperty<double> MenuShadowElevationProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, double>("MenuShadowElevation", typeof(MaterialComboBox));
    public static double GetMenuShadowElevation(ComboBox owner) => owner.GetValue(MenuShadowElevationProperty);
    public static void SetMenuShadowElevation(ComboBox owner, double value) => owner.SetValue(MenuShadowElevationProperty, value);

    public static readonly AttachedProperty<double> MenuTonalElevationProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, double>("MenuTonalElevation", typeof(MaterialComboBox));
    public static double GetMenuTonalElevation(ComboBox owner) => owner.GetValue(MenuTonalElevationProperty);
    public static void SetMenuTonalElevation(ComboBox owner, double value) => owner.SetValue(MenuTonalElevationProperty, value);

    /// <summary>Measure and position the menu within the system bars.</summary>
    public static readonly AttachedProperty<bool> UsePlatformInsetsProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, bool>("UsePlatformInsets", typeof(MaterialComboBox), true);
    public static bool GetUsePlatformInsets(ComboBox owner) => owner.GetValue(UsePlatformInsetsProperty);
    public static void SetUsePlatformInsets(ComboBox owner, bool value) => owner.SetValue(UsePlatformInsetsProperty, value);

    /// <summary>Constrain the menu to the field width. Set false on the ComboBox for intrinsic item sizing.</summary>
    public static readonly AttachedProperty<bool> MatchAnchorWidthProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("MatchAnchorWidth", typeof(MaterialComboBox), true, inherits: true);
    public static bool GetMatchAnchorWidth(Control owner) => owner.GetValue(MatchAnchorWidthProperty);
    public static void SetMatchAnchorWidth(Control owner, bool value) => owner.SetValue(MatchAnchorWidthProperty, value);

    public static readonly AttachedProperty<object?> LabelProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, object?>("Label", typeof(MaterialComboBox), null);
    public static object? GetLabel(ComboBox owner) => owner.GetValue(LabelProperty);
    public static void SetLabel(ComboBox owner, object? value) => owner.SetValue(LabelProperty, value);

    public static readonly AttachedProperty<IDataTemplate?> LabelTemplateProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IDataTemplate?>("LabelTemplate", typeof(MaterialComboBox), null);
    public static IDataTemplate? GetLabelTemplate(ComboBox owner) => owner.GetValue(LabelTemplateProperty);
    public static void SetLabelTemplate(ComboBox owner, IDataTemplate? value) => owner.SetValue(LabelTemplateProperty, value);

    public static readonly AttachedProperty<object?> LeadingIconProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, object?>("LeadingIcon", typeof(MaterialComboBox));
    public static object? GetLeadingIcon(ComboBox owner) => owner.GetValue(LeadingIconProperty);
    public static void SetLeadingIcon(ComboBox owner, object? value) => owner.SetValue(LeadingIconProperty, value);

    public static readonly AttachedProperty<IDataTemplate?> LeadingIconTemplateProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IDataTemplate?>("LeadingIconTemplate", typeof(MaterialComboBox));
    public static IDataTemplate? GetLeadingIconTemplate(ComboBox owner) => owner.GetValue(LeadingIconTemplateProperty);
    public static void SetLeadingIconTemplate(ComboBox owner, IDataTemplate? value) => owner.SetValue(LeadingIconTemplateProperty, value);

    public static readonly AttachedProperty<object?> TrailingIconProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, object?>("TrailingIcon", typeof(MaterialComboBox));
    public static object? GetTrailingIcon(ComboBox owner) => owner.GetValue(TrailingIconProperty);
    public static void SetTrailingIcon(ComboBox owner, object? value) => owner.SetValue(TrailingIconProperty, value);

    public static readonly AttachedProperty<IDataTemplate?> TrailingIconTemplateProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IDataTemplate?>("TrailingIconTemplate", typeof(MaterialComboBox));
    public static IDataTemplate? GetTrailingIconTemplate(ComboBox owner) => owner.GetValue(TrailingIconTemplateProperty);
    public static void SetTrailingIconTemplate(ComboBox owner, IDataTemplate? value) => owner.SetValue(TrailingIconTemplateProperty, value);

    /// <summary>Shows the default rotating arrow when the trailing slot has no custom content or template.</summary>
    public static readonly AttachedProperty<bool> ShowDropDownArrowProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, bool>("ShowDropDownArrow", typeof(MaterialComboBox), true);
    public static bool GetShowDropDownArrow(ComboBox owner) => owner.GetValue(ShowDropDownArrowProperty);
    public static void SetShowDropDownArrow(ComboBox owner, bool value) => owner.SetValue(ShowDropDownArrowProperty, value);

    public static readonly AttachedProperty<object?> SupportingTextProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, object?>("SupportingText", typeof(MaterialComboBox), null);
    public static object? GetSupportingText(ComboBox owner) => owner.GetValue(SupportingTextProperty);
    public static void SetSupportingText(ComboBox owner, object? value) => owner.SetValue(SupportingTextProperty, value);

    public static readonly AttachedProperty<IDataTemplate?> SupportingTextTemplateProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IDataTemplate?>("SupportingTextTemplate", typeof(MaterialComboBox), null);
    public static IDataTemplate? GetSupportingTextTemplate(ComboBox owner) => owner.GetValue(SupportingTextTemplateProperty);
    public static void SetSupportingTextTemplate(ComboBox owner, IDataTemplate? value) => owner.SetValue(SupportingTextTemplateProperty, value);

    public static readonly AttachedProperty<bool> IsErrorProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, bool>("IsError", typeof(MaterialComboBox), false);
    public static bool GetIsError(ComboBox owner) => owner.GetValue(IsErrorProperty);
    public static void SetIsError(ComboBox owner, bool value) => owner.SetValue(IsErrorProperty, value);

    public static readonly AttachedProperty<string> ErrorMessageProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, string>("ErrorMessage", typeof(MaterialComboBox), "Invalid input");
    public static string GetErrorMessage(ComboBox owner) => owner.GetValue(ErrorMessageProperty);
    public static void SetErrorMessage(ComboBox owner, string value) => owner.SetValue(ErrorMessageProperty, value);

    public static readonly AttachedProperty<TextFieldLabelPosition> LabelPositionProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, TextFieldLabelPosition>("LabelPosition", typeof(MaterialComboBox), TextFieldLabelPosition.Inside);
    public static TextFieldLabelPosition GetLabelPosition(ComboBox owner) => owner.GetValue(LabelPositionProperty);
    public static void SetLabelPosition(ComboBox owner, TextFieldLabelPosition value) => owner.SetValue(LabelPositionProperty, value);

    public static readonly AttachedProperty<bool> AlwaysMinimizeLabelProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, bool>("AlwaysMinimizeLabel", typeof(MaterialComboBox), false);
    public static bool GetAlwaysMinimizeLabel(ComboBox owner) => owner.GetValue(AlwaysMinimizeLabelProperty);
    public static void SetAlwaysMinimizeLabel(ComboBox owner, bool value) => owner.SetValue(AlwaysMinimizeLabelProperty, value);

    public static readonly AttachedProperty<TextFieldLabelAlignment> ExpandedLabelAlignmentProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, TextFieldLabelAlignment>("ExpandedLabelAlignment", typeof(MaterialComboBox), TextFieldLabelAlignment.Start);
    public static TextFieldLabelAlignment GetExpandedLabelAlignment(ComboBox owner) => owner.GetValue(ExpandedLabelAlignmentProperty);
    public static void SetExpandedLabelAlignment(ComboBox owner, TextFieldLabelAlignment value) => owner.SetValue(ExpandedLabelAlignmentProperty, value);

    public static readonly AttachedProperty<TextFieldLabelAlignment> MinimizedLabelAlignmentProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, TextFieldLabelAlignment>("MinimizedLabelAlignment", typeof(MaterialComboBox), TextFieldLabelAlignment.Start);
    public static TextFieldLabelAlignment GetMinimizedLabelAlignment(ComboBox owner) => owner.GetValue(MinimizedLabelAlignmentProperty);
    public static void SetMinimizedLabelAlignment(ComboBox owner, TextFieldLabelAlignment value) => owner.SetValue(MinimizedLabelAlignmentProperty, value);

    public static readonly AttachedProperty<bool> OutlinedProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, bool>("Outlined", typeof(MaterialComboBox), false);
    public static bool GetOutlined(ComboBox owner) => owner.GetValue(OutlinedProperty);
    public static void SetOutlined(ComboBox owner, bool value) => owner.SetValue(OutlinedProperty, value);

    public static readonly AttachedProperty<MenuItemShapes?> ItemShapesProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxItem, MenuItemShapes?>("ItemShapes", typeof(MaterialComboBox));
    public static MenuItemShapes? GetItemShapes(ComboBoxItem owner) => owner.GetValue(ItemShapesProperty);
    public static void SetItemShapes(ComboBoxItem owner, MenuItemShapes? value) => owner.SetValue(ItemShapesProperty, value);
}

internal static class ComboBoxThemeDefaults
{
    public static readonly AttachedProperty<CornerRadius> MenuCornerRadiusProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, CornerRadius>("MenuCornerRadius", typeof(ComboBoxThemeDefaults));
    public static CornerRadius GetMenuCornerRadius(ComboBox owner) => owner.GetValue(MenuCornerRadiusProperty);
    public static void SetMenuCornerRadius(ComboBox owner, CornerRadius value) => owner.SetValue(MenuCornerRadiusProperty, value);

    public static readonly AttachedProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IBrush?>("Foreground", typeof(ComboBoxThemeDefaults));
    public static IBrush? GetForeground(ComboBox owner) => owner.GetValue(ForegroundProperty);
    public static void SetForeground(ComboBox owner, IBrush? value) => owner.SetValue(ForegroundProperty, value);

    public static readonly AttachedProperty<IBrush?> BackgroundProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IBrush?>("Background", typeof(ComboBoxThemeDefaults));
    public static IBrush? GetBackground(ComboBox owner) => owner.GetValue(BackgroundProperty);
    public static void SetBackground(ComboBox owner, IBrush? value) => owner.SetValue(BackgroundProperty, value);

    public static readonly AttachedProperty<IBrush?> BorderBrushProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IBrush?>("BorderBrush", typeof(ComboBoxThemeDefaults));
    public static IBrush? GetBorderBrush(ComboBox owner) => owner.GetValue(BorderBrushProperty);
    public static void SetBorderBrush(ComboBox owner, IBrush? value) => owner.SetValue(BorderBrushProperty, value);

    public static readonly AttachedProperty<IBrush?> PlaceholderForegroundProperty =
        AvaloniaProperty.RegisterAttached<ComboBox, IBrush?>("PlaceholderForeground", typeof(ComboBoxThemeDefaults));
    public static IBrush? GetPlaceholderForeground(ComboBox owner) => owner.GetValue(PlaceholderForegroundProperty);
    public static void SetPlaceholderForeground(ComboBox owner, IBrush? value) => owner.SetValue(PlaceholderForegroundProperty, value);
}

// FuncDataTemplate<T> matches null for a reference type, and ContentPresenter builds that
// template when Content is null. An empty selection must not materialize a blank row.
internal sealed class ComboBoxSelectionTemplateConverter : IMultiValueConverter
{
    public static ComboBoxSelectionTemplateConverter Instance { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count >= 2 && values[0] is not null && values[0] != AvaloniaProperty.UnsetValue && values[1] is IDataTemplate template
            ? template : null;
}
