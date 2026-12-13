# 从 VisualAnimationScope 迁移 · Migration from VisualAnimationScope

使用 `VisualAnimationScope` 的代码可按下表迁移到 `AnimationScope`。第 9 节说明作用域重建、取消与帧等待的行为。可编译示例见 [MigrationSamples](../../ComposeAnimation.Test/DocSamples.cs)。

## 1. 根环境 · Root

| 旧 · Old | 新 · New |
|---|---|
| `VisualAnimationScope.Initialize(window)` | `AnimationScope.Initialize(window)` |
| `VisualAnimationScope.Initialize(window, clock)` | `AnimationScope.Initialize(window, frameSource)`（`IFrameSource?`） |
| `VisualAnimationScope.Initialize(window, clock, timeProvider)` | `AnimationScope.Initialize(window, frameSource, timeProvider)` |

## 2. 控件 Scope：`Create` / `Dispose` → `Get` · Control scopes

旧模型在附着时创建、脱离时释放；新模型在使用处取得、从不释放。

```csharp
// 旧 · Old
private VisualAnimationScope? _motion;
protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
{
    base.OnAttachedToVisualTree(e);
    _motion = VisualAnimationScope.Create(this);
    _alpha = _motion.CreateAnimatable(IsSelected ? 1f : 0f);
}
protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
{
    _motion?.Dispose();
    _motion = null;
    base.OnDetachedFromVisualTree(e);
}
private void Animate(float target) => _ = _alpha!.AnimateToAsync(target, spec);
```

```csharp
// 新 · New
private readonly Animatable<float> _alpha = new(new FloatConverter(), 0f, VisibilityThresholds.Float);
private void Animate(float target) => _ = _alpha.AnimateToAsync(AnimationScope.Get(this), target, spec);
```

- `AnimationScope.Get(this)` 是 O(1) 查找，重复调用返回同一个 Scope；**不要** `Dispose` 它，也不要缓存到脱离之后。控件未附着时 `Get` 抛出 `InvalidOperationException`。
- 状态对象（`Animatable`/`Transition`/`InfiniteTransition`）不再依赖 Scope，可以在字段初始化时创建，跨附着/脱离保留。
- 需要在重新挂到树上（换父级）后重启工作的组件，订阅 `AnimationScope.AddScopeChangedHandler(this, handler)`：`e.NewScope` 为新 Scope（脱离时为 null），在处理程序里用新 Scope 重新运行。`IAnimationScopeHost` 是库内部接口，M3E 使用该事件。
- `scope.IsEnding`（旧公开属性）已不公开。旧代码 `_motion is { IsEnding: false } motion` 的守卫在 `Get` 模型中一般可以删除（`Get` 不会返回已结束的 Scope）；需要判断某个已保存的 Scope 是否已结束时，用 `scope.Lifetime.IsCancellationRequested`。

## 3. 短生命周期子 Scope · Sub-lifetimes

| 旧 · Old | 新 · New |
|---|---|
| `var child = scope.CreateChild(); … child.Dispose();` | `using var child = scope.CreateChild();`（返回 `AnimationChildScope : IDisposable`） |

`Dispose` 只取消该子 Scope 及其后代的运行；父 Scope 结束或重建时子 Scope 自动结束；重复释放无副作用。

## 4. 状态对象构造 · Constructing state objects

| 旧 · Old | 新 · New |
|---|---|
| `new Animatable<T>(converter, initial, clock, threshold, label)` | `new Animatable<T>(converter, initial, threshold, label)` |
| `scope.CreateAnimatable(1f)`（float/double/int/Point/Vector/Size/Rect/Color… 重载） | `new Animatable<float>(new FloatConverter(), 1f, VisibilityThresholds.Float)`（其他类型同理：`DoubleConverter`+`VisibilityThresholds.Double` 等；旧扩展正是这样构造的） |
| `scope.CreateAnimatable(value, converter, threshold, label)` | `new Animatable<T>(converter, value, threshold, label)` |
| `new Transition<T>(initial, clock)` / `scope.CreateTransition(initial)` | `new Transition<T>(initial)` / `new Transition<T>(transitionState)` |
| `new InfiniteTransition(clock)` / `scope.CreateInfiniteTransition()` | `new InfiniteTransition()` |

常见值类型也可以使用 `Animatable.Create(initialValue)`，例如 `Animatable.Create(1f)`。

## 5. 运行取 Scope 作为第一个参数 · Runs take the scope first

| 旧 · Old | 新 · New |
|---|---|
| `animatable.AnimateToAsync(target, spec, block, priority, ct)` | `animatable.AnimateToAsync(scope, target, spec, block, priority, ct)` |
| `animatable.AnimateToAsync(target, spec, initialVelocity, …)` | `animatable.AnimateToAsync(scope, target, spec, initialVelocity, …)` |
| `animatable.AnimateDecayAsync(initialVelocity, decay, …)` | `animatable.AnimateDecayAsync(scope, initialVelocity, decay, …)` |
| `transition.RunAsync(ct)` | `transition.RunAsync(scope, ct)` |
| `infinite.RunAsync(ct)` | `infinite.RunAsync(scope, ct)` |
| `seekable.AnimateToAsync(target, spec, ct)` | `seekable.AnimateToAsync(scope, target, spec, ct)` |
| `clock.AnimateAsync(…)` / `clock.AnimateDecayAsync(…)`（`SuspendAnimation` 扩展） | `SuspendAnimation.AnimateAsync(scope, …)` / `SuspendAnimation.AnimateDecayAsync(scope, …)` |
| `await scope.Clock.NextFrameAsync(ct)` | `await scope.NextFrameAsync(ct)` |

`scope` 是 `FrameScope`（Runtime 中的公开抽象基类）；Avalonia 代码传 `AnimationScope`。`SnapToAsync`、`Stop`、`UpdateBounds` 不取 Scope。使用显式 `initialVelocity` 的 `AnimateToAsync` 重载时也要传入 `animationSpec`，可传 `null` 采用默认弹簧。

## 6. 帧源与测试 · Frame sources and tests

| 旧 · Old | 新 · New |
|---|---|
| `IAnimationFrameClock` | `IFrameSource`（窗口帧源；窗口内部唯一的 FrameClock 是它的唯一消费者） |
| `ManualAnimationFrameClock` | `ManualFrameSource`（成员不变：`AdvanceBy`、`SendFrame`、`PendingFrameCount`、`Now`） |
| `AnimationTestWindow.TestClock` | `AnimationTestWindow.FrameSource` |
| `scope.Clock` | 已删除：把 Scope 本身传给运行 |
| `SharedAnimationFrameClock` | 已删除（内部 `FrameClock` 取代） |

## 7. 时长缩放 · DurationScale

| 旧 · Old | 新 · New |
|---|---|
| `Animated.DurationScale`（附加属性） | `AnimationScope.DurationScale`（附加属性 `AnimationScope.DurationScaleProperty`，`AnimationScope.SetDurationScale(control, x)`） |
| `scope.DurationScale = x` | 不变（实例属性）；注意 Scope 重建后实例值丢失，需要时在 `ScopeChanged` 处理程序里重新设置 |

附加值沿继承链传递，实例值与祖先值相乘。

## 8. 诊断 · Diagnostics

旧的公开计数与错误字段（`LastError`、`LastDiagnosticError`、`ActiveTaskCount`、`ActiveChildCount`、`SubscriptionCount`、`BindingCount`、`PendingAnimationCount`、`IsEnding`）已从公开面移除。错误统一通过 `AnimationScope.AnimationFailed` 事件报告（向根冒泡）。

## 9. 迁移后会注意到的行为差异 · Behaviour differences

- **D17 恢复而非重启：** 控件换父级导致 Scope 重建时，内置宿主（`AnimatedVisibility`、`AnimatedContent`、`AnimatedContentSize`、`AnimatedBounds`、`LookaheadSize`、`LookaheadPosition`、`Animated.Properties`）带着当前值与速度在新 Scope 中继续。自己写的运行（第 2 节）在 `ScopeChanged` 中以原状态对象重新运行时同样连续：`Animatable` 保留值与速度。
- **`RunAsync` 第二次调用：** 在已有运行的状态上再次 `RunAsync` 会取消前一个运行，不再抛出“already has a frame loop”。
- **脱离时在排空时释放：** 控件脱离树时 Scope 不同步结束，在下一次排空（下一帧前或一次合并的分发器回调）结束；在此之前其运行仍在继续。
- **`DelayAsync` 负值：** 负的延迟（`Timeout.InfiniteTimeSpan` 除外）在调用处同步抛出 `ArgumentOutOfRangeException`。
- **`Animated.Properties` 跟随祖先：** 运行在宿主的 `Get` Scope 中，因此跟随祖先 `DurationScale`、随祖先 Scope 结束，并在换父级时恢复。
- **已结束 Scope：** 在已结束的 Scope 上启动运行抛出 `ObjectDisposedException`；状态对象本身仍可使用（用新 Scope 再运行）。
- **帧等待只能消费一次：** `NextFrameAsync` 返回的 `ValueTask` 只能 await 一次（`ValueTask` 的约定；等待者已池化）。

<a id="附录m3e-调用点统计--appendix-call-sites-in-srcmaterial3expressive"></a>

## 10. 检查清单 · Checklist

1. 默认时钟可删除 `VisualAnimationScope.Initialize`。使用自定义时钟时改为首次使用前调用 `AnimationScope.Initialize`。
2. 删除 `VisualAnimationScope? _motion` 字段及附着/脱离中的 `Create`/`Dispose`；在使用处 `AnimationScope.Get(this)`。
3. `CreateAnimatable/CreateTransition/CreateInfiniteTransition` → 构造函数（第 4 节），状态对象改为字段初始化。
4. 每个运行调用加 Scope 第一参数（第 5 节）；`motion.Clock.NextFrameAsync` → `scope.NextFrameAsync`。
5. `{ IsEnding: false }` 守卫：删除或改为 `Lifetime.IsCancellationRequested`。
6. 需要换父级后重启的组件：`AddScopeChangedHandler`。
7. `Animated.DurationScale` → `AnimationScope.DurationScale`。
8. 测试：`ManualAnimationFrameClock` → `ManualFrameSource`，`TestClock` → `FrameSource`。
9. 构建、跑 M3E 测试；对照第 9 节检查快照/时序断言。
