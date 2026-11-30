using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Material3Expressive.Foundation.Interaction;

namespace ControlCatalog.Pages.Expressive;

public partial class DragHandlePage : UserControl
{
    private readonly MaterialInteractionSource _interactions;
    private MaterialInteractionEvent.DragStart? _drag;

    public DragHandlePage()
    {
        InitializeComponent();
        _interactions = (MaterialInteractionSource)Resources["ResizeInteractions"]!;
        Splitter.AddHandler(Thumb.DragStartedEvent, BeginResize, handledEventsToo: true);
        Splitter.AddHandler(Thumb.DragCompletedEvent, FinishResize, handledEventsToo: true);
    }

    private void BeginResize(object? sender, VectorEventArgs e)
    {
        _drag = new MaterialInteractionEvent.DragStart();
        _interactions.Emit(_drag);
    }

    private void FinishResize(object? sender, VectorEventArgs e)
    {
        if (_drag is { } drag)
            _interactions.Emit(new MaterialInteractionEvent.DragStop(drag));
        _drag = null;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_drag is { } drag)
            _interactions.Emit(new MaterialInteractionEvent.DragCancel(drag));
        _drag = null;
        base.OnDetachedFromVisualTree(e);
    }
}
