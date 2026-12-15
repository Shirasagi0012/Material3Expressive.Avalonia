# FloatingToolbar 维护说明

## Token 配置路径

内部必需 spring 的 stiffness 必须大于零。模板首次挂载、重挂或资源暂时撤回时，未就绪配置不构造或提交运行时 spring；有效配置恢复后重新提交当前视觉目标。正在运行的通道继续使用已验证并捕获的规格，不回退 Expressive、Snap 或另一套默认值。

主题将尺寸、运动和 elevation 默认配置送入有效属性；ExpandedShadowElevation 现在是非 nullable double，普通/FAB 默认值在内部条件候选中选择后以主题优先级提供。AnimationSpec 为主题提供的有效有限规格，调用方仍可整值替换。移除重复的公开尺寸/elevation/padding Defaults 常量，行为与展开订阅工厂继续保留。

.vibrant 背景和 FAB 模板/高度只切换内部候选，应用普通 Style、Binding、LocalValue 具有正常优先级。两侧显隐运动在每个新目标读取当前有效规格，运行结果不写回配置。滚动 behavior 的 null spec 参数仍表示使用已挂载 owner 的主题配置，density 相关 decay 工厂不 Token 化。

FAB 分支以 FloatingActionButton 或 FloatingActionButtonTemplate 任一非空为条件，模板-only 同样代表上游非空 FAB 内容 lambda。
pseudoclass、elevation、测量及排列使用同一 presence 规则；收起保留内容分配，移除模板后回到普通三槽分支。
`TemplateOnlyFab_SelectsFabLayoutAndRetainsAllocation` 覆盖两方向及模板移除；双端 `floating-toolbar-template`
补充方向、FAB 位置、展开/收起、vibrant、RTL 和动画反向。Catalog 的 vibrant 横向例使用 template-only 入口。
该 suite 的 44 个双端用例均在既定 raster 容差内，重复捕获与额外被动截图稳定；结构化事实相等。

使用方法见 [README](README.md)。普通入口和 FAB 入口共用公开 ContentControl API，
但各自保持上游布局、占位和动画分支。

## 上游与本地入口

固定版本由 [upstream-baseline.json](../../../../docs/upstream-baseline.json) 指定：AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`；Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。
两份 Material3 `FloatingToolbar.kt` 在原核对记录中相同。

| 上游文件 / 符号 | 本地对应 |
| --- | --- |
| [FloatingToolbar.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/FloatingToolbar.kt)：`HorizontalFloatingToolbar` / `VerticalFloatingToolbar` | [FloatingToolbar.cs](FloatingToolbar.cs)、[主题](FloatingToolbar.axaml)、[FloatingToolbarLayout](FloatingToolbarLayout.cs) |
| `FloatingToolbarDefaults`、`minimumInteractiveBalancedPadding`、FAB helper | [FloatingToolbarTokenSource](FloatingToolbarTokenSource.cs)、[FloatingToolbarFabContentLayout](FloatingToolbarFabContentLayout.cs)及共享最小交互读数 |
| `FloatingToolbarScrollBehavior` / `FloatingToolbarState` / `VerticalNestedScrollExpansionNode` | [FloatingToolbarScrollBehavior](FloatingToolbarScrollBehavior.cs)、[FloatingToolbarExpansionPolicy](FloatingToolbarExpansionPolicy.cs) |
| animation 的 `EnterExitTransition.kt` / `Transition.kt` | [FloatingToolbarVisibility](FloatingToolbarVisibility.cs)与共享 ComposeAnimation |
| Foundation `Scroll.kt`、UI `Placeable.kt` | 受限滚动测量、物理像素放置与布局对齐 |

当前 ComposeAnimation 随仓库源码构建，外部依赖遵循相应中央包配置；接入方式统一见[公共接入](../../../../docs/GETTING_STARTED.md)。

## 已确认适配与职责

组件以 ContentControl 和模板提供普通/FAB 槽，应用持有展开状态，宿主提供触摸探索状态。展开辅助策略返回 IDisposable 订阅。原生 ScrollChanged 不提供剩余 fling 速度，显式 fling 入口供这类宿主使用。

普通入口按 Expanded 隐藏两侧槽，FAB 入口则保留全部占位而只显示 FAB。模板不能把两者简化成
同一个 IsVisible。默认 padding 为 8、交叉轴最小尺寸 64 DIP；ContainerBetweenSpace 原始 Token
不等于 Row/Column 默认 Spacing，不额外插入。FAB helper 保留 Button 的交互和显隐能力，
动画中内容中心按 Compose Box 取整到物理像素，自定义固定尺寸仍受自身约束。

[Compact](../../../../docs/DECISIONS.md#42-compact-布局密度预设)通过 `MainAxisLeadingSpace` 和
`MainAxisTrailingSpace` 将两端默认留白由 8 调整为 4 DIP。Standard 从对应的
`ContainerLeadingSpace` 和 `ContainerTrailingSpace` 动态引用，两轴仍能读到旧键的覆写。
两套模板共用有效 Padding。Compact 的交叉轴留白为 6 DIP，普通容器最小尺寸为 40 DIP。自定义 Shape 分支在主轴也使用交叉轴留白。FAB 展开和收起尺寸在 Standard 下为 56/80 DIP，在 Compact 下为 40/52 DIP。外层布局保留收起时的交叉轴尺寸。

IconButton/FAB 最小交互留白通过内部对齐读数聚合；普通两侧槽使用 FastSpatial，
`minimumInteractiveBalancedPadding` 使用 DefaultEffects。Standard 的 48 DIP 分配和补齐两轴留白的确认范围见
[共享决定](../../../../docs/DECISIONS.md#6-最小交互布局与工具栏对齐读数)。

## 滚动、焦点与生命周期不变量

FloatingToolbarState 保留 Float 运算、Offset 在 limit..0 钳制及独立 ContentOffset；单改
OffsetLimit 不自动重钳制 Offset。限位在 LayoutUpdated 计算，位置取父级物理左上坐标，保留像素取整前后的差值。
见[决定 63](../../../../docs/DECISIONS.md#63-镜像与滚动退出位置本轮授权)。默认 spline/snap 先在实际 density 的物理像素内计算再转回 DIP；
自定义动画规格使用公开 DIP。衰减后的 snap、上游有符号 delta 比较及剩余速度返回都需保留。
直接拖动按 ExitDirection 投影，但释放速度不再随退出方向反转第二次。

ScrollSource 对同窗口的单轴物理 ScrollViewer 通过 `FloatingToolbarScrollConnection` 注册到既有
MaterialScrollCoordinator；注册 owner 是栏与来源的最近共同可视 Control 祖先，对应 Compose 中承载正文与浮动栏
的 nestedScroll 宿主，而非任意兄弟栏的深度。post 消费包含正文和内层 post，不包含 pre；本组件返回零位移消费。
compositor 完成每笔事务后，通过有序通知在 UI 以原 Float DIP 算法更新 ContentOffset/Offset。
正文释放的真实剩余速度在相同队列后进入 OnPostFlingAsync，返回值沿用上游 settleFloatingToolbar 将其
remainingVelocity 作为 nested consumption 的现有契约；没有重新解释为 available-minus-returned。
Touch/pen 使用固定 Core 的 18 DIP slop；新输入取消旧 settling，普通 wheel 不制造 post-fling。
源、behavior、共同祖先、模板与触摸探索改变时释放旧注册，晚到通知按 attach 代次丢弃。
非物理/逻辑/双轴来源保留原 ScrollChanged OffsetDelta 兼容观察及显式 OnPostFlingAsync。
behavior 只能有一个可见 owner，不能共享其运行时状态。

`IsScrollConnected` 表示是否接入实际参与链。物理正文的惯性遵循[合成滚动决定](../../../../docs/DECISIONS.md#18-普通物理滚动与-appbar-的合成接入)。

展开辅助策略读取应用 Expanded；同步回调后立即读回，其他外部变化在下一次实际滚动前观察。
通知不改 Expanded、不隐藏整个工具栏；阈值/方向固定在订阅期，释放后才可换配置。
触摸探索由宿主提供；automation 的 forceCollapse 独立于应用状态，Expand 只清除此标志。
普通入口 Offset 非零时临时抑制后代焦点，恢复时释放旧属性值而不是强制写默认值。

阴影高度以 `BindAnimatedValue` 从 Float 投影为 double，并以 Animation 优先级贡献到内部 Surface；卸载后恢复底层值。`ComponentMotionContributionTests` 检查反向和卸载。

<a id="历史问题与验证入口"></a>

## 验证入口

`floating-toolbar` 中 balanced-padding、普通反向、横向 FAB 和模板 FAB 反向的定向样本在原容差内。

[FloatingToolbarTests](../../../../tests/Material3Expressive.Tests/FloatingToolbarTests.cs) 覆盖 Token/状态、
占位、对齐、实际 ScrollViewer 消费、订阅释放、拖动、焦点恢复、automation 与 detach。
[Avalonia 场景](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/FloatingToolbarCases.cs)与
[Compose 场景](../../../../tests/VisualParity/reference/src/main/kotlin/cases/FloatingToolbarCases.kt)
包含方向、普通/FAB、位置、主题、RTL、内容/约束、外观覆盖、展开/反向、滚动、snap/fling。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~FloatingToolbarTests
./tests/VisualParity/parity.ps1 prepare-reference --family floating-toolbar
./tests/VisualParity/parity.ps1 run --family floating-toolbar
./tests/VisualParity/parity.ps1 self-test --family floating-toolbar
```

几何夹具使用受父约束的固有尺寸，对应 Modifier.size，不能用强制 Width 溢出来迁就比较。
实体触屏惯性、辅助技术客户端和真实文字排版需单独验证。
报告比较与稳定性的含义见 [VisualParity](../../../../tests/VisualParity/README.md)。

## 显式容器形状

固定 AndroidX/Core 的 FloatingToolbar.kt 内容相同。
四个工具栏重载的 shape 参与 graphicsLayer 裁剪/阴影与背景，Standard/Vibrant FAB helper 各有独立 shape。
普通/FAB 两套工具栏模板把 Shape 传至既有 Surface；专用 FAB 模板传递 FloatingActionButton.Shape。
Shape 为 null 时使用 CornerRadius。
`ToolbarShapeTests` 验证两轴收起尺寸、百分比重算、切换到直接/模板 FAB、独立形状与重挂；
`toolbar-shape` 双端套件覆盖两轴/三个位置、圆角/切角/百分比、RTL、受限模板、展开/收起/反向和滚动。

<a id="公开过渡工厂2026-11-09"></a>

## 公开过渡工厂

固定 AndroidX/Core `FloatingToolbarDefaults.horizontalEnterTransition(Alignment.Horizontal)`、
`verticalEnterTransition(Alignment.Vertical)`、`horizontalExitTransition(Alignment.Horizontal)`、
`verticalExitTransition(Alignment.Vertical)` 的实现相同：以 FastSpatial 调用 Expand/Shrink 的对应轴入口。
Defaults 工厂返回 Enter/ExitTransition，内部工具栏复用这些入口。

Compose 的 composable theme/布局环境在本地由显式 `AnimatedVisibility owner`、alignment 和
`Foundation.Motion.SpringSpec animationSpec` 表达。调用方负责在主题输入变更后重新配置结果，
不把一次性 Token 读取伪装成动态主题，也不新增 Visibility 包装控件或动画循环。
本轮授权将物理像素 IntSize 投影和 PostExit→Visible 的 400 stiffness / 1px 返回弹簧交给
[EnterExitMotion](../../../../modules/ComposeAnimation/docs/usage/components/animated-visibility.md#尺寸采样与槽内容替换本轮授权)。
之前 FloatingToolbarSizeSpec 中的返回分支在共享层选默认弹簧时不会执行。现在它只在 Vectorize 时
根据实际 density 设置常规 0.01px 阈值，保持 SpringSpec 身份以接续中断速度。

`FloatingToolbarTransitionTests` 和 `floating-toolbar-transition` 覆盖两轴对齐、规格替换、循环、反向和重挂。共享 AnimatedVisibility 以 `TargetCommitPhase=AfterFrame` 在本帧采样后提交目标，显隐工厂本身不修改提交模式。效果层在物理 LTR 坐标中裁剪，内容 presenter 继承宿主方向。

Core 在同一个 AnimatedVisibility 槽更新内容尺寸。工具栏两侧保留同一个
[FrameCommittedContentPresenter](../../Foundation/FrameCommittedContentPresenter.cs)，换控件立即释放旧视觉对象。
连续替换两次，两个旧对象都能立即复用，尺寸通道在下一次帧末才收到最后一个尺寸。
旧对照却直接换掉了 AnimatedVisibility.Content，导致重建整个作用域。双端改用实际槽结构及
MaterialCenter 父级，继续比较相同节点、替换时间与每个尺寸。独立测试另查真实工具栏更换侧项时的
旧视觉对象释放、新内容挂载、作用域和动画延续。动态替换与反向、居中、重挂场景均已通过原标准。

```powershell
./tests/VisualParity/parity.ps1 self-test --family floating-toolbar-transition
```
