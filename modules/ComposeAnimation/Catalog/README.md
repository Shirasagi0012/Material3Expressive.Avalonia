# ComposeAnimation Catalog

Run the Avalonia desktop catalog from `modules/ComposeAnimation` with the .NET 10 SDK.

```powershell
dotnet run --project Catalog/Catalog.csproj
dotnet run --project Catalog/Catalog.csproj -- --demo sheet/music
```

## Choosing a layout sample

Use `--demo <id>` to open one sample. The first five rows below use ordinary Avalonia layout.

| ID | What to try | Source |
| --- | --- | --- |
| `motion/slot` | Change a grid column and expand a label together. Toggle again mid-flight. The marker shows the parent's reserved width. | [MotionSlot](Demos/Motion/SlotDemo.axaml) |
| `motion/items` | Move the first item to the end of a nonvirtualized wrap panel. New containers appear in place. Retained containers slide into their new slots. | [MotionItemsControl](Demos/Motion/ItemsDemo.axaml) |
| `motion/tracks` | Start the upper animation and scrub the lower rectangle with the slider. Compare clock-driven `BoundsMotion` with fraction-driven `BoundsTracker`. | [TrackPanel](Demos/Motion/TrackPanel.cs) |
| `sheet/music` | Pick a song, drag the cover down, then pull up from the mini player. At 0.25× speed, grab a moving cover to reverse the opening. | [Sheet XAML](Demos/Player/MusicPlayerView.axaml) and [view model](Demos/Player/PlayerViewModel.cs) |
| `shared/reflow` | Watch a paragraph wrap at the flying card's current width. Compare it with the scaled contents of `shared/list-detail`. | [RemeasureToBounds](Demos/Shared/SharedReflowDemo.axaml) and [ScaleToBounds](Demos/Shared/SharedListDetailDemo.axaml) |
| `lookahead/prediction` | The outline marks the nested tag's final position before its parent expands. The parent and tag have independent timelines. | [LookaheadRoot](Demos/Lookahead/PredictionDemo.axaml) and [MeasureApproach](Demos/Lookahead/ForecastPanel.cs) |
| `bounds/boundary` | Toggle reflow as the card expands. The editor normally keeps its target width and clips the overflow. With reflow the text wraps at the current width. | [LookaheadBoundary.Reflow](Demos/Bounds/BoundsBoundaryDemo.axaml) |

The [native layout guide](../docs/usage/components/native-layout.md) covers local bounds animation and item movement. The [sheet guide](../docs/usage/components/sheet.md) covers gesture ownership and matching parts across templates. The music demo uses fictional tracks and simulated playback. The player is a standalone `UserControl`. Its view model only handles selection, playback state and the open flag. [MusicSheetDemo](Demos/Player/MusicSheetDemo.axaml.cs) supplies that data context and the catalog diagnostics.

The **预测布局** group contains the expert samples. Each uses an explicit `LookaheadRoot` with finite constraints. Explore `lookahead/size-position` for independent size and placement, `bounds/scroll-frame` for scrolling coordinates and `reparent/live` for changing parents during an active animation.

## Controls and automation

The speed selector offers 0.25×, 0.5× and 1×. Reset recreates the current demo at 1×. Expand **调试数据** to sample live and target values every 100 ms without resizing the stage. The sidebar offers theme selection and **开发工具** for running individual actions. Each action starts with a fresh demo. Navigating away cancels it.

```powershell
dotnet run --project Catalog/Catalog.csproj -- --list-actions sheet/music
dotnet run --project Catalog/Catalog.csproj -- --run sheet/music --action LaunchAndReverse --out artifacts/catalog-actions
dotnet run --project Catalog/Catalog.csproj -- --run lookahead/prediction --out artifacts/catalog-actions
dotnet run --project Catalog/Catalog.csproj -- --verify-ui artifacts/catalog-ui
```

- `--list-actions` prints the action names without opening a window.
- `--run` opens a light-theme desktop window, advances a `ProbeFrameSource` at 1/60 s per step and writes PNGs and a manifest under `<out>/<demo-id>/<action>/`. Each demo also has an aggregate manifest. Substitute `--all` for the demo ID to run all catalog actions.
- `--verify-ui` checks navigation, themes, diagnostics, reset, speed controls and the minimum window size. It saves screenshots and `ui-verification.json` or a `failure.txt` report.

Use a fresh output directory for each run. The exit codes are 0 for success, 1 for a failed check and 2 for invalid arguments.

## Adding a demo

1. Under `Demos/`, derive an internal control from `DemoControlBase` with a public constructor taking `DemoContext context`. Call `InitializeComponent()` when using AXAML. Register it with `[Demo("stable/id", Title = "标题", Page = "分组", PageOrder = 0, Order = 0)]`. Use `Experimental = true` for experimental features.
2. Use the theme classes in [CatalogTheme.axaml](Themes/CatalogTheme.axaml). Place the fixed-height `demo-stage` above `demo-controls` in `demo-root`. Allow room for all animation states. For a `Canvas`, reserve width explicitly. For size transitions, align to the start or center on the changing axis so that stretch does not mask the animation.
3. Supply diagnostics with `AddDiagnostic("宽度", () => current, () => target, "DIP")` or `AddBoundsDiagnostics`. The frame handles sampling.
4. Use the inherited `Motion` scope for engine factories, subscriptions and launches. The shell supplies the frame source and duration scale. In `popup/flyout` the real popup and owner share the same probe clock.
5. Mark public parameterless `void` or `Task` methods with `[DemoAction]`. Use `AdvanceAsync`, `CaptureAsync`, `Assert` and `Click` for the same scenario in interactive and automated modes. Use `AssertEventuallyAsync` to wait for a layout milestone across display refresh rates. `Click` raises the routed event only. Execute a bound button command separately when the action needs both.

`DemoFrame` 负责实例生命周期与展开栏，`CatalogWindow` 负责导航与主题，`CatalogTheme.axaml` 维护统一的视觉样式。已有 demo ID 与动作名称保持稳定，可继续使用原来的调用方式。

`engine/spec-gallery` 使用 `BindAnimatedValue(..., project)` 将七条 Point 动画投影为 TranslateTransform 的 X/Y，
不逐帧覆盖普通属性。该页显式保留 720 DIP 的舞台最小宽度，因为 Canvas 子项不提供自然宽度；
`PlayAndCompare` 也检查途中小球及弹簧过冲位于截图范围，避免仅捕获行标题却将动作判为通过。
2026-11-05 当前动作产生 initial/mid/settled 三张实际截图，50 项断言通过。

## 弹层与新增页面

- `popup/flyout`（显隐过渡）：`Flyout` 中的 `AnimatedVisibility`。`--run` 使用真实桌面平台，弹层是真实的 `PopupRoot`，与窗口共用 `ProbeFrameSource`，因此动作是确定性的。页面只做公开可见的检查（推进、途中关闭后重新打开、所有者上的 `DurationScale` 继承到弹层内容）；内容 Scope 的父级身份与 `AnimationFailed` 计数需要内部 API，由单元测试覆盖（`AnimationScopeRebuildTest.FlyoutContent_ParentsToTheOwnerControlsScope` 等）。
- `lookahead/size-position`（预测布局）：`LookaheadSize` 与 `LookaheadPosition` 的重排、途中改尺寸与运行中换栏。蓝色块内的富文本显示目标宽高，外框按当前动画样本扣除底部间距。
- `engine/infinite-transition`（时间控制）：`InfiniteTransition` 与 `Transition` 在 0.5×/1×/3× 速度下；改速时 `InfiniteTransition` 从初值重新开始，`Transition` 按新缩放从起点重算播放时间（与上游一致）。
