using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.VisualTree;
using ComposeAnimation;

namespace Material3Expressive.Foundation;

/// <summary>A retained slot under AnimatedVisibility. Publish application data
/// after sampling the old segment. A child's own remeasure stays immediate.</summary>
internal sealed class FrameCommittedContentPresenter : ContentPresenter
{
    public static readonly StyledProperty<object?> SlotProperty =
        AvaloniaProperty.Register<FrameCommittedContentPresenter, object?>(nameof(Slot));
    public static readonly StyledProperty<IDataTemplate?> SlotTemplateProperty =
        AvaloniaProperty.Register<FrameCommittedContentPresenter, IDataTemplate?>(nameof(SlotTemplate));
    public object? Slot { get => GetValue(SlotProperty); set => SetValue(SlotProperty, value); }
    public IDataTemplate? SlotTemplate { get => GetValue(SlotTemplateProperty); set => SetValue(SlotTemplateProperty, value); }
    protected override Type StyleKeyOverride => typeof(ContentPresenter);
    private IDisposable? _pending;
    private Size? _measuredSize, _retainedSize;

    public FrameCommittedContentPresenter()
    {
        AnimationScope.AddScopeChangedHandler(this, (_, e) =>
        {
            if (_pending is not null && e.NewScope is not null) Present();
        });
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        _measuredSize = size;
        return _retainedSize?.Constrain(availableSize) ?? size;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != SlotProperty && change.Property != SlotTemplateProperty) return;
        if (!this.IsAttachedToVisualTree() || this.FindAncestorOfType<AnimatedVisibility>() is not { IsIdle: false })
        {
            Present();
            return;
        }
        if (Content is Control && !ReferenceEquals(Content, Slot))
        {
            // A visual must be released for reuse immediately. Only its previous
            // measurement is retained until the slot's next composition.
            _retainedSize ??= _measuredSize;
            UpdateContent();
        }
        _pending ??= AnimationScope.Get(this).ScheduleFrameCommit(Present);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Present();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelPending();
        _measuredSize = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void CancelPending()
    {
        _pending?.Dispose();
        _pending = null;
        if (_retainedSize is null) return;
        _retainedSize = null;
        InvalidateMeasure();
    }

    private void Present()
    {
        CancelPending();
        UpdateContent();
    }

    private void UpdateContent()
    {
        SetCurrentValue(ContentTemplateProperty, SlotTemplate);
        SetCurrentValue(ContentProperty, Slot);
    }
}
