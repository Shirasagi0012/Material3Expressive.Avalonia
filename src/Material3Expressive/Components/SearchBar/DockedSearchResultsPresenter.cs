using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.VisualTree;
using ComposeAnimation;

namespace Material3Expressive.Components;

// DockedSearchBar's content lambda reads application state during composition, after existing
// animations sample the frame. Changing the result of that lambda is distinct from a retained
// child's own remeasure (for example when the available viewport changes).
internal sealed class DockedSearchResultsPresenter : ContentPresenter
{
    public static readonly StyledProperty<object?> ResultsProperty =
        AvaloniaProperty.Register<DockedSearchResultsPresenter, object?>(nameof(Results));
    public static readonly StyledProperty<IDataTemplate?> ResultsTemplateProperty =
        AvaloniaProperty.Register<DockedSearchResultsPresenter, IDataTemplate?>(nameof(ResultsTemplate));
    public object? Results { get => GetValue(ResultsProperty); set => SetValue(ResultsProperty, value); }
    public IDataTemplate? ResultsTemplate { get => GetValue(ResultsTemplateProperty); set => SetValue(ResultsTemplateProperty, value); }
    protected override Type StyleKeyOverride => typeof(ContentPresenter);
    private CancellationTokenSource? _pending;
    private double? _measuredHeight, _retainedHeight;

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = base.MeasureOverride(availableSize);
        _measuredHeight = size.Height;
        return _retainedHeight is { } previous ? size.WithHeight(Math.Min(previous, availableSize.Height)) : size;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ResultsProperty && change.Property != ResultsTemplateProperty) return;
        if (!this.IsAttachedToVisualTree() || this.FindAncestorOfType<AnimatedVisibility>() is not { IsIdle: false })
        {
            CancelPending();
            Present();
            return;
        }
        if (Content is Control && !ReferenceEquals(Content, Results))
        {
            // Release the previous visual for immediate reparenting, but publish the replacement's
            // measured height at the same frame boundary as an application data template.
            _retainedHeight ??= _measuredHeight;
            Present();
        }
        if (_pending is not null) return;
        var scope = AnimationScope.Get(this);
        var pending = _pending = new();
        _ = scope.Launch(async _ =>
        {
            try
            {
                if (await scope.WaitForFrameEndAsync(pending.Token) && ReferenceEquals(_pending, pending))
                {
                    _pending = null;
                    ReleaseHeight();
                    Present();
                }
            }
            finally
            {
                if (ReferenceEquals(_pending, pending)) _pending = null;
                pending.Dispose();
            }
        }, "Docked search results");
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Present();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        CancelPending();
        base.OnDetachedFromVisualTree(e);
    }

    private void CancelPending()
    {
        var pending = _pending;
        _pending = null;
        pending?.Cancel();
        ReleaseHeight();
    }

    private void ReleaseHeight()
    {
        if (_retainedHeight is null) return;
        _retainedHeight = null;
        InvalidateMeasure();
    }

    private void Present()
    {
        SetCurrentValue(ContentTemplateProperty, ResultsTemplate);
        SetCurrentValue(ContentProperty, Results);
    }
}
