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

    private List<Rect>? _selectionBounds;

    internal void DrawHighlight(DrawingContext context, Point origin)
    {
        if (!ShowSelectionHighlight || SelectionStart == SelectionEnd || EditorSelectionBrush is not { } brush) return;
        // TextPresenter invalidates the layout on either endpoint change. Brush and blink
        // changes can replay these rectangles without rebuilding the glyph map.
        foreach (var rect in _selectionBounds ??= SelectionBounds())
            context.FillRectangle(brush, rect.Translate((Vector)origin));
    }

    // TextFieldCoreModifier.drawDefaultSelectionHighlight uses the visible paragraph path,
    // not TextLayout.HitTestTextRange which expands a partial ligature to a whole glyph.
    private List<Rect> SelectionBounds()
    {
        var bounds = new List<Rect>();
        var start = Math.Min(SelectionStart, SelectionEnd);
        var end = Math.Max(SelectionStart, SelectionEnd);
        var lines = TextLayout.TextLines;
        string? text = null;
        if (lines.FirstOrDefault() is OutputTextLine output)
        {
            start = output.Display(start);
            end = output.Display(end);
            text = _displayedText;
        }
        else if (TemplatedParent is not IPasswordProjection && (PasswordChar == default || RevealPassword))
        {
            text = Text ?? string.Empty;
            if (!string.IsNullOrEmpty(PreeditText)) text = text.Insert(CaretIndex, PreeditText);
        }
        var top = 0d;
        foreach (var displayed in lines)
        {
            var line = displayed is EditorTextLine wrapper ? wrapper.Line : displayed;
            if (line.FirstTextSourceIndex >= end) break;
            var limit = line.FirstTextSourceIndex + line.Length - line.NewLineLength;
            if (limit > start)
                GraphemeBounds.AppendRanges(bounds, GraphemeBounds.Read(line, text, limit),
                    start, end, 0, top, displayed.Height);
            top += displayed.Height;
        }
        return bounds;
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
