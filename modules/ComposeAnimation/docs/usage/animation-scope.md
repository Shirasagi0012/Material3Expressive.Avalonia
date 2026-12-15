# AnimationScope：动画环境与生命周期

Scope 管理直接动画、任务、值订阅和动画属性贡献。Material 等消费者继续决定目标值、规格和交互规则。

## 建立根环境

普通窗口在 UI 线程首次调用 `Get` 或 `GetRoot` 时按需建立环境。需要在加载内容前监听错误时可以提前取得根。
自定义帧源或延时调度器仍需在首次使用前显式初始化一次。

```csharp
public MainWindow()
{
    var root = AnimationScope.GetRoot(this);
    root.AnimationFailed += (_, failure) =>
        logger.LogError(failure.Exception, "{Host}: {Operation}",
            failure.Host.GetType().Name, failure.OperationLabel);
    InitializeComponent();
}
```

`Initialize(window, clock)` 可以提供固定帧源；源仍由提供者拥有。默认 UI 帧源和每窗口唯一的内部 FrameClock 由内部实现提供，旧的共享帧时钟类型已删除。同根控件和派生 PopupRoot 自动共享按需请求，空闲时不泵帧；Overlay 使用所在根环境。关闭窗口结束根环境，根没有公开的 `Dispose`；根结束后不能重新初始化同一个普通 TopLevel。

### 窗口生命周期的 Scope：`GetRoot`

多个控件共享、需要在某个使用者脱离后继续存在的状态（例如抽屉或导航栏的共享状态），用 `AnimationScope.GetRoot(topLevel)` 取得窗口根 Scope，再在其上 `CreateChild("…")`。`GetRoot` 不创建控件 Scope、不写继承属性，窗口中其他控件 Scope 的父级不受影响。PopupRoot 使用共享所有者时钟的弹层作用域。**不要**对 TopLevel 调用 `Get`：那会在 TopLevel 上创建一个控件 Scope，并让窗口中之后的所有控件 Scope 挂到它下面。

## 控件与 Scope 归属

控件已附着后调用 `AnimationScope.Get(owner)`（`owner` 为 Visual），重复调用返回同一个 Scope。它的父级是最近的祖先控件 `Get` Scope（沿继承链，含 Popup/Flyout），否则是窗口根。不要释放它：控件脱离树时 Scope 结束；在树内移动时 Scope 会被标记为过期，并在下一帧等待者恢复前合并重建一次（每帧至多一次），随后控件的直接路由事件 `AnimationScope.ScopeChangedEvent` 触发，参数 `AnimationScopeChangedEventArgs` 携带 `OldScope` 与 `NewScope`（控件离开树时 `NewScope` 为 null）。用 `AnimationScope.AddScopeChangedHandler(control, handler)` / `RemoveScopeChangedHandler` 订阅，并在处理程序中重启运行；恢复期间发生的移动从下一帧生效。

控件脱离树时 Scope 不会同步结束：它与移动一样先标记为过期，在下一次排空（下一帧开始前，或没有帧时由一次合并的分发器回调）结束，`ScopeChanged` 以 `NewScope = null` 触发；在此之前它的任务和动画仍在运行。若 Scope 已因父 Scope 结束而结束，`Get` 会当场同步重建它（同时触发 `ScopeChanged`），因此 `Get` 不会返回已结束的 Scope。通过 `AddScopeChangedHandler` 添加的处理程序相互隔离：某个处理程序抛错会被报告到 `AnimationFailed`，其余处理程序照常执行。非 `Interactive` 宿主的事件参数 `Source` 为 null。没有宿主会推迟自身 Scope 的重建：显式 `LookaheadRoot` 内的 `Lookahead.MoveContent` 是同步事务，事务进行期间排空不会运行（窗口根上的移动标志让排空保持队列不动，事务提交或中止后再重新安排）。事务提交后，即使跨不同祖先 Scope 移动，`AnimatedBounds` 的飞行也会在下一次排空时移入新 Scope（随之采用新 Scope 的 `DurationScale` 与生命周期），不会中断。

内置宿主在 Scope 重建时恢复在途运行，而不是重启或丢弃：`AnimatedVisibility`、`AnimatedContent`、`AnimatedContentSize`、`LookaheadSize`、`LookaheadPosition`、`AnimatedBounds` 与 `Animated.Properties` 都从当前值在新 Scope 继续；控件脱离且不再挂回时在该次排空释放。`AnimatedBounds` 仅在运动参考基准不受影响时恢复（同一坐标参考祖先、同一运动帧），否则释放。重建处理程序若让宿主再次过期，会在下一帧再重建一次，期间数值保持一帧。

```csharp
var motion = AnimationScope.Get(button);
var surface = currentSurface; // 捕获本次模板，异步退出不重新读取可变字段
var alpha = Animatable.Create(0d, label: "State layer");
motion.SubscribeValue(alpha, value => surface.SetLayerOpacity(value));

_ = motion.Launch(ct => alpha.AnimateToAsync(motion, .12,
    new TweenSpec<double>(TimeSpan.FromMilliseconds(75)), cancellationToken: ct), "Hover");
```

```csharp
AnimationScope.AddScopeChangedHandler(button, (_, e) =>
{
    if (e.NewScope is { } scope) _ = StartHoverAsync(scope); // 持有旧 Scope 的运行在这里重启
});
```

逻辑子 Scope 用 `scope.CreateChild(label)`，返回 `AnimationChildScope : AnimationScope, IDisposable`；`using var child = scope.CreateChild();` 只结束该子 Scope 及其后代，父 Scope 结束或重建时它也会自动结束。没有 `DisposeAsync`。

`Animatable`、`Transition`、`InfiniteTransition` 只是状态，不持有时钟、生命周期或 Scope（D19）。每次运行在调用处指定 Scope：`AnimateToAsync(scope, …)`、`AnimateDecayAsync(scope, …)`、`RunAsync(scope, …)`、`SeekableTransitionState.AnimateToAsync(scope, …)`；Scope 提供帧、生命周期和时长倍率。Scope 结束时，`Animatable` 和 `RunAsync` 报告 `ScopeEnded`，`SeekableTransitionState.AnimateToAsync` 返回 `false`。之后在该 Scope 上启动运行会抛 `ObjectDisposedException`；状态对象本身不受影响，可以在新 Scope 中从停下的值继续。不带 Scope 的成员（`SnapToAsync`、`UpdateTarget`、`Stop` 等）不受旧 Scope 结束影响。同一对象上相同或更高优先级的运行接管前一次运行：旧运行的清理完成后新运行才采样。

### 一次视觉挂载（本轮授权）

若控件在每次进入视觉树时重新创建动效，离开时立即停掉，用 `CreateAttachment`。
移动到另一个容器时，旧的挂载在卸载事件结束，新挂载跟随目标窗口的时钟。
这也适用于目标窗口已经接收控件、旧窗口还没有排空的情况。
第一次启动就读取目标父级的倍率与无限动画策略，避免旧父级禁止播放时新动效永远无法启动。
普通 `Get` 在帧前排空前仍返回原作用域。

```csharp
// 在挂载回调里创建，字段类型为 AnimationChildScope?
_motion = AnimationScope.CreateAttachment(this, "Card");
// 在卸载回调里清除引用。也可在模板被替换时提前释放。
_motion?.Dispose();
_motion = null;
```

以前在挂载回调调用 `Get(this).CreateChild()`，同一轮移动后仍可取得即将结束的旧作用域。
旧作用域在帧前重建时会连同刚创建的子作用域一起清理。现在，挂载未结束时，重建保留
当前挂载的任务、提交与绑定。新宿主作用域安装后，挂载继承其时长倍率和无限动画策略。
离树前启动的旧挂载任务不会恢复，跨窗口也不转移已有帧等待者。

已有 `Get`、`CreateChild` 和 `ScopeChanged` 契约保持不变。需要在移动时重新测量、
从旧状态恢复，或明确要求随父级重建而结束的调用方继续使用这些入口。
旧版本要覆盖相同场景，需在 `ScopeChanged` 里按当前挂载重新创建绑定并提交尚未处理的目标。

## 消费动画值后提交新目标

当一个动画的采样结果驱动另一个动画目标时，可在拥有的 `AnimationScope` 上使用：

```csharp
if (!await scope.WaitForFrameEndAsync(cancellationToken)) return;
// 这里读取最新目标；同一批次内的多个变化由调用方合并。
await alpha.AnimateToAsync(scope, latestTarget, spec, cancellationToken: cancellationToken);
```

帧内调用等当前批次全部采样完成；帧间调用等下一批次完成。它不补发一帧，不受 DurationScale 影响，
取消连接调用方和作用域。此入口用于目标提交，不保证布局/渲染已完成，也不是通用 Compose 重组实现。
Material3Expressive 的 PullToRefreshArrow 是实际调用方；自定义逐帧采样使用 `RunFramesAsync(frame => continueRunning, ct)`；一次性帧边界使用 `WaitForNextFrameAsync(ct)` 并检查 bool。

### 帧末读取共享过渡状态（本轮授权）

`MutableTransitionState.TargetState` 既是应用可立即查询的请求，也可能是组合动画的输入。
普通 `new Transition<T>(state)` 在请求时直接改目标。若需要像固定 `rememberTransition`
那样先采样正在运行的动画，再读取同一帧内的最新请求，可以显式选择帧末同步。

```csharp
var state = new MutableTransitionState<bool>(false);
using var transition = new Transition<bool>(state, "Hint");
var opacity = transition.AnimateValue(new FloatConverter(), visible => visible ? 1f : 0f);
_ = scope.Launch(ct => transition.RunFrameCommittedAsync(scope, ct));
state.TargetState = true;
```

初始连接仍立即读取，帧间多次写入只提交最后的值。直接调 `transition.UpdateTarget(...)`
仍同步生效。运行结束或被接管时同步未处理的写入，撤销旧帧请求，过渡可在新 scope 重用。
显式释放过渡时只完成已经提交的目标。TooltipBox 用它保持显示请求立即可读和退出过渡。
本轮授权还允许 `DeferredTransitionState<T>` 使用这个入口。在同帧内多次 `Defer` 或 `AnimateTo` 时，
目标、挂起标记和可空的挂起值一起提交。松手时用上一帧实际摆放的位置衔接。外部控制的 seek
仍按原生命周期运行。需要即时同步时使用 `RunAsync`。

### 分开采样值与提交后的 effect

当上游先读取动画值构建视图，再执行更新动画的 effect 时，使用同一帧提交队列：

```csharp
scope.BindFrameCommittedValue(surface, MaterialSurface.ShadowElevationProperty,
    elevation, static value => (double)value);
scope.ScheduleFrameCommit(() =>
    _ = scope.Launch(ct => elevation.SnapToAsync(newElevation, ct)));
```

绑定初值立即生效；后续通知合并，在帧采样后先捕获本批全部值，再执行本批 effect。
effect 中的 snap 立即改变运行时值，后续输入可以读到它，但显示值在下一批提交。
这保留 FAB 的 `shadowElevation(...).value` / `LaunchedEffect.updateElevation` 顺序，
没有给动画补帧或改写时间。两入口共用 AnimatedState 的根级帧末队列，重入加入下一批；
返回的 IDisposable 可取消尚未执行的 effect 或解除绑定，Scope 结束自动清理并恢复底层属性值。
同一时钟、同一阶段、同一批次的 effect 按登记顺序执行，子 Scope 也在这一顺序内。取消早先的
effect 不会让后加入的 effect 提前。重复登记同一个绑定时，在它第一次登记的位置读取最新值。
一个 effect 一次执行。配置合并和运行取消仍由组件负责。effect 异常通过 AnimationFailed 报告。
后续投影异常仅释放该绑定、恢复底层属性值并报告，不取消同批其他绑定或 effect；初次投影异常在调用处抛出。

只需提交一次、且工作属于当前视觉挂载时，直接使用 `Visual` 重载（本轮授权）。

```csharp
var pending = button.ScheduleFrameCommit(ApplyColor);
```

控件须在窗口内。它与作用域重载使用同一批次和顺序，不会为控件创建作用域。
控件离树、关窗或释放 `pending` 都会撤销尚未执行的操作。
旧的 `AnimationScope.Get(button).ScheduleFrameCommit(...)` 会在作用域重建时取消操作。
换成控件重载后，无需监听 `ScopeChanged` 再排队，原来的登记位置也会保留。
组件卸载时仍需清空保存句柄的字段，避免重挂时误判任务还在等待。

此能力不模拟完整重组，也不是渲染屏障。直接在 draw 阶段读取动画的消费者继续用
`BindAnimatedValue`；不要统一延后所有动画输出。现有入口与行为保持兼容。

## FrameScope：运行为什么接收 Scope

`ComposeAnimation.Runtime` 直接使用 Avalonia 的调度器。窗口与视觉树生命周期属于依赖 Runtime 的 `ComposeAnimation.Avalonia` 模块，Runtime 无须引用这个模块中的 `AnimationScope`。运行入口接收它的基类 `FrameScope`：提供 `NextFrameAsync`、`Lifetime`（Scope 结束时取消）与有效 `DurationScale`。`AnimationScope` 就是一个 `FrameScope`，所以 `alpha.AnimateToAsync(AnimationScope.Get(this), …)` 直接可用；`SuspendAnimation` 等运行时辅助同样接收 `FrameScope`。

`scope.DelayAsync(delay, ct)` 是普通的挂起等待：不请求动画帧、不受 `DurationScale` 影响，取消跟随调用者令牌与 Scope 生命周期；负的 `delay`（`Timeout.InfiniteTimeSpan` 除外）同步抛 `ArgumentOutOfRangeException`。

### 计时与取消的线程归属（本轮授权）

`FrameClock` 在窗口根创建时确定调度器，帧等待、计时完成及取消都回到这个实例。原先计时回调临时读取全局 `Dispatcher.UIThread`，可能在窗口关闭后才运行。Avalonia 12.1.5 的 Headless 每例清理时重置全局调度器，而第一个访问线程会成为新 UI 线程。后台回调在此时访问会让下一窗口的合成器无法初始化。

`CoroutineDelayTest.LateTimerCannotClaimTheNextHeadlessSessionDispatcher` 在窗口和会话结束后重放已出队的定时回调，断言工作线程没有取得调度器。外部调用与延迟优先级保持不变。回退为临时查询会重新引入这一竞态。

## ScopeChanged 的重入

`ScopeChangedEvent` 是直接路由事件。`AddScopeChangedHandler` 添加的处理程序彼此隔离（抛错报告到 `AnimationFailed`，其余照常执行）；直接用 `AddHandler(ScopeChangedEvent, …)` 添加的处理程序**不隔离**，抛错会打断同一次分发。处理程序内再次移动控件或让 Scope 过期是允许的：它在下一帧再重建一次（每帧至多一次，D18）。

## 重建规则

- **父级**：沿逻辑/继承父链找最近的 `Get` Scope（D13），否则窗口根。
- **过期与排空**：移动、模板替换、脱离只把 Scope 标记为过期；同一帧内的多次变化合并，在下一帧等待者恢复前统一排空（D14/D16）；没有帧时由一次合并的分发器回调排空。
- **每帧至多一次**（D18）。本轮授权保留对重入的限制，排空中再次过期的宿主留到下一帧，避免单个处理程序无限占用 UI 线程。之前从帧前钩子直接等待会加入当前批次，窗口空闲时可能遗失后续重建。现在由窗口在采样批次内检查剩余队列并续订下一帧，排空或关窗后释放请求。旧版本可把连续移动合并到处理程序外。见 `ConsecutiveHandlerMovesRequestEachDeferredFrameEvenWithoutOtherAnimations`。
- **弹层**（D15）：`Flyout`、`ContextMenu`、`ToolTip` 的内容以所有者控件的 Scope 为父，继承其 `DurationScale` 并共用窗口帧时钟；独立 `Popup` 没有所有者 Scope 时回退到所在窗口的根。

## D17：恢复而不是重启

以下内置宿主在重建时从当前值继续：`AnimatedVisibility`、`AnimatedContent`、`AnimatedContentSize`、`LookaheadSize`、`LookaheadPosition`、`AnimatedBounds`、`Animated.Properties`。仍然重置的情况：

- 显式 `ResetAnimation`；
- 真正的 Lookahead 上下文变化（进入另一个 Lookahead 根）；
- `AnimatedBounds` 的运动参考基准改变（Q-H：坐标参考祖先或运动帧不同）；
- 控件脱离后没有在本次排空前挂回：在排空时释放。

批次进行中发生的换父从下一帧生效。[MotionSlot 与 BoundsMotion](components/native-layout.md) 在宿主脱离视觉树时立即重置原点。

### 换父时的速度和时钟（本轮授权，O7）

Avalonia 的 Normal 与 Render 调度上下文不同，取消后旧任务的清理可能立即完成，也可能稍后执行。
之前尺寸动画依赖 Render 下尚未清零的速度，属性动画则可能把即将退出的任务当成存活任务。
实测普通优先级下高度在 80 多停一帧，跨窗时两只时钟相差 30 秒还会直接到达 140。

`ScopeResumeBinding` 在撤销旧作用域之前保存正在运行的几何动画。普通属性动画另有自己的声明生命周期。
两者和 `AnimatedState` 都通过 `Animatable.ResumeFrom` 按固定版 `Animatable.kt` 进入互斥区之前的规则接续。
同一时钟保留速度和上一帧时间，跨窗口保留速度并从新时钟首帧计时。
不改变普通 Task 等待者的调度、正常取消或显式重置。旧版本如需绕开该问题，应等动画结束再换父。
验证见 `ContentSizeRebuildResumeTest` 和 `CoordinatorScopeTest`。

### 连续重建中的播放时间（本轮授权，O3）

此前可见性与内容切换在每次重建后以第一帧重新计算开始时间。每次换父都会丢一帧，
八次连续换父后，100 ms 线性淡入还停在 0.32，对照组已到 1。两份固定版 `Transition.kt`
的 `onFrame` 都以帧时间减去过渡起点，再按当前倍率换算播放时间。作用域重建没有改变过渡目标。

现在 `AnimatedVisibility` 和 `AnimatedContent` 在同一时钟换父且自身持有播放循环时保留过渡起点。
普通的取消后再启动、跨窗移动以及外部持有的过渡仍沿原有时间规则。依赖旧暂停的代码应显式控制播放，
回退到旧版本时可先等过渡结束再换父。见 `ARebuildRequestedByEveryHandlerCannotStarveAnOwnedTransition`
与 `NewWindowKeepsPlayTimeButDoesNotReuseThePreviousTimeOrigin`。

## MoveContent 规则

[Lookahead.MoveContent](components/animated-bounds.md) 是同一 `LookaheadRoot` 内的同步事务：事务内不能发生布局、帧或分发器轮转，否则抛 `InvalidOperationException("MoveContent failed: {reason}. Tree edits are not rolled back.")`——已做的树编辑**不会回滚**。事务打开期间排空被挂起；提交后，已提交的 `AnimatedBounds` 飞行在下一次排空时移入新 Scope，随之采用新 Scope 的 `DurationScale` 与生命周期（Q-E），不会中断。

## 已知交互

同一控件的同一属性有 Avalonia `Transitions` 时，`Animated.Properties` 让出该属性。规则与迁移见[同一属性的动画来源](components/animated-properties.md#同一属性的动画来源本轮授权o6)。

## 帧跳转与成本（本轮授权，O2）

D4 要求在 UI 线程以 Normal 优先级排队一次，同一帧内的等待者按登记顺序直接恢复。
旧实现用 `ContinueWith` 避免普通 await 在 UI 线程内联或转到线程池，但每帧要多建一个任务，
使用 `RunContinuationsAsynchronously` 的帧源也可能在池上稍后才排队。
现在仅登记内部续订时指定独立的分发器上下文，随即恢复调用方上下文。帧源已就绪、在 UI 线程
完成或由后台线程完成，都会先排好该帧，再执行随后提交的同级工作。应用无需修改，依赖两次
调度之间空隙的代码应显式等待帧完成。回退可恢复 `DispatcherHop` 原来的 `ContinueWith` 实现。

.NET 10 x64 Release、Avalonia 12.1.5 下，`FrameClockAllocationTest` 实测手动帧源到动画
整个路径从每帧 664 B 降到 528 B，10 与 200 个动画相同。该值含分发器与测试源的固定成本，
不能推断各平台实际窗口的总分配量。顺序回归见 `SourceCompletion_QueuesOneBatchBeforeLaterUiWork`。

## 图示

一帧的流程：

```mermaid
sequenceDiagram
    participant Src as IFrameSource (RAF)
    participant FC as FrameClock (每窗口)
    participant Hooks as 帧前钩子
    participant D as Dispatcher
    participant W as 等待者 / 运行
    participant After as 等待者后钩子
    Src->>FC: 帧时间 t
    FC->>D: 一次跳转（D4，Normal）
    D->>FC: 开始本帧批次
    FC->>Hooks: 排空过期 Scope → 重建 → OnScopeChanged / 恢复
    FC->>FC: 快照等待者列表
    FC->>W: 按登记顺序以同一时间戳 t 恢复
    W->>W: 采样、写值
    W->>After: 协调器 / Bounds 应用
    alt 没有等待者
        FC-->>Src: 空闲，不再请求帧
    else
        FC->>Src: 请求下一帧
    end
```

Scope 树：

```mermaid
flowchart TD
    Root["窗口根（首次取用或 Initialize）"] --> A["Get(panel)"]
    A --> B["Get(button)"]
    B --> C["CreateChild(#quot;Ripple#quot;)"]
    B --> P["Get(flyout 内容)<br/>父级为所有者 Scope（D15）"]
    Root --> S["Get(独立 Popup 内容)<br/>无所有者，回退到根"]
    An["Animatable"] -.运行绑定.-> B
    T["Transition"] -.运行绑定.-> C
    I["InfiniteTransition"] -.运行绑定.-> P
```

Scope 的生命：

```mermaid
stateDiagram-v2
    [*] --> Live: Get / CreateChild
    Live --> Stale: 移动 / 模板替换 / 脱离
    Stale --> Rebuilt: 排空时仍在树内
    Rebuilt --> Live: 旧 Scope 结束，ScopeChanged(old, new)
    Stale --> Ended: 排空时已脱离
    Live --> Ended: 窗口关闭 / 父 Scope 结束 / 子 Scope Dispose
    Ended --> [*]
```

## 任务、取消和诊断

`Launch(Func<CancellationToken, Task>, label?)` 在调用线程同步调用委托，在用户代码之前登记，不使用 Task.Run。它返回委托原任务，保留成功、取消和失败状态，同时完整观察错误。委托的同步异常转成失败任务；错误线程、已结束 Scope 或空委托属于同步调用错误。

新任务不会预先停止已有动画。Animatable 自身的互斥、中断、当前值与速度接续规则不变。一个任务失败不会取消兄弟任务。顺序流程应等待子任务并传递取消令牌；用户在流程内部自行创建并丢弃的任意业务任务不会自动被接管。

`scope.WaitForNextFrameAsync(ct)` 返回一次消费的 ValueTask<bool>，在帧批次中内联恢复，停止返回 false；`WaitForFrameEndAsync` 则保留帧末提交边界。旧 `NextFrameAsync` 为兼容保留取消异常契约，动画实现不再用它驱动循环。

`DelayAsync` 和 `WaitForSignalAsync` 返回 bool，正常停止返回 false。信号等待每次只做一次信号/停止竞争，不在每帧使用 `WhenAny`；底层信号的真实错误继续传播。

根 `AnimationFailed` 提供 `FailureId`、`SourceScope`、实际 `Host`、可选 `OperationLabel` 和原始异常；`LastError`、`LastDiagnosticError` 等诊断成员不再公开，统一从这里取失败。取消任务不报告；以 Faulted 状态完成的任务即使携带 OperationCanceledException 也报告。聚合异常逐项处理，未保留来源的新异常是新失败。受管操作链、保留的 await/EDI 异常传播轨迹用于去重，不按消息文本去重；弱异常记录不持有永久任务或 Scope 历史。

诊断处理器抛错不会打断其他处理器或必要清理，也不递归发布。帧源故障在根报告一次，并停止同一固定环境的后续源请求。规格和局部回调故障不破坏其他控件的帧源。

## 值订阅与动画绑定

```csharp
var progress = Animatable.Create(0d);
using var binding = motion.BindAnimatedValue(bar, ProgressBar.ValueProperty, progress);
using var subscription = motion.SubscribeValue(progress, value => UpdateDrawing(value));

// 采样类型与目标属性不同，或一个动画值提供多个属性时，使用纯投影。
var position = Animatable.Create(new Point(0, 0));
var transform = new TranslateTransform();
using var x = motion.BindAnimatedValue(transform, TranslateTransform.XProperty, position, p => p.X);
using var y = motion.BindAnimatedValue(transform, TranslateTransform.YProperty, position, p => p.Y);
```

建立关系立即发布当前值，响应 Value、null 或空属性名通知，不额外合并相等值。订阅不拥有外部传入的动画对象。

`BindAnimatedValue` 以单向 Animation 优先级贡献采样值，不建立额外过渡。释放只移除自己的贡献，恢复普通绑定、样式或本地值。两类资源可提前释放，也会在 Scope 结束时统一撤销。Ending 后同步重入或排队通知不再通过受管消费端更新。

带 `project` 的重载要求纯转换函数，不改变源的数值算法、时间或生命周期，不拥有源对象。
例如保留 Float 动画后投影到 Avalonia double 属性，或投影为 Transform；不要在 SubscribeValue 回调中用普通属性赋值替代动画绑定。
Catalog `engine/spec-gallery` 的七条 Point 动画通过此重载分别驱动 X/Y。

## 结束与临时效果

Scope 因控件脱离树、在树内移动重建、父 Scope 结束或重建、窗口关闭而结束。结束时先禁用订阅再撤销绑定，随后取消任务和帧等待、停止动画；它不阻塞 UI，也没有公开的 `Dispose`/`DisposeAsync`。持有旧 Scope 的运行在 `ScopeChanged` 处理程序中重启；忽略取消的用户代码仍需自行合作退出。

临时效果用子 Scope，随 `using` 结束：

```csharp
using var ripple = motion.CreateChild("Ripple");
var radius = Animatable.Create(0d);
ripple.SubscribeValue(radius, value => surface.SetRippleRadius(value));
await ripple.Launch(ct => radius.AnimateToAsync(ripple, 100, cancellationToken: ct), "Grow");
```

子 Scope 提前 `Dispose()` 只结束它自己和后代，父 Scope 不受影响；父 Scope 结束或重建时也会自动结束它。完成任务和提前释放的消费资源会及时移出活动登记。

## 调速与属性吸附

Scope 链的 `DurationScale` 是继承的时长乘数；控件子树用继承的附加属性 `AnimationScope.DurationScale`（`AnimationScope.GetDurationScale` / `SetDurationScale`，XAML 写作 `AnimationScope.DurationScale="0.5"`）。有效倍率 = Scope 链的 `DurationScale`（根在初始化时取自 `MotionDurationScale.ScaleFactor`）× 宿主自身的附加属性值。4 表示 0.25× 播放，0 让有限动画在下一帧到达终点。它们改变播放策略，保持原始帧时间戳；倍率变化时沿用上游语义：`Transition` 按新倍率从起点重算播放时间（`(帧时间 − 起点) / 倍率`，可能出现一次跳变），`InfiniteTransition` 从初值重新起播；`Animatable` 的单次运行按每帧增量计时。0 时有限动画到达终点，`InfiniteTransition` 吸附到目标并在倍率恢复为正数后重新起播。

本轮授权修复倍率与续播边界。旧驱动用“当前时刻减去已播放时间乘以倍率”倒推出起点，恢复时可能抹掉不足一个墙钟刻度的进度或溢出。有限和无限过渡改为保存帧时刻、当时的播放位置与倍率。普通停播后从原位置续播，同一时钟上的作用域重建仍保留已流逝的时间。仅显式零倍率表示直接到达终值。正倍率乘积限制在 `double.Epsilon` 到 `double.MaxValue` 之间，播放时间最大为 `TimeSpan.MaxValue`。无限重复在上限按最后可表示的相位取样，改变倍率会重新开始。

调用方无需改签名。若旧逻辑依赖把极小正数相乘得到零来关闭动效，请直接设置 `DurationScale = 0`。在需兼容旧版的场合可在常规倍率下恢复，下一帧再切换倍率。

在 `Get` 得到的 Scope 上直接设置 `scope.DurationScale` 会在该 Scope 重建后丢失，需要时在 `ScopeChanged` 处理程序中重新设置。

```csharp
AnimationScope.SetDurationScale(demo, 4);
await Animated.SnapToTargetAsync(border, Visual.OpacityProperty);
```

属性吸附立即结束当前贡献并读取实际基础目标，即使目标未变也结束。声明、Spec、普通绑定和样式保持原样，未来目标变化继续按声明播放。

## 拦截无限动画

在首次使用前设置 `root.InfiniteAnimationPolicy`。子作用域默认继承，设置独立策略只影响该子树，
赋回 `null` 恢复继承。策略在 UI 线程上调用，可以用作用域提供的取消令牌异步等待，
再调用并等待一次 `next()`。直接返回会跳过操作，正在等待该帧的运行报告 `Interrupted`。
取消调用方和结束作用域仍分别报告 `Canceled` 与 `ScopeEnded`。其他异常仍由运行任务报告。

```csharp
// 静态截图中跳过无限效果，有限动画照常运行。
root.InfiniteAnimationPolicy = (_, _) => Task.CompletedTask;
```

`InfiniteTransition` 和无限规格的 `Animatable` 在每次请求帧时读取策略。
`SuspendAnimation.RunInfiniteOperationAsync(scope, operation, cancellationToken)` 可包住由多个有限动画和普通延时构成的无限效果入口，
例如 LoadingIndicator 在启动形变与旋转之前执行一次。已被跳过的效果需要重新启动。
未安装策略时仍由共享时钟直接采样。倍率、普通延时和普通 `NextFrameAsync` 不经过拦截。

**本轮授权复核**　无限效果的调用方取消、作用域结束或策略跳过均返回 `false`。旧的无策略分支只要回调返回就报告成功，换成直通策略却会返回 `false`。两个入口现在遵循同一个停止条件。没有停止请求时，抛出 `OperationCanceledException` 的策略或回调与其他故障一样使任务进入 `Faulted`，调用方可观察原异常。需要主动跳过时，直接从策略返回或取消传入的令牌。回退至本轮中间实现时，调用方须自行核对令牌和作用域状态。

本轮授权保留原有 `FrameScope` 的公开成员。调度器和自定义效果都从传入的运行上下文读取生效的策略，仅 `AnimationScope` 负责覆盖与继承。曾使用本轮中间版本的应用，把 `scope.RunInfiniteOperationAsync(start, ct)` 改为上面的静态入口，在持有的 `AnimationScope` 上配置策略。升级起点版本无需修改。回退到不支持策略的版本时，在宿主中决定是否启动整个效果，单独设置播放倍率不足以阻止普通延时。

## 测试支持

测试项目通过 NuGet 引用同版本的 `Shirasagi0012.ComposeAnimation.TestSupport` 包：

```csharp
using Avalonia.Threading;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using ComposeAnimation.TestSupport;

using var clock = new ManualFrameSource(Dispatcher.UIThread.VerifyAccess);
var window = new AnimationTestWindow(clock) { Content = control };
window.Show();
Dispatcher.UIThread.RunJobs();

var motion = AnimationScope.Get(control);
var value = Animatable.Create(0d);
var playing = motion.Launch(ct => value.AnimateToAsync(motion, 1,
    new TweenSpec<double>(TimeSpan.FromMilliseconds(100)), cancellationToken: ct));
clock.SendFrame(TimeSpan.Zero); // 显式起点帧
Dispatcher.UIThread.RunJobs();
clock.AdvanceBy(TimeSpan.FromMilliseconds(100)); // 只发送这一帧
await AnimationTestDispatcher.WaitUntilAsync(() => playing.IsCompleted);
await playing;
window.Close();
```

`SendFrame` 绝对时间单调不减；`AdvanceBy` 不隐式补帧。手动时钟支持多等待者、取消、PendingFrameCount 和 Dispose。送帧不代表布局或渲染完成。条件等待有 Dispatcher 轮数上限，也不声称整个应用已空闲。`window.Close()` 结束根环境，根没有公开的 Dispose。

## 从旧 API 迁移

旧的 Scope、时钟和工厂成员已删除，没有兼容别名。逐项对照、前后代码与行为差异见 [迁移指南](migration-from-visual-animation-scope.md)。
