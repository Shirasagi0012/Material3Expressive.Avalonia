using Avalonia;
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

// Preserve the native client for composition/caret coordination, but never disclose
// surrounding password content. Clients are told explicitly that it is unavailable.
internal sealed class SecureTextInputMethodClient : TextInputMethodClient, IDisposable
{
    internal TextInputMethodClient Inner { get; }
    private readonly SecureTextField? _owner;
    private bool _disposed;
    internal SecureTextInputMethodClient(TextInputMethodClient inner, SecureTextField? owner = null)
    {
        Inner = inner;
        _owner = owner;
        inner.TextViewVisualChanged += VisualChanged;
        inner.CursorRectangleChanged += CursorChanged;
        inner.SelectionChanged += SelectionUpdated;
        inner.ResetRequested += Reset;
        inner.InputPaneActivationRequested += Activate;
    }
    public override Visual TextViewVisual => Inner.TextViewVisual;
    public override bool SupportsPreedit => Inner.SupportsPreedit;
    public override bool SupportsSurroundingText => false;
    public override string SurroundingText => string.Empty;
    public override Rect CursorRectangle => Inner.CursorRectangle;
    public override TextSelection Selection { get => default; set { } }
    public override void SetPreeditText(string? text) => SetPreeditText(text, null);
    public override void SetPreeditText(string? text, int? cursorPos)
    {
        if (_disposed) return;
        if (_owner?.InputTransformation is not null && !string.IsNullOrEmpty(text))
        {
            if (_owner.FilterPreedit(Inner, text, cursorPos)) RequestReset();
        }
        else Inner.SetPreeditText(text, cursorPos);
    }
    public override void ExecuteContextMenuAction(ContextMenuAction action)
    {
        if (_disposed || action is ContextMenuAction.Copy or ContextMenuAction.Cut) return;
        if (action == ContextMenuAction.SelectAll && _owner is not null)
            _owner.SelectAllFromIme(Inner);
        else Inner.ExecuteContextMenuAction(action);
    }
    // InputMethodManager reads TextInputOptions on client installation and on reset.
    internal void RefreshOptions() => RequestReset();

    private void VisualChanged(object? sender, EventArgs e) => RaiseTextViewVisualChanged();
    private void CursorChanged(object? sender, EventArgs e) => RaiseCursorRectangleChanged();
    private void SelectionUpdated(object? sender, EventArgs e) => RaiseSelectionChanged();
    private void Reset(object? sender, EventArgs e) => RequestReset();
    private void Activate(object? sender, EventArgs e) => RaiseInputPaneActivationRequested();
    public void Dispose()
    {
        _disposed = true;
        Inner.TextViewVisualChanged -= VisualChanged;
        Inner.CursorRectangleChanged -= CursorChanged;
        Inner.SelectionChanged -= SelectionUpdated;
        Inner.ResetRequested -= Reset;
        Inner.InputPaneActivationRequested -= Activate;
    }
}
