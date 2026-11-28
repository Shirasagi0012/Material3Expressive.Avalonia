// SheetDefaults.kt / BottomSheetDefaults.DragHandle, fixed AndroidX baseline. Apache-2.0.
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

/// <summary>The decorative horizontal grip used in bottom sheets, including its vertical padding.</summary>
public class BottomSheetDragHandle : TemplatedControl
{
    public static readonly StyledProperty<double> HandleWidthProperty =
        AvaloniaProperty.Register<BottomSheetDragHandle, double>(nameof(HandleWidth));
    public static readonly StyledProperty<double> HandleHeightProperty =
        AvaloniaProperty.Register<BottomSheetDragHandle, double>(nameof(HandleHeight));
    public static readonly StyledProperty<MaterialShape?> ShapeProperty =
        MaterialSurface.ShapeProperty.AddOwner<BottomSheetDragHandle>();

    public double HandleWidth { get => GetValue(HandleWidthProperty); set => SetValue(HandleWidthProperty, value); }
    public double HandleHeight { get => GetValue(HandleHeightProperty); set => SetValue(HandleHeightProperty, value); }
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }

    private MaterialSurface? _surface;
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _surface = e.NameScope.Find<MaterialSurface>("PART_Surface");
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new HandlePeer(this);
    private sealed class HandlePeer(BottomSheetDragHandle handle) : ControlAutomationPeer(handle)
    {
        protected override string? GetNameCore() => base.GetNameCore() is { Length: > 0 } name
            ? name : BottomSheetStrings.Get("BottomSheetDragHandleDescription");

        protected override Rect GetBoundingRectangleCore()
        {
            // The semantics modifier is inside the vertical padding and outside the Surface.
            if (handle._surface is not { } surface || TopLevel.GetTopLevel(handle) is not { } root
                || surface.TransformToVisual(root) is not { } transform)
                return base.GetBoundingRectangleCore();
            return new Rect(surface.Bounds.Size).TransformToAABB(transform);
        }

        protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => [];
    }
}
