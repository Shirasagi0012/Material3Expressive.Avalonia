using Avalonia;
using Avalonia.Input.TextInput;

namespace Material3Expressive.Components;

public partial class StateTextField
{
    private EditingInputClient? _inputClient;

    private void OnInputClientRequested(object? sender, TextInputMethodClientRequestedEventArgs e)
    {
        if (e.Source != this || e.Client is not { SupportsSurroundingText: true } || e.Client == _inputClient) return;
        if (e.Client != _inputClient?.Inner)
        {
            _inputClient?.Dispose();
            _inputClient = new(this, e.Client);
        }
        e.Client = _inputClient;
    }

    // The native client is owned by the TextBox and can outlive a draft. An
    // adapter returned for an earlier state must stop forwarding in both directions.
    internal void EndInputClient()
    {
        Edits.InvalidateInput();
        EndDrop();
        if (_inputClient is not { } client) return;
        _inputClient = null;
        client.Dispose();
        client.Inner.SetPreeditText(null);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        EndInputClient();
        base.OnDetachedFromVisualTree(e);
    }

    private sealed class EditingInputClient : TextInputMethodClient, IDisposable
    {
        private readonly StateTextField _owner;
        private bool _settingSelection;
        internal TextInputMethodClient Inner { get; }

        internal EditingInputClient(StateTextField owner, TextInputMethodClient inner)
        {
            _owner = owner;
            Inner = inner;
            inner.TextViewVisualChanged += VisualChanged;
            inner.CursorRectangleChanged += CursorChanged;
            inner.SurroundingTextChanged += TextChanged;
            inner.SelectionChanged += SelectionUpdated;
            inner.ResetRequested += Reset;
            inner.InputPaneActivationRequested += Activate;
        }

        public override Visual TextViewVisual => Inner.TextViewVisual;
        public override Rect CursorRectangle => Inner.CursorRectangle;
        private bool Active => _owner._inputClient == this;
        public override bool SupportsPreedit => Active && Inner.SupportsPreedit;
        public override bool SupportsSurroundingText => Active && !_owner.IsProtectedInput && Inner.SupportsSurroundingText;
        public override string SurroundingText => SupportsSurroundingText ? Inner.SurroundingText : string.Empty;

        public override TextSelection Selection
        {
            get => SupportsSurroundingText ? Inner.Selection : default;
            set
            {
                if (!SupportsSurroundingText || _owner.IsReadOnly || !_owner.IsEffectivelyEnabled) return;
                var state = _owner.EditingState;
                var range = new TextSelection(Math.Clamp(value.Start, 0, state.Text.Length),
                    Math.Clamp(value.End, 0, state.Text.Length));
                if (range == state.Selection) return;
                var buffer = new TextFieldBuffer(state) { Selection = range };
                var previous = Inner.Selection;
                _settingSelection = true;
                try { _owner.CommitUserEdit(buffer); }
                finally { _settingSelection = false; }
                if (Active && Inner.Selection != previous) RaiseSelectionChanged();
            }
        }

        public override void SetPreeditText(string? text) => SetPreeditText(text, null);
        public override void SetPreeditText(string? text, int? cursorPos)
        {
            if (Active) Inner.SetPreeditText(text, cursorPos);
        }
        public override void ExecuteContextMenuAction(ContextMenuAction action)
        {
            if (!Active) return;
            if (_owner.IsProtectedInput && action is ContextMenuAction.Copy or ContextMenuAction.Cut) return;
            if (action == ContextMenuAction.SelectAll && SupportsSurroundingText) Selection = new(0, SurroundingText.Length);
            else Inner.ExecuteContextMenuAction(action);
        }

        private void VisualChanged(object? sender, EventArgs e) => RaiseTextViewVisualChanged();
        private void CursorChanged(object? sender, EventArgs e) => RaiseCursorRectangleChanged();
        private void TextChanged(object? sender, EventArgs e)
        {
            if (SupportsSurroundingText) RaiseSurroundingTextChanged();
        }
        private void SelectionUpdated(object? sender, EventArgs e)
        {
            if (!_settingSelection && SupportsSurroundingText) RaiseSelectionChanged();
        }
        private void Reset(object? sender, EventArgs e) => RequestReset();
        private void Activate(object? sender, EventArgs e) => RaiseInputPaneActivationRequested();
        public void Dispose()
        {
            Inner.TextViewVisualChanged -= VisualChanged;
            Inner.CursorRectangleChanged -= CursorChanged;
            Inner.SurroundingTextChanged -= TextChanged;
            Inner.SelectionChanged -= SelectionUpdated;
            Inner.ResetRequested -= Reset;
            Inner.InputPaneActivationRequested -= Activate;
        }
    }
}
