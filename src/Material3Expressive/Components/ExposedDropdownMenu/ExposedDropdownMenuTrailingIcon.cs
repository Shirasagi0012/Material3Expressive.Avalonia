/* ExposedDropdownMenuDefaults.TrailingIcon / internal Icons.Filled.ArrowDropDown.
 * Fixed baseline: docs/upstream-baseline.json; Copyright The Android Open Source Project, Apache-2.0. */
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Material3Expressive.Foundation.Rendering;
using Avalonia.VisualTree;
using ComposeAnimation;

namespace Material3Expressive.Components;

/// <summary>An exposed-menu arrow sized by the icon slot. The committed expanded state rotates it by 180 degrees.</summary>
public class ExposedDropdownMenuTrailingIcon : Control
{
    public static readonly StyledProperty<bool> IsExpandedProperty =
        AvaloniaProperty.Register<ExposedDropdownMenuTrailingIcon, bool>(nameof(IsExpanded));
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        TextElement.ForegroundProperty.AddOwner<ExposedDropdownMenuTrailingIcon>();
    public bool IsExpanded { get => GetValue(IsExpandedProperty); set => SetValue(IsExpandedProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }
    private static readonly Geometry Arrow = Geometry.Parse("M 7,10 l 5,5 5,-5 Z");

    private IDisposable? _commit;
    private bool _expanded;

    static ExposedDropdownMenuTrailingIcon()
    {
        AffectsRender<ExposedDropdownMenuTrailingIcon>(ForegroundProperty);
        AffectsMeasure<ExposedDropdownMenuTrailingIcon>(MaterialSymbol.DefaultSizeProperty);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != IsExpandedProperty) return;
        if (this.IsAttachedToVisualTree()) _commit ??= this.ScheduleFrameCommit(CommitRotation);
        else CommitRotation();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _commit?.Dispose();
        CommitRotation();
        base.OnDetachedFromVisualTree(e);
    }

    private void CommitRotation()
    {
        _commit = null;
        _expanded = IsExpanded;
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = MaterialSymbol.GetDefaultSize(this);
        return new Size(size, size).Constrain(availableSize);
    }
    public override void Render(DrawingContext context)
    {
        var scale = Math.Min(Bounds.Width, Bounds.Height) / 24;
        var rotation = _expanded ? Matrix.CreateTranslation(-12, -12) * Matrix.CreateRotation(Math.PI) * Matrix.CreateTranslation(12, 12) : Matrix.Identity;
        using var transform = context.PushTransform(rotation * Matrix.CreateScale(scale, scale)
            * Matrix.CreateTranslation((Bounds.Width - 24 * scale) / 2, (Bounds.Height - 24 * scale) / 2));
        context.DrawGeometry(Foreground, null, Arrow);
    }
}
