using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Reactive;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Server;
using Avalonia.Threading;

namespace SmoothScroll.Avalonia.Controls;

public partial class ScrollPresenter
{
    // Avalonia 12.1.5, ServerCompositionVisual.DirtyInputs.cs. Clip has no
    // animated setter. Keep the direct server write and its invalidation together.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "OnFieldsDeserialized")]
    private static extern void InvalidateFields(ServerCompositionVisual visual, CompositionVisualChangedFields fields);

    /// <summary>The last physical tracker position known to the UI, including alignment
    /// underflow and overscroll. Null for a detached presenter or a logical scroll.</summary>
    public Vector? CompositionPosition => _interactionTracker is null || IsLogicalScrollActive ? null : _trackerPosition;

    /// <summary>
    /// Attaches a scroll-dependent clip and an inner parallax translation to two dedicated
    /// visuals. Returns null until a physical presenter and both visuals are attached.
    /// </summary>
    /// <remarks>
    /// Register and dispose on the UI thread. Capture immutable inputs only. Both callbacks
    /// run on the compositor, with physical tracker position in DIP and the current zoom.
    /// The projection returns local clip bounds and content displacement. Draw the outline
    /// at the local origin. Its translation is applied after the path is complete.
    /// The UI Clip may mirror the last layout for hit testing.
    /// Reserve the content visual's composition Translation for this binding.
    /// Dispose before recycling the visuals or replacing their binding.
    /// </remarks>
    public IDisposable? TryBindScrollMask(Visual mask, Visual content,
        Func<Vector, double, (Rect Bounds, Vector Translation)> project,
        Action<IGeometryContext, Rect> draw)
    {
        Dispatcher.UIThread.VerifyAccess();
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(draw);
        if (IsLogicalScrollActive || _interactionTracker is not { } tracker ||
            ElementComposition.GetElementVisual(mask) is not { } maskVisual ||
            ElementComposition.GetElementVisual(content) is not { } contentVisual ||
            maskVisual.Compositor != tracker.Compositor || contentVisual.Compositor != tracker.Compositor)
            return null;

        var compositor = tracker.Compositor;
        var clipTarget = maskVisual.Server;
        var translationTarget = contentVisual.Server;
        var renderer = AvaloniaLocator.Current.GetRequiredService<IPlatformRenderInterface>();
        IGeometryImpl? clip = null;
        Rect? previous = null;
        var subscription = tracker.ObserveComposition((position, scale) =>
        {
            var (bounds, translation) = project(position, scale);
            if (previous != bounds)
            {
                var geometry = renderer.CreateStreamGeometry();
                using (var path = geometry.Open())
                {
                    path.SetFillRule(FillRule.NonZero);
                    draw(path, new Rect(bounds.Size));
                }
                clip = bounds.Position == default ? geometry :
                    geometry.WithTransform(Matrix.CreateTranslation(bounds.X, bounds.Y));
                previous = bounds;
                SetClip(clip);
            }
            SetTranslation(translation);
        });
        mask.PropertyChanged += MaskChanged;
        return Disposable.Create(() =>
        {
            mask.PropertyChanged -= MaskChanged;
            subscription.Dispose();
            var original = mask.Clip?.PlatformImpl;
            compositor.PostServerJob(() =>
            {
                // A UI clip arriving in the same batch takes precedence over cleanup.
                if (clip is not null && ReferenceEquals(clipTarget.Clip, clip)) SetClip(original);
                SetTranslation(default);
            });
        });

        void MaskChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
        {
            // CompositionTarget.TryHitTest reads the UI-side clip. When a new
            // snapshot is published, retain the current compositor position for paint.
            if (e.Property == ClipProperty) compositor.PostServerJob(() =>
            {
                if (clip is not null && !ReferenceEquals(clipTarget.Clip, clip)) SetClip(clip);
            });
        }

        void SetClip(IGeometryImpl? value)
        {
            clipTarget.Clip = value;
            // A server-side update bypasses deserialization. Mark the same composition,
            // bounds and clip fields dirty as a normal UI clip change.
            InvalidateFields(clipTarget, CompositionVisualChangedFields.Clip);
        }

        void SetTranslation(Vector delta)
        {
            var value = new Vector3D(delta.X, delta.Y, 0);
            if (translationTarget.Translation == value) return;
            translationTarget.Translation = value;
            InvalidateFields(translationTarget, CompositionVisualChangedFields.Translation);
        }
    }
}
