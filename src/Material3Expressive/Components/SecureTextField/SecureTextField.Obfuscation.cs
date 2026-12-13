using Avalonia;
using Avalonia.Input;
using ComposeAnimation;
using System.Text;

namespace Material3Expressive.Components;

public partial class SecureTextField : IPasswordProjection
{
    private AnimationChildScope? _revealScope;
    private CancellationTokenSource? _hideCancellation;
    private int _revealIndex = -1;
    private bool _revealingPreedit;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        _editDepth++;
        try { base.OnPropertyChanged(change); }
        finally { _editDepth--; }
        if (change.Property == TextProperty || change.Property == SelectionStartProperty ||
            change.Property == SelectionEndProperty || change.Property == CaretIndexProperty)
            CommitNativeValue(allowMerge: false);
        if (change.Property == IsUndoEnabledProperty) UpdateHistoryAvailability();
        if (change.Property == TextObfuscationModeProperty)
        {
            if (TextObfuscationMode is TextObfuscationMode.Hidden or TextObfuscationMode.Visible)
                HideRevealedCharacter();
            _presenter?.RefreshDisplay();
        }
    }

    protected override void OnLostFocus(FocusChangedEventArgs e)
    {
        HideRevealedCharacter();
        base.OnLostFocus(e);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _revealScope = AnimationScope.Get(this).CreateChild("SecureTextField.Reveal");
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ++_inputEpoch;
        HideRevealedCharacter();
        _revealScope?.Dispose();
        _revealScope = null;
        base.OnDetachedFromVisualTree(e);
    }

    bool IPasswordProjection.UnderlinePreedit => TextObfuscationMode != TextObfuscationMode.RevealLastTyped;

    void IPasswordProjection.PreeditChanged(string? text)
    {
        if (_suppressPreeditReveal || !IsFocused || IsReadOnly || !IsEffectivelyEnabled || text?.Length != 1 || SelectionStart != SelectionEnd)
            HideRevealedCharacter();
        else ApplyUserChange(CaretIndex, preedit: true);
    }

    private void ApplyUserChange(int insertion, bool preedit = false)
    {
        if (insertion < 0 || TextObfuscationMode != TextObfuscationMode.RevealLastTyped)
        {
            HideRevealedCharacter();
            return;
        }
        // Upstream deliberately leaves the deadline unchanged for replacement at the
        // same insertion index; it is not a debounce of every TextChanged notification.
        _revealingPreedit = preedit;
        if (_revealIndex == insertion)
        {
            _presenter?.RefreshDisplay();
            return;
        }
        CancelHide();
        _revealIndex = insertion;
        _presenter?.RefreshDisplay();
        if (_revealScope is null)
        {
            HideRevealedCharacter();
            return;
        }
        var cancellation = _hideCancellation = new CancellationTokenSource();
        var scope = _revealScope;
        _ = scope.Launch(async _ =>
        {
            if (await scope.DelayAsync(TimeSpan.FromMilliseconds(1500), cancellation.Token)
                && ReferenceEquals(_hideCancellation, cancellation)) HideRevealedCharacter();
        }, "SecureTextField.HideLastTyped");
    }

    private void HideRevealedCharacter()
    {
        CancelHide();
        _revealingPreedit = false;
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
        var codepointIndex = 0;
        var preeditLength = preeditText?.Length ?? 0;
        var preeditCodepoints = preeditText?.EnumerateRunes().Count() ?? 0;
        foreach (var rune in source.EnumerateRunes())
        {
            var inPreedit = preeditLength != 0 && sourceIndex >= caretIndex && sourceIndex < caretIndex + preeditLength;
            var committedIndex = codepointIndex - (preeditLength != 0 && sourceIndex >= caretIndex + preeditLength
                ? preeditCodepoints : 0);
            // A preedit reveal is confined to the composition. Its UTF-16 insertion
            // point must never expose a committed character after a surrogate pair.
            if (TextObfuscationMode is TextObfuscationMode.RevealLastTyped or TextObfuscationMode.System
                && (_revealingPreedit
                    ? inPreedit && sourceIndex == _revealIndex
                    : !inPreedit && committedIndex == _revealIndex))
            {
                display.Append(rune.ToString());
                for (var index = 1; index <= rune.Utf16SequenceLength; index++) offsets.Add(sourceIndex + index);
            }
            else
            {
                display.Append(PasswordChar);
                offsets.Add(sourceIndex + rune.Utf16SequenceLength);
            }
            sourceIndex += rune.Utf16SequenceLength;
            codepointIndex++;
        }
        return (display.ToString(), offsets);
    }
}
