using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;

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

    private static readonly ConditionalWeakTable<TextBox, Protection> Policies = new();

    static MaterialSecureTextField()
    {
        IsSecureProperty.Changed.AddClassHandler<TextBox>((owner, _) =>
        {
            // A binding can change IsSecure synchronously while its mask, keyboard or
            // line limits are being set or restored. Finish one change per editor.
            var policy = Policies.GetOrCreateValue(owner);
            if (policy.Updating) return;
            policy.Updating = true;
            try
            {
                while (GetIsSecure(owner) != policy.Active)
                {
                    // Even with identical keyboard options an old client must not
                    // keep access to surrounding text after the switch.
                    if (owner is StateTextField editor) editor.EndInputClient();
                    policy.Update(owner);
                }
            }
            finally
            {
                policy.Updating = false;
                if (!policy.Active) Policies.Remove(owner);
            }
            if (owner.IsFocused)
                owner.RaiseEvent(new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent });
        });
    }

    internal static void RefreshKeyboardOptions(SecureTextField field)
    {
        if (Policies.TryGetValue(field, out var policy)) policy.Client?.RefreshOptions();
    }

    internal static void ResetInputClient(SecureTextField field)
    {
        if (!Policies.TryGetValue(field, out var policy) || policy.Client is not { } client) return;
        policy.ClearInputClient();
        client.Inner.SetPreeditText(null);
        if (field.IsFocused)
            field.RaiseEvent(new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent });
    }

    private sealed class Protection
    {
        private List<IDisposable?>? _restrictions;
        public bool Updating { get; set; }
        public bool Active => _restrictions is not null;
        public SecureTextInputMethodClient? Client { get; private set; }

        public void Update(TextBox owner)
        {
            if (GetIsSecure(owner) == Active) return;
            if (_restrictions is null)
            {
                owner.CopyingToClipboard += BlockClipboardExport;
                owner.CuttingToClipboard += BlockClipboardExport;
                owner.AddHandler(InputElement.KeyDownEvent, BlockExportShortcut, RoutingStrategies.Tunnel);
                owner.AddHandler(InputElement.TextInputMethodClientRequestedEvent, ProtectInputClient, RoutingStrategies.Bubble, handledEventsToo: true);
                owner.DetachedFromVisualTree += ClearInputClientOnDetach;

                // SecureTextField -> BasicSecureTextField: SingleLine and secure keyboard defaults.
                // Temporary priority values retain the caller's bindings when restrictions are removed.
                // A stock TextBox can have a live peer before the theme is applied.
                // Its value and change notifications both read the effective mask.
                var native = owner is not (SecureTextField or StateTextField);
                var mask = owner.PasswordChar == default ? '•' : owner.PasswordChar;
                List<IDisposable?> restrictions =
                [
                    native ? owner.SetValue(TextBox.RevealPasswordProperty, false, BindingPriority.Animation) : null,
                    native ? owner.SetValue(TextBox.PasswordCharProperty, mask, BindingPriority.Animation) :
                        owner is StateTextField ? owner.SetValue(TextBox.PasswordCharProperty, '•', BindingPriority.Style) : null,
                    owner.SetValue(TextInputOptions.MultilineProperty, false, BindingPriority.Animation),
                    // SecureTextField coerces its content type to Password or Pin.
                    owner is SecureTextField ? null : owner.SetValue(TextInputOptions.ContentTypeProperty, TextInputContentType.Password, BindingPriority.Animation),
                    owner.SetValue(TextInputOptions.IsSensitiveProperty, true, BindingPriority.Animation),
                    owner.SetValue(TextInputOptions.ShowSuggestionsProperty, false, BindingPriority.Animation),
                    owner.SetValue(TextInputOptions.AutoCapitalizationProperty, false, BindingPriority.Animation),
                ];
                TextFieldLineLimits.SingleLine.ApplyTo(owner, restrictions);
                _restrictions = restrictions;
            }
            else
            {
                owner.CopyingToClipboard -= BlockClipboardExport;
                owner.CuttingToClipboard -= BlockClipboardExport;
                owner.RemoveHandler(InputElement.KeyDownEvent, BlockExportShortcut);
                owner.RemoveHandler(InputElement.TextInputMethodClientRequestedEvent, ProtectInputClient);
                owner.DetachedFromVisualTree -= ClearInputClientOnDetach;
                ClearInputClient();
                foreach (var restriction in _restrictions) restriction?.Dispose();
                _restrictions = null;
            }
        }

        private void ProtectInputClient(object? sender, TextInputMethodClientRequestedEventArgs e)
        {
            if (sender is not TextBox owner || e.Source != owner || e.Client is null || e.Client is SecureTextInputMethodClient) return;
            if (owner is SecureTextField { WantsInputMethod: false })
            {
                e.Client = null;
                return;
            }
            if (Client?.Inner != e.Client)
            {
                ClearInputClient();
                Client = new(e.Client, owner as SecureTextField);
            }
            e.Client = Client;
        }

        private void ClearInputClientOnDetach(object? sender, VisualTreeAttachmentEventArgs e) => ClearInputClient();

        public void ClearInputClient()
        {
            var client = Client;
            Client = null;
            client?.Dispose();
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
