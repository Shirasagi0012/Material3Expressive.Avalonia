# ComposeAnimation Catalog

Run the Avalonia desktop catalog from `modules/ComposeAnimation` with the .NET 10 SDK.

```powershell
dotnet run --project Catalog/Catalog.csproj
dotnet run --project Catalog/Catalog.csproj -- --demo motion/tracks
```

## Choosing a layout sample

Use `--demo <id>` to open one sample.

| ID | What to try | Source |
| --- | --- | --- |
| `motion/tracks` | Start the upper animation and scrub the lower rectangle with the slider. Compare clock-driven `BoundsMotion` with fraction-driven `BoundsTracker`. | [TrackPanel](Demos/Motion/TrackPanel.cs) |
| `content-size/text` | Toggle details to watch the container resize smoothly around wrapping text. | [TextGrowthDemo](Demos/ContentSize/TextGrowthDemo.axaml) |
| `content-size/reflow` | Resize an item in a wrap layout and watch sibling items reflow. | [ReflowDemo](Demos/ContentSize/ReflowDemo.axaml) |

The [native layout guide](../docs/usage/components/native-layout.md) covers `BoundsMotion`, `BoundsTracker`, and four-bound constraint propagation.

## Controls and automation

The speed selector offers 0.25×, 0.5× and 1×. Reset recreates the current demo at 1×. Expand **调试数据** to sample live and target values every 100 ms without resizing the stage. The sidebar offers theme selection and **开发工具** for running individual actions. Each action starts with a fresh demo. Navigating away cancels it.

```powershell
dotnet run --project Catalog/Catalog.csproj -- --list-actions motion/tracks
dotnet run --project Catalog/Catalog.csproj -- --run motion/tracks --action CompareClocks --out /tmp/catalog-actions
dotnet run --project Catalog/Catalog.csproj -- --verify-ui /tmp/catalog-ui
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
- `engine/infinite-transition`（时间控制）：`InfiniteTransition` 与 `Transition` 在 0.5×/1×/3× 速度下；改速时 `InfiniteTransition` 从初值重新开始，`Transition` 按新缩放从起点重算播放时间（与上游一致）。
