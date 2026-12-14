# 自适应导航场景维护说明

## 1. 上游基线与职责映射

固定 AndroidX Adaptive `988ac9734e82`、Core `81dc27113bb0` 和 `adaptive-navigation3-desktop:1.4.0-alpha01` 的 `compose/material3/adaptive/adaptive-navigation3` 五个 commonMain Kotlin 文件一致。参考端使用 Navigation 3 UI 与 Runtime 1.1.0，执行 ListDetailSceneStrategy 与 SupportingPaneSceneStrategy。Avalonia 的 PaneSceneStrategy 负责条目分组，PaneSceneHost 对应 ThreePaneScaffoldScene.kt 的布局和场景内返回。

## 2. 关键机制与架构契约

策略从栈顶向前扫描。遇到没有对应布局标记的条目即停止；其他场景键跳过，匹配条目保留绝对栈索引。窗格数包括浮层和重排。返回先按四种行为找到相对索引，再从整个栈顶向前检查，若先遇外部条目则结束本场景的返回处理。PreviousEntries 始终包含应保留的外部条目。

相同场景键与布局复用 Scaffold，同一角色复用 AnimatedPane。渲染取各角色最后一个条目；列表详情占位工厂则按逆向扫描最后一次记录，即组内最早列表条目。固定代码的详情边界动画也从最后一个列表条目取值。两套职责由测试分别约束。

## 3. 已确认决定与已知差异

两种布局共享同一个策略类型，各布局的角色标记独立。应用返回栈拥有条目与业务状态，内容由 Avalonia 控件工厂挂载。返回目标查找复用窗格导航器的四种策略。跨场景 NavDisplay、条目装饰器和应用级持久化属于宿主。

`Transition.kt` 先以 Float 插值进度，再乘纳秒时长并取整；FloatSpringSpec 截至整毫秒。默认窗格边界按 PaneMotion.kt 分别对四条物理像素边采样，显式规格保持原值。入场首帧 Avalonia 已放置屏幕外的内容时，Core 可能还没有可配对节点。

## 4. 验证入口

`PaneSceneTests`、`PaneNavigatorTests` 覆盖场景边界、重复内容键、四种返回条件、单窗格退让、占位与控件复用。双端 `./tests/VisualParity/parity.ps1 self-test --family pane-scene` 检查两个布局在 LTR、RTL 的状态、页面实际边界及转换图像。

### 场景返回手势与端点

固定 ThreePaneScaffoldScene.kt 在场景内处理 NavigationBackHandler。按展开数将同一三次贝塞尔缓动的进度分别乘 0.1、0.15、0.2，并直接传给普通 seekTo。进入空闲状态后按场景最新目标恢复。每次完成按开始返回时计算的记录数逐条通知应用。Avalonia 的场景按键与布局持有自己的可观察过渡状态，手势更新在两个事件之间保留栈；取消或完成后的动画在帧提交阶段启动。窗口的 Escape 与 BackRequested 只交给当前活动的宿主，模态层优先。

双端 `pane-scene-back` 用真实导航事件比较弹栈次数、条目、动效进度及整图。实体设备的系统手势上报尚未经验证。

### 快速取消与重复预览

窗格用带 FrameScope 的 SeekToAsync 改向，运行中的通道继续以原规格、速度和进度推进新段起点。暂停手势时保持指定进度。旧作用域卸载或被新操作取代时停止；退场中重新进入的窗格保留 PostExit，反向滑动使用 1 物理像素可见阈值。

取消后的中间帧曾有边缘位置差异。`pane-scene-back` 可对照单栏第 18 帧与支持窗格双栏第 13/18 帧。列表详情双栏取消后再预览时，Core 曾从过期的预布局坐标开始而出现暂时空白。Avalonia 按已确认的决定从当前可见位置继续。
