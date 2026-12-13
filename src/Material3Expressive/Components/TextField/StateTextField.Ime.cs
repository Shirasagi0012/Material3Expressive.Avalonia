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

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _inputClient?.Dispose();
        _inputClient = null;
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
        public override bool SupportsPreedit => Inner.SupportsPreedit;
        public override bool SupportsSurroundingText => Inner.SupportsSurroundingText;
        public override string SurroundingText => Inner.SurroundingText;

        public override TextSelection Selection
        {
            get => Inner.Selection;
            set
            {
                if (_owner._inputClient != this || _owner.IsReadOnly || !_owner.IsEffectivelyEnabled) return;
                var state = _owner.EditingState;
                var range = new TextSelection(Math.Clamp(value.Start, 0, state.Text.Length),
                    Math.Clamp(value.End, 0, state.Text.Length));
                if (range == state.Selection) return;
                var buffer = new TextFieldBuffer(state.Text, state.Selection) { Selection = range };
                var previous = Inner.Selection;
                _settingSelection = true;
                try { _owner.CommitUserEdit(buffer); }
                finally { _settingSelection = false; }
                if (Inner.Selection != previous) RaiseSelectionChanged();
            }
        }

        public override void SetPreeditText(string? text) => Inner.SetPreeditText(text);
        public override void SetPreeditText(string? text, int? cursorPos) => Inner.SetPreeditText(text, cursorPos);
        public override void ExecuteContextMenuAction(ContextMenuAction action)
        {
            if (action == ContextMenuAction.SelectAll) Selection = new(0, SurroundingText.Length);
            else Inner.ExecuteContextMenuAction(action);
        }

        private void VisualChanged(object? sender, EventArgs e) => RaiseTextViewVisualChanged();
        private void CursorChanged(object? sender, EventArgs e) => RaiseCursorRectangleChanged();
        private void TextChanged(object? sender, EventArgs e) => RaiseSurroundingTextChanged();
        private void SelectionUpdated(object? sender, EventArgs e)
        {
            if (!_settingSelection) RaiseSelectionChanged();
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
