using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Components;

public enum MenuColorStyle { Standard, Vibrant }

/// <summary>Appearance and interaction options for native menus using Material themes.</summary>
public static partial class MenuAppearance
{
    public static readonly AttachedProperty<object?> LeadingIconProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxItem, object?>("LeadingIcon", typeof(MenuAppearance));
    public static object? GetLeadingIcon(ComboBoxItem owner) => owner.GetValue(LeadingIconProperty);
    public static void SetLeadingIcon(ComboBoxItem owner, object? value) => owner.SetValue(LeadingIconProperty, value);

    public static readonly AttachedProperty<IDataTemplate?> LeadingIconTemplateProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxItem, IDataTemplate?>("LeadingIconTemplate", typeof(MenuAppearance));
    public static IDataTemplate? GetLeadingIconTemplate(ComboBoxItem owner) => owner.GetValue(LeadingIconTemplateProperty);
    public static void SetLeadingIconTemplate(ComboBoxItem owner, IDataTemplate? value) => owner.SetValue(LeadingIconTemplateProperty, value);

    public static readonly AttachedProperty<object?> SelectedLeadingIconProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxItem, object?>("SelectedLeadingIcon", typeof(MenuAppearance));
    public static object? GetSelectedLeadingIcon(ComboBoxItem owner) => owner.GetValue(SelectedLeadingIconProperty);
    public static void SetSelectedLeadingIcon(ComboBoxItem owner, object? value) => owner.SetValue(SelectedLeadingIconProperty, value);

    public static readonly AttachedProperty<IDataTemplate?> SelectedLeadingIconTemplateProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxItem, IDataTemplate?>("SelectedLeadingIconTemplate", typeof(MenuAppearance));
    public static IDataTemplate? GetSelectedLeadingIconTemplate(ComboBoxItem owner) => owner.GetValue(SelectedLeadingIconTemplateProperty);
    public static void SetSelectedLeadingIconTemplate(ComboBoxItem owner, IDataTemplate? value) => owner.SetValue(SelectedLeadingIconTemplateProperty, value);

    public static readonly AttachedProperty<bool> ShowDefaultSelectionIndicatorProperty =
        AvaloniaProperty.RegisterAttached<ComboBoxItem, bool>("ShowDefaultSelectionIndicator", typeof(MenuAppearance), true);
    public static bool GetShowDefaultSelectionIndicator(ComboBoxItem owner) => owner.GetValue(ShowDefaultSelectionIndicatorProperty);
    public static void SetShowDefaultSelectionIndicator(ComboBoxItem owner, bool value) => owner.SetValue(ShowDefaultSelectionIndicatorProperty, value);

    public static readonly AttachedProperty<Foundation.MaterialHorizontalArrangement?> HorizontalArrangementProperty =
        AvaloniaProperty.RegisterAttached<Control, Foundation.MaterialHorizontalArrangement?>("HorizontalArrangement", typeof(MenuAppearance));
    public static Foundation.MaterialHorizontalArrangement? GetHorizontalArrangement(MenuItem owner) => owner.GetValue(HorizontalArrangementProperty);
    public static void SetHorizontalArrangement(MenuItem owner, Foundation.MaterialHorizontalArrangement? value) => owner.SetValue(HorizontalArrangementProperty, value);

    public static Foundation.MaterialHorizontalArrangement? GetHorizontalArrangement(ComboBoxItem owner) => owner.GetValue(HorizontalArrangementProperty);
    public static void SetHorizontalArrangement(ComboBoxItem owner, Foundation.MaterialHorizontalArrangement? value) => owner.SetValue(HorizontalArrangementProperty, value);

    public static readonly AttachedProperty<Foundation.Rendering.MaterialShape?> ShapeProperty =
        AvaloniaProperty.RegisterAttached<Control, Foundation.Rendering.MaterialShape?>("Shape", typeof(MenuAppearance));
    public static Foundation.Rendering.MaterialShape? GetShape(MenuItem owner) => owner.GetValue(ShapeProperty);
    public static void SetShape(MenuItem owner, Foundation.Rendering.MaterialShape? value) => owner.SetValue(ShapeProperty, value);
    public static Foundation.Rendering.MaterialShape? GetShape(ComboBoxItem owner) => owner.GetValue(ShapeProperty);
    public static void SetShape(ComboBoxItem owner, Foundation.Rendering.MaterialShape? value) => owner.SetValue(ShapeProperty, value);
    public static readonly AttachedProperty<Foundation.Rendering.MaterialShape?> SelectedShapeProperty =
        AvaloniaProperty.RegisterAttached<Control, Foundation.Rendering.MaterialShape?>("SelectedShape", typeof(MenuAppearance));
    public static Foundation.Rendering.MaterialShape? GetSelectedShape(MenuItem owner) => owner.GetValue(SelectedShapeProperty);
    public static void SetSelectedShape(MenuItem owner, Foundation.Rendering.MaterialShape? value) => owner.SetValue(SelectedShapeProperty, value);
    public static Foundation.Rendering.MaterialShape? GetSelectedShape(ComboBoxItem owner) => owner.GetValue(SelectedShapeProperty);
    public static void SetSelectedShape(ComboBoxItem owner, Foundation.Rendering.MaterialShape? value) => owner.SetValue(SelectedShapeProperty, value);

    /// <summary>Observes and emits interactions for a native Material menu item; null uses an internal source.</summary>
    public static readonly AttachedProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.RegisterAttached<Control, MaterialInteractionSource?>("InteractionSource", typeof(MenuAppearance));
    public static MaterialInteractionSource? GetInteractionSource(MenuItem owner) => owner.GetValue(InteractionSourceProperty);
    public static void SetInteractionSource(MenuItem owner, MaterialInteractionSource? value) => owner.SetValue(InteractionSourceProperty, value);
    public static MaterialInteractionSource? GetInteractionSource(ComboBoxItem owner) => owner.GetValue(InteractionSourceProperty);
    public static void SetInteractionSource(ComboBoxItem owner, MaterialInteractionSource? value) => owner.SetValue(InteractionSourceProperty, value);

    public static readonly AttachedProperty<object?> SupportingTextProperty =
        AvaloniaProperty.RegisterAttached<Control, object?>("SupportingText", typeof(MenuAppearance));
    public static object? GetSupportingText(MenuItem owner) => owner.GetValue(SupportingTextProperty);
    public static void SetSupportingText(MenuItem owner, object? value) => owner.SetValue(SupportingTextProperty, value);
    public static object? GetSupportingText(ComboBoxItem owner) => owner.GetValue(SupportingTextProperty);
    public static void SetSupportingText(ComboBoxItem owner, object? value) => owner.SetValue(SupportingTextProperty, value);

    public static readonly AttachedProperty<IDataTemplate?> SupportingTextTemplateProperty =
        AvaloniaProperty.RegisterAttached<Control, IDataTemplate?>("SupportingTextTemplate", typeof(MenuAppearance));
    public static IDataTemplate? GetSupportingTextTemplate(MenuItem owner) => owner.GetValue(SupportingTextTemplateProperty);
    public static void SetSupportingTextTemplate(MenuItem owner, IDataTemplate? value) => owner.SetValue(SupportingTextTemplateProperty, value);
    public static IDataTemplate? GetSupportingTextTemplate(ComboBoxItem owner) => owner.GetValue(SupportingTextTemplateProperty);
    public static void SetSupportingTextTemplate(ComboBoxItem owner, IDataTemplate? value) => owner.SetValue(SupportingTextTemplateProperty, value);

    public static readonly AttachedProperty<object?> TrailingContentProperty =
        AvaloniaProperty.RegisterAttached<Control, object?>("TrailingContent", typeof(MenuAppearance));
    public static object? GetTrailingContent(MenuItem owner) => owner.GetValue(TrailingContentProperty);
    public static void SetTrailingContent(MenuItem owner, object? value) => owner.SetValue(TrailingContentProperty, value);
    public static object? GetTrailingContent(ComboBoxItem owner) => owner.GetValue(TrailingContentProperty);
    public static void SetTrailingContent(ComboBoxItem owner, object? value) => owner.SetValue(TrailingContentProperty, value);

    public static readonly AttachedProperty<IDataTemplate?> TrailingContentTemplateProperty =
        AvaloniaProperty.RegisterAttached<Control, IDataTemplate?>("TrailingContentTemplate", typeof(MenuAppearance));
    public static IDataTemplate? GetTrailingContentTemplate(MenuItem owner) => owner.GetValue(TrailingContentTemplateProperty);
    public static void SetTrailingContentTemplate(MenuItem owner, IDataTemplate? value) => owner.SetValue(TrailingContentTemplateProperty, value);
    public static IDataTemplate? GetTrailingContentTemplate(ComboBoxItem owner) => owner.GetValue(TrailingContentTemplateProperty);
    public static void SetTrailingContentTemplate(ComboBoxItem owner, IDataTemplate? value) => owner.SetValue(TrailingContentTemplateProperty, value);

    public static readonly AttachedProperty<MenuColorStyle> ColorStyleProperty =
        AvaloniaProperty.RegisterAttached<AvaloniaObject, MenuColorStyle>(
            "ColorStyle", typeof(MenuAppearance), inherits: true);
    public static MenuColorStyle GetColorStyle(AvaloniaObject owner) => owner.GetValue(ColorStyleProperty);
    public static void SetColorStyle(AvaloniaObject owner, MenuColorStyle value) => owner.SetValue(ColorStyleProperty, value);

    /// <summary>Use the Material menu transition when a native submenu next opens.</summary>
    public static readonly AttachedProperty<bool> AnimateSubmenusProperty =
        AvaloniaProperty.RegisterAttached<AvaloniaObject, bool>("AnimateSubmenus", typeof(MenuAppearance), inherits: true);
    public static bool GetAnimateSubmenus(AvaloniaObject owner) => owner.GetValue(AnimateSubmenusProperty);
    public static void SetAnimateSubmenus(AvaloniaObject owner, bool value) => owner.SetValue(AnimateSubmenusProperty, value);

    static MenuAppearance()
    {
        ActivateOnF10Property.Changed.AddClassHandler<Menu>(UpdateF10Activation);
        ForwardToPresenter(ColorStyleProperty);
        ForwardToPresenter(AnimateSubmenusProperty);
    }

    // MenuFlyout isn't an ancestor of its presenter. Only bridge properties
    // that the flyout has actually changed, including on each new presentation.
    private static void ForwardToPresenter<T>(AttachedProperty<T> property)
    {
        property.Changed.AddClassHandler<MenuFlyout>((flyout, _) =>
        {
            flyout.Opening -= Opening;
            flyout.Opening += Opening;
            Apply(flyout);
        });

        void Opening(object? sender, EventArgs e) => Apply((MenuFlyout)sender!);
        void Apply(MenuFlyout flyout)
        {
            if (flyout.Popup.Child is MenuFlyoutPresenter presenter)
                presenter.SetCurrentValue(property, flyout.GetValue(property));
        }
    }
}
