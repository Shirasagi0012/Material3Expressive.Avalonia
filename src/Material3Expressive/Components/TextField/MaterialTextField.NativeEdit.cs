using System.Runtime.CompilerServices;
using Avalonia.Controls;

namespace Material3Expressive.Components;

public static partial class MaterialTextField
{
    // Avalonia 12.1.5. Assigning Text directly marks an external replacement
    // and clears the native undo stack. These are the native editor's own operations.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SetTextFromEdit")]
    internal static extern void SetTextFromEdit(TextBox owner, string? value);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SnapshotUndoRedo")]
    internal static extern void SnapshotUndoRedo(TextBox owner, bool ignoreChangeCount);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "SanitizeInputText")]
    internal static extern string? SanitizeInputText(TextBox owner, string? value);
}
