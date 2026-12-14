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
    internal static string LimitInputLength(string input, int retainedLength, int maxLength)
    {
        if (maxLength <= 0) return input;
        var count = Math.Max(0, maxLength - retainedLength);
        if (count >= input.Length) return input;
        if (count > 0 && char.IsSurrogatePair(input, count - 1)) count--;
        return input[..count];
    }

    // Avalonia 12.1.5. Assigning Text directly marks an external replacement
    // and clears the native undo stack. These are the native editor's own operations.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetTextFromEdit")]
    internal static extern void SetTextFromEdit(TextBox owner, string? value);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SnapshotUndoRedo")]
    internal static extern void SnapshotUndoRedo(TextBox owner, bool ignoreChangeCount);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SanitizeInputText")]
    internal static extern string? SanitizeInputText(TextBox owner, string? value);
}
