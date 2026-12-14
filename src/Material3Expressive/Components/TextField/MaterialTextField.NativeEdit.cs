using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Media;

namespace Material3Expressive.Components;

public static partial class MaterialTextField
{
    // SkikoText.nonAndroid.kt. Set the Windows default before application
    // options are applied, so XAML and later changes on the editor still win.
    internal static void SetEditorTextOptions(TextBox field)
    {
        if (OperatingSystem.IsWindows()) TextOptions.SetTextRenderingMode(field, TextRenderingMode.Antialias);
    }

    // Native MaxLength accepts a prefix, unlike the all-or-nothing input filter.
    // Never turn a complete supplementary character into a lone high surrogate.
    internal static bool TryPrepareInput(TextBox owner, string? input, int retainedLength, bool allowEmpty, out string text)
    {
        // SingleLineCodepointTransformation keeps CR/LF in the editing state.
        text = (owner is StateTextField { LineLimits.IsSingleLine: true }
            ? input?.Replace("\u007f", "") : SanitizeInputText(owner, input)) ?? string.Empty;
        if (owner.MaxLength > 0 && text.Length > owner.MaxLength - retainedLength)
        {
            var count = Math.Max(0, owner.MaxLength - retainedLength);
            if (count > 0 && char.IsSurrogatePair(text, count - 1)) count--;
            text = text[..count];
        }
        return text.Length > 0 || allowEmpty && string.IsNullOrEmpty(input);
    }

    // Avalonia 12.1.5. Assigning Text directly marks an external replacement
    // and clears the native undo stack. These are the native editor's own operations.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetTextFromEdit")]
    internal static extern void SetTextFromEdit(TextBox owner, string? value);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SnapshotUndoRedo")]
    internal static extern void SnapshotUndoRedo(TextBox owner, bool ignoreChangeCount);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SanitizeInputText")]
    private static extern string? SanitizeInputText(TextBox owner, string? value);
}
