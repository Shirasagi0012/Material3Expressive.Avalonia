using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Foundation.Motion;

namespace Material3Expressive.Components;

// Template-only inputs to the existing Surface shape engine. No extra input or ripple mechanism.
internal static class ButtonSurfaceState
{
    // Host policy: does replacing an animated shape also replace its indication node?
    internal static readonly AttachedProperty<bool> ShapeIndicationProperty =
        AvaloniaProperty.RegisterAttached<Control, bool>("ShapeIndication", typeof(ButtonSurfaceState));

    // Optional independently collected press state. Null keeps the existing controller aggregate.
    public static readonly AttachedProperty<bool?> IsPressedProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, bool?>("IsPressed", typeof(ButtonSurfaceState));
    public static bool? GetIsPressed(MaterialSurface owner) => owner.GetValue(IsPressedProperty);
    public static void SetIsPressed(MaterialSurface owner, bool? value) => owner.SetValue(IsPressedProperty, value);
    // Split's resting/pressed OuterCornerSize is 100%; its checked CircleShape remains 50%.
    public static readonly AttachedProperty<bool> SplitOuterCornersProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, bool>("SplitOuterCorners", typeof(ButtonSurfaceState));
    public static bool GetSplitOuterCorners(MaterialSurface owner) => owner.GetValue(SplitOuterCornersProperty);
    public static void SetSplitOuterCorners(MaterialSurface owner, bool value) => owner.SetValue(SplitOuterCornersProperty, value);
    public static readonly AttachedProperty<bool?> IsCheckedProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, bool?>("IsChecked", typeof(ButtonSurfaceState));
    public static bool? GetIsChecked(MaterialSurface owner) => owner.GetValue(IsCheckedProperty);
    public static void SetIsChecked(MaterialSurface owner, bool? value) => owner.SetValue(IsCheckedProperty, value);
    public static readonly AttachedProperty<CornerRadius?> CheckedCornerRadiusProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, CornerRadius?>("CheckedCornerRadius", typeof(ButtonSurfaceState));
    public static CornerRadius? GetCheckedCornerRadius(MaterialSurface owner) => owner.GetValue(CheckedCornerRadiusProperty);
    public static void SetCheckedCornerRadius(MaterialSurface owner, CornerRadius? value) => owner.SetValue(CheckedCornerRadiusProperty, value);
    public static readonly AttachedProperty<SpringSpec?> ShapeSpecProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, SpringSpec?>("ShapeSpec", typeof(ButtonSurfaceState));
    public static SpringSpec? GetShapeSpec(MaterialSurface owner) => owner.GetValue(ShapeSpecProperty);
    public static void SetShapeSpec(MaterialSurface owner, SpringSpec? value) => owner.SetValue(ShapeSpecProperty, value);
    public static readonly AttachedProperty<SpringSpec?> BorderWidthAnimationProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, SpringSpec?>("BorderWidthAnimation", typeof(ButtonSurfaceState));
    public static SpringSpec? GetBorderWidthAnimation(MaterialSurface owner) => owner.GetValue(BorderWidthAnimationProperty);
    public static void SetBorderWidthAnimation(MaterialSurface owner, SpringSpec? value) => owner.SetValue(BorderWidthAnimationProperty, value);
    public static readonly AttachedProperty<SpringSpec?> BorderColorAnimationProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, SpringSpec?>("BorderColorAnimation", typeof(ButtonSurfaceState));
    public static SpringSpec? GetBorderColorAnimation(MaterialSurface owner) => owner.GetValue(BorderColorAnimationProperty);
    public static void SetBorderColorAnimation(MaterialSurface owner, SpringSpec? value) => owner.SetValue(BorderColorAnimationProperty, value);
    public static readonly AttachedProperty<bool> ResetOnShapeChangeProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, bool>("ResetOnShapeChange", typeof(ButtonSurfaceState), true);
    public static bool GetResetOnShapeChange(MaterialSurface owner) => owner.GetValue(ResetOnShapeChangeProperty);
    public static void SetResetOnShapeChange(MaterialSurface owner, bool value) => owner.SetValue(ResetOnShapeChangeProperty, value);
    public static readonly AttachedProperty<bool> AnimateBorderProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, bool>("AnimateBorder", typeof(ButtonSurfaceState));
    public static bool GetAnimateBorder(MaterialSurface owner) => owner.GetValue(AnimateBorderProperty);
    public static void SetAnimateBorder(MaterialSurface owner, bool value) => owner.SetValue(AnimateBorderProperty, value);
    public static readonly AttachedProperty<double> CheckedOverlayOpacityProperty = AvaloniaProperty.RegisterAttached<MaterialSurface, double>("CheckedOverlayOpacity", typeof(ButtonSurfaceState));
    public static double GetCheckedOverlayOpacity(MaterialSurface owner) => owner.GetValue(CheckedOverlayOpacityProperty);
    public static void SetCheckedOverlayOpacity(MaterialSurface owner, double value) => owner.SetValue(CheckedOverlayOpacityProperty, value);

    static ButtonSurfaceState()
    {
        IsPressedProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.OnButtonStateChanged());
        SplitOuterCornersProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.OnButtonStateChanged());
        IsCheckedProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.OnButtonStateChanged());
        CheckedCornerRadiusProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.OnButtonStateChanged());
        ShapeSpecProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.OnButtonStateChanged());
        AnimateBorderProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.UpdateButtonBorder());
        BorderWidthAnimationProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.UpdateButtonBorder());
        BorderColorAnimationProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.UpdateButtonBorder());
        ResetOnShapeChangeProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.OnButtonStateChanged());
        CheckedOverlayOpacityProperty.Changed.AddClassHandler<MaterialSurface>((s, _) => s.OnButtonStateChanged());
    }
}
