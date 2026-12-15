# Runtime 引擎核心概念

本文面向要直接用 C# 写动画代码的读者。运行时行为参考 `ComposeAnimation.Test/AnimatableTest.cs` 与 `ComposeAnimation.Test/TransitionTest.cs`；交互演示见 `Catalog/Demos/Engine`。

## 两层架构

- **`ComposeAnimation.Runtime`**（命名空间 `ComposeAnimation.Runtime`）：纯动画引擎。只引用 Avalonia 的基础类型与 `Dispatcher`（`Point`/`Size`/`Rect`、帧回调等），不含任何控件，可以脱离 XAML 在任意代码中使用。
- **`ComposeAnimation.Avalonia`**（命名空间 `ComposeAnimation`，XAML 前缀 `ca:`）：控件层。`AnimatedVisibility`、`AnimatedContent`、`AnimatedContentSize` 等控件内部就是创建 `Animatable<T>`、`Transition<TState>` 并在帧时钟上驱动它们；控件层暴露的规格对象（如 `DoubleSpringSpec`）也只是 Runtime 规格的 XAML 友好封装。

因此，理解了 Runtime 就理解了整个库的行为：控件层负责"什么时候播"，引擎负责"怎么播"。

## 由绝对位置估算速度

`Lsq2VelocityTracker` 每个实例记录一个轴。递增毫秒时间戳搭配原始位置，返回值沿用位置单位，按秒计算。
调用 `Add(time, position)` 记录各帧，`Calculate()` 估计最新样本的速度。
指针松手时使用 `Calculate(releaseTime)` 检查最后一次移动是否已超过 40 ms。
`RepeatLast()` 重放最近的样本，保留原始时间。新手势开始前调用 `Reset()`。
该类型处理绝对位置，滚轮增量需要独立的差分速度估算。

## 帧时钟与 AnimationScope

`IFrameSource` 保留显式时钟的底层入口：`VerifyAccess()` 检查所属线程；`NextFrameAsync(CancellationToken)` 返回下一帧的绝对时间戳并支持取消。自定义帧源通过 `AnimationScope.Initialize` 提供；运行入口接收 `FrameScope`。

默认动画环境按需创建。自定义帧源在加载内容之前通过 `AnimationScope.Initialize(topLevel, clock)` 注入。默认帧源与每窗口唯一的内部 FrameClock 由内部实现提供，不再公开构造；旧的共享帧时钟类型已删除。一个根环境固定一个帧源，同根控件、直接动画与派生 Popup 自动共享按需请求；整个根最多有一个挂起的源请求。UI 动画 API 必须在 UI 线程调用。

```csharp
using Avalonia;
using Avalonia.Animation.Easings;
using ComposeAnimation;
using ComposeAnimation.Runtime;

// 注入自定义帧源。默认时钟无需初始化。
public MainWindow(IFrameSource clock)
{
    AnimationScope.Initialize(this, clock);
    InitializeComponent();
}
```

```csharp
// 控件附着之后；重复调用返回同一个 Scope，不需要也不应释放
var motion = AnimationScope.Get(control);
var alpha = Animatable.Create(0d);
motion.BindAnimatedValue(control, Visual.OpacityProperty, alpha);
_ = motion.Launch(ct => alpha.AnimateToAsync(motion, 1, cancellationToken: ct), "Fade in");
```

控件在树内移动时，旧 Scope 会在下一帧等待者恢复前合并重建一次，随后控件的 `ScopeChanged` 事件触发，持有旧 Scope 的运行应在 `AnimationScope.AddScopeChangedHandler` 注册的处理程序中重启。控件脱离树时 Scope 结束，窗口关闭结束根环境（根没有公开的 `Dispose`）。`scope.NextFrameAsync(ct)` 等待窗口的下一帧，并在帧批次中内联恢复。状态对象不绑定 Scope：每次运行传入 Scope，Scope 结束会取消其中的运行，状态仍可在新 Scope 中继续。详见 [Scope 使用与迁移](../animation-scope.md)。

测试项目引用 `ComposeAnimation.TestSupport`，使用 `AnimationTestWindow(clock)` 在 Content 初始化前建立环境。`ManualFrameSource.SendFrame(absoluteTime)` 发送一个绝对时间戳；`AdvanceBy(delta)` 只发送一帧，不隐式补起点帧。送帧后仍需推进 Dispatcher；`AnimationTestDispatcher.WaitUntilAsync` 提供有上限的条件等待。

## 异步模型与中断

使用 `new SpringSpec<float>(.9, 700.25, .01f)` 配合内置 `FloatConverter` 时，弹簧保留固定 Compose 的
Float 参数、位移差、速度与输出边界，并把采样时间截到整毫秒。解析求解中的 Double 中间运算仍保留。
`SpringSpec<double>`、其他转换器及直接构造的标量/向量规格继续使用 Double 和完整 TimeSpan 精度；
不能把整个引擎强制缩窄为 Float。公共签名不变；依赖旧 float 精确数值或亚毫秒样本的应用需重新核对快照。
双端 `animation-spring` 覆盖三种阻尼、反向初速度、大位移和静止，Material3 的实际形状消费者另行验证。

动画由每窗口共享时钟的回调直接采样；每次运行的 Task 只等待最终结果，不参与逐帧推进。`Animatable<T>.AnimateToAsync` 返回 `Task<AnimationResult<T>>`，包含结束快照和原因：`Finished`、`BoundReached`、`Interrupted`（替换、Stop、优先级拒绝）、`ScopeEnded` 或 `Canceled`（调用方令牌）。正常停止不会构造并抛出取消异常；真正的采样、转换、回调、帧源和清理错误仍传播为失败任务。

```csharp
var result = await alpha.AnimateToAsync(motion, 1, cancellationToken: ct);
if (result.EndReason != AnimationEndReason.Finished) return;
// 只有确实到达目标后才开始下一步。
```

`Animatable<T>` 的互斥与速度接续保持不变。新运行等待旧采样回调返回及清理完成后再写入；优先级仍为 `Default` < `UserInput` < `PreventUserInput`。`SnapToAsync` 返回 `bool`，表示是否实际提交；`SuspendAnimation`、`Transition.RunAsync` 和 `InfiniteTransition.RunAsync` 返回 `AnimationEndReason`。

注意 `AnimationState<T>` + `SuspendAnimation` 静态方法是**没有互斥保护**的底层入口，同一状态并发播放会交错写值；需要打断安全时请用 `Animatable<T>`。

### 在组件中共享 MutatorMutex

`MutatorMutex` 是公开的 Runtime 类型，可用于 Tooltip 等组件的长时间状态操作。需要相互排斥的操作共享同一个实例；不同实例互不影响。

```csharp
var mutex = new MutatorMutex();
var operation = mutex.MutateAsync(async ct =>
{
    await Task.Delay(TimeSpan.FromSeconds(1), ct);
    return "completed";
}, priority: MutatePriority.UserInput);

await operation;
```

`MutateAsync<TResult>` 遵循同级或更高优先级抢占、更低优先级拒绝的规则；新操作会等待旧操作及其 `finally` 清理完成。操作必须响应传入的取消令牌，否则抢占只能发出取消请求，新操作仍需等待旧操作退出。动画调用提供 `interruptedResult` 工厂，将进入临界区前的停止或优先级拒绝映射成状态；委托本身也应通过结果退出。未提供工厂的通用业务调用保留 Task 取消契约。真正的异常直接传给调用方。

`CancelCurrent()` 请求取消但不等待清理；需要等待时，先保存 `CurrentCompletion`，再取消并等待保存的 Task，按操作的状态契约处理停止。`CurrentCompletion` 在没有当前操作时为 null。这套抢占规则适合交互状态协调；需要按顺序等待的消息队列应使用公平排队的机制。

#### 取消中重入（本轮授权）

旧实现为保证先结束旧操作，在登记新请求前同步取消旧操作。若取消回调也申请写入，
第三个请求会和旧优先级比较，随后还可能被第二个请求覆盖。固定 AndroidX 和 Core
的 `InternalMutatorMutex.tryMutateOrCancel` 先登记新持有者，再通知旧持有者。

现在在同一处发布优先级和 `CurrentCompletion`，锁外通知旧操作。回调中的同级或
更高级请求可以再次取代新请求，低级请求被拒绝。只有最后取得资格的请求能在旧操作
清理后执行。等待者自己取消时，仍可通过 `CurrentCompletion` 观察未结束的旧写入。
同步回调也能取得当前任务，切勿在自身回调内等待该任务。取消注册中的错误仍同步抛出。

现有签名和停止结果不变。若原来靠回调里的低优先级操作排队，改在持有者完成后显式发起。
需要回退时先把回调中的再次申请移到旧操作完成之后，再回到旧版本。
回归见 `MutatorMutexTest` 的重入、跨线程观察、等待取消与异常清理用例。

## 可绑定性

`Animatable<T>`（以及 `Transition`、`InfiniteTransition`、它们的动画节点）继承自 CommunityToolkit.Mvvm 的 `ObservableObject`，实现 `INotifyPropertyChanged`。`Value`、`Velocity`、`IsRunning`、`TargetValue`、`LowerBound`、`UpperBound` 等属性在时钟线程上逐帧引发 `PropertyChanged`，可以**直接作为 Avalonia 绑定源**：

```csharp
var animatable = new Animatable<double>(new DoubleConverter(), 0);
// XAML: <ProgressBar Value="{Binding Progress.Value}" />，Progress 是这个 Animatable<double>
```

注意：为了不错过整数/颜色取整等场景下的帧，**赋相同值时通知不会被抑制**——每一帧都会引发 `Value` 通知。

## `MotionDurationScale`

`MotionDurationScale` 使用 `AsyncLocal` 为当前异步上下文中新建的根作用域提供初始时长倍率。

```csharp
public static class MotionDurationScale
{
    public static double ScaleFactor { get; set; }  // 默认 1，必须有限且 >= 0
    public static void Reset();                     // 恢复当前异步上下文的默认值 1
}
```

墙钟增量除以时长倍率得到播放增量。`2` 表示半速播放，`0` 让有限动画在下一帧直接跳到终值。`Reset()` 恢复默认设置，已经创建的作用域保持原倍率。

运行中用作用域或附加属性调速。`Transition` 和 `InfiniteTransition` 还会乘以自身倍率。各类驱动在倍率变化时的处理见[作用域](../animation-scope.md)。时钟时间戳保持原值。

`AnimationState<T>.FinishedTime` 和回调中的 `AnimationRun<T>.FinishedTime` 记录实际完成帧的时刻。半速下从 100ms 开始、时长 20ms 的动画若跳过 140ms，下一帧是 165ms，完成和接续播放的起点都在 165ms。接续动画首帧会把完成时刻清回 `UnspecifiedTime`。

## 概念关系与选择指南

各概念分层组合：

1. **`Animation<T>`**：无状态的曲线对象，给定播放时间返回 `GetValue`/`GetVelocity`，如 `TargetBasedAnimation<T>`、`DecayAnimation<T>`。
2. **`IAnimationSpec<T>`**：规格（如 `SpringSpec<T>`、`TweenSpec<T>`、`SnapSpec<T>`、`KeyframesSpec<T>`、`ArcAnimationSpec<T>`、`RepeatableSpec<T>`），经 `Vectorize(converter)` 转成向量规格后驱动 `Animation<T>`。规格与值解耦、可复用。详见 [./animation-specs.md](./animation-specs.md)。
3. **`Animatable<T>` / `AnimationState<T>`**：值持有者，把 `Animation<T>` 跑到帧时钟上，逐帧更新可绑定的 `Value`。`Animatable<T>` 额外提供互斥与打断语义。
4. **`Transition<TState>`**：状态驱动的一组动画——为每个属性注册"按状态取目标值 + 按状态切换段取规格"，`UpdateTarget` 改目标状态即整树协同过渡。详见 [./transitions.md](./transitions.md)。`InfiniteTransition` 是共享时间线的无限循环版本。

选择指南：

| 场景 | 该用什么 |
| --- | --- |
| 用 C# 动画单个值 | `Animatable<T>.AnimateToAsync` |
| 底层逐帧驱动、不需要打断保护 | `AnimationState<T>` + `SuspendAnimation` |
| 状态切换同时驱动多个属性 | `Transition<TState>` |
| 无限循环动画 | `InfiniteTransition` + `InfiniteRepeatableSpec<T>` |
| 惯性/甩动衰减 | `Animatable<T>.AnimateDecayAsync` + `DecayAnimationSpec.ExponentialDecay<T>()` |
| UI 控件进出场 | `AnimatedVisibility`（见 [../components/animated-visibility.md](../components/animated-visibility.md)） |
| styled 属性值变化自动动画 | `Animated.Properties`（见 [../components/animated-properties.md](../components/animated-properties.md)） |

## 一个最小例子

```csharp
// UI 控件附着后
var motion = AnimationScope.Get(control);
var animatable = Animatable.Create(0d);

var task = animatable.AnimateToAsync(motion, 100,
    new TweenSpec<double>(duration: TimeSpan.FromMilliseconds(100), easing: new LinearEasing()));

var result = await task;
if (result.EndReason == AnimationEndReason.Finished)
{
    // animatable.Value == 100；中断则按结果决定是否继续。
}
```

更多内容：[../README.md](../README.md) 返回文档入口；遇到问题时见 [../advanced/troubleshooting.md](../advanced/troubleshooting.md)。

## 运行与 Scope

运行时状态类型（`Animatable`、`Transition`、`InfiniteTransition`、`SeekableTransitionState`）构造时不需要时钟或 Scope。每次运行在调用处传入 `FrameScope`（Avalonia 中即 `AnimationScope`）：`AnimateToAsync(scope, …)`、`AnimateDecayAsync(scope, …)`、`RunAsync(scope, …)`，`SuspendAnimation` 同样接收 `FrameScope`。

- **一个状态同一时刻一个运行**（D21）：同一对象的新运行通过 `MutatorMutex` 接管旧运行，旧运行清理完成后新运行才采样；`RunAsync` 在第二个 Scope 上启动会取消第一个，而不是抛错。
- **取消保留当前值**：`Animatable` 在途接管会接续速度；旧运行已停止并完成清理时，速度已归零。要保留末速度，使用 `result.EndState.Velocity`。
- **子过渡没有自己的帧**：子 `Transition` 由父过渡的帧循环驱动，对其调用 `RunAsync` 会抛错。
- **已结束的 Scope**：在其上启动运行抛 `ObjectDisposedException`；状态对象仍可用。
- **本轮授权决定**　保留 `AnimateToAsync` 两个重载。省略初速会接续当前向量，显式传入 `default(T)` 也有独立语义，合并为可选参数无法区分。显式初速时传 `animationSpec: null` 仍使用默认弹簧。启动状态和求值器共享同一次向量转换，调用方无需迁移。
