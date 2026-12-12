// Fixed Foundation TextFieldLineLimits.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

public sealed record TextFieldLineLimits
{
    public static TextFieldLineLimits SingleLine { get; } = new(true, 1, 1);
    public static TextFieldLineLimits Default { get; } = MultiLine();
    public bool IsSingleLine { get; }
    public int MinLines { get; }
    public int MaxLines { get; }
    private TextFieldLineLimits(bool single, int min, int max) => (IsSingleLine, MinLines, MaxLines) = (single, min, max);
    public static TextFieldLineLimits MultiLine(int minLines = 1, int maxLines = int.MaxValue)
    {
        if (minLines < 1 || minLines > maxLines) throw new ArgumentOutOfRangeException(nameof(minLines));
        return new(false, minLines, maxLines);
    }
}

public partial class StateTextField
{
    public static readonly StyledProperty<TextFieldLineLimits> LineLimitsProperty =
        AvaloniaProperty.Register<StateTextField, TextFieldLineLimits>(nameof(LineLimits), TextFieldLineLimits.Default, validate: x => x is not null);
    public TextFieldLineLimits LineLimits { get => GetValue(LineLimitsProperty); set => SetValue(LineLimitsProperty, value); }

    // Null keeps the native paragraph height, including custom editor layouts.
    internal virtual double? GetSingleLineViewportHeight(TextPresenter presenter) => null;

    private void ApplyLineLimits()
    {
        var limits = LineLimits;
        SetCurrentValue(AcceptsReturnProperty, !limits.IsSingleLine);
        SetCurrentValue(AcceptsTabProperty, !limits.IsSingleLine);
        SetCurrentValue(TextWrappingProperty, limits.IsSingleLine ? TextWrapping.NoWrap : TextWrapping.Wrap);
        SetCurrentValue(MinLinesProperty, limits.MinLines);
        SetCurrentValue(MaxLinesProperty, limits.MaxLines == int.MaxValue ? 0 : limits.MaxLines);
        SetCurrentValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, limits.IsSingleLine ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled);
        SetCurrentValue(ScrollViewer.VerticalScrollBarVisibilityProperty, limits.IsSingleLine ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden);
        this.FindDescendantOfType<SecureTextPresenter>()?.RefreshDisplay();
    }
}
