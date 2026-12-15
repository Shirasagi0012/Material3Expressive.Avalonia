# VisualParity 已确认的设计决定

运行入口和结果格式见 [README](README.md)，用例编写规则见 [AUTHORING](AUTHORING.md)，测量与容差算法见 [MEASUREMENTS](MEASUREMENTS.md)。组件特有的适配、差异和证据记在各组件的 INTERNALS.md。

<a id="主键指针时间与原生路由2026-11-05"></a>

## 主键指针时间与原生路由

`AvaloniaHost.Input` 使用窗口自身的 MouseDevice、InputRoot 和 raw-input 路由。共享测试适配器 `HeadlessMouseInput` 按与 Compose 相同的一秒原点注入逻辑毫秒，并将实际发送时间记入 `pointerTimeMs`。Headless 的公开鼠标扩展从秒表取时，截图耗时会影响用这些事件计算的速度。需要比较速度的旧墙钟捕获必须重新采集。

本轮授权下，触摸和滚轮也由两端宿主提供事件时间。旧场景自行反射构造原始事件，日期的 600 ms 前导帧要手工折进时间原点，年份网格和搜索弹层仍有墙钟输入。现由宿主从当前场景时间计算，组件只指定输入类型、位置与方向。保留对话框同一时刻 move 和 down 之间不排空调度器的顺序。历史墙钟样本只能用于对照，回退时应同时恢复两端的时间换算和场景接线。

输入保留指针身份、主键状态和捕获后的越界投递，绘制和送帧由场景显式安排。[PointerTimeTests](Material3Expressive.Parity.Tests/Capture/PointerTimeTests.cs) 检查时间与路由。[pointer-velocity](Material3Expressive.Parity/Cases/PointerVelocityCases.cs) 比较真实手势的释放值，包含同时间戳、反向、暂停和拖动中内容移位。后者的产品行为见 [AppBar 的鼠标布局更新](../../src/Material3Expressive/Components/AppBar/INTERNALS.md#鼠标拖动期间的布局更新)。

[pane-resize](reference/src/main/kotlin/cases/PaneResizeCases.kt) 按 Core `ComposeSceneMediator.desktop.kt` 把 18 DIP 换算成物理像素作为 touchSlop。离屏 `PlatformContext.Empty` 固定取 18 px，会使 `DragGestureDetector.kt` 按 touchSlop / 144 计算的鼠标阈值在 4× 下缩小到四分之一，连带改变拖动后的弹簧起点。
### Headless 平台接口（本轮授权）

旧采集端靠反射构造原始输入，能使用公开引用程序集。接入原生调度器时钟后，Avalonia 12.1.5 的引用程序集禁止应用实现 `IControlledDispatcherImpl` 等接口。使用实现程序集又会触发 `AVA3001`。两个宿主现在仅通过 [HeadlessPlatform.props](../Shared/HeadlessPlatform.props) 选择同一份输入代码和平台接口，并显式禁止打包。警告在已核对的版本上继续显示。升级后先验收本节及下文的时钟回归，再更新警告的适用版本。其他项目和其他告警不变。

原始鼠标、滚轮、触摸参数和设备改为直接构造，签名在编译时核对。内部 HeadlessWindowImpl 的入口仍在 [HeadlessInput](../Shared/Input/HeadlessInput.cs) 内检查。回退到公开引用程序集还需撤去采集时钟、恢复原始事件的反射创建，并重新评估光标闪烁。

## 独立用例、C# 定义与冻结配置

C# 数据源是用例定义的唯一来源。每个组件的测试类按 suite/scenario 标记场景，具体用例 ID 稳定。C# 只扫描指定执行程序集，Compose 只扫描 producer 自己的 jar。校验并筛选后，将所选配置冻结为 JSON。两端用同一份配置调用实际 API，配置参与元数据哈希并写入结果。每次捕获创建独立测试实例，由场景管理资源。这样可以扩充组件用例而无需维护双份矩阵或中央注册表。

## 覆盖与采样由用例作者负责

静态用例覆盖核心外观维度的有效组合，其他维度按实现关系和边界选择。作者负责使静态样本达到目标状态，并在持续动画中从第 0 帧安排采样。动态用例共享输入时间线和观察时刻，围绕实际行为阶段取样。按目标选择测量，结构化读数用于定位视觉或行为差异。具体选择见[用例编写](AUTHORING.md#用例粒度与覆盖选择)。

## Core 布局与语义读取（本轮授权）

固定 Core 的 `LayoutNode.children` 是内部非空节点列表，`semanticsConfiguration` 的 getter
可能重新计算语义。原先各场景按内部方法前缀查找子节点并读缓存，升级时要逐处核验。
[LayoutInspection](reference/src/main/kotlin/capture/LayoutInspection.kt) 统一这一对反射操作与完整前序遍历，
仍读 `_semanticsConfiguration`，保留缓存为空、节点未合并、字段或签名变化时报错的区别。
组件仍决定是否跳过某个子树和是否触发动作，外部报告格式不变。
对照改前保存的日期标题、时段切换、切换按钮、下拉刷新 33 个样本，除制品环境外观测记录相同，逐张 PNG 哈希相同。
升级 Core 时先查上述接口，复核这些代表场景。回退可还原原有局部读取方法。

## Avalonia 采集等待合成完成

`AvaloniaHost.Draw` 在 UI 线程排空 Dispatcher 工作，等待合成批次渲染完成，包括完成回调触发的后续提交。Dispatcher 队列为空时仍可能有待渲染批次。宿主只读检查 Compositor 的待提交、待处理批次及其 `Rendered` 状态。主动请求提交会制造新的工作。超过 20 轮或内部字段类型改变即报错，升级 Avalonia 或切换线程模式时需重新核验。

绘制不推进手动时钟，`Snapshot` 只读取最近完成的图像。[AvaloniaCaptureTests](Material3Expressive.Parity.Tests/Capture/AvaloniaCaptureTests.cs) 检查提交后的像素、渲染回调引起的变化和采样时的帧号。

## 原生计时器与主动绘制（本轮授权）

旧宿主只接管动画帧和可选的根延迟，以保留平台的输入调度。日期自动聚焦和模式切换的重复检查中，
即使逻辑时间相同，额外保存图像也可能让光标提前闪动，两个样本各有 4×92 个物理像素改变。
现在为显式启用 `useDispatcherClock` 的 Headless 窗口让原生 DispatcherTimer 和根延迟共用同一时钟。
保持光标、原始图像、全部测量和阈值。未设置选项的用例和产品不改变计时方式。

[DispatcherClock](Material3Expressive.Parity/Capture/DispatcherClock.cs) 使用
[Avalonia 12.1.5 的实现替换入口](https://github.com/AvaloniaUI/Avalonia/blob/5825bf8c66fba0c11e67c980d8ece6444576bffa/src/Avalonia.Base/Threading/Dispatcher.cs)
保持挂起计时器的剩余期限，并沿用原生队列、信号和循环。仅测试进程启用不稳定接口。每个整毫秒推进根延迟，
到期时调用 Dispatcher 已订阅的唤醒事件，再排空作业。临时停下 HeadlessRenderTimer，退出时恢复。
升级后需复核 ReplaceImplementation、SnapshotTimersForUnitTests、ManagedDispatcherImpl 及渲染器标签，
运行 [DelaySchedulerTests](Material3Expressive.Parity.Tests/Capture/DelaySchedulerTests.cs)
和 DrawWaitsForSubmittedPixelsAndRenderCallbackChanges。回退时移除选项并保留根的手动时钟，
重新检查光标同端重复性。该选项不接管原生动画的秒表或独立线程的系统时间。

## Compose 普通延迟与 timeout 共用宿主时间

单例命令和常驻 worker 都在命令行线程用 `runBlocking(MainUIDispatcher)` 执行一个可挂起场景。
场景创建、布局、输入、绘制及关闭在 Swing 事件线程上串行执行。等候结果和读写 worker 请求留在命令行线程。
固定 Core 的 `RectManager` 在布局结束时派发回调，也会经 `Actuals.skiko.kt` 和 `Actuals.desktop.kt` 使用
Skiko 的 Swing 定时器。如果宿主在另一个线程测量，定时器可能同时恢复 `AwaitFirstLayoutModifier` 等待的
Pager 滚动，导致 `forceRemeasure` 重入布局。与该定时器共用事件线程后，场景挂起时仍能处理事件。
这个入口不推进虚拟时间或补送帧。[调度入口](reference/src/main/kotlin/Main.kt) 与
[首次布局回归](reference/src/test/kotlin/ComposeHostTests.kt) 覆盖连续场景、挂起恢复和释放。

固定 Core 的 `FlushCoroutineDispatcher` 实现普通 delay 调度，timeout 则使用协程库默认的 `invokeOnTimeout`。为使 Tooltip 超时等行为可重复采集，参考进程在初始化协程与 Skia 前启用 coroutines 1.9.0 的 Main delay 路由。`ReferenceTimeoutClock` 将 Compose 调度上下文和显式 Main 的 timeout 转交当前 TestCoroutineScheduler，后台 IO 与 Skiko FrameWatcher 继续使用 DefaultExecutor。

同一进程只允许一个活动宿主。advanceTo 先执行到期任务，frame 再发送一批等待者，退出先取消场景任务再解除调度器连接。升级 Core 或协程库时应核对上下文类型、DefaultDelay 路径，并运行 [ComposeHostTests](reference/src/test/kotlin/ComposeHostTests.kt) 的 `hostTest`，覆盖取消、同期限顺序、被动截图、连续宿主与后台时间隔离。

## 自包含结果、PNG 与独立报告

用例概览链接到单采样点的 YAML，后者保留双端来源、语义、原值和不可用原因。概览计数表示观测次数。PNG 是唯一持久化像素来源，统一为 sRGB 8-bit straight alpha。C# 生成结果和索引，Vite 插件校验并只读提供文件。报告 Worker 解码 PNG，避免 Canvas 读回丢失精度。前端阈值只影响展示，门禁使用运行时结果。

### Headless framebuffer 的 alpha 保留

固定 Avalonia.Headless 的 `GetLastRenderedFrame` 将预乘 framebuffer 的副本标为 Opaque，丢失透明度。测试宿主在原始同步锁内复制已完成 framebuffer，保留其 AlphaFormat 后再规范化为 PNG。私有字段类型改变时采集失败，需要复核。已丢失 alpha 的旧图像须重新采集，重比较无法恢复。依据见 [HeadlessWindowImpl 固定源码](https://github.com/AvaloniaUI/Avalonia/blob/5825bf8c66fba0c11e67c980d8ece6444576bffa/src/Headless/Avalonia.Headless/HeadlessWindowImpl.cs) 和 [FramebufferAlphaTests](Material3Expressive.Parity.Tests/Capture/FramebufferAlphaTests.cs) 中透明、半透明、不透明与被动重复采集的回归。

## Raster 降采样容差试用

保留 4× 原图及其精确差分，按 4×4 块平均得到 1× 图像。整图和每个非空配对布局区域的最大通道差均须 ≤20，逐像素最大通道差的区域平均值均须 ≤1（0～255）。最大差允许边缘的抗锯齿微差，区域均值限制大面积偏色。这是试用阈值，不代表已校准的感知标准。原图不同但满足容差时记为 withinTolerance。结构化事实和重复性仍精确比较。区域和透明像素的处理见[测量约定](MEASUREMENTS.md#raster-容差判定)，回归见 [RasterToleranceTests](Material3Expressive.Parity.Tests/Comparison/RasterToleranceTests.cs)。

## 独立参考准备与顺序执行

`prepare-reference` 在一个常驻 JVM 中顺序补齐参考并发布不可变清单。普通 `run` 固定该清单，重新采集 Avalonia。参考身份或配置不匹配时，在采集前报错。Avalonia 在单进程、单 UI 线程执行，每例独立创建 fixture、宿主和时钟。这样既可摊薄启动成本，也保留清晰的用例边界。

构建冻结到独立目录，选中用例、配置、环境与参考身份写入运行计划。用例结果校验后逐例原子发布，追加进度日志，结束时生成完整索引。执行错误或自检不稳定时保留相应的临时证据。`recompare` 只比较已有证据，不沿用旧重复性结论。共享产物库、并行执行与断点续跑属于后续扩展，是否引入须依据分阶段计时。产物和清理范围见[缓存与完整性](README.md#缓存与完整性)。

### 可执行副本与进程寿命（本轮授权）

旧设计为复用固定构建保留每次重建的完整目录。一次连续开发产生 409 份 Avalonia 与 150 份 Compose 构建，文件长度之和约 252 GiB。正式结果已携带配置、环境、原始图像和哈希，离线重比无需这些可执行副本。

[BuildSnapshot.ForRun](Material3Expressive.Parity/Execution/BuildSnapshot.cs) 先校验已有持久构建。未命中时各会话使用独立目录，逐个复制并核对哈希，避免源目录原地写入或另一会话退出影响当前捕获。默认在 .NET 子进程或 JVM 退出后释放本次副本。代价是相同构建多次运行可能重复复制。需要复用时见[持久缓存选项](README.md#缓存与完整性)。原 `BuildSnapshot.Create` 仍返回持久目录。持久发布遇到并发写入时复核对方的文件集合与内容。旧缓存、参考快照、失败现场与正式结果均不在清理范围内。

Windows 清单键使用正斜杠，传给文件系统时恢复原生分隔符，识别冻结子进程时兼容扩展路径前缀。[定向检查](Material3Expressive.Parity.Tests/Capture/BuildSnapshotTests.cs) 覆盖两个同时持有的副本、源文件重写、长路径和旧缓存损坏。实测 280 字符入口下的 `loading-indicator.dynamic.mode.plain` 与 `loading-indicator.dynamic.detach.contained` 双端重复稳定，退出后两处临时构建都为空，再执行 `recompare --require-match` 通过。

<a id="2026-11-05输入坐标与基线变更夹具的等价性修复"></a>
<a id="2026-11-06buttongroup-自绘内容的颜色失效"></a>

## 双端夹具的输入与绘制

- Drawer 的子项按压从场景包围框左边取物理偏移，以保持 RTL 下的命中位置。RichTooltip 改变显式基线时保留同一槽根，仅更新 alignment lines，使测试观察基线变化。
- 时间侧栏的鼠标和触摸边缘输入均在 PM 可见表面物理左边缘外 3 DIP、高度中点。RTL 下直接将本地 x = −3 映射到窗口会落到右侧。两端在 trace 中提交实际输入坐标。布局角点另按[测量定义](MEASUREMENTS.md#通用读数与组件专用读数)配对。
- 时间侧栏明确使用与本地相同的 Expressive motion。时制切换保留请求时刻和紧随其后的采样，避免把提交时序与稳定布局混为一谈。两端分别通过 `LocalCursorBlinkEnabled=false` 和 `CaretBlinkInterval=0` 保持聚焦光标常亮，避免墙钟改变重复截图。实际焦点、光标形状、颜色和整图继续参与采集。
- SnackbarHost 交接中的标记按钮允许越界绘制，与参考 Canvas 的裁剪范围一致。Card 检查非角色容器的环境前景回退时，两端提供相同的外层内容色并分别读取外层与组件颜色。
- 自绘标记读取继承的 Foreground 时，应将其登记为绘制依赖。Chip 夹具的状态选择器限定为 Chip，以免写入模板后代。这两个条件分别由 [FeedbackFixtureTests](Material3Expressive.Parity.Tests/Cases/FeedbackFixtureTests.cs) 的换色与禁用色回归保护。

<a id="2026-11-06scrollfield-数字项目的必要文字覆盖"></a>

## ScrollField 数字项目的必要文字覆盖

固定 `ScrollFieldDefaults.Item` 将本地化数字与选中排版作为可见内容。`scroll-field-number` 因此捕获真实数字、字号和字重，参考端使用带 fontFamily 的 30 角色 Typography 和 Expressive motion，保留 emphasized 角色。滚动容器与输入场景使用非文字标记，Canvas 两端均按物理坐标绘制并保留窄宽度下的溢出。见 [ScrollFieldNumberCases](reference/src/main/kotlin/cases/ScrollFieldNumberCases.kt)。

## SecureTextField 遮蔽呈现的必要文字覆盖

`secure-obfuscation`、`secure-ime` 使用合成字符串验证末字符揭示、1500ms 隐藏与组合输入。光标设为透明以隔离闪烁，保留实际显示文字、UTF-16 长度、焦点和整图。Avalonia 从实际 shaping 的显示 runs 读取文字，供原生索引使用的占位文本不能代表显示值。桌面键入使用固定 Core 的 AWT KEY_TYPED。

参考夹具将 `PlatformContext.startInputMethod` 交给固定 Core 的 DesktopTextInputService2，经 PlatformComponent.Empty 和 AWT InputMethodEvent 执行实际 adapter 及 Foundation 输入转换。升级时须重新核对反射使用的平台接口。Avalonia 使用 TextInputMethodClient.SetPreeditText，提交时清除预编辑再发送原生 TextInput。此范围仅含程序内客户端，系统输入法窗口需单独验证。见 [Core 夹具](reference/src/main/kotlin/cases/SecureTextFieldImeCases.kt) 与[组件维护说明](../../src/Material3Expressive/Components/SecureTextField/INTERNALS.md)。

## AppBarOverflowIndicator 描述提示的必要文字覆盖

固定 `AppBarOverflowIndicator` 使用本地化内容描述构建 PlainTooltip。描述提示场景以 en-US 和 Roboto 捕获真实文字、布局和整图。纯图标场景使用 MoreVert 路径。提示文字、波纹与参考端重复性分别报告，证据入口见[组件维护说明](../../src/Material3Expressive/Components/AppBar/INTERNALS.md)。

<a id="2026-11-09合成线程输入事务先于显式动画帧"></a>

## 合成线程输入事务先于显式动画帧

PullToRefreshBox 中注入的原始触摸事件先进入 SmoothScroll 合成请求队列。Core 在输入后执行 scheduler.runCurrent 再发帧。Avalonia 因此在 raw input 后先执行 Draw，排空合成事务及 FIFO 通知，再按原定时间发送显式动画帧。这个顺序只适用于需要比较同一输入完成阶段的场景。[ScrollInputFrameOrderTests](Material3Expressive.Parity.Tests/Capture/ScrollInputFrameOrderTests.cs) 检查移动、释放和下一帧等待者的先后，以及 Draw 前后的事件时间和帧时间。

PullToRefreshBox 夹具显式提供与 Core 相同的 PrimaryContainer / OnPrimaryContainer，并保留正文滚动惯性，以便比较真实释放轨迹。

## RTL 几何的有序四角（本轮授权）

固定 Core 的 `LayoutCoordinates.localToRoot` 以物理左上角为 (0, 0)，方向影响布局放置。
Avalonia 12.1.5 在相邻视觉对象镜像策略不同时设置 HasMirrorTransform。以前直接枚举本地 (0, 0)
会把 RTL 的物理右侧当成左侧，还会掩盖真正的负缩放。`AvaloniaMeasurements.Geometry` 现在先按
原生镜像链选定局部 TL、TR、BR、BL，再将四点分别转换到捕获窗口。没有对场景坐标排序。
尺寸、轴对齐包围盒、四角独立数值、精度和栅格判据均保留。显式负缩放仍产生反序坐标。

合并后双端默认使用物理四角的测量定义。旧结果的原生角点仍保留原定义，跨定义比较前需要按用例重新采集。要复现旧数据，回退此次
局部顶点枚举变更。定向自测为 `GeometryMeasurementTests`，双端样本为 `docked-search-bar.static.rtl`
及 `search-bar-gap.static.expanded.*.rtl.*`。

## 固定槽的内容更新和重测（本轮授权）

停靠搜索的 `dynamic.content` 在组合读取应用数据，使用 Catalog 同样的 ContentTemplate 路径。
`dynamic.remeasure` 在两端都直接修改已挂载子项测量时读取的值。过去 C# 两例都走第二条路径。
工具栏侧项同样复用实际模板的固定内容槽，与 Core 的组合作用域保持一致。
输入时刻、取样、图像和测量标准不变。直接替换整个 AnimatedVisibility.Content 的释放语义由动画模块单测验证。

## 桌面默认配色（本轮授权）

此前 82 个文件分别复制固定明暗值。以固定 Core 的 ColorScheme.kt 形参默认值为准，
依次展开 ColorLightTokens、ColorDarkTokens 和 PaletteTokens。固定 AndroidX 与 Core 的
47 组令牌引用相同，另有 SurfaceTint 引用 Primary。生成的 48 对颜色只供应视觉试件。
每个场景仍持有取哪些角色、何时写入和自定义哪些颜色的决定。未选择的角色沿用原本的来源。

在仓库根目录执行 `./scripts/SyncParityColors.ps1 -CoreRepo D:\source\compose-multiplatform-core`
核对已签入的表。核实升级后才加 `-Update`。普通运行不访问上游。新增用例直接使用
[按角色赋值](AUTHORING.md)入口。回退时按每个调用点的顺序重新展开所属角色的明暗字面量。

导航的常规 `navigation-suite` 和 `navigation-suite-item` 保持原平台配色。
每个类型另有 `.fixed` 版本。前者使用固定的 Surface 和 SurfaceContainer。后者在两个宿主父级
提供相同的青色环境色，反馈照常从实际呈现层继承。来自 Core MaterialTheme 的根内容色为
LocalContentColor 默认黑色，本地主题为 OnSurface。切换类型、指针、选中、禁用、徽章与所有读数
均保持一致。平台用例和相同输入的用例分别报告。

## 统一桌面输入环境（本轮授权）

原来个别夹具修正拖动阈值，其他夹具沿用空平台。固定 Core `ComposeSceneMediator.desktop.kt` 的
DesktopViewConfiguration 只用 18.dp 覆盖 touchSlop，其他配置委托给 PlatformContext.DefaultViewConfiguration。
`DragGestureDetector.kt` 的鼠标比例为 1/144。`PlatformContext.Empty` 在 4× 仍给 18px，导致
`pane-resize.bottom.ltr` 第 16 帧把 415.92062px 截成 415px，桌面与控件值为 416.1638px。
[ComposeHost](reference/src/main/kotlin/capture/ComposeHost.kt) 统一补桌面默认值，只在平台仍为默认配置时接管，
保留明确指定的窗口、配置以及组合内部的 LocalViewConfiguration。空窗口原本就已聚焦，尺寸仍取实际场景。
删除组件夹具的重复配置和无固定来源的分栏速度上限，保留原几何及整图比较，加测缩放原值和快速释放。
需要重现空平台时可显式传入委托给 DefaultViewConfiguration 的独立 ViewConfiguration。
回退该提交可恢复旧环境，参考缓存随夹具指纹更新。

## 状态草稿的实际文字

`state-text-field.dynamic.styled-draft` 使用固定 Roboto 和相同的拉丁字母、数字及标点，
以便逐个 UTF-16 单元比较真实样式、字宽、基线与图像。两个外观都实际经过筛选输入、保存恢复和撤销重做。
`editor.style-ranges` 为草稿中原有的半开区间，`text.resolved-weight-argb` 读取最终布局。
前者保留重复区间及添加顺序，后者包含显示回调的叠加。分别报告这两类读数和整图结果。
