# SharedTransition 共享元素过渡

> [!WARNING]
> Shared transitions are experimental. Use a retained overlay when navigation removes the outgoing page or the flight must cross an endpoint's clip. For a gesture-driven transition between mounted views, see [Sheet](./sheet.md). The overlay coordinates a parent transition, and seeking that transition cancels preparation and active sessions.

Both `SharedElement` and `SharedBounds` work in an ordinary Avalonia layout. `SharedBounds.ResizeMode="RemeasureToBounds"` supports native wrapping text, templates and chrome. An explicit [predictive layout](../advanced/custom-lookahead-containers.md) is useful when an independently computed destination must survive a changing ancestor layout.

共享元素过渡（shared element transition）让两个页面上的控件在导航时表现为"同一个元素飞过去"：列表里的卡片展开成详情页大图，而不是各自淡入淡出。ComposeAnimation 的 SharedTransition 将 Jetpack Compose 的共享元素模型移植到 Avalonia，建立在两层既有设施之上：

- **[`AnimatedVisibility`](./animated-visibility.md) 或 [`AnimatedContent`](./animated-content.md)** 为页面中的端点（共享内容）提供进入与退出作用域。
- **调用方持有的 [`Transition<TState>`](../runtime/transitions.md)**：页面状态机由调用方创建、驱动帧循环（`RunAsync(scope)`）并负责 `Dispose()`；`SharedTransitionHost` 只在其上协调共享过渡，不接管它的生命周期。

The host matches keys when its parent transition changes target. Use `BeginUpdate()` to group a key or content change with the page switch. Compare the [list and detail](../../../Catalog/Demos/Shared/SharedListDetailDemo.axaml) and [live text reflow](../../../Catalog/Demos/Shared/SharedReflowDemo.axaml) examples.

## 快速开始

This example keeps the outgoing card registered while the details view enters. The parent transition and the application's window share a clock. Each visibility source derives from that same transition.

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"
        xmlns:local="using:Demo" x:Class="Demo.MainWindow"
        x:CompileBindings="False">
    <ca:SharedTransitionHost x:Name="Host">
        <Grid>
            <ca:AnimatedVisibility x:Name="ListPage"
                                   Enter="{x:Static local:MainWindow.PageEnter}"
                                   Exit="{x:Static local:MainWindow.PageExit}">
                <ItemsControl ItemsSource="{Binding Items}">
                    <ItemsControl.ItemTemplate>
                        <DataTemplate>
                            <ca:SharedBounds Key="{Binding Id}">
                                <Button Content="{Binding Title}" Click="Open"/>
                            </ca:SharedBounds>
                        </DataTemplate>
                    </ItemsControl.ItemTemplate>
                </ItemsControl>
            </ca:AnimatedVisibility>
            <ca:AnimatedVisibility x:Name="DetailsPage"
                                   Enter="{x:Static local:MainWindow.PageEnter}"
                                   Exit="{x:Static local:MainWindow.PageExit}">
                <StackPanel Spacing="12">
                    <ca:SharedBounds x:Name="DetailsCard" Padding="24">
                        <TextBlock x:Name="DetailsTitle" FontSize="24"/>
                    </ca:SharedBounds>
                    <Button Content="Back" Click="Back"/>
                </StackPanel>
            </ca:AnimatedVisibility>
        </Grid>
    </ca:SharedTransitionHost>
</Window>
```

```csharp
using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Demo;

public sealed record DemoItem(string Id, string Title);

public partial class MainWindow : Window
{
    public static readonly EnterTransition PageEnter =
        new FadeIn { Spec = new TweenSpec<double>(TimeSpan.FromMilliseconds(120)) };
    public static readonly ExitTransition PageExit =
        new FadeOut { Spec = new TweenSpec<double>(TimeSpan.FromMilliseconds(120)) };

    public DemoItem[] Items { get; } = [new("lake", "Lake"), new("grove", "Grove")];
    private readonly Transition<bool> _page = new(true);

    public MainWindow()
    {
        var motion = AnimationScope.GetRoot(this);
        InitializeComponent();
        DataContext = this;
        Host.Transition = _page;
        ListPage.Source = VisibilitySource.From(_page, list => list);
        DetailsPage.Source = VisibilitySource.From(_page, list => !list);
        Opened += (_, _) => _ = motion.Launch(ct => _page.RunAsync(motion, ct));
        Closed += (_, _) => _page.Dispose();
    }

    private void Open(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: DemoItem item })
        {
            using (Host.BeginUpdate())
            {
                DetailsCard.Key = item.Id;
                DetailsTitle.Text = item.Title;
                _page.UpdateTarget(false);
            }
        }
    }

    private void Back(object? sender, RoutedEventArgs e) => _page.UpdateTarget(true);
}
```

Keep the selected key and content until the return flight hands drawing back to the list. Both sides of a pair must have equal keys and the same sharing kind. The endpoint wrappers and the host use their default control templates.

## 核心概念

### Host 坐标空间

`SharedTransitionHost` 是一个 `ContentControl`，定义一个共享过渡坐标空间。覆盖层（overlay）就画在 host 模板内的 `SharedTransitionOverlay` 上，所有飞行矩形都以 host 坐标表示。规则：

- **不同 host 里的端点永不配对**；端点还必须与 host 在同一个 `TopLevel`（窗口）里，跨窗口的 key 会回退为普通进入/退出。
- 一个 host 绑定**一个**父 `Transition`：开始共享准备之后再更换或清空 `Transition` 会抛出 `InvalidOperationException`；调用 `BeginUpdate()` 之前必须先设置 `Transition`。
- host 不启动、不停止也不 `Dispose` 父 transition 的帧循环——那始终是调用方的责任。

### 端点与注册时机

`SharedElement` 和 `SharedBounds` 都继承自抽象类 `SharedTransitionContent`，称为**端点**（endpoint）。端点不需要手工注册：

- 端点与 `AnimateEnterExit` 共同查找最近的 `IEnterExitScopeHost`，既可以是 `AnimatedVisibility`，也可以是 `AnimatedContent` 的页面槽。它将这个作用域注册到最近的 `SharedTransitionHost`。没有作用域或 `Key` 为 null 的端点不注册。
- 本轮授权修复原先只认 `AnimatedVisibility` 导致的漏配和误配。嵌套时以页面槽为准。旧应用若有意关闭某页的共享，可清空该页的端点键。已显式指定父过渡时，页面必须由它驱动，例如 `pages.Source = ContentSource.From(parent)`。需要跨多个页面容器配对时给宿主显式设置共同的 `Transition`。
- 注册随可视树连接。只在准备或共享动画仍需要端点时保留已经离开的注册。自动推断的页面父过渡结束后，宿主立即解约，再显示时使用新连接。

### 手势预览与交接

将 `SharedTransitionHost.Transition` 和页面的 `ContentSource.From` 绑定到同一个 `DeferredTransition<T>`。在两页放置同键的 `SharedElement` 或同键的 `SharedBounds`。手势由页面的 [MutableTransformSpec](./animated-content.md#预览下一页) 声明。关闭时 `state.AnimateTo(原页)`，确认时 `state.AnimateTo(下一页)`。

`state.Defer(下一页)` 后，宿主以退出页的变换原点、缩放和偏移绘制原图。图片保持自身透明度，原位的两个副本停止命中测试。预览阶段不新建动画会话。对同一手势调用 `Invalidate(采样毫秒)` 即可刷新。两端都设置 `PermitTransformDuringDeferredTransition="False"` 可让图片留在原位。

松手后，宿主从上次排布位置出发。缩放速度作用在四条边各自到原点的距离上，再加平移速度。取消时使用同一个边界规约返回原页。反向中断沿用现有动画，目标页仍有手动偏移时保留覆盖层至偏移归零。换键、移除端点或销毁宿主会释放预览。

本轮授权按两份锁定上游的 `SharedElementEntry` 与 `SharedContentNode` 补齐这条路径。旧版只处理实际目标变化。无需迁移普通导航，需恢复先前的整页呈现可在挂起期间暂时移除共享键。桌面参考的一项区别是只改变闭包中的偏移，静止页面的图层会沿用旧录制直到下一次绘制失效，松手却使用最新位置。这里保留显式 `Invalidate` 立即预览的契约，避免画面在松手时追跳。

### Key 跨页面匹配

一次导航中，host 收集所有端点的快照并按 `Key` 匹配：一个**离开方**（当前可见、目标隐藏）与一个**进入方**（当前隐藏、目标可见）配上同一 key，就形成一次共享会话。匹配失败的 key 回退为普通的 `Enter`/`Exit` 动画：

- 同一方向（同侧）出现重复 key 是**二义**（ambiguous），该 key 整体回退，matcher 不会按注册顺序挑选。
- `SharedElement` 与 `SharedBounds` 即使 key 相同也**不配对**（模式不匹配），两侧都按普通内容显示。
- 目标端缺少有效布局矩形（未完成布局、零尺寸、跨 `TopLevel`、含不可逆的用户 `RenderTransform` 等）时，该 key 回退。

### 准备（preparation）与生成（generation）

每次父 transition 的目标将要变化，scope 会先创建一次**准备**：为所有已注册端点拍摄快照（key、当前/目标可见状态、布局矩形），并持有父 transition 与各可见性 transition 的准备租约，阻止它们提前完成。每次准备带一个单调递增的**生成号**（`Generation`）。

The coordinator waits for a completed layout to resolve the destinations. A late template can trigger a new resolution. If the deadline expires before any layout, the host abandons that preparation. After a layout, the host can still install ready pairs and leave unresolved keys to ordinary enter and exit effects. The default deadline is 1,200 ms. Canceling preparation leaves the application's navigation state intact.

本轮授权修复列表条目重建时的误取消。之前单个无配对条目被替换，也会取消其他键的准备。现在准备阶段只保留原先可见的来源，已卸下的目标模板会退出匹配。运行中的会话自行保留端点。相同可见性分支的最后一个容器移除时释放该分支的预留，其他分支继续。列表可用 `ItemsControl` 和 `Key="{CompiledBinding Id}"`，见演示。若希望主动放弃整批，应在 `BeginUpdate()` 返回的更新上调用 `Cancel()`。

`Host.BeginUpdate()` 把一批 key/内容/可见性变更合并成**一个**生成；没有它，对 `UpdateTarget` 的每次调用、每次内容绑定变化都可能各自触发一次准备。

### 覆盖层绘制

飞行期间，配对端点的原地在位绘制被抑制，改由 host 的覆盖层绘制（通过 `VisualBrush` 捕获表面）。覆盖层 `IsHitTestVisible = false`，不会成为隐形的点击障碍；会话结束的同一回调里恢复进入方树的绘制并移除覆盖层。离开方端点保持抑制，直到它的可见性作用域把它卸载——即使共享会话先于普通退出动画完成。

## API 要点

### `SharedTransitionHost : ContentControl`

| 成员 | 类型 | 说明 |
| --- | --- | --- |
| `Transition` | `Transition?`（styled） | Parent transition owned by the caller. Set it before `BeginUpdate()`. Keep it stable for the mounted host |
| `PreparationTimeout` | `TimeSpan`（styled） | 准备等待布局的超时，默认 1200ms；设为负值禁用超时 |
| `BeginUpdate()` | 返回 `SharedTransitionUpdate` | 开启一个变更批，`Dispose` 时提交为一个准备生成。未设置 `Transition` 时抛出 `InvalidOperationException` |
| `Scope` | `SharedTransitionScope?` | 当前共享作用域（低层入口，见下） |
| `IsPreparing` | `bool` | 是否有准备正在等待布局/提交 |
| `IsOverlayActive` | `bool` | 覆盖层当前是否在绘制飞行内容 |
| `RegisteredEndpointCount` | `int` | 当前已注册端点数 |
| `ActiveSessionCount` | `int` | 未关闭的共享会话数 |
| `EndpointStates` | `string` | 各端点 `key: 当前状态->目标状态` 的汇总（如 `photo: Visible->PostExit`），以 ` \| ` 连接 |
| `LastPreparationParticipants` | `string` | 最近一次准备请求的参与者摘要，无请求时为 `-` |
| `Diagnostics` | `IReadOnlyList<string>` | 最近一次布局/准备解析产生的诊断（未匹配、二义、模式不符等 key），每次布局通过前清空重建 |
| `LastPreparationError` / `LastSessionError` | `Exception?` | 最近一次准备回调 / 会话运行与交接的异常；失败只取消该次协调，不影响导航 |

### `SharedTransitionContent : ContentControl`（abstract）

| 成员 | 类型 | 说明 |
| --- | --- | --- |
| `Key` | `object?`（styled） | 跨页面匹配键，`null` 不注册 |
| `PermitTransformDuringDeferredTransition` | `bool`（styled） | 预览时跟随退出页的缩放和位移，默认开启 |
| `BoundsTransform` | `SharedBoundsTransform?`（styled） | 边界动画规约来源；为 `null` 时使用 `new SpringSpec<Rect>()` |
| `ZIndexInOverlay` | `double`（styled） | 该端点在覆盖层中的 Z 顺序，用于多个并发共享会话的叠放 |

### `SharedElement : SharedTransitionContent`

手势预览时绘制退出方，目标提交后只有**进入方**内容画在覆盖层，源端点只提供起始矩形并保持在位不绘制。适合图片、图标等两侧内容视觉一致的场合。

### `SharedBounds : SharedTransitionContent`

两侧各自保留自己的内容：源淡出、目标淡入，经过同一个动画矩形。适合卡片、文字等在移动中内容也会变化的场合。额外成员：

| 成员 | 类型 | 说明 |
| --- | --- | --- |
| `FadeSpec` | `IFiniteAnimationSpec<double>`（styled） | 内容交叉淡入淡出规约，默认 `new SpringSpec<double>()`。边界与淡变可用不同规约，会话等两者都完成 |
| `ResizeMode` | `SharedBoundsResizeMode`（styled） | `ScaleToBounds`（默认，按各端原尺寸缩放）或 `RemeasureToBounds`（飞行中对真实内容实时重测，见下文） |
| `ContentScale` | `SharedContentScale`（styled） | 缩放策略，默认 `FillWidth` |
| `ScaleAlignment` | `VisibilityAlignment`（styled） | 缩放后的内容对齐，默认 `Center`，Start、End 遵循当前端点的方向 |

### `SharedBoundsTransform`

| 成员 | 类型 | 说明 |
| --- | --- | --- |
| `Spec` | `IFiniteAnimationSpec<Rect>` | 边界动画规约，默认 `new SpringSpec<Rect>()` |
| `Create(Rect from, Rect to)` | `virtual` 方法 | 按本次飞行的起点/终点矩形选择规约；默认返回 `Spec`。可派生后按距离、方向等返回不同规约 |

### `SharedTransitionScope`（低层）

本轮授权把不读取状态值的生命周期通知放回过渡基类。原实现为了从非泛型属性创建子时间线，通过反射寻找封闭泛型和私有工厂。现在按同一个父过渡直接创建，共享作用域不再需要按状态类型派生。旧构造器仅限程序集内部的派生类型，外部继续使用原工厂。如果应用依赖反射判断抽象类，请改用公开类型和工厂。定位播放时连接宿主会直接抛出与工厂相同的 `InvalidOperationException`，原先捕获 `TargetInvocationException` 并读取内部异常的地方应直接捕获原异常。需要兼容两版时保留旧分支并增加直接捕获。

`SharedTransitionHost` 的正常入口已足够；只有绕过 host 自建协调时才直接使用它。`sealed`、`IDisposable`；`static SharedTransitionScope Create<TState>(Transition<TState> parent)` 创建；公开 `ParentTransition`、`Generation`、`IsUpdating`、`IsPreparing`、`LastPreparationError`/`LastSessionError`、`BeginUpdate()`。它不启动/停止父 transition 的帧循环，自身也不负责渲染。

### `SharedTransitionUpdate : IDisposable`

`BeginUpdate()` 返回的同步变更批。`Dispose` 提交最外层批次；`Cancel()` 放弃整批协调（不回滚已经写入的应用状态）。**不要跨 `await` 持有**；嵌套批次必须按获取的反序 `Dispose`。

## 常见模式 / 进阶用法

### 选择 `SharedElement` 还是 `SharedBounds`

| 控件 | 覆盖层内容 | 典型用途 |
| --- | --- | --- |
| `SharedElement` | 仅进入方捕获 | 图片、图标等两侧视觉一致的内容 |
| `SharedBounds` | 同一矩形内源淡出 + 目标淡入 | 卡片、文字等移动中内容也变化的场合 |

两者都保留逻辑父级、`DataContext`、绑定以及用户设置的 `Opacity`/`RenderTransform`。

### 共享内容的缩放迁移

本轮授权修改 `SharedBounds.ResizeMode=ScaleToBounds` 的默认呈现。旧实现让画刷填满整个矩形，可复用任意普通内容，但宽高比不同的两页会在飞行中拉扁图文。两份锁定的 `SharedTransitionScope.kt` 均指定 `FillWidth` 与 `Center`。两端独立按原宽等比缩放，按 `SkipToLookaheadSizeNode.kt` 将取整后的图层对齐，再按原比例绘制。合成半透明图层时先分组再应用透明度。

需要恢复旧版拉伸效果时，在两端设置 `ContentScale="FillBounds"`。其余策略包括按高缩放的 `FillHeight`、完整适配的 `Fit`、填满并裁剪的 `Crop`、仅缩小以适配的 `Inside` 和保持原尺寸的 `None`。重测模式及 `SharedElement` 不使用这些设置。

### Scaling and live reflow

`SharedBounds` chooses the resize policy per endpoint. The two sides can use different policies. In `ScaleToBounds` the overlay keeps the original line breaks and scales each participant independently using its `ContentScale` and `ScaleAlignment`.

In `RemeasureToBounds` the endpoint reserves its resting size with its parent. The capture surface measures and arranges the real content at the current flight size. The overlay draws that surface at its own size. When the bounds and fade finish, it retains the endpoints until Avalonia confirms the final layout.

```xml
<ca:SharedBounds Key="note" ResizeMode="RemeasureToBounds"
                 Width="184" Height="238" Padding="16" CornerRadius="12">
    <Border>
        <TextBlock Text="{Binding Description}" TextWrapping="Wrap"/>
    </Border>
</ca:SharedBounds>
```

On the other page use the same key and a different destination size. A regular `ContentTemplate` works as well. The default endpoint template owns the suppression and capture layers. Put arbitrary content inside it. Intrinsic sizing can require both a destination measure and a sample measure. Fixing both dimensions lets the endpoint skip the destination probe during a resize. A late edit hidden by the current width can become observable on the next size sample or during the final handoff check.

#### Explicit prediction

Use [LookaheadRoot](../advanced/custom-lookahead-containers.md) only where a parent layout must independently publish future geometry, for example when nested shared bounds need a future position that the current ancestor size cannot expose. A participating endpoint takes its destination from the committed snapshot. A new snapshot can invalidate a pending handoff even when the rectangle is unchanged.

```xml
<ca:LookaheadRoot Width="354" Height="184">
    <ca:SharedBounds Key="note" ResizeMode="RemeasureToBounds">
        <ca:LookaheadTextBlock Text="{Binding Description}" TextWrapping="Wrap"/>
    </ca:SharedBounds>
</ca:LookaheadRoot>
```

Within this predictive tree the endpoint requires its default template, stretch content alignment, no `ContentTemplate`, no padding or border thickness, and one direct `ILookaheadLayoutNode` control. Move decorations into the cooperative content. Use a `LookaheadBoundary` to stop prediction at an ordinary subtree whose internal geometry can stay at the destination constraints. The chain between a predictive endpoint and its host must support layout translations without user transforms or mirroring. A rejected predictive layout reports an exception.

### 为什么需要 `BeginUpdate()`

If selection and navigation change together, update them in one synchronous batch so the host can capture the old page and resolve the correct new key. Keep the batch on the UI thread and close it before awaiting other work. For fixed keys the parent transition's target change can start preparation directly.

### 定制边界与淡变规约

The list and detail demo uses a rectangle spring and a separate content crossfade. To change the bounds duration while switching the content immediately, define the following fields on the example window.

```csharp
public static readonly SharedBoundsTransform CardMotion = new()
{
    Spec = new TweenSpec<Avalonia.Rect>(TimeSpan.FromMilliseconds(600),
        easing: new Avalonia.Animation.Easings.CubicEaseInOut())
};
public static readonly IFiniteAnimationSpec<double> ContentHandoff = new SnapSpec<double>();
```

```xml
<ca:SharedBounds Key="{Binding Id}"
                 BoundsTransform="{x:Static local:MainWindow.CardMotion}"
                 FadeSpec="{x:Static local:MainWindow.ContentHandoff}" />
```

A `SnapSpec<double>` hands off the content immediately while the rectangle continues moving. Override `SharedBoundsTransform.Create(Rect from, Rect to)` to choose a spec based on direction or distance.

### 多个并发会话的叠放

同一批导航中可以有多个 key 同时飞行（例如整组卡片）。用 `ZIndexInOverlay` 控制它们在覆盖层中的叠放顺序：

```xml
<ca:SharedElement Key="{Binding Id}" ZIndexInOverlay="1" />
```

### 与页面 `Enter`/`Exit` 配合

共享会话只接管配对端点；页面的其余部分仍由 `AnimatedVisibility` 的 `Enter`/`Exit` 负责。demo 的做法是给页面配一个 120ms 的 `FadeIn`/`FadeOut`（上文 `PageEnter`/`PageExit`），只淡入淡出共享卡片之外的集合，视觉上卡片"持续存在"，其余内容让位。`Enter`/`Exit` 的呈现变换（淡入/滑动/缩放）会被共享布局读取自动剥离，不会污染飞行矩形。

### 运行中的反转与忙状态

Reversing an active pair carries its current sample and velocity into the return flight. A content fade inverts on reversal. If unrelated navigation should wait, the application can combine `_page.IsRunning`, `Host.IsPreparing` and `Host.IsOverlayActive` into a busy state.

## 注意事项与诊断

- **调用方拥有父 transition**：创建 `Transition<TState>`、设置 `Host.Transition`、`RunAsync(scope)` 启动帧循环、窗口关闭时 `Dispose()`，都是应用的责任。host 只协调，不接管生命周期。
- **先设 `Transition` 再 `BeginUpdate()`**，且开始共享准备后不得更换 `Transition`（抛 `InvalidOperationException`）。
- **端点必须在某个祖先 `AnimatedVisibility` 下**，且两侧页面的 `Source` 必须派生自同一个父 transition，否则永不配对。
- **Key 规则**：`null` 不注册；同侧重复 key 按二义回退；`SharedElement` 与 `SharedBounds` 同 key 不配对。
- **准备超时**由 `PreparationTimeout` 设置，默认 1200ms。超时前没有完成过布局则取消本批准备，已经完成过布局则保留可用配对，其余键回退为普通动画。负值禁用超时。
- **诊断入口**：
  - `Diagnostics`——每次布局通过时重建，列出未匹配、二义、模式不符、跨 `TopLevel` 等 key 的原因；
  - `LastPreparationError` / `LastSessionError`——准备回调与会话运行/交接的最近异常；这些失败只取消当次协调，**不会改动应用的导航状态**；
  - `EndpointStates`、`LastPreparationParticipants`、`RegisteredEndpointCount`、`ActiveSessionCount`——快速核对注册与配对是否符合预期。
- The host retains user transforms on the native path. A button's transient press scale can affect the measured source. If that is undesirable, keep press transforms inside the shared endpoint.
- **覆盖层不接收输入**（`IsHitTestVisible = false`）；共享中的端点外层同样不命中测试，原位不会成为隐形点击目标。
- **嵌套共享内容**：子级 `SharedElement`/`SharedBounds` 有自己的会话时会从父级捕获中剔除；若子级始终未配对则不会被抑制，父级不会留下空洞。
- **运行中的 `ResizeMode` 变更**会取消当前飞行，而不是连续切换模式。

### Lifetime and seeking

The parent transition supplies the session timeline. Removing the host cancels outstanding work and releases overlay resources. An active preparation or session can temporarily retain an outgoing registration. Pairing is local to a mounted host. Reparenting across hosts cannot transfer a flight. Starting a seek cancels pending preparations and active sessions, and a new shared preparation cannot begin while seeking. Use [Sheet](./sheet.md) to drag between mounted endpoints.

## Catalog and related guides

From the ComposeAnimation module directory, run either of the following examples.

```powershell
dotnet run --project Catalog/Catalog.csproj -- --demo shared/list-detail
dotnet run --project Catalog/Catalog.csproj -- --demo shared/reflow
```

- [AnimatedVisibility and VisibilitySource](./animated-visibility.md)
- [Parent transition lifetime](../runtime/transitions.md)
- [Predictive layout containers](../advanced/custom-lookahead-containers.md)
- [Animation scope](../animation-scope.md)
- [Documentation index](../README.md)
