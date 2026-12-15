using System.Collections.Frozen;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Styling;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

/// <summary>
/// Baseline defaults for the five Button sizes, shared by every button style. Raw metrics come
/// from ButtonXSmall/Small/Medium/Large/XLargeTokens v0_11_0 at docs/upstream-baseline.json's pins.
/// Shapes hop into the sys corner scale; typography follows ButtonDefaults.textStyleFor.
/// ContentPadding is a local compound slot derived from ButtonDefaults.contentPaddingFor with
/// hasStartIcon/hasEndIcon false. It includes the composable's extra-small 12dp correction and
/// vertical padding, which are not raw size tokens.
/// Immutable baseline: <see cref="Changed"/> is a documented no-op.
/// </summary>
public class ButtonSizesTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.Button.MinWidth] = 58d,
        [Comp.Button.MinimumInteractiveSize] = new TokenRef(Sys.MinimumInteractiveSize),
        [Comp.Button.ExtraSmallIconSpacing] = 4d,
        [Comp.ButtonXSmall.ContainerHeight] = 32d,
        [Comp.ButtonXSmall.ContainerShapeRound] = new TokenRef(Sys.Shape.Full),
        [Comp.ButtonXSmall.ContainerShapeSquare] = new TokenRef(Sys.Shape.Medium),
        [Comp.ButtonXSmall.PressedContainerShape] = new TokenRef(Sys.Shape.Small),
        [Comp.ButtonXSmall.ContentPadding] = new Thickness(12, 6),
        [Comp.ButtonXSmall.IconSize] = 20d,
        [Comp.ButtonXSmall.IconLabelSpace] = 8d,
        [Comp.ButtonXSmall.OutlinedOutlineWidth] = new Thickness(1),
        [Comp.ButtonXSmall.LabelTextFont] = new TokenRef(Sys.TypeScale.LabelLarge.Font),
        [Comp.ButtonXSmall.LabelTextStyle] = new TokenRef(Sys.TypeScale.LabelLarge.Style),
        [Comp.ButtonXSmall.LabelTextSize] = new TokenRef(Sys.TypeScale.LabelLarge.Size),
        [Comp.ButtonXSmall.LabelTextWeight] = new TokenRef(Sys.TypeScale.LabelLarge.Weight),
        [Comp.ButtonXSmall.LabelTextTracking] = new TokenRef(Sys.TypeScale.LabelLarge.LetterSpacing),
        [Comp.ButtonXSmall.LabelTextLineHeight] = new TokenRef(Sys.TypeScale.LabelLarge.LineHeight),

        [Comp.ButtonSmall.ContainerHeight] = 40d,
        [Comp.ButtonSmall.ContainerShapeRound] = new TokenRef(Sys.Shape.Full),
        [Comp.ButtonSmall.ContainerShapeSquare] = new TokenRef(Sys.Shape.Medium),
        [Comp.ButtonSmall.PressedContainerShape] = new TokenRef(Sys.Shape.Small),
        [Comp.ButtonSmall.ContentPadding] = new Thickness(16, 10),
        [Comp.ButtonSmall.IconSize] = 20d,
        [Comp.ButtonSmall.IconLabelSpace] = 8d,
        [Comp.ButtonSmall.OutlinedOutlineWidth] = new Thickness(1),
        [Comp.ButtonSmall.LabelTextFont] = new TokenRef(Sys.TypeScale.LabelLarge.Font),
        [Comp.ButtonSmall.LabelTextStyle] = new TokenRef(Sys.TypeScale.LabelLarge.Style),
        [Comp.ButtonSmall.LabelTextSize] = new TokenRef(Sys.TypeScale.LabelLarge.Size),
        [Comp.ButtonSmall.LabelTextWeight] = new TokenRef(Sys.TypeScale.LabelLarge.Weight),
        [Comp.ButtonSmall.LabelTextTracking] = new TokenRef(Sys.TypeScale.LabelLarge.LetterSpacing),
        [Comp.ButtonSmall.LabelTextLineHeight] = new TokenRef(Sys.TypeScale.LabelLarge.LineHeight),

        [Comp.ButtonMedium.ContainerHeight] = 56d,
        [Comp.ButtonMedium.ContainerShapeRound] = new TokenRef(Sys.Shape.Full),
        [Comp.ButtonMedium.ContainerShapeSquare] = new TokenRef(Sys.Shape.Large),
        [Comp.ButtonMedium.PressedContainerShape] = new TokenRef(Sys.Shape.Medium),
        [Comp.ButtonMedium.ContentPadding] = new Thickness(24, 16),
        [Comp.ButtonMedium.IconSize] = 24d,
        [Comp.ButtonMedium.IconLabelSpace] = 8d,
        [Comp.ButtonMedium.OutlinedOutlineWidth] = new Thickness(1),
        [Comp.ButtonMedium.LabelTextFont] = new TokenRef(Sys.TypeScale.TitleMedium.Font),
        [Comp.ButtonMedium.LabelTextStyle] = new TokenRef(Sys.TypeScale.TitleMedium.Style),
        [Comp.ButtonMedium.LabelTextSize] = new TokenRef(Sys.TypeScale.TitleMedium.Size),
        [Comp.ButtonMedium.LabelTextWeight] = new TokenRef(Sys.TypeScale.TitleMedium.Weight),
        [Comp.ButtonMedium.LabelTextTracking] = new TokenRef(Sys.TypeScale.TitleMedium.LetterSpacing),
        [Comp.ButtonMedium.LabelTextLineHeight] = new TokenRef(Sys.TypeScale.TitleMedium.LineHeight),

        [Comp.ButtonLarge.ContainerHeight] = 96d,
        [Comp.ButtonLarge.ContainerShapeRound] = new TokenRef(Sys.Shape.Full),
        [Comp.ButtonLarge.ContainerShapeSquare] = new TokenRef(Sys.Shape.ExtraLarge),
        [Comp.ButtonLarge.PressedContainerShape] = new TokenRef(Sys.Shape.Large),
        [Comp.ButtonLarge.ContentPadding] = new Thickness(48, 32),
        [Comp.ButtonLarge.IconSize] = 32d,
        [Comp.ButtonLarge.IconLabelSpace] = 12d,
        [Comp.ButtonLarge.OutlinedOutlineWidth] = new Thickness(2),
        [Comp.ButtonLarge.LabelTextFont] = new TokenRef(Sys.TypeScale.HeadlineSmall.Font),
        [Comp.ButtonLarge.LabelTextStyle] = new TokenRef(Sys.TypeScale.HeadlineSmall.Style),
        [Comp.ButtonLarge.LabelTextSize] = new TokenRef(Sys.TypeScale.HeadlineSmall.Size),
        [Comp.ButtonLarge.LabelTextWeight] = new TokenRef(Sys.TypeScale.HeadlineSmall.Weight),
        [Comp.ButtonLarge.LabelTextTracking] = new TokenRef(Sys.TypeScale.HeadlineSmall.LetterSpacing),
        [Comp.ButtonLarge.LabelTextLineHeight] = new TokenRef(Sys.TypeScale.HeadlineSmall.LineHeight),

        [Comp.ButtonXLarge.ContainerHeight] = 136d,
        [Comp.ButtonXLarge.ContainerShapeRound] = new TokenRef(Sys.Shape.Full),
        [Comp.ButtonXLarge.ContainerShapeSquare] = new TokenRef(Sys.Shape.ExtraLarge),
        [Comp.ButtonXLarge.PressedContainerShape] = new TokenRef(Sys.Shape.Large),
        [Comp.ButtonXLarge.ContentPadding] = new Thickness(64, 48),
        [Comp.ButtonXLarge.IconSize] = 40d,
        [Comp.ButtonXLarge.IconLabelSpace] = 16d,
        [Comp.ButtonXLarge.OutlinedOutlineWidth] = new Thickness(3),
        [Comp.ButtonXLarge.LabelTextFont] = new TokenRef(Sys.TypeScale.HeadlineLarge.Font),
        [Comp.ButtonXLarge.LabelTextStyle] = new TokenRef(Sys.TypeScale.HeadlineLarge.Style),
        [Comp.ButtonXLarge.LabelTextSize] = new TokenRef(Sys.TypeScale.HeadlineLarge.Size),
        [Comp.ButtonXLarge.LabelTextWeight] = new TokenRef(Sys.TypeScale.HeadlineLarge.Weight),
        [Comp.ButtonXLarge.LabelTextTracking] = new TokenRef(Sys.TypeScale.HeadlineLarge.LetterSpacing),
        [Comp.ButtonXLarge.LabelTextLineHeight] = new TokenRef(Sys.TypeScale.HeadlineLarge.LineHeight),
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) =>
        Values.TryGetValue(key, out value!);

    // Immutable baseline: the table never changes, so the event is a documented no-op.
    public event EventHandler? Changed { add { } remove { } }
}


/// <summary>
/// Baseline defaults for the elevated Button slots (upstream ElevatedButtonTokens v0_11_0). The
/// per-state elevations alias the <c>md.sys.elevation.level*</c> DIP levels: resting/focus/pressed
/// at level 1, hover at level 2, disabled at level 0. The theme combines them into
/// <see cref="ButtonElevation"/> on the button; its animation feeds the surface. Immutable baseline:
/// <see cref="Changed"/> is a documented no-op.
/// </summary>
public class ElevatedButtonTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.ElevatedButton.ContainerColor] = new TokenRef(Sys.Color.SurfaceContainerLow),
        [Comp.ElevatedButton.ContentColor] = new TokenRef(Sys.Color.Primary),
        [Comp.ElevatedButton.StateLayerColor] = new TokenRef(Comp.ElevatedButton.ContentColor),
        [Comp.ElevatedButton.HoverStateLayerColor] = new TokenRef(Comp.ElevatedButton.StateLayerColor),
        [Comp.ElevatedButton.PressedStateLayerColor] = new TokenRef(Comp.ElevatedButton.StateLayerColor),
        [Comp.ElevatedButton.FocusedStateLayerColor] = new TokenRef(Comp.ElevatedButton.StateLayerColor),
        [Comp.ElevatedButton.DisabledContainerColor] = new WithAlpha(Sys.Color.OnSurface, 0.10),
        [Comp.ElevatedButton.DisabledContentColor] = new WithAlpha(Sys.Color.OnSurfaceVariant, Sys.State.DisabledContentOpacity),

        [Comp.ElevatedButton.ContainerElevation] = new TokenRef(Sys.Elevation.Level1),
        [Comp.ElevatedButton.HoveredContainerElevation] = new TokenRef(Sys.Elevation.Level2),
        [Comp.ElevatedButton.FocusedContainerElevation] = new TokenRef(Sys.Elevation.Level1),
        [Comp.ElevatedButton.PressedContainerElevation] = new TokenRef(Sys.Elevation.Level1),
        [Comp.ElevatedButton.DisabledContainerElevation] = new TokenRef(Sys.Elevation.Level0),
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) =>
        Values.TryGetValue(key, out value!);

    // Immutable baseline: the table never changes, so the event is a documented no-op.
    public event EventHandler? Changed { add { } remove { } }
}

/// <summary>
/// Baseline defaults for the filled Button color slots (design doc §7.5). Component→system
/// mappings are <see cref="TokenRef"/> entries resolved hop-by-hop at the consumption side
/// (§5.1), and the disabled colors are <see cref="WithAlpha"/> derivations over
/// the component color/opacity defaults (container: OnSurface at 10%, content:
/// OnSurfaceVariant at 38%). Local color overrides still restyle disabled buttons. Metrics/shape/typography
/// live in <see cref="ButtonSizesTokenSource"/> — the size
/// axis is orthogonal to the style axis upstream. Immutable baseline: <see cref="Changed"/> is a
/// documented no-op.
/// </summary>
public class FilledButtonTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.FilledButton.ContainerColor] = new TokenRef(Sys.Color.Primary),
        [Comp.FilledButton.ContentColor] = new TokenRef(Sys.Color.OnPrimary),
        [Comp.FilledButton.StateLayerColor] = new TokenRef(Comp.FilledButton.ContentColor),
        [Comp.FilledButton.HoverStateLayerColor] = new TokenRef(Comp.FilledButton.StateLayerColor),
        [Comp.FilledButton.PressedStateLayerColor] = new TokenRef(Comp.FilledButton.StateLayerColor),
        [Comp.FilledButton.FocusedStateLayerColor] = new TokenRef(Comp.FilledButton.StateLayerColor),
        [Comp.FilledButton.DisabledContainerColor] = new WithAlpha(Sys.Color.OnSurface, 0.10),
        [Comp.FilledButton.DisabledContentColor] = new WithAlpha(Sys.Color.OnSurfaceVariant, Sys.State.DisabledContentOpacity),

        [Comp.FilledButton.ContainerElevation] = new TokenRef(Sys.Elevation.Level0),
        [Comp.FilledButton.HoveredContainerElevation] = new TokenRef(Sys.Elevation.Level1),
        [Comp.FilledButton.FocusedContainerElevation] = new TokenRef(Sys.Elevation.Level0),
        [Comp.FilledButton.PressedContainerElevation] = new TokenRef(Sys.Elevation.Level0),
        [Comp.FilledButton.DisabledContainerElevation] = new TokenRef(Sys.Elevation.Level0),
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) =>
        Values.TryGetValue(key, out value!);

    // Immutable baseline: the table never changes, so the event is a documented no-op.
    public event EventHandler? Changed { add { } remove { } }
}

/// <summary>
/// Baseline defaults for the outlined Button slots (upstream OutlinedButtonTokens v0_11_0). The
/// container is transparent at rest and when disabled (upstream composable, not a token).
/// DisabledOutlineColor follows the composable rather than the raw token table: it is the resting
/// outline color with the component's 0.10 opacity applied, not the table's plain
/// OutlineVariant. Immutable baseline: <see cref="Changed"/> is a documented no-op.
/// </summary>
public class OutlinedButtonTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.OutlinedButton.ContainerColor] = Colors.Transparent,
        [Comp.OutlinedButton.ContentColor] = new TokenRef(Sys.Color.OnSurfaceVariant),
        [Comp.OutlinedButton.StateLayerColor] = new TokenRef(Comp.OutlinedButton.ContentColor),
        [Comp.OutlinedButton.HoverStateLayerColor] = new TokenRef(Comp.OutlinedButton.StateLayerColor),
        [Comp.OutlinedButton.PressedStateLayerColor] = new TokenRef(Comp.OutlinedButton.StateLayerColor),
        [Comp.OutlinedButton.FocusedStateLayerColor] = new TokenRef(Comp.OutlinedButton.StateLayerColor),
        [Comp.OutlinedButton.DisabledContainerColor] = Colors.Transparent,
        [Comp.OutlinedButton.DisabledContentColor] = new WithAlpha(Sys.Color.OnSurfaceVariant, Sys.State.DisabledContentOpacity),

        [Comp.OutlinedButton.OutlineColor] = new TokenRef(Sys.Color.OutlineVariant),
        [Comp.OutlinedButton.DisabledOutlineColor] = new WithAlpha(Comp.OutlinedButton.OutlineColor, 0.10),
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) =>
        Values.TryGetValue(key, out value!);

    // Immutable baseline: the table never changes, so the event is a documented no-op.
    public event EventHandler? Changed { add { } remove { } }
}

/// <summary>
/// Baseline defaults for the text Button slots (upstream TextButtonTokens v0_11_0). ContentColor
/// maps to Primary because the upstream composable overrides its own LabelColor token
/// (OnSurfaceVariant) with a "TODO replace once the token is corrected" comment — the composable
/// is treated as the source of truth. The container is transparent at rest and when disabled.
/// Immutable baseline: <see cref="Changed"/> is a documented no-op.
/// </summary>
public class TextButtonTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.TextButton.ContainerColor] = Colors.Transparent,
        [Comp.TextButton.ContentColor] = new TokenRef(Sys.Color.Primary),
        [Comp.TextButton.StateLayerColor] = new TokenRef(Comp.TextButton.ContentColor),
        [Comp.TextButton.HoverStateLayerColor] = new TokenRef(Comp.TextButton.StateLayerColor),
        [Comp.TextButton.PressedStateLayerColor] = new TokenRef(Comp.TextButton.StateLayerColor),
        [Comp.TextButton.FocusedStateLayerColor] = new TokenRef(Comp.TextButton.StateLayerColor),
        [Comp.TextButton.DisabledContainerColor] = Colors.Transparent,
        [Comp.TextButton.DisabledContentColor] = new WithAlpha(Sys.Color.OnSurfaceVariant, Sys.State.DisabledContentOpacity),
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) =>
        Values.TryGetValue(key, out value!);

    // Immutable baseline: the table never changes, so the event is a documented no-op.
    public event EventHandler? Changed { add { } remove { } }
}

/// <summary>
/// Baseline defaults for the filled tonal Button slots (upstream TonalButtonTokens v0_11_0).
/// Immutable baseline: <see cref="Changed"/> is a documented no-op.
/// </summary>
public class TonalButtonTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.TonalButton.ContainerColor] = new TokenRef(Sys.Color.SecondaryContainer),
        [Comp.TonalButton.ContentColor] = new TokenRef(Sys.Color.OnSecondaryContainer),
        [Comp.TonalButton.StateLayerColor] = new TokenRef(Comp.TonalButton.ContentColor),
        [Comp.TonalButton.HoverStateLayerColor] = new TokenRef(Comp.TonalButton.StateLayerColor),
        [Comp.TonalButton.PressedStateLayerColor] = new TokenRef(Comp.TonalButton.StateLayerColor),
        [Comp.TonalButton.FocusedStateLayerColor] = new TokenRef(Comp.TonalButton.StateLayerColor),
        [Comp.TonalButton.DisabledContainerColor] = new WithAlpha(Sys.Color.OnSurface, Sys.State.DisabledContainerOpacity),
        [Comp.TonalButton.DisabledContentColor] = new WithAlpha(Sys.Color.OnSurface, Sys.State.DisabledContentOpacity),

        [Comp.TonalButton.ContainerElevation] = new TokenRef(Sys.Elevation.Level0),
        [Comp.TonalButton.HoveredContainerElevation] = new TokenRef(Sys.Elevation.Level1),
        [Comp.TonalButton.FocusedContainerElevation] = new TokenRef(Sys.Elevation.Level0),
        [Comp.TonalButton.PressedContainerElevation] = new TokenRef(Sys.Elevation.Level0),
        [Comp.TonalButton.DisabledContainerElevation] = new TokenRef(Sys.Elevation.Level0),
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) =>
        Values.TryGetValue(key, out value!);

    // Immutable baseline: the table never changes, so the event is a documented no-op.
    public event EventHandler? Changed { add { } remove { } }
}

/// <summary>Material options for Avalonia buttons using an interactive MaterialSurface template.</summary>
public static class MaterialButton
{
    static MaterialButton() => MaterialSurface.ElevationSourceProperty.OverrideDefaultValue<Button>(ElevationProperty);

    /// <summary>An explicit static shape, or null to use the button's CornerRadius.</summary>
    public static readonly AttachedProperty<MaterialShape?> ShapeProperty =
        AvaloniaProperty.RegisterAttached<Button, MaterialShape?>("Shape", typeof(MaterialButton));
    public static MaterialShape? GetShape(Button button) => button.GetValue(ShapeProperty);
    public static void SetShape(Button button, MaterialShape? value) => button.SetValue(ShapeProperty, value);

    /// <summary>The pressed shape. Two CutCornerShapes morph; other paths switch directly. Requires Shape.</summary>
    public static readonly AttachedProperty<MaterialShape?> PressedShapeProperty =
        AvaloniaProperty.RegisterAttached<Button, MaterialShape?>("PressedShape", typeof(MaterialButton));
    public static MaterialShape? GetPressedShape(Button button) => button.GetValue(PressedShapeProperty);
    public static void SetPressedShape(Button button, MaterialShape? value) => button.SetValue(PressedShapeProperty, value);

    /// <summary>An optional shared input and feedback stream for native Material button themes.</summary>
    public static readonly AttachedProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.RegisterAttached<Button, MaterialInteractionSource?>("InteractionSource", typeof(MaterialButton));

    public static MaterialInteractionSource? GetInteractionSource(Button button) => button.GetValue(InteractionSourceProperty);
    public static void SetInteractionSource(Button button, MaterialInteractionSource? value) => button.SetValue(InteractionSourceProperty, value);

    /// <summary>The leading icon content for a native Button, ToggleButton, or SplitButton part.</summary>
    public static readonly AttachedProperty<object?> IconProperty =
        AvaloniaProperty.RegisterAttached<Button, object?>("Icon", typeof(MaterialButton));

    public static object? GetIcon(Button button) => button.GetValue(IconProperty);
    public static void SetIcon(Button button, object? value) => button.SetValue(IconProperty, value);

    /// <summary>The data template used to create the leading icon content.</summary>
    public static readonly AttachedProperty<IDataTemplate?> IconTemplateProperty =
        AvaloniaProperty.RegisterAttached<Button, IDataTemplate?>("IconTemplate", typeof(MaterialButton));

    public static IDataTemplate? GetIconTemplate(Button button) => button.GetValue(IconTemplateProperty);
    public static void SetIconTemplate(Button button, IDataTemplate? value) => button.SetValue(IconTemplateProperty, value);

    /// <summary>The corners while pressed, or null to retain the button's CornerRadius.</summary>
    public static readonly AttachedProperty<CornerRadius?> PressedCornerRadiusProperty =
        AvaloniaProperty.RegisterAttached<Button, CornerRadius?>("PressedCornerRadius", typeof(MaterialButton));

    public static CornerRadius? GetPressedCornerRadius(Button button) => button.GetValue(PressedCornerRadiusProperty);
    public static void SetPressedCornerRadius(Button button, CornerRadius? value) => button.SetValue(PressedCornerRadiusProperty, value);

    /// <summary>Interaction shadow heights, or null to leave the template's elevation unchanged.</summary>
    public static readonly AttachedProperty<ButtonElevation?> ElevationProperty =
        AvaloniaProperty.RegisterAttached<Button, ButtonElevation?>("Elevation", typeof(MaterialButton));

    public static ButtonElevation? GetElevation(Button button) => button.GetValue(ElevationProperty);
    public static void SetElevation(Button button, ButtonElevation? value) => button.SetValue(ElevationProperty, value);
}

/// <summary>Button shadow heights in DIPs. Configuration can be shared; animation state cannot.</summary>
public sealed record ButtonElevation : ISurfaceElevation
{
    IDisposable ISurfaceElevation.Update(MaterialSurface surface, Control owner, MaterialInteractionController interaction,
        bool updateInteraction, IDisposable? playback)
    {
        // Button.kt uses the last press/hover/focus, independently of drag and of the shape collector.
        var target = owner.GetValue(ButtonInteraction.ElevationInteractionProperty) ?? interaction.LastPressHoverOrFocus;
        var motion = (ButtonElevationController?)playback ?? new ButtonElevationController(surface, interaction.Motion!,
            ButtonElevationController.Target(this, target, interaction.IsEnabled));
        motion.Update(this, target, interaction.IsEnabled);
        return motion;
    }

    public double Default { get; init; }
    public double Pressed { get; init; }
    public double Focused { get; init; }
    public double Hovered { get; init; }
    public double Disabled { get; init; }

    /// <summary>Combines five bindings in Default, Pressed, Focused, Hovered, Disabled order.</summary>
    public static IMultiValueConverter FromValues { get; } = new ElevationConverter();

    private sealed class ElevationConverter : IMultiValueConverter
    {
        public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
            values is [double rest, double pressed, double focused, double hovered, double disabled]
                ? new ButtonElevation
                {
                    Default = rest, Pressed = pressed, Focused = focused,
                    Hovered = hovered, Disabled = disabled
                }
                : AvaloniaProperty.UnsetValue;
    }
}

/// <summary>Per-button playback of Button.kt's elevation policy.</summary>
internal sealed class ButtonElevationController : IDisposable
{
    private readonly Animatable<float> _elevation;
    private readonly AnimationChildScope _motion;
    private (ButtonElevation Values, InteractionState Interaction, bool Enabled) _pending;
    private bool _commitPending;
    private CancellationTokenSource? _effect;
    private Task? _effectTask;

    internal ButtonElevationController(MaterialSurface surface, AnimationScope parentScope, double initial)
    {
        _motion = parentScope.CreateChild("Elevation");
        _elevation = new Animatable<float>(new FloatConverter(), (float)initial, VisibilityThresholds.Float);
        _motion.BindFrameCommittedValue(surface, MaterialSurface.ShadowElevationProperty, _elevation, static value => (double)value);
    }

    internal static double Target(ButtonElevation values, InteractionState interaction, bool enabled) =>
        !enabled ? values.Disabled : interaction switch
        {
            InteractionState.Pressed => values.Pressed,
            InteractionState.Focused => values.Focused,
            InteractionState.Hovered => values.Hovered,
            _ => values.Default
        };

    internal void Update(ButtonElevation values, InteractionState interaction, bool enabled)
    {
        _pending = (values, interaction, enabled);
        if (_commitPending || _motion.Lifetime.IsCancellationRequested)
            return;
        _commitPending = true;
        _motion.ScheduleFrameCommit(() =>
        {
            // Button.kt's LaunchedEffect runs after composition. Coalesce changes in that frame.
            _commitPending = false;
            var pending = _pending;
            Apply(pending.Values, pending.Interaction, pending.Enabled);
        });
    }

    private void Apply(ButtonElevation values, InteractionState interaction, bool enabled)
    {
        var target = (float)Target(values, interaction, enabled);
        if (_elevation.TargetValue == target)
            return;

        // Button.kt infers the outgoing interaction from the previous target, in this order.
        // Equal heights therefore behave like Compose even when several states share a token.
        var from = _elevation.TargetValue == (float)values.Pressed ? InteractionState.Pressed
            : _elevation.TargetValue == (float)values.Hovered ? InteractionState.Hovered
            : _elevation.TargetValue == (float)values.Focused ? InteractionState.Focused
            : InteractionState.None;
        // LaunchedEffect(target) cancels and joins the previous job before restarting.
        // Animatable's direct retargeting would instead retain its last frame and velocity.
        _effect?.Cancel();
        var previous = _effectTask;
        _effectTask = _motion.Launch(async token =>
        {
            if (previous is not null) { try { await previous; } catch (OperationCanceledException) { } }
            using var effect = CancellationTokenSource.CreateLinkedTokenSource(token);
            _effect = effect;
            try
            {
                if (!enabled || from == InteractionState.None && interaction == InteractionState.None)
                    await _elevation.SnapToAsync(target, effect.Token);
                else
                {
                    // internal/Elevation.kt: incoming 120ms; outgoing hover 120ms, others 150ms.
                    var incoming = interaction != InteractionState.None;
                    await _elevation.AnimateToAsync(_motion, target,
                        new TweenSpec<float>(TimeSpan.FromMilliseconds(incoming || from == InteractionState.Hovered ? 120 : 150),
                            easing: incoming ? ComposeEasings.FastOutSlowIn : new CubicBezierEasing(0.4, 0, 0.6, 1)),
                        cancellationToken: effect.Token);
                }
            }
            finally { if (ReferenceEquals(_effect, effect)) _effect = null; }
        }, "Elevation");
    }

    public void Dispose()
    {
        _motion.Dispose();
    }
}
