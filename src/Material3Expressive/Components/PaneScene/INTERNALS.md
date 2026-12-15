# 自适应导航场景维护说明

## 1. 上游基线与职责映射

固定 AndroidX Adaptive `988ac9734e82`、Core `81dc27113bb0` 和 `adaptive-navigation3-desktop:1.4.0-alpha01` 的 `compose/material3/adaptive/adaptive-navigation3` 五个 commonMain Kotlin 文件一致。参考端使用 Navigation 3 UI 与 Runtime 1.1.0，执行 ListDetailSceneStrategy 与 SupportingPaneSceneStrategy。Avalonia 的 PaneSceneStrategy 负责条目分组，PaneSceneHost 对应 ThreePaneScaffoldScene.kt 的布局和场景内返回。

## 2. 关键机制与架构契约

策略从栈顶向前扫描。遇到没有对应布局标记的条目即停止；其他场景键跳过，匹配条目保留绝对栈索引。窗格数包括浮层和重排。返回先按四种行为找到相对索引，再从整个栈顶向前检查，若先遇外部条目则结束本场景的返回处理。PreviousEntries 始终包含应保留的外部条目。

相同场景键与布局复用 Scaffold，同一角色复用 AnimatedPane。渲染取各角色最后一个条目；列表详情占位工厂则按逆向扫描最后一次记录，即组内最早列表条目。固定代码的详情边界动画也从最后一个列表条目取值。两套职责由测试分别约束。

## 3. 已确认决定与已知差异

两种布局共享同一个策略类型，各布局的角色标记独立。应用返回栈拥有条目与业务状态，内容由 Avalonia 控件工厂挂载。返回目标查找复用窗格导航器的四种策略。跨场景 NavDisplay、条目装饰器和应用级持久化属于宿主。

`Transition.kt` 先以 Float 插值进度，再乘纳秒时长并取整；FloatSpringSpec 截至整毫秒。默认窗格边界按 PaneMotion.kt 分别对四条物理像素边采样，显式规格保持原值。本轮授权修正了场景入场的创建顺序。旧实现为取得滑动时长，在目标提交帧把新条目和窗格一起挂载，
导致第 8、68 帧各有一个额外的屏幕外节点。按 `ThreePaneScaffoldScene.kt` 的 LaunchedEffect 时序，
仍然提前测量窗格，下一帧提交新条目，卸载前取消尚未执行的工厂。现有可见内容的替换不延迟。
两种策略 × 两个方向共 68 帧的节点、几何和整图全等。Catalog 直接读场景的上一个值决定能否返回，不依赖工厂副作用。
回退可恢复 SceneContent 挂载时立即调用工厂，详见 `PaneSceneTests.SceneEffectComposesEnteringContentOnTheFollowingFrameUnlessRemoved`。

## 4. 验证入口

`PaneSceneTests`、`PaneNavigatorTests` 覆盖场景边界、重复内容键、四种返回条件、单窗格退让、占位与控件复用。双端 `./tests/VisualParity/parity.ps1 self-test --family pane-scene` 检查两个布局在 LTR、RTL 的状态、页面实际边界及转换图像。

### 场景返回手势与端点

本轮授权将系统返回及 Escape 的场景搜索范围缩到前台弹层。过去只查找对话框等 ModalPresenter，独立菜单覆盖场景时可能同时弹出应用页面。
自适应导航按固定 ThreePaneScaffoldScene.kt 独立定义返回进度曲线，当前四个参数与 Material3 BackHandler.kt 相同。

固定 ThreePaneScaffoldScene.kt 在场景内处理 NavigationBackHandler。按展开数将同一三次贝塞尔缓动的进度分别乘 0.1、0.15、0.2，并直接传给普通 seekTo。进入空闲状态后按场景最新目标恢复。每次完成按开始返回时计算的记录数逐条通知应用。Avalonia 的场景按键与布局持有自己的可观察过渡状态，手势更新在两个事件之间保留栈；取消或完成后的动画在帧提交阶段启动。窗口的 Escape 与 BackRequested 只交给当前活动的宿主，模态层优先。

双端 `pane-scene-back` 用真实导航事件比较弹栈次数、条目、动效进度及整图。实体设备的系统手势上报尚未经验证。

### 快速取消与重复预览

窗格用带 FrameScope 的 SeekToAsync 改向，运行中的通道继续以原规格、速度和进度推进新段起点。暂停手势时保持指定进度。旧作用域卸载或被新操作取代时停止；退场中重新进入的窗格保留 PostExit，反向滑动使用 1 物理像素可见阈值。

**本轮授权的取消处理。** 固定 `ThreePaneScaffold.kt` 给退场窗格减 0.1 层。相对次序已正确，
但 Avalonia 12.1.5 仅交换两个空 Decorator 的 ZIndex 时没有重绘重叠部分。双栏支持窗格第 13 帧，
退场内容从 x=1278 px 起遮挡已在前方的窗格，单独重绘可消除末端 2 px。现在动效变更时标记
已有 Surface 重绘。单栏、三栏两种策略及支持窗格双栏共 60 个返回帧全等。
回退可移除换向时的 Surface 重绘，调用方无须迁移。

**列表详情双栏保留从当前可见位置换向。** 固定两端 `AnimateBoundsModifier.kt` 的
`BoundsTracker.updateTargetOffset` 取 `current.topLeft` 作起点，也标有中断问题。
`pane-scene-back.list-detail.2` 在 4× 下前进到第 10 帧，主栏左缘均为 131 px。取消后第 13、18 帧，
Core 先跳到 0 再折返 178 px，Avalonia 自 131 回到 77 px。第 49 帧都在 0。再次预览第 51 帧的进度为零，
Core 直接移至旧目标 352 px，左侧空白。Avalonia 保持 0。依据这一证据，本轮授权确认保留连续位置，
包括首次取消。第 13、18、51、54、57、65 帧的栅格差异仍由比较器报告，栈、弹栈数、进度及终态相同。
`PaneSceneTests.DetailBoundsStayContinuousWhenCancellingAndRepeatingAPreview` 保护两次交接。
不改变现有调用约定。若固定版本更新，先重跑该场景，再重新审视预布局原点。
