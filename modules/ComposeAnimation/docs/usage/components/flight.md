# Flight

`Flight` connects one or more A-to-B control pairs on a shared progress timeline without Lookahead layout. Each endpoint independently runs **Live** in place or as a one-shot **Snapshot** in an overlay, and explicit shuttles choreograph every frame.

## Basic transition

Plain controls default to `Flight.Live(control)`. Choose a built-in shuttle (`Shuttles.MoveA()`, `Shuttles.MoveB()`, `Shuttles.Crossfade()`) or pass a per-frame callback directly. Pass an `IFiniteAnimationSpec<double>` to use a spring, tween or keyframes.

```csharp
using var flight = Flight.Create(stage);
flight.Connect(miniPlayer, fullPlayer, Shuttles.MoveB(
    new SpringSpec<double>(dampingRatio: 0.82, stiffness: 260)));

var end = await flight.AnimateToAsync(1, TimeSpan.FromMilliseconds(600));
if (end == AnimationEndReason.Finished)
    ShowFullPlayer();
```

Each built-in creates one `TargetBasedAnimation<double>` per connection during preparation when given a spec. It samples from 0 to 1 across the shared timeline, including any delay in the spec. `Crossfade` uses the same sample for placement and opacity. A spring can move both layers past the destination while opacity stays in [0, 1].

For a simple curve, pass an `IEasing` directly, as in `Shuttles.MoveB(ComposeEasings.FastOutSlowIn)`. Omit the argument for linear motion.

## Timing and reversal

`Flight.Progress`, `FlightFrame.Progress` and the `Alongside` sampler share a linear position in `[0, 1]`. `Create`, `Seek` and `AnimateToAsync` clamp finite inputs to that range and reject NaN and infinities.

`AnimateToAsync(targetProgress, duration, cancellationToken)` takes the time for a full traversal. A run from 0.7 to 0 with a 600 ms duration takes 420 ms at normal speed. The host's duration scale still applies. Zero duration reaches the target on the first animation frame. Negative durations are invalid.

For custom shuttles and `Alongside`, we recommend creating a `TargetBasedAnimation` once in setup and sampling it with `curve.GetValue(curve.Duration * progress)`. Use `f.Progress` in a shuttle and the callback argument in `Alongside`. This fits the curve to the full timeline. For a delayed start, map a subrange to [0, 1] first. For example, `Math.Clamp((f.Progress - 0.4) / 0.45, 0, 1)` plays from 40% to 85%. A spring can overshoot locally. `Flight.Lerp` allows extrapolation, and layer opacity clamps to [0, 1].

Reversing retraces the same curves, including any spring overshoot. The position stays continuous and the velocity can change direction immediately. To reverse an active transition, call `AnimateToAsync(0, closeDuration)` on the same session. Let the page or controller keep the session alive across requests. Commit final visibility and dispose the session only when the latest run returns `AnimationEndReason.Finished`.

If you already disposed the opening session, keep A and B in their original order and create a new session at B. This applies progress 1 on the first sample and starts playback there.

```csharp
using var flight = Flight.Create(stage, initialProgress: 1, overlay: plane);
flight.Connect(Flight.Snapshot(jacket), spread, albumFlip);
var end = await flight.AnimateToAsync(0, closeDuration);
if (end == AnimationEndReason.Finished)
    showShelf();
```

Use the last committed page state to choose the starting value. The default is 0. You can also start from a saved drag position such as 0.43. For a default overlay, omit the argument or write `overlay: default` to disambiguate the overloads.

Concurrent `PrepareAsync` calls share one preparation. Canceling a later wait only cancels that wait. If preparation fails or the first caller cancels, Flight releases temporary resources and keeps the connections for another attempt. Setup runs again on retry. Disposing a session or ending its host scope is final.

## Live vs. Snapshot endpoints

| Endpoint | What moves during flight | Notes |
| --- | --- | --- |
| `control` or `Flight.Live(control)` | The real, mounted control in place | Keeps live content and child animations running; inherits ancestor clipping and native visual-tree Z-order |
| `Flight.Snapshot(control, rasterScale?)` | A bitmap captured once during `PrepareAsync` in the overlay | Escapes ancestor clipping (such as `ScrollViewer`); hides the original in place while preserving layout; default scale follows `TopLevel.RenderScaling` (clamped at 4096 px per edge) |

All four combinations (`Live → Live`, `Snapshot → Live`, `Live → Snapshot`, `Snapshot → Snapshot`) work in both directions.

Keep both endpoints attached, visible and laid out. To capture B before showing it, set the opacity of its outer container to zero and leave B itself opaque. Use `Alongside` to reveal that container together with the first frame. The page commits its final visibility before disposing the session.

A snapshot's `Size` stays at the captured logical dimensions. Its `Bounds` follow the source when layout changes. The next sample or `RefreshBounds()` fits the original bitmap to the new resting geometry. `Place(rect)` and custom `Transform` matrices always work from the captured size.

## Multiple sibling connections & scrubbing

Split independent moving parts into non-overlapping sibling subtrees and connect each pair to the same `Flight`:

```csharp
using var flight = Flight.Create(stage);
flight.Connect(miniSurface, fullSurface, Shuttles.MoveB());
flight.Connect(Flight.Snapshot(miniCover), fullCover, flipCover);
flight.Connect(miniTitle, fullTitle, Shuttles.Crossfade(ComposeEasings.FastOutSlowIn));

await flight.PrepareAsync();
flight.Seek(0.43); // Order-independent pure frame sampling
```

Every layer resets to its resting transform and default opacity (`1`, or `0` for a snapshot's hidden in-place control) before each frame sample, so jumping directly via `Seek(t)` never leaks stale state from previous frames.

## Original controls and snapshots

Use `f.A.OriginalOpacity` and `f.B.OriginalOpacity` to reveal the original control in place. Both opacity values clamp to [0, 1] and reset before every sample.

| Endpoint | `Opacity` | `OriginalOpacity` |
| --- | --- | --- |
| Live | Mounted control, default 1 | Same value. The last write wins |
| Snapshot | Bitmap in the overlay, default 1 | Original control in its parent, default 0 |

For example, at the start of a transition out of a scroll viewer, the original jacket preserves the viewport clip. The moving snapshot can then travel outside the viewport. When jumping backward with `Seek`, the original returns to its default opacity unless the shuttle explicitly reveals it again.

```csharp
flight.Connect(Flight.Snapshot(jacket), spread, f =>
{
    var t = f.Progress;
    f.A.OriginalOpacity = t == 0 ? 1 : Math.Clamp((t - 0.75) / 0.25, 0, 1);
    f.A.Opacity = t > 0 && t < 0.5 ? 1 : 0;
    f.B.Opacity = t >= 0.5 ? 1 : 0;
    (t < 0.5 ? f.A : f.B).Place(Flight.Lerp(f.A.Bounds, f.B.Bounds, t));
});
```

## Live endpoint properties

Register a styled property with `ctx.A.Property(...)` or `ctx.B.Property(...)` during setup. The handle writes only to that Live endpoint. Access the resting geometry through `ctx.A.Bounds` and `ctx.B.Bounds`. Each sample resets the property to its value at setup. Repeated requests for the same property on the same endpoint share one value.

This example uses a snapshot of the jacket and a live detail border. The shuttle samples a `TargetBasedAnimation` with the shared progress so seeking and reversing also drive the corner radius.

```csharp
flight.Connect(Flight.Snapshot(jacket), spread, Shuttles.Create(ctx =>
{
    var radius = ctx.B.Property(Border.CornerRadiusProperty);
    var curve = new TargetBasedAnimation<CornerRadius>(
        new TweenSpec<CornerRadius>(TimeSpan.FromMilliseconds(300)),
        new CornerRadiusConverter(), new CornerRadius(12), spread.CornerRadius);

    return f =>
    {
        var t = f.Progress;
        var rect = Flight.Lerp(f.A.Bounds, f.B.Bounds, t);
        f.A.Place(rect);
        f.B.Place(rect);
        f.A.Opacity = 1 - t;
        f.B.Opacity = t;
        radius.Value = curve.GetValue(curve.Duration * t);
    };
}));
```

- A snapshot is already rendered. Requesting a property on that endpoint throws during setup. Use the layer's opacity and transform to animate the bitmap.
- Opacity, render transform, transform origin and Z order are reserved. Use `Opacity`, `OriginalOpacity`, `Transform` or `Place(rect)` on each frame. Live controls keep their native stacking order.
- Driving `Width` or `Height` preserves the Live endpoint's pre-flight geometry. For real layout, set those dimensions and use a translation for positioning.
- Flight revokes its animation-priority contributions on disposal, rollback or host detach, exposing the latest underlying bindings, styles and local values.

## Accompanying animations

Use `flight.Alongside` before preparation to animate visuals without a matching endpoint. The setup callback receives a dedicated `FlightAlongsideContext` with `Opacity` and `RelativeTransform`. Its sampler receives the same linear progress as each shuttle, including the initial frame, seeking and reversal.

```csharp
flight.Connect(Flight.Snapshot(jacket), spread, albumFlip);
flight.Alongside(ctx =>
{
    var dim = ctx.Opacity(scrim);
    var shift = ctx.RelativeTransform(shelf);
    return progress =>
    {
        dim.Value = 0.45 * Math.Min(progress / 0.6, 1);
        shift.Value = Matrix.CreateTranslation(-36 * ComposeEasings.FastOutSlowIn.Ease(progress), 0);
    };
});
```

To reveal a hidden parent while its Live children animate, register `var parent = ctx.Opacity(hiddenHost);` and return `_ => parent.Value = 1;`. See the [mini player](../../../Catalog/Demos/Flight/MiniPlayerFlightDemo.axaml.cs) and [shelf](../../../Catalog/Demos/Flight/ShelfFlipFlightDemo.axaml.cs) examples.

- Flight prepares the shuttles first, then runs each `Alongside` setup once per preparation attempt. Each frame samples all shuttles and accompanying animations before committing their values together.
- Opacity resets to its value at setup and clamps writes to [0, 1]. Local transforms reset to identity and optionally override the transform origin. A shuttle's `ctx.MeasureBounds(visual)` excludes these transforms, so moving the shelf keeps the jacket's resting bounds stable.
- Within one setup, requesting the same property again shares the handle. Use the same origin for repeated transforms. Separate declarations can drive different properties on one visual. Conflicting property claims, endpoints (including snapshot originals) and overlay layers are rejected during preparation.
- Disposal, failed preparation and host detach revoke the temporary bindings. The latest underlying values become visible.

## Overlays and measurement

- `ctx.AddOverlay(control, ctx.B.Bounds.Size)` mounts a temporary control. Its `FlightOverlayLayer` supports `Layout(rect)` for real relayout. Only endpoint layers expose `OriginalOpacity`.
- `FlightLayer.Transform` maps layer local coordinates into host coordinates and supports 3×3 perspective matrices. `FlightLayer.ZIndex` controls snapshot and temporary overlay order, defaulting to registration order each sample.
- `ctx.MeasureBounds(visual)` on the shuttle context measures resting bounds in host coordinates, including layout changes such as scrolling.

## Overlay mounting

`Flight.Create(host)` lazily mounts an overlay onto the host's `AdornerLayer` only when snapshots or `AddOverlay` are used (inheriting host `ThemeVariant`, `Resources`, `Styles`, and `DataContext`). When you need the flight overlay sandwiched between sibling layers (for example, below a pinned top bar), place a plain `<Panel x:Name="FlightOverlay" IsHitTestVisible="False" />` in your layout and pass it to `Flight.Create(host, FlightOverlay)`.
