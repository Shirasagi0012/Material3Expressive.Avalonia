# Material Shape for Avalonia

`androidx\graphics\graphics-shapes` ported to Avalonia.

This module is maintained in the Material3Expressive repository and referenced directly by its projects.
Package versions and publishing are described in the [root README](../../README.md#版本与发布).

## Features

- **Material 3 Expressive Shapes** Access the complete set of predefined Material 3 shapes, or customize your own shapes. 
- **Shape Morphing** Create smooth, high-performance animations that morph between any two arbitrary shapes.
- **Avalonia Integration**:
  - Generate standard Avalonia Geometry objects for custom use.
  - Use MaterialShapeView to render static shapes.
  - Use MorphShapeView to implement morphing animations between two shapes.

## Geometry conversion

`RoundedPolygon.ToGeometry()` and `Morph.ToGeometry(progress)` mirror androidx's
`compose/material3/internal/ShapeUtil.kt`, including its `startAngle`, `repeatPath` and
`closePath` parameters.

Two deviations, both deliberate:

- **`startAngle` defaults to `0` here, not `270`.** Upstream's `toPath` is internal and every
  caller re-centres the result, so its default is harmless there. On a public API a non-zero
  default would silently rotate — and, since the rotation is about the origin rather than the
  shape's centre, translate — every shape drawn through it. Pass
  `AvaloniaExtensions.StartAngleTop` when porting material3 drawing code.
- **The rotation is applied about the origin**, exactly as upstream does; the pivot only decides
  where the first anchor's angle is measured from.

## Small and collapsed shapes

This round's authorized decisions (本轮授权) follow the pinned `Point.kt` and
`Utils.kt` for short, nonzero directions. The old length tolerance was intended
to omit invisible contour segments. Applying it to a radial direction made
fully smoothed 32- and 64-point stars with radius 0.001 at the corners produce
NaN coordinates. The distance tolerance still applies to the final contour.
An antipodal arc also clamps the cosine to its mathematical range before the square root.

`CubicBezier.CircularArc` now throws `ArgumentException` if either endpoint
coincides with the center, following the fixed upstream precondition. Previously it
returned invalid coordinates. Validate both endpoints, or use
`CubicBezier.StraightLine(p, p)` to represent a point. No repository caller
requires an invalid arc.

Both upstreams divide by the larger side in `normalized()`. A zero-size
polygon now normalizes to the unit square's center and retains its features.
A constant cubic also stays exactly constant when measured and split. This
allows a loading indicator to morph from a point. Its scale is determined by
the other polygons. For compatibility an explicit center still allows an empty
feature list, unlike the upstream public factory. The existing measurement
fallback uses the resulting single cubic. To roll back, guard zero-size inputs
and zero radii in callers before reverting the shape and indicator changes.

## Known limitations

- `MorphShapeView` builds a fresh `StreamGeometry` for every `Progress` change, i.e. once per
  frame while morphing. This is not an oversight: Avalonia 12's `StreamGeometry` has no rewind —
  `_strokePath` is readonly and re-`Open()`ing *appends* — so a geometry cannot be rebuilt in
  place. Avoiding the per-frame allocation means dropping to a custom draw operation with a
  reused `SKPath`, which trades away the non-Skia backends.

## Gallery

You can explore the capabilities and play with different Material Shapes by building and running the included Gallery App.

<img width="656" height="1035" alt="MaterialShape.Gallery Demo" src="https://github.com/user-attachments/assets/ea687ad3-3101-4d48-8ed7-ae572550dafd" />
