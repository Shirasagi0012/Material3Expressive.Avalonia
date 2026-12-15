# AnimatedVisibility / enter-exit

## Reference and responsibilities

Reference: `docs/upstream-baseline.json`, AndroidX
`f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`,
`compose/animation/animation/src/commonMain/kotlin/androidx/compose/animation/AnimatedVisibility.kt`
and `EnterExitTransition.kt`. The selected Compose Multiplatform Core has the same two files.

- `AnimatedVisibility` owns the source connection and one presentation. Its layout policy alone
  removes the outer target footprint. `Content`/`ContentTemplate`/`Source` replacement retains
  the existing reset contract; changing only the control template preserves the presentation.
- `AnimatedVisibilityScope` owns the shared three-state transition, preparation and resources.
- Each effect owner (`AnimatedVisibility`, `AnimateEnterExit`, `ContentSlot`) owns its own
  `EnterExitMotion`, registered through `Scope.Own`. A layout only connects to a motion.
- `EnterExitMotion` retains active effect definitions and deferred animation channels across
  reversal and template replacement. `trackActiveEnter`/`trackActiveExit`, segment spec selection,
  `currentAlignment` and interruption offset follow the reference. Crossfade explicitly overrides
  the alpha spec for all segments.
- `EnterExitLayout` measures full content and applies current values to `EnterExitSurface`.
  Opacity and transform matrix samples use Animation-priority contributions. The user content's
  bindings, logical parent, opacity and transform are not replaced.
  Like the graphics layer in EnterExitTransition.kt, fade the subtree once. Avalonia pushes a visual's
  opacity before its own render options. EnterExitLayout requests full opacity handling on behalf of
  its immediate child EnterExitSurface only while translucent. At endpoints it inherits again.
- `EnterExitContentPresenter` keeps native content/template creation and rendering, and supplies
  independent decoration geometry for the cooperative target/actual policies.

## Layout and preparation

All visibility nodes join an ancestor domain using `RegisterInherited`; they never create a local
domain themselves. Outside a domain they keep native visibility animation. Cooperative content
can be used directly; ordinary content still requires an explicit `LookaheadBoundary` in a target tree.

`ILookaheadPreparationParticipant` realizes templates before observing/building the target tree.
Target callbacks neither realize templates nor create/sample animation channels. Presented content
and its data template are withheld while absent, even if a containing domain applies the host template.
Only the first actual measure releases the scope's initial layout preparation.

Target measurement retains full content geometry. Approach measures with current incoming
constraints and uses the committed target content size as the animation reference; native layout
uses its actual full measurement. Frame samples invalidate only actual measure/arrange/visuals.
Ordinary expand/shrink clips/aligns full-sized content; it does not measure children at the animated width.

`Transition.AnimationsReconfiguring` is an internal synchronization point after state/segment updates
and before channel endpoint selection. It makes active definitions coherent for every channel without
depending on a side effect in the alpha selector. The existing preparation lease prevents completion
while layout-dependent channels are being configured; seek previews do not acquire this lease.

## Accepted adaptations (2026-10-16)

The maintainer approved the implementation structure in the AnimatedVisibility design conversation.

- A hidden target has no outer footprint, including its own Margin/minimum/fixed size preferences,
  while retained descendants remain measurable/placeable. `LayoutWithoutFootprint` and the internal
  `HasLayoutFootprint` result flag express this in both target and actual bridges. Parent-owned space
  is unaffected. This preserves the local absent-content contract; it is not Compose Modifier-order parity.
- Layout and effects use DIP at the API boundary. Under the current refactoring authorization,
  rounded visibility layouts project each sampled size to IntSize and each slide or alignment
  offset to signed IntOffset. The built-in layout springs resolve a one-pixel threshold at
  vectorization, when density is available. Explicit specs retain their thresholds and raw velocity.
  UseLayoutRounding=false preserves continuous size and offset values.
- Effect alignment uses the reference's physical LTR formulas, including in RTL. Ordinary content
  layout still follows Avalonia FlowDirection. This replaces the previous effect-anchor RTL flip.
- Native `IsVisible=false` immediately ends presentation. Source and content/template replacement
  reset the presentation; control-template replacement keeps its scope and motion. Existing environment
  rebuild/drain recovery continues through `ScopeResumeBinding`.
- A hidden ancestor prevents measurement without changing the host's own `IsVisible`.
  Initial and target layout reservations keep that presentation alive until measurement supplies the
  endpoints. Once the last real animation finishes they no longer poll the frame clock. Releasing
  the reservation, registering a channel, or changing a target requests a new frame. A caller's
  `BeginPreparation()` and active siblings still advance normally. This Avalonia-only distinction
  avoids a busy loop when selecting a result hides a search pane in the same event.
- Deferred pending visibility prepares content and participates in state mapping.
  The declaration is reusable. Each presentation owns a fresh transform scope per gesture.
  See the fixed `DeferredEnterExitTransition.kt` (`combinedSlide` and the handoff effects)
  and `EnterExitTransition.kt` (`DeferredTransitionCleanupEffect`). Sample the callback
  in actual layout after target measurement. Repeated layouts cannot reapply forced initial values.
  The offset provider overrides the same LSQ2 calculation used by pointer input. Per-host samples
  and callbacks are released with their presentation. During manual input the last placement
  supplies handoff values for both automatic and manual channels. A frame-committed target can
  arrive after sampling but before placement. Using that newer automatic sample instead would
  jump a frame on release. Only explicitly mutated effects can add new channels at handoff.
- The common source includes `startCatchUp`, which only launches springs for already mutated fields.
  The first writes occur at placement in `combinedSlide`. In the pinned desktop run, frame 7 of
  `visibility-transform.dynamic.interrupt` has an automatic alpha of .6 and x of 102 px but renders
  the manual alpha of .25 at 192 px immediately. Both interrupted cases exercise this order.
  We follow these desktop samples under this round’s authorization. No extra spring runs before
  the first placement. This does not establish the scheduling order of an Android device.
- Veils follow `EnterExitTransition.kt` and share the runtime Oklab converter. The transparent
  endpoint retains its RGB channels. Only a nonzero veil attaches a draw-only visual. A local
  veil is drawn after the child inside the surface. A parent veil is a sibling of the surface.
  For a simultaneous size effect, map the clip back through the scale and translation onto
  the surface so the veil can cover the parent. No geometry is added to target measurement.
  The parent subscription ends on removal or template replacement.
  The fixed `visibility-veil` pairs pass existing thresholds. In four size samples the external
  centering of a 51 px child differs by one physical pixel. Avalonia 12.1.5 `Layoutable.ArrangeCore`
  and `LayoutHelper` round 198.5 to 198, Compose Box rounds it to 199. This round retains native
  parent placement. The child's measured size, internal alignment and timed colors agree.
- Under this round's authorization only active effects allocate channels. A scoped seek retains a
  moving initial value and its source segment across equal child targets. The two-endpoint
  `visibility-seek` cases inspect disposal, total duration, progress and pixels. With the fixed
  Core, removing the last fade after completing 1 → 2 resets the parent value to 1 at rest,
  although current and target are both 2. Its duration observer calls `seekToFraction` again after
  the fraction resets. We restrict resampling to a live seek so a completed animation stays at 2.
  The comparator still reports this difference. See the [runtime guide](../../docs/usage/runtime/transitions.md)
  for delayed registration and migration.

## Checks

`AnimatedVisibilityLookaheadTest` covers stable final header geometry during animated collapse,
zero footprint with retained descendants, hidden templates, reentry, template replacement, pending
target commit/cancellation, preparation retention at zero duration, and active effect replacement.
Existing visibility/content/Crossfade/shared-transition/scope-resume tests cover the shared callers.
Headless results do not certify desktop GPU rendering or Compose visual parity.
