using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Material3Expressive.Foundation.Typography;

namespace Material3Expressive.Components;

internal sealed partial class SecureTextPresenter
{
    public static readonly StyledProperty<IBrush?> EditorSelectionBrushProperty =
        AvaloniaProperty.Register<SecureTextPresenter, IBrush?>(nameof(EditorSelectionBrush));
    public static readonly StyledProperty<IBrush?> EditorCaretBrushProperty =
        AvaloniaProperty.Register<SecureTextPresenter, IBrush?>(nameof(EditorCaretBrush));

    public IBrush? EditorSelectionBrush
    {
        get => GetValue(EditorSelectionBrushProperty);
        set => SetValue(EditorSelectionBrushProperty, value);
    }

    public IBrush? EditorCaretBrush
    {
        get => GetValue(EditorCaretBrushProperty);
        set => SetValue(EditorCaretBrushProperty, value);
    }

    static SecureTextPresenter() =>
        AffectsRender<SecureTextPresenter>(EditorSelectionBrushProperty, EditorCaretBrushProperty);

    private bool DrawsEditingVisuals => TemplatedParent is StateTextField or IPasswordProjection;

    internal void DrawHighlight(DrawingContext context, Point origin)
    {
        if (!ShowSelectionHighlight || SelectionStart == SelectionEnd || EditorSelectionBrush is not { } brush) return;
        var start = Math.Min(SelectionStart, SelectionEnd);
        foreach (var rect in TextLayout.HitTestTextRange(start, Math.Abs(SelectionEnd - SelectionStart)))
            context.FillRectangle(brush, rect.Translate((Vector)origin));
    }

    // TextFieldSelectionState.calculateCursorRect and TextFieldCursor.desktop.kt.
    // The desktop thickness is 1 DIP. Align stroke edges to physical pixels.
    internal void DrawCursor(DrawingContext context, Point lastLineOrigin, EditorTextLine last)
    {
        if (SelectionStart != SelectionEnd || !CaretVisible(this) || EditorCaretBrush is not { } brush ||
            TemplatedParent is not TextBox { IsReadOnly: false, IsEffectivelyEnabled: true }) return;

        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var cursor = CursorRectangle;
        var thickness = Math.Max(1, Math.Floor(scale));
        var half = thickness / 2;
        var x = cursor.X * scale + (FlowDirection == FlowDirection.RightToLeft ? -half : half);
        x = Math.Max(half, Math.Min(x, Bounds.Width * scale - half));
        x = lastLineOrigin.X + (thickness % 2 == 1 ? Math.Floor(x) + 0.5 : Math.Round(x)) / scale;
        var y = lastLineOrigin.Y + last.Height - TextLayout.Height + cursor.Y;
        // SkikoParagraph.getCursorRect tests offset - 1 == lastLine.start and
        // offset == text.length, even for a single non-newline character.
        var inset = 0d;
        if (string.IsNullOrEmpty(PreeditText) && (TemplatedParent is IPasswordProjection
            ? _displayedText.Length == 1 && CaretIndex == Text?.Length
            : last.AtSingleUnitEnd(CaretIndex)))
        {
            var metrics = SkiaTypefaceMetrics.For(new Typeface(FontFamily, FontStyle, FontWeight, FontStretch).GlyphTypeface);
            if (metrics.Ascent > 0)
                inset = Math.Max(0, (cursor.Height - (metrics.Ascent + metrics.Descent) * FontSize) / 2);
        }
        context.DrawLine(new Pen(brush, thickness / scale), new(x, y + inset), new(x, y + cursor.Height - inset));
    }

    // Avalonia 12.1.5 has a sealed TextPresenter.Render and no public blink phase.
    // Follow the existing native timer, including ShowCaret / HideCaret and focus.
    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_caretBlink")]
    private static extern ref bool CaretVisible(TextPresenter presenter);
}
