// Fixed Foundation TextFieldLineLimits.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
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

    internal static bool FitsSingleLine(AvaloniaObject? owner) =>
        owner is TextBox { AcceptsReturn: false, TextWrapping: TextWrapping.NoWrap, MinLines: <= 1 };

    // The secure theme temporarily pins the same settings over live application bindings.
    internal void ApplyTo(TextBox owner, List<IDisposable?>? restrictions = null)
    {
        Set(TextBox.AcceptsReturnProperty, !IsSingleLine);
        Set(TextBox.AcceptsTabProperty, !IsSingleLine);
        Set(TextBox.TextWrappingProperty, IsSingleLine ? TextWrapping.NoWrap : TextWrapping.Wrap);
        Set(TextBox.MinLinesProperty, MinLines);
        Set(TextBox.MaxLinesProperty, MaxLines == int.MaxValue ? 0 : MaxLines);
        Set(ScrollViewer.HorizontalScrollBarVisibilityProperty, IsSingleLine ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled);
        Set(ScrollViewer.VerticalScrollBarVisibilityProperty, IsSingleLine ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Hidden);

        void Set<T>(StyledProperty<T> property, T value)
        {
            if (restrictions is null) owner.SetCurrentValue(property, value);
            else restrictions.Add(owner.SetValue(property, value, BindingPriority.Animation));
        }
    }
}

public partial class StateTextField
{
    public static readonly StyledProperty<TextFieldLineLimits> LineLimitsProperty =
        AvaloniaProperty.Register<StateTextField, TextFieldLineLimits>(nameof(LineLimits), TextFieldLineLimits.Default, validate: x => x is not null);
    public TextFieldLineLimits LineLimits { get => GetValue(LineLimitsProperty); set => SetValue(LineLimitsProperty, value); }

    private void ApplyLineLimits()
    {
        LineLimits.ApplyTo(this);
        this.FindDescendantOfType<SecureTextPresenter>()?.RefreshDisplay();
    }
}
