using System.Runtime.CompilerServices;
using Avalonia.Controls.Documents;
using Avalonia.Media.TextFormatting;

namespace ComposeAnimation;

// Avalonia 12.1.5: isolate paragraph and inline APIs here. Do not access
// TextBlock's live constraint, runs or layout caches.
internal static class AvaloniaTextLayoutInterop
{
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "BuildTextRun")]
    internal static extern void BuildTextRun(Inline inline, IList<TextRun> runs);

    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_LineSpacing")]
    internal static extern void SetLineSpacing(TextParagraphProperties properties, double value);
}
