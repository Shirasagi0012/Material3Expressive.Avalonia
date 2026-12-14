using Avalonia;
using Avalonia.Input;
using Avalonia.Input.TextInput;
using Avalonia.Media.TextFormatting;

namespace Material3Expressive.Components;

public partial class SecureTextField
{
    public static readonly StyledProperty<bool> ShowKeyboardOnFocusProperty =
        AvaloniaProperty.Register<SecureTextField, bool>(nameof(ShowKeyboardOnFocus), true);

    /// <summary>When false, defer the IME client until a tap or an explicit keyboard request while focused.</summary>
    public bool ShowKeyboardOnFocus
    {
        get => GetValue(ShowKeyboardOnFocusProperty);
        set => SetValue(ShowKeyboardOnFocusProperty, value);
    }

    private bool _keyboardRequested;
    internal bool WantsInputMethod => ShowKeyboardOnFocus || _keyboardRequested;

    /// <summary>Activates a deferred IME client for the current focus session.</summary>
    public void RequestKeyboard()
    {
        if (WantsInputMethod || !IsFocused || IsReadOnly || !IsEffectivelyEnabled) return;
        _keyboardRequested = true;
        RequeryInputClient();
    }

    private void RequeryInputClient() =>
        RaiseEvent(new TextInputMethodClientRequeryRequestedEventArgs { RoutedEvent = InputMethod.TextInputMethodClientRequeryRequestedEvent });

    private EventHandler<MaterialTextLayoutEventArgs>? _layoutChanged;
    private TextLayout? _reportedLayout;
    private Size _reportedSize;

    /// <summary>Reports the projected text layout after layout. The native layout is valid only during the callback.</summary>
    /// <remarks>Visible and temporarily revealed characters can appear in the layout. Do not persist or log it.</remarks>
    public event EventHandler<MaterialTextLayoutEventArgs>? TextLayoutChanged
    {
        add
        {
            if (_layoutChanged is null && value is not null) LayoutUpdated += ReportLayout;
            _layoutChanged += value;
        }
        remove
        {
            _layoutChanged -= value;
            if (_layoutChanged is not null) return;
            LayoutUpdated -= ReportLayout;
            _reportedLayout = null;
        }
    }

    private void ReportLayout(object? sender, EventArgs e)
    {
        if (_presenter is not { IsMeasureValid: true, IsArrangeValid: true } presenter ||
            presenter.TemplatedParent != this || _layoutChanged is not { } changed) return;
        var layout = presenter.TextLayout;
        var size = presenter.Bounds.Size;
        if (layout == _reportedLayout && size == _reportedSize) return;
        _reportedLayout = layout;
        _reportedSize = size;
        changed(this, new MaterialTextLayoutEventArgs(layout, size, presenter.FlowDirection));
    }
}
