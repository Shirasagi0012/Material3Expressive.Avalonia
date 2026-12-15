# SmoothScroll.Avalonia

Material3Expressive 使用的物理滚动、漫游、缩放与合成线程交互模块。
源码来自 [Shirasagi0012/SmoothScroll.Avalonia](https://github.com/Shirasagi0012/SmoothScroll.Avalonia)
初始版本取自提交 `429c3c685a1e630337024c2500a9814b96fcc10c`，对应原 NuGet `12.0.0.1`。
模块已移植 [PR #3](https://github.com/Shirasagi0012/SmoothScroll.Avalonia/pull/3)
截至 `2890a5745fcba77dd992d7fc3430a77576afbeff` 的库和测试改动，包括连续请求的完成通知、
虚拟列表滚动锚点、延迟挂载与拖动缩放。保留 [MIT 许可证](LICENSE.txt)及[原始使用说明](README.upstream.md)。
源码构建通过 ProjectReference 引用仓内模块。此模块使用 Material3Expressive 名下的包 ID，
以便独立仓库继续维护原来的包。首发版本为 `12.0.0.2-m3`。

| 项目 | NuGet 包 ID |
| --- | --- |
| Controls | `Shirasagi0012.Material3Expressive.Avalonia.SmoothScroll` |
| Interaction | `Shirasagi0012.Material3Expressive.Avalonia.SmoothScroll.Interaction` |

升级 Material3Expressive 时，新包会随主库恢复。显式引用了独立 SmoothScroll 包的应用，
应移除相应的旧引用，避免两个版本的同名程序集进入同一个应用。C# 和 XAML 用法沿用现有命名空间。

## 仓内扩展

子控件捕获指针、处理移动并调用 `PreventGestureRecognition()` 后，尚未开始平移的滚动父级会让出这次拖动。
只处理按下或移动的普通子项仍允许父级滚动。已有的嵌套滚动、双指缩放和正在进行的平移继续走各自的路径。

本轮授权增加 `InteractionTracker.ObserveComposition((position, scale) => ...)`。注册和释放在 UI 线程，初次取值和后续变化在同一合成器的锁内执行。只传入不可变数据或合成器输出句柄，回调中不要访问控件、阻塞或把错误抛到呈现循环。返回的订阅按服务器任务的顺序解除，随后释放输出。它允许多个被动观察者同时工作，不占用纵向滚动参与者，也不改变缩放或边界行为。原调用方无需修改。

### 滚动参与者与缩放（本轮授权）

旧协议直接拒绝挂载参与者后的所有缩放，避免使用滞后的布局范围。现在合成线程已有原始内容尺寸和当前比例，
可以让 `IScrollMovementParticipant` 实现选择 `public bool SupportsZoom => true;`。默认仍为 false。
普通参与者沿用默认的 `GetVerticalBounds` 即可。需要自己调整视口时可这样计算。

```csharp
public ScrollBounds GetVerticalBounds(in ScrollMovementContext context) =>
    context.ScaledExtent is { } height
        ? new ScrollBounds(0, Math.Max(0, height - CurrentViewport))
        : new ScrollBounds(context.Minimum, context.Maximum);
```

`ScaledExtent` 是合成线程按当前比例换算的内容高度，单位 DIP。只配置了显式上下限时为 null。
该值也参与上下文记录的相等比较，原构造和解构参数不变。自定义视口必须和内容一样来自合成线程的状态。
收放以指定中心修正位置，不占用滚动消费量。双指平移仍走原位移协议。
松手时先采集缩放速度，若有纵向释放回调，仅由它决定纵向剩余速度。
回退时移除实现的选择加入属性即可。未适配的实现、原生吸附终点重定向保持原约束。
回归见 [滚动范围](tests/SmoothScroll.Avalonia.Tests/ScrollMovementTests.cs) 和 [松手接力](tests/SmoothScroll.Avalonia.Tests/ScrollReleaseTests.cs)。

### 缩放范围（本轮授权）

原文档要求缩放受上下限约束。原先模板创建前非正目标回到 1，创建后按范围截取，
从 0.75 倍继续缩小时反而可能放大。挂载后还可能把 NaN 写入布局。
现在 `ScrollView`、`ScrollPresenter` 的 `ZoomFactor`、`ZoomTo` 和 `ZoomBy` 共用同一规则。
负值和负无穷停在下限，正无穷停在上限，NaN 按 1 再截取。缩放中心仍要求有限坐标。
配置时使用正有限上下限。分两步更新造成上下限暂时交叉时，按较小和较大值解释。
不合规的单个界限沿用视图的 1 倍回退。收紧界限同步约束已有值。

呈现器属性赋值现与视图一样立即生效。原先依赖呈现器隐式动画的代码改为
`presenter.ZoomTo(target, isAnimated: true)`。原先传 0 来重置的代码改传 1。
如需回退业务行为，在调用前显式把无效目标改为 1。相关渲染和事件用例见
[ScrollViewHeadlessTests](tests/SmoothScroll.Avalonia.Tests/ScrollViewHeadlessTests.cs)。

直接使用 `InteractionTracker` 时，原先客户端读到的初值 0 与合成端的 1 不同。
两端现均从 1 开始，默认范围为 0.1 到 10。捏合、动画和惯性均使用 `InteractionTracker.ClampScale`。
直接写入 `Scale`、`MinScale` 或 `MaxScale` 必须使用正有限值，非法配置或非有限中心会在入队前抛出
`ArgumentOutOfRangeException`。写入 `Scale` 仍是底层直接赋值，需按范围及中心变换时调用
`TryUpdateScale`。需要更大范围的应用请显式放宽边界，依赖 0 判断初始化的应用请独立记录状态。
回退需同步恢复两端初值与各状态的截取逻辑。验证见 [ScrollMovementTests](tests/SmoothScroll.Avalonia.Tests/ScrollMovementTests.cs)。

### 运动参数和触摸回弹（本轮授权）

原先独立呈现器注册了与视图同名的六个数值，却没有复制校验。向 `ScrollPresenter` 直接设置
`ScrollInputMultiplier`、`ZoomInputMultiplier`、两个 `InertiaDecayRate`、`OverscrollElasticity`
和 `OverscrollBounceRate` 现在沿用 `ScrollView` 的默认值和校验。原有独立属性及订阅范围保留。
两个锚点比率仍是共享属性，现明确继承校验，NaN 仍表示禁用对应轴。
Avalonia 12.1.5 的 `StyledPropertyMetadata.GenerateTypeSafeMetadata` 会移除其他所有者的校验回调。
应用请传入非负输入倍率、0.01 至 0.9999 的衰减率、0 至 1 的弹性和正有限回弹倍率。
自定义方向请在输入层转换，不能再用负倍率反向。回退只需恢复独立呈现器原注册。

直接使用 `InteractionTracker` 时，两个惯性衰减率的读数现与首帧实际采用的 0.95 一致。
原来读到的 0 不能用于推算轨迹。控件仍使用 80 毫秒半衰期。可用 `InteractionTracker.ClampInertiaDecayRate`
计算生效范围。直写衰减率及 `ConfigurePhysics` 的参数必须有限。
`InputElementInteractionSource` 的两种输入倍率和可选的 `VerticalTouchSlop` 必须非负、有限。
非法设置将抛出 `ArgumentOutOfRangeException` 并保留旧值。要关闭自定义阈值请传 null。
回退时应一同恢复输入校验及旧的读取规则。没有依赖非法配置的调用方不需迁移。

边界移动时按当前弹性反算触点距离；旧反算固定为 0.5，导致非默认值的位移突变。
松手回弹沿用原来的临界阻尼方程。当每帧的阻尼项会反转速度时，用该方程的解析解，
避免低帧率或大倍率把正文推过边界。普通帧长沿用已有采样。回退校验和物理积分可分别进行。
相关回归见 [ScrollViewHeadlessTests](tests/SmoothScroll.Avalonia.Tests/ScrollViewHeadlessTests.cs)
和 [ScrollMovementRegressionTests](tests/SmoothScroll.Avalonia.Tests/ScrollMovementRegressionTests.cs)。

### 参与者的触摸越界（本轮授权）

`IScrollMovementParticipant.SupportsOverscroll` 默认返回 false。实现显式返回 true 后，
触摸或笔拖出上下边界时，先执行前置消费、正文、后置消费，最后仅把 `Remaining` 中朝向边界外的
距离用于拉伸。同一方向的后续样本按未压缩距离累计。反向先收回已拉出的距离，余量才作为下一笔
`Requested` 进入分发。纯收回、释放回弹、取消归位都不向参与者伪造滚动。

跟踪器的 `Position` 包含视觉拉伸。参与者收到的正文位置及视图的 `Offset` 保持在范围内。
在已拉出时松手按回弹方程处理，速度足够反向越过边界时才把进入正文的部分交给参与者。
从范围内发起的自定义惯性轨迹、鼠标、滚轮和程序滚动保持原有的边界行为。
取消或把弹性设为零会立即归位，下一笔拖动无需抵消旧拉伸。
原有参与者不需迁移。回退可关闭参与者开关或将呈现器的 `OverscrollElasticity` 设为 0。
验证见 [指针、位移和释放](tests/SmoothScroll.Avalonia.Tests/ScrollMovementRegressionTests.cs)。

### 手势与释放

分页、日期行等不公开物理 Extent 的后代可以实现 `IScrollGestureSource`。按下时用 `GestureAxis` 保留自身触摸与笔拖动方向，未启用时返回 null。`IsWaitingForDrag` 只对已记录、尚未超过阈值的指针返回 true，供可点击后代取消按压时移交捕获。平滑视口仍可接管正交方向和缩放，普通 `IScrollable` 子项沿用原有链式传递。

`InteractionTracker.ConfigureVerticalScroll(factory, canConsumeAtBoundary, preFling)`
增加可选异步释放回调。距离为 DIP、速度为 DIP/s，正 Y 增加滚动 Offset。
回调在 UI 线程接收可用纵向速度，返回其消费量；不得超过可用量或改变符号。
消费后剩余速度交回合成线程，横向速度保持原值。
`ConfigureVerticalScrollRelease(callback)` 可单独有序更新该回调，保留原参与者与动效；
移除最后一个释放消费者时传 null，恢复原直接释放路径，不引入无意义的 UI 往返。

释放请求先停留在有身份的事务中。此前滚动快照经原通知队列发送到 UI 后才调用回调，
即使零速度也等待回调完成。组合线程不等待 UI 或 Task，也不从 UI 回读控件。
新输入、显式取消、绝对定位、重配置或卸载取消令牌并废弃旧事务；忽略取消的旧回调
完成后不能启动旧惯性。没有回调时保留原释放路径。

本轮授权增加 `IScrollMovementParticipant.CreateVerticalFling(velocity)`。默认返回 null，沿用原指数衰减。
纯纵向拖动可在 pre-fling 之后返回 `VerticalScrollFling`，提供线程安全的单调时钟、时长、边界容差
和按播放时间返回累计位移与速度的采样函数。采样函数使用 DIP 和 DIP/s，输出须有限，不访问 UI。
同一时间戳仅处理一次，默认首个新帧从播放时间零开始。超过边界容差就把当前速度留给 post-fling。
本轮授权增加两个可选的初始化属性。首帧在输入队列结束后立即可用时可设 `StartAtRelease = true`，
如果 pre-fling 已经在当前帧中恢复则沿用默认值。需要整数物理滚动时设 `BodyPixelScale`（每 DIP 像素数），
引擎只对正文可见位移取整，保留小数余量，pre/post 仍接收原始消费量。旧构造方式和默认值不变。
从已取整的采样迁移时同时去掉自定义采样中的取整。回退可省略这两个属性并恢复原采样。

需要对齐桌面手势速度时可实现 `IScrollMovementParticipantFactory.VerticalTouchVelocity`。
本轮授权加入的可选回调由 UI 线程读取，只有使用 `VerticalTouchSlop` 的单轴 touch/pen 手势才会使用。
参数为按时间排列的最近 20 个窗口位置（毫秒与 DIP，含按下及已识别的移动）、释放时刻和按下时的密度。
回调负责停顿阈值、速度限幅与异常样本，返回向下为正的 DIP/s，非有限值按零处理。
未实现或返回 null 时保留模块原生拟合和限速。双轴、缩放及鼠标无需迁移。
普通滚轮、缩放、双轴释放和无参与者路径保持不变。提供自定义采样的应用若需回退，只需恢复 null。

`ScrollReleaseFailed` 在 UI 线程报告非取消异常或非法消费量；无订阅者时异常通过 UI
dispatcher 重新抛出。失败不视为零消费成功，也不会继续启动惯性。
本轮授权修正了参与者自己取消任务时的错误上报。旧实现只检查跟踪器令牌，下拉刷新被刷新动画取代时会误报。
现在回调返回的已取消任务终止本次释放，保留当前位置。真正的故障仍会上报，包括故障任务中的
`OperationCanceledException`。依赖错误事件区分取消的调用方应在自己的回调中观察任务状态。
回退时须同时恢复参与者原先的取消适配，避免向 UI 线程抛出正常中断。
该入口覆盖真实指针释放与显式 `CompleteVerticalScroll`，没有新增滚轮会话结束推断。
固定 Core `Scrollable.kt::onScrollStopped` 在普通滚轮使用默认 FlingBehavior 时直接返回，
不会向父级 dispatchPreFling；`AbstractScrollableNode.kt::shouldBeTriggeredByMouseWheel`
仅允许自定义 fling 行为进入该路径。原 SmoothScroll 滚轮物理惯性仍属既有原生适配，
不把其 Inertia 位移重标为 Core 的 UserInput 线性滚轮动画。

`ScrollPresenter.VerticalTouchSlop` 是可选的垂直 touch/pen 识别阈值（DIP）。仅横轴禁用、
纵轴启用的平移手势消费该配置；首笔跨越阈值的输入扣除阈值后立即投递余量，速度仍记录真实指针位置。
默认 null 保留原有识别方式。Material PullToRefreshBox 临时贡献固定 Core 的 18 DIP，断开后恢复原属性源，
对应 `DragGestureDetector.calculatePostSlopOffset`，不改变普通 ScrollViewer 的默认体验。

有异步释放消费者时，已开始的指针拖动失去捕获按零速度释放，映射固定 Core
`DragGestureNode.processDragCancel` → `ScrollableNode.onDragStopped`；这使已拉出的刷新状态仍能回弹。
无释放消费者时保留原有参与者取消行为。显式 CancelScroll、重配与卸载继续取消事务，
不会把卸载的旧状态重新启动为刷新。

### 首次合成前的完成事件（本轮授权）

`ScrollView` 为每个已接受的请求分配 `CorrelationId`，同一视图的滚动和缩放共用编号。视图已套用模板但合成器尚未就绪时，偏移和缩放仍即时写入，完成事件留在 Render 优先级。旧代码执行排队通知时直接结束当前操作，可能误报下一个请求已完成。现在由 `ScrollPresenter.Operations.cs` 同时匹配视图实例和编号，旧请求被替换或视图换绑后只报告一次 `Interrupted`。应用按发送者和编号关联完成事件即可。回退该文件会恢复提前通知，由 `ScrollOperationTests` 覆盖三个入口和重挂同号情况。

### 拖动结束时继续导航（本轮授权）

松手到达静止位置时，`StateChanged` 仍先于完成回调。以前在逐个通知后才清除本次请求，回调中的 `ZoomTo` 可能被旧请求判为中断，`ScrollTo` 也可能被标为布局变化。现在在通知前保存滚动与缩放的最终值、来源及编号并一并放弃旧请求的所有权。调用方可直接在 `StateChanged` 或 `ScrollCompleted` 中导航，已为绕过旧问题而延迟一帧的代码可去掉延迟。回退需一起还原 `ScrollView.Operations.cs` 与 `ScrollPresenter` 的结束处理。实测入口为 `NavigationDuringIdleDeliveryKeepsItsOwnResultAndSource`。

### 关窗和开始通知中的替换（本轮授权）

原逻辑只看呈现器持有的合成请求号。应用在 `ScrollStarting` 中关窗时，视图已经发出编号，合成器尚未收到请求，导致已关闭窗口仍会被写入并报告成功。现在由视图负责已发出编号的中断和完成。关窗或换模板期间不再接受将交给旧合成器的新请求。中断处理已关窗时，尚未发出开始事件的外层调用返回 `ScrollView.NoCorrelationId`。

共享同一个合成跟踪器的滚动和缩放只有一个程序目标。在开始通知中发起另一种导航，前者会收到一次 `Interrupted`，新请求保留自己的编号、目标和来源。手势本身仍可同时平移与缩放。首次合成前的两个即时操作也可独立完成。按编号等待的应用应跳过 `NoCorrelationId`，若需延续导航，请交给仍挂载的视图。回退需一并还原停止接收请求、请求开始及动画回调后的检查。见 [ScrollOperationTests](tests/SmoothScroll.Avalonia.Tests/ScrollOperationTests.cs)。

### 合成通知的线程归属（本轮授权）

Avalonia 12.1.5 在每次独立 Headless 会话结束后清空全局调度器。若合成线程此时读取 `Dispatcher.UIThread`，它会在工作线程上创建下次会话读到的实例。现在提交、回调、访问校验跟随各自的 `Compositor.Dispatcher` 或控件的 `Dispatcher`，迟到的批次仍由原客户端的释放状态筛掉。单 UI 线程调用方无须修改。自建宿主应在创建合成器的 UI 线程上注册和释放对象。升级时核对合成器内部属性和 `LateServerNotificationCannotClaimTheNextUiDispatcher`。若该属性不可用，在创建 tracker 时记录宿主调度器再转发。

### 合成位置与内容对齐（本轮授权）

原实现把所有物理滚动都当作由 tracker 负责对齐，合成时抵消了原生 `ScrollViewer` 已排好的居中、右对齐和底部对齐。现在 `ScrollViewerPresenter` 从排版读取未滚动的内容原点，溢出轴保留完整内容；绘制时只扣实时滚动距离。边距、边框、内边距和方向变化参与相同的布局。带缩放的 `ScrollView` 仍通过 tracker 范围对齐，逻辑滚动仍由子控件决定。

使用原生模板时去掉为旧偏移手工添加的平移。需要固定左上角时设 `HorizontalContentAlignment="Left"` 和 `VerticalContentAlignment="Top"`。回退本批时同步恢复应用补偿。可用 `ComposedContentTracksNativeAlignmentResizeAndMarginsOnBothAxes` 核对布局、像素和命中。

### 滚动蒙版

`ScrollPresenter.TryBindScrollMask(mask, content, project, draw)` 用于需要剪裁和视差的物理滚动内容。合成线程独占绘制时的剪裁和内部平移。UI 侧可按 `CompositionPosition` 和 `ZoomFactor` 更新命中测试所读的 `Clip`。解除绑定后恢复最新 UI 轮廓。回调只收位置、缩放、几何上下文及不可变布局数据，计算形状的业务规则属于调用方。逻辑滚动或尚未附着时返回 null，重挂载或复用前释放旧订阅。见 [像素回归](tests/SmoothScroll.Avalonia.Tests/ScrollViewerSmoothThemeTests.cs)。

`Clip` 不是可动画的合成属性。本轮授权把 Avalonia 12.1.5 对合成服务器字段的失效处理限制在 [ScrollPresenter.Mask.cs](src/SmoothScroll.Avalonia.Controls/ScrollPresenter.Mask.cs) 中。这里需要访问该版本的 `ServerCompositionVisual.OnFieldsDeserialized`。升级 Avalonia 时应复核签名并运行 `PhysicalMaskAndParallaxFollowTheSameFrameAndRestoreAfterDisposal`。未绑定的滚动视口不使用此路径。

## 构建与验证

模块跟随主仓库的 .NET 10、Avalonia 和中央依赖配置；不保留原 net8.0 多目标。
合成 API 的内部访问使用原来的 `IgnoresAccessChecksToGenerator`，版本固定为 1.0.0。
库保留原测试，并补充 `ScrollReleaseTests` 验证顺序、消费、零速度、取消、错误和旧路径。

```powershell
dotnet test modules/SmoothScroll.Avalonia/tests/SmoothScroll.Avalonia.Tests/SmoothScroll.Avalonia.Tests.csproj
```

组件层的 nested-scroll 顺序、刷新算法、状态与视觉由主库负责；此模块不引用 Material3
组件，不改变其动画规格，也不声称原物理滚动算法等同 Compose Foundation 的惯性算法。
