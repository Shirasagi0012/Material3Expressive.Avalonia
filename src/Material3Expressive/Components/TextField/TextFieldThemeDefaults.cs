using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Material3Expressive.Foundation;
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Material3Expressive.Components;

// State triggers select theme defaults here. The native properties receive them
// through ordinary theme bindings, so application styles and local values win.
internal static class TextFieldThemeDefaults
{
    // Only strings supply inferred accessibility text. A control used as a label
    // has its own semantics and must never be announced via Control.ToString().
    public static readonly FuncValueConverter<object?, string?> AccessibleName = new(value => value as string);
    public static readonly AttachedProperty<int?> MaxTextLengthProperty =
        AvaloniaProperty.RegisterAttached<TextBox, int?>("MaxTextLength", typeof(TextFieldThemeDefaults));
    public static int? GetMaxTextLength(TextBox owner) => owner.GetValue(MaxTextLengthProperty);

    // TextFieldSelectionState.canShowSelectAllMenuItem. No selected text enters the menu.
    public static readonly FuncMultiValueConverter<object?, bool> CanSelectAll = new(values =>
        values.ToArray() is [int length, int start, int end] && Math.Abs(end - start) != length);

    private static readonly Lazy<MaterialTranslations> AutomationText =
        new(() => new("Material3Expressive.Components.TextField.TextFieldAutomation.json"));

    public static readonly FuncMultiValueConverter<object?, string?> AccessibleHelp = new(values =>
    {
        if (values.ToArray() is not [var error, var validation, var message, var supporting, var limit, var native]) return null;
        var help = (error is true || validation is true ? message : supporting) as string;
        if (limit is not int length) return help;
        if (native is int max && max > 0) length = Math.Min(max, length);
        var hint = AutomationText.Value.Get("MaxTextLength", null, length);
        return string.IsNullOrWhiteSpace(help) ? hint : $"{help} {hint}";
    });

    internal static void PublishHelpChange(TextBox field, AvaloniaPropertyChangedEventArgs change) =>
        ControlAutomationPeer.FromElement(field)?.RaisePropertyChangedEvent(
            AutomationElementIdentifiers.HelpTextProperty, change.OldValue, change.NewValue);

    // Template-owned source, including the private fallback. Consumers observe the same
    // stream as the decoration without installing a second native input controller.
    internal static readonly AttachedProperty<Foundation.Interaction.MaterialInteractionSource?> EffectiveInteractionSourceProperty =
        AvaloniaProperty.RegisterAttached<TextBox, Foundation.Interaction.MaterialInteractionSource?>("EffectiveInteractionSource", typeof(TextFieldThemeDefaults));
    // Core popup scenes preserve the parent's focused editor while their own focus owner
    // navigates the menu. The Avalonia overlay shares one focus manager instead.
    internal static readonly AttachedProperty<bool> RetainPopupFocusProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("RetainPopupFocus", typeof(TextFieldThemeDefaults));

    // Only the request that opens a popup originates in a composition SideEffect.
    internal static readonly AttachedProperty<bool> CommitFocusInteractionProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("CommitFocusInteraction", typeof(TextFieldThemeDefaults));

    public static readonly AttachedProperty<bool> IsFocusedProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("IsFocused", typeof(TextFieldThemeDefaults));
    public static bool GetIsFocused(TextBox owner) => owner.GetValue(IsFocusedProperty);
    public static void SetIsFocused(TextBox owner, bool value) => owner.SetValue(IsFocusedProperty, value);

    public static readonly AttachedProperty<bool> IndicatorFocusedProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("IndicatorFocused", typeof(TextFieldThemeDefaults));
    public static bool GetIndicatorFocused(TextBox owner) => owner.GetValue(IndicatorFocusedProperty);
    public static void SetIndicatorFocused(TextBox owner, bool value) => owner.SetValue(IndicatorFocusedProperty, value);

    public static readonly AttachedProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.RegisterAttached<TextBox, IBrush?>("Foreground", typeof(TextFieldThemeDefaults));
    public static IBrush? GetForeground(TextBox owner) => owner.GetValue(ForegroundProperty);
    public static void SetForeground(TextBox owner, IBrush? value) => owner.SetValue(ForegroundProperty, value);

    public static readonly AttachedProperty<IBrush?> BackgroundProperty =
        AvaloniaProperty.RegisterAttached<TextBox, IBrush?>("Background", typeof(TextFieldThemeDefaults));
    public static IBrush? GetBackground(TextBox owner) => owner.GetValue(BackgroundProperty);
    public static void SetBackground(TextBox owner, IBrush? value) => owner.SetValue(BackgroundProperty, value);

    public static readonly AttachedProperty<IBrush?> BorderBrushProperty =
        AvaloniaProperty.RegisterAttached<TextBox, IBrush?>("BorderBrush", typeof(TextFieldThemeDefaults));
    public static IBrush? GetBorderBrush(TextBox owner) => owner.GetValue(BorderBrushProperty);
    public static void SetBorderBrush(TextBox owner, IBrush? value) => owner.SetValue(BorderBrushProperty, value);

    public static readonly AttachedProperty<IBrush?> PlaceholderForegroundProperty =
        AvaloniaProperty.RegisterAttached<TextBox, IBrush?>("PlaceholderForeground", typeof(TextFieldThemeDefaults));
    public static IBrush? GetPlaceholderForeground(TextBox owner) => owner.GetValue(PlaceholderForegroundProperty);
    public static void SetPlaceholderForeground(TextBox owner, IBrush? value) => owner.SetValue(PlaceholderForegroundProperty, value);

    public static readonly AttachedProperty<IBrush?> CaretBrushProperty =
        AvaloniaProperty.RegisterAttached<TextBox, IBrush?>("CaretBrush", typeof(TextFieldThemeDefaults));
    public static IBrush? GetCaretBrush(TextBox owner) => owner.GetValue(CaretBrushProperty);
    public static void SetCaretBrush(TextBox owner, IBrush? value) => owner.SetValue(CaretBrushProperty, value);

}

// Mirrors the decoration's label-presence rule without embedding baseline values
// or consulting property precedence outside Avalonia.
internal sealed class TextFieldPaddingDefaultConverter : IMultiValueConverter
{
    public static TextFieldPaddingDefaultConverter Instance { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count < 4 ? AvaloniaProperty.UnsetValue :
        values[0] is not null && values[0] != AvaloniaProperty.UnsetValue &&
        values[1] is TextFieldLabelPosition.Inside ? values[3] : values[2];
}
