using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.Media;

namespace Material3Expressive.Components;

/// <summary>
/// Secure entry restrictions for a native TextBox. The stock automation peer follows
/// the visible value, so native editors keep their mask while this policy is active.
/// Use SecureTextField for a protected editor that can also show its contents.
/// </summary>
public static class MaterialSecureTextField
{
    public static readonly AttachedProperty<bool> IsSecureProperty =
        AvaloniaProperty.RegisterAttached<TextBox, bool>("IsSecure", typeof(MaterialSecureTextField));

    public static bool GetIsSecure(TextBox owner) => owner.GetValue(IsSecureProperty);
    public static void SetIsSecure(TextBox owner, bool value) => owner.SetValue(IsSecureProperty, value);

    private static readonly ConditionalWeakTable<TextBox, IDisposable?[]> Restrictions = new();
    private static readonly ConditionalWeakTable<TextBox, SecureTextInputMethodClient> InputClients = new();

    static MaterialSecureTextField()
    {
        IsSecureProperty.Changed.AddClassHandler<TextBox>((owner, change) =>
        {
            // Revoke the surrounding-text adapter before changing the protection
            // policy, even if the keyboard options already happen to match.
            if (owner is StateTextField editor) editor.EndInputClient();
            if (change.GetNewValue<bool>())
            {
                // SecureTextField -> BasicSecureTextField: SingleLine and secure keyboard defaults.
                // Temporary priority values retain the caller's bindings when restrictions are removed.
                // A stock TextBox can have a live peer before the theme is applied.
                // Its value and change notifications both read the effective mask.
                var native = owner is not (SecureTextField or StateTextField);
                var mask = owner.PasswordChar == default ? '•' : owner.PasswordChar;
                Restrictions.Add(owner,
                [
                    native ? owner.SetValue(TextBox.RevealPasswordProperty, false, BindingPriority.Animation) : null,
                    native ? owner.SetValue(TextBox.PasswordCharProperty, mask, BindingPriority.Animation) :
                        owner is StateTextField ? owner.SetValue(TextBox.PasswordCharProperty, '•', BindingPriority.Style) : null,
                    owner.SetValue(TextBox.AcceptsReturnProperty, false, BindingPriority.Animation),
                    owner.SetValue(TextBox.AcceptsTabProperty, false, BindingPriority.Animation),
                    owner.SetValue(TextBox.TextWrappingProperty, TextWrapping.NoWrap, BindingPriority.Animation),
                    owner.SetValue(TextBox.MinLinesProperty, 1, BindingPriority.Animation),
                    owner.SetValue(TextBox.MaxLinesProperty, 1, BindingPriority.Animation),
                    owner.SetValue(TextInputOptions.MultilineProperty, false, BindingPriority.Animation),
                    // SecureTextField coerces its content type to Password or Pin.
                    owner is SecureTextField ? null : owner.SetValue(TextInputOptions.ContentTypeProperty, TextInputContentType.Password, BindingPriority.Animation),
                    owner.SetValue(TextInputOptions.IsSensitiveProperty, true, BindingPriority.Animation),
                    owner.SetValue(TextInputOptions.ShowSuggestionsProperty, false, BindingPriority.Animation),
                    owner.SetValue(TextInputOptions.AutoCapitalizationProperty, false, BindingPriority.Animation),
                ]);
                owner.CopyingToClipboard += BlockClipboardExport;
                owner.CuttingToClipboard += BlockClipboardExport;
                owner.AddHandler(InputElement.KeyDownEvent, BlockExportShortcut, RoutingStrategies.Tunnel);
                owner.AddHandler(InputElement.TextInputMethodClientRequestedEvent, ProtectInputClient, RoutingStrategies.Bubble, handledEventsToo: true);
                owner.DetachedFromVisualTree += ClearInputClientOnDetach;
            }
            else
            {
                owner.CopyingToClipboard -= BlockClipboardExport;
                owner.CuttingToClipboard -= BlockClipboardExport;
                owner.RemoveHandler(InputElement.KeyDownEvent, BlockExportShortcut);
                owner.RemoveHandler(InputElement.TextInputMethodClientRequestedEvent, ProtectInputClient);
                owner.DetachedFromVisualTree -= ClearInputClientOnDetach;
                ClearInputClient(owner);
                if (Restrictions.TryGetValue(owner, out var restrictions))
                {
                    Restrictions.Remove(owner);
                    foreach (var restriction in restrictions) restriction?.Dispose();
                }
            }
            if (owner.IsFocused)
                owner.RaiseEvent(new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent });
        });
    }

    private static void ProtectInputClient(object? sender, TextInputMethodClientRequestedEventArgs e)
    {
        if (sender is not TextBox owner || e.Source != owner || e.Client is null || e.Client is SecureTextInputMethodClient) return;
        if (owner is SecureTextField { WantsInputMethod: false })
        {
            e.Client = null;
            return;
        }
        if (!InputClients.TryGetValue(owner, out var client) || client.Inner != e.Client)
        {
            ClearInputClient(owner);
            client = new(e.Client, owner as SecureTextField);
            InputClients.Add(owner, client);
        }
        e.Client = client;
    }

    internal static void RefreshKeyboardOptions(SecureTextField field)
    {
        if (InputClients.TryGetValue(field, out var client)) client.RefreshOptions();
    }

    internal static void ResetInputClient(SecureTextField field)
    {
        if (!InputClients.TryGetValue(field, out var client)) return;
        client.Inner.SetPreeditText(null);
        ClearInputClient(field);
        if (field.IsFocused)
            field.RaiseEvent(new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent });
    }

    private static void ClearInputClientOnDetach(object? sender, VisualTreeAttachmentEventArgs e) => ClearInputClient((TextBox)sender!);

    private static void ClearInputClient(TextBox owner)
    {
        if (InputClients.TryGetValue(owner, out var client))
        {
            InputClients.Remove(owner);
            client.Dispose();
        }
    }

    // TextBox.Copy/Cut do not consult CanCopy/CanCut. The routed events protect direct calls,
    // context actions and IME actions too, including when RevealPassword is true.
    private static void BlockClipboardExport(object? sender, RoutedEventArgs args) => args.Handled = true;

    private static void BlockExportShortcut(object? sender, KeyEventArgs args)
    {
        if (Application.Current?.PlatformSettings?.HotkeyConfiguration is not { } keys) return;
        if (keys.Copy.Any(key => key.Matches(args)) || keys.Cut.Any(key => key.Matches(args)))
            args.Handled = true;
    }
}
