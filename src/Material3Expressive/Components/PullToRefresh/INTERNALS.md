# Pull to refresh 内部机制与维护说明

## 1. 上游基线与职责映射

AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c` 与 Core `81dc27113bb08670ce8db88a70bdb2bff2328c06` 的
`compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/pulltorefresh/PullToRefresh.kt` 内容相同。

| 上游符号 / 职责 | 本地类型 / 成员 | 对应说明 |
| --- | --- | --- |
| `PullToRefreshStateImpl` | `PullToRefreshState` | Float Animatable、默认弹簧、距离与运行状态 |
| `PullToRefreshSampleCustomState` | 派生 `PullToRefreshState`、受保护 `AnimateToAsync` | 自定义操作复用相同的 Animatable 和挂载生命周期 |
| `PullToRefreshDefaults.IndicatorBox` | `PullToRefreshIndicatorBox` / 内部 Layout | 软尺寸、仅顶部裁剪、图层平移、条件阴影 |
| `Indicator` / `CircularArrowProgressIndicator` | `PullToRefreshIndicator` / `PullToRefreshArrow` | 箭头与现有 CircularProgressIndicator Crossfade |
| `LoadingIndicator` | `PullToRefreshLoadingIndicator` | 现有 ContainedLoadingIndicator 的确定/不确定重载 Crossfade |
| `ArrowValues` / `drawArrow` | 同名内部计算和 Skia 绘制 | Float 运算、超阈值张力和物理像素箭头 |
| `Modifier.pullToRefresh` | `PullToRefreshHost` | 只挂载滚动参与者和状态，正文通过单个 presenter 布局；指示器可放在宿主外 |
| `PullToRefreshBox` | 同名 ContentControl | 正文与默认/自定义 Indicator 槽，自动连接唯一纵向物理视口 |
| `PullToRefreshModifierNode` | `PullToRefreshScrollBehavior` / `PullToRefreshScrollParticipant` | 共享 Float 距离算法，显式与合成 pre/post，UI pre-fling、刷新请求及回弹 |

## 2. 关键机制与架构契约

State 保存原始 Float，不额外钳制到 0–1。两个动画方法使用 Animatable 的默认弹簧，保持速度和取消语义；
它们不是 Material MotionScheme 动画。显式 Snap 可在未挂载时执行。消费方共享窗口根下的子作用域，最后一个消费者离开时取消运行，保留值，重挂后可继续操作。

`PullToRefreshState` 可派生，三个操作均为 virtual；`AnimateToAsync` 接受有限动画规格，默认 null 仍走原默认弹簧。
`IPullToRefreshState` 用 INotifyPropertyChanged 表达上游的两个可观察值，三个异步操作使用 Task/CancellationToken。内置状态继续管理距离 Animatable；应用拥有自定义状态及其资源。
指示器只订阅/退订，滚动策略传递自己作用域的取消令牌。内容的 Animation 优先级绑定接受任意通知源。
空属性名通知代表全部属性变化。迁移和示例见 README。

图层位移为 `fraction * round(maxDistance * density) - measuredHeightPx`，再转换到 DIP。布局尺寸保持不变；
裁剪只限制 y≥0，不能使用 ClipToBounds 把下方内容和侧边阴影裁掉。背景不应用 Surface 的 tonal elevation。
Compose 的 LTRB 极值转换成 Avalonia 的 xywh 时需为宽度和变换留下浮点余量，避免 Skia 溢出后整层消失。
尺寸、默认圆角、颜色、高度和 Effects spring 从主题提供，不在属性元数据复制默认值；Expressive 尺寸和颜色引用 LoadingIndicator Token。

刷新 Crossfade 与箭头阈值透明度复用 ComposeAnimation。透明度目标在 fraction≥1 时为 1，否则为 .3；同一侧连续改变距离不能重启动画。
箭头复用 `AnimatedState` 的 AfterFrame + Restart：按 `animateFloatAsState` 的 SideEffect 提交顺序，
在旧动画当帧采样后取最新目标；帧间多次跨越阈值只提交最终目标。中断先取消旧任务，再从当前显示值
以零速度和新首帧启动，不沿用裸 Animatable 的旧速度/时间基准；距离状态自己的可中断弹簧语义不受影响。
旧内容保留到 Crossfade 结束才卸载，取消其持续动画。动画对 Avalonia 属性以 Animation 优先级绑定，释放恢复底层属性源。
Expressive 确定模式在 fraction>1 时整体额外旋转 `-(fraction-1)*180°`，模式切换创建各自的 LoadingIndicator 状态。
其内部画布保持 LoadingIndicator Token 的 requiredSize，在小父约束内居中溢出，由外层形状裁剪。
Crossfade 启用 Avalonia 完整图层透明度合成；内容仅在透明度小于 1 时按图层尺寸裁剪，复现 Compose Auto 离屏层。
卸载先隐藏并断开拥有的 Crossfade，再移除子树，避免子动画在已释放的作用域上继续启动。

滚动 behavior 在实际密度中累计 Float 像素，threshold 取整后计算 .5 拖动倍率和张力，公开入参/返回值为 DIP 与 DIP/s。
pre 仅消费向上的 UserInput，post 消费剩余输入并发布比例；side effect、禁用或 State 动画中不消费。
释放不检查 enabled，严格 `adjustedDistance > threshold` 才发出请求；向上速度或未拉动时消费为零。
刷新状态变化按重组提交边界合并，旧帧先采样，随后执行阈值/隐藏动画；finally 保留上游清零和阈值赋值顺序。
显式 behavior 不注册 ScrollViewer；自动 Box 的数值参与器在组合线程消费位移，通过有序快照在 UI
发布相同状态。首次越阈值的 touch/pen 输入仅扣除固定 Core 的 18 DIP slop。Double 协议出口夹取
Float 舍入产生的微小超额，内部距离运算不变。共享参与与异步释放见[决定 §39](../../../../docs/DECISIONS.md#39-物理滚动共享参与与异步释放)。
Box 默认拉伸内容以给 Avalonia ScrollViewer 有限视口，这是相对于 Compose 默认 TopStart 的布局适配，
不改滚动算法；外部可覆盖内容对齐。自定义 Indicator 拥有自己的状态绑定与 MaxDistance。
State 替换保留累计距离、不 Snap 新状态；取消旧本地 scope 并用代次隔离迟到任务属于框架生命周期适配，
不声称固定上游 update 本身执行取消。刷新事件中同步移除或换源后，旧回调不再动画新状态。
已开始的拖动取消遵循固定 Core `DragGestureNode.processDragCancel` 的零速度 onDragStopped，
故拉动未越阈值会回弹、超阈值仍请求刷新。仅有实际异步释放消费者时启用这一捕获丢失路径；
卸载或显式 CancelScroll 仍废弃事务，不从已卸载 owner 触发请求。

箭头保留上游不寻常的两个运算：外层 rotate 的参数是未乘 360 的 rotation；箭头局部角度为 endAngle 减物理像素 strokeWidth。
不能因视觉直觉将它们改为其他角度。Skia 图元在实际密度的物理像素中构造，并消费合成层 CurrentOpacity。

## 3. 已确认决定与已知差异

- **独立滚动宿主**：`PullToRefreshHost` 对应 Modifier.pullToRefresh，仅自动连接一个纵向物理视口；外层跳过内层管理的视口。`PullToRefreshBox` 在此基础上提供指示器。
- **本轮授权的保存边界**。固定 `PullToRefreshStateImpl.Saver` 只序列化当前 Float。内置 `Save/Restore` 对应这个值，延续日期选择器由应用持有快照的规则。Avalonia 没有隐式 rememberSaveable 宿主，跨页面持久化由调用方选择。自动连接限于唯一纵向物理视口。逻辑单位、横纵分流和多个并列视口均缺少唯一的纵向物理位移，明确使用显式策略。
- **显式形状**：IndicatorBox.Shape 对应固定上游 shape，经 Surface 统一背景、阴影和内容裁剪。两种内置指示器继承此属性，双端使用 IndicatorBox 自定义内容组合进行比较。
- **未经验证**：实体触屏/触控笔、屏幕阅读器客户端和非 Windows 平台。原生 raw-touch 现已覆盖，不能推广为实体设备验收。
- **换状态**：固定上游的圆箭头由 `remember { derivedStateOf { progress() ... } }` 捕获首次 progress。换源后，绘制和位移读新状态，透明度仍读旧状态。本地所有呈现跟随当前 State，避免继续订阅已替换的 ViewModel。

本轮授权修正了原先直接将 `Task<AnimationResult>` 当作 `Task` 返回而丢失中断的问题。
固定 `Animatable.animateTo` 被抢占时会取消协程，`pull-refresh-scroll.callback` 和 `.detach` 均显示 canceled 且 velocity 为零。
在内置状态的异步边界恢复取消，外部实现完成后再检查释放令牌。回退可一并撤回状态与滚动适配，代价是重新接受旧释放的过期速度。

回弹卸载时保留最后一个已采样距离，卸载即断开，避免销毁后仍访问关联的窗口。
`pull-refresh-scroll.detach-commit` 和 `pull-refresh-host.detach-commit` 在同一帧采样后移除，末值与参考相同。
保留原 `.detach` 检查直接移除，Core 在重组前多采 1 ms 或一帧。业务如需重组顺序，可用
`AnimationScope.GetRoot(window).ScheduleFrameCommit(...)` 安排移除。自定义 Tween 仍可有 Float 量级尾差。

本轮授权把 Crossfade 的目标写入移到帧末。原本在两次采样之间立即重定向，导致 81 ms 的反向丢掉旧弹簧末次速度。
`pull-to-refresh.dynamic.{circular,loading}.{refresh,reverse}` 与 `external-pull-state.loading.reverse`
逐帧读取两个实际图层的顺序、数量与透明度。使用 Float 弹簧后读数相同，图像在原容差内。
初次装配仍立即使用当前状态，同帧回退和卸载取消排队目标。现在由 `Crossfade.TargetCommitPhase` 管理这三种情况，删除指示器的额外队列。回退时可单独恢复同步目标更新，反向将重现约 0.013 的透明度差。

[正文惯性](../../../../docs/DECISIONS.md#50-嵌套正文的纵向释放)由合成线程执行。
`pull-refresh-host.reverse`、`pull-refresh-box.dynamic.expressive.reverse` 与新增不碰边的
`pull-refresh-host.body-fling` 重复捕获稳定，三个场景的距离和正文位置逐帧相同。

回调前排空位移快照，等待 UI 状态操作后返回剩余速度；新输入、换源和卸载取消旧事务。祖先 pre、正文、
反向 post 的次序适用于标准 AppBar 共存；逻辑/双轴/歧义视口明确不连接。普通 Core 滚轮默认不发 pre-fling，
滚轮 idle 不产生刷新请求。

<a id="外部状态验证2026-11-09"></a>

## 4. 验证入口

`pull-refresh-host` 用固定 Compose 的真实 `Modifier.pullToRefresh`，比较无指示器时原始触摸、正文消费、反向、禁用、刷新及回弹中的卸载。行为测试 `StandaloneHostOwnsOnlyItsBodyAndDoesNotCompeteWithAnEnclosingBox` 覆盖内外宿主视口归属转移。

- `tests/Material3Expressive.Tests/PullToRefreshTests.cs`：距离、动画中断、共享消费者、换源、透明度、Crossfade、资源更新、尺寸约束及卸载。
- `PullToRefreshCases.cs` / `.kt`：传统/Expressive、距离阶段、明暗、RTL、受限空间、颜色与距离覆盖、自定义内容及刷新/反向/卸载；含半透明绘制和帧内目标合并。
- `./tests/VisualParity/parity.ps1 self-test --family pull-to-refresh`；实际结果以生成报告为准。
- Catalog：`PullToRefreshDemo`，示范真实自动正文、显式控制距离、外部状态与刷新状态。
- 自定义运动：`pull-to-refresh.custom-motion.*` 覆盖传统/Expressive 的高回弹、反向/Snap 和卸载重挂；`pull-refresh-scroll.custom-motion.*` 验证滚动策略调用派生操作。行为测试另检查显式取消、共享消费者及任务释放。
- `ExternalPullToRefreshStateTests` 及双端外部状态用例覆盖阈值、换源、卸载和重新挂载。`PullToRefreshBoxTests`、`PullToRefreshReleaseLifetimeTests` 检查自动正文的实际 raw-touch、视口归属和释放任务生命周期。
