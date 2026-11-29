using Avalonia;
using Avalonia.Controls;
using ComposeAnimation.Runtime;

namespace Material3Expressive.Components;

/// <summary>Applies the Material FAB show/hide modifier to arbitrary content.</summary>
public sealed class FloatingActionButtonVisibility : ContentControl
{
    public static readonly StyledProperty<bool> AnimatedVisibleProperty =
        FloatingActionButton.AnimatedVisibleProperty.AddOwner<FloatingActionButtonVisibility>();
    public static readonly StyledProperty<float> HiddenScaleProperty =
        FloatingActionButton.HiddenScaleProperty.AddOwner<FloatingActionButtonVisibility>();
    public static readonly StyledProperty<RelativePoint> VisibilityAlignmentProperty =
        FloatingActionButton.VisibilityAlignmentProperty.AddOwner<FloatingActionButtonVisibility>();
    public static readonly StyledProperty<IFiniteAnimationSpec<float>?> VisibilityScaleSpecProperty =
        FloatingActionButton.VisibilityScaleSpecProperty.AddOwner<FloatingActionButtonVisibility>();
    public static readonly StyledProperty<IFiniteAnimationSpec<float>?> VisibilityAlphaSpecProperty =
        FloatingActionButton.VisibilityAlphaSpecProperty.AddOwner<FloatingActionButtonVisibility>();

    public bool AnimatedVisible { get => GetValue(AnimatedVisibleProperty); set => SetValue(AnimatedVisibleProperty, value); }
    public float HiddenScale { get => GetValue(HiddenScaleProperty); set => SetValue(HiddenScaleProperty, value); }
    public RelativePoint VisibilityAlignment { get => GetValue(VisibilityAlignmentProperty); set => SetValue(VisibilityAlignmentProperty, value); }
    public IFiniteAnimationSpec<float>? VisibilityScaleSpec { get => GetValue(VisibilityScaleSpecProperty); set => SetValue(VisibilityScaleSpecProperty, value); }
    public IFiniteAnimationSpec<float>? VisibilityAlphaSpec { get => GetValue(VisibilityAlphaSpecProperty); set => SetValue(VisibilityAlphaSpecProperty, value); }
}
