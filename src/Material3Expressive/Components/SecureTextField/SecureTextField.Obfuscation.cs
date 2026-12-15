using Avalonia;
using Avalonia.Input;
using ComposeAnimation;
using System.Text;

namespace Material3Expressive.Components;

public partial class SecureTextField : IPasswordProjection
{
    private CancellationTokenSource? _hideCancellation;
    private int _revealIndex = -1;
    // UTF-16 offset in Text, or in the composition for a preedit reveal.
    // Keep only the accepted unit until expiry, never a copy of the password.
    private char? _revealedUnit;

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        HideRevealedCharacter();
        _keyboardRequested = false;
        base.OnLostFocus(e);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Edits.InvalidateInput();
        _keyboardRequested = false;
        _reportedLayout = null;
        HideRevealedCharacter();
        base.OnDetachedFromVisualTree(e);
    }

    bool IPasswordProjection.UnderlinePreedit => TextObfuscationMode is TextObfuscationMode.Visible or TextObfuscationMode.Hidden;

    void IPasswordProjection.PreeditChanged(string? text)
    {
        if (_suppressPreeditReveal || text?.Length != 1 || SelectionStart != SelectionEnd)
            HideRevealedCharacter();
        else ApplyUserChange(CaretIndex);
    }

    private void ApplyUserChange(int insertion, char? committedUnit = null)
    {
        if (insertion < 0 || Edits.StatePending || !IsFocused || IsReadOnly || !IsEffectivelyEnabled ||
            TextObfuscationMode != TextObfuscationMode.RevealLastTyped ||
            committedUnit is { } unit && (char.IsSurrogate(unit) || Text is not { } current ||
                insertion >= current.Length || current[insertion] != unit))
        {
            HideRevealedCharacter();
            return;
        }
        // Upstream deliberately leaves the deadline unchanged for replacement at the
        // same insertion index; it is not a debounce of every TextChanged notification.
        _revealedUnit = committedUnit;
        if (_revealIndex == insertion)
        {
            _presenter?.RefreshDisplay();
            return;
        }
        CancelHide();
        // The visual can acquire a new scope without detaching. Resolve only for a new
        // deadline and revoke synchronously if the environment ends before the delay.
        var scope = AnimationScope.Get(this);
        var cancellation = _hideCancellation = new CancellationTokenSource();
        _revealIndex = insertion;
        _ = scope.Launch(async lifetime =>
        {
            void HideIfCurrent()
            {
                if (ReferenceEquals(_hideCancellation, cancellation)) HideRevealedCharacter();
            }

            using var ending = lifetime.Register(HideIfCurrent);
            try { await scope.DelayAsync(TimeSpan.FromMilliseconds(1500), cancellation.Token); }
            finally { HideIfCurrent(); }
        }, "SecureTextField.HideLastTyped");
        _presenter?.RefreshDisplay();
    }

    private void HideRevealedCharacter()
    {
        CancelHide();
        _revealedUnit = null;
        if (_revealIndex == -1) return;
        _revealIndex = -1;
        _presenter?.RefreshDisplay();
    }

    private void CancelHide()
    {
        var cancellation = _hideCancellation;
        _hideCancellation = null;
        cancellation?.Cancel();
        cancellation?.Dispose();
    }

    // The presenter supplies its composition and caret together with the composed text.
    // A mask represents one code point. Record the UTF-16 source boundary of each display unit.
    (string Text, List<int>? Offsets) IPasswordProjection.ProjectPassword(string source, int caretIndex, string? preeditText)
    {
        if (TextObfuscationMode == TextObfuscationMode.Visible) return (source, null);
        var offsets = new List<int> { 0 };
        var display = new StringBuilder();
        var sourceIndex = 0;
        var preeditLength = preeditText?.Length ?? 0;
        foreach (var rune in source.EnumerateRunes())
        {
            var inPreedit = preeditLength != 0 && sourceIndex >= caretIndex && sourceIndex < caretIndex + preeditLength;
            // Input change ranges and the native caret both count UTF-16 units.
            // An offset alone is insufficient after a replacement or undo.
            var committedIndex = sourceIndex >= caretIndex + preeditLength ? sourceIndex - preeditLength : sourceIndex;
            if (TextObfuscationMode is TextObfuscationMode.RevealLastTyped or TextObfuscationMode.System
                && rune.Utf16SequenceLength == 1
                && (_revealedUnit is { } unit
                    ? !inPreedit && committedIndex == _revealIndex && rune.Value == unit
                    : inPreedit && sourceIndex == _revealIndex))
            {
                display.Append((char)rune.Value);
            }
            else display.Append(PasswordChar);
            sourceIndex += rune.Utf16SequenceLength;
            offsets.Add(sourceIndex);
        }
        return (display.ToString(), offsets);
    }
}
