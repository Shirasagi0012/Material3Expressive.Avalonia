# FloatingActionButton 维护说明

使用入口见 [README](README.md)。多个公开尺寸共享类型，但保留不同上游内容重载、布局与动画分支。

## 固定上游与职责

固定版本见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`；Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。
Material3 前缀为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。

| 上游文件 / 符号 | 本地入口与职责 |
| --- | --- |
| [FloatingActionButton.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/FloatingActionButton.kt)：四尺寸 FAB / Extended FAB、`FloatingActionButtonDefaults` | [FloatingActionButton.cs](FloatingActionButton.cs)、[主题](FloatingActionButton.axaml)、[FabLayout](FabLayout.cs)与[ExtendedFabLayout](ExtendedFabLayout.cs) |
| FAB icon/content overloads | 基类 `FloatingActionButton.Icon` / `IconTemplate`；标准 FAB 在两者存在时用图标槽，否则保留原 Content 路径。Extended FAB 继承同一属性和状态 |
| `FloatingActionButtonMenu.kt`：`FloatingActionButtonMenu` / `FloatingActionButtonMenuItem` / `ToggleFloatingActionButton` | [菜单及条目布局](FloatingActionButtonMenu.cs)、[ToggleFloatingActionButton](ToggleFloatingActionButton.cs) |
| FAB / ExtendedFab / FabMenuBaseline 相关 tokens | [FloatingActionButtonTokenSource](FloatingActionButtonTokenSource.cs)及主题配置绑定；Composable 修正不覆盖原始 Token |
| `FloatingActionButtonElevationAnimatable`、`animateFloatingActionButton` | [FloatingActionButtonElevation](FloatingActionButtonElevation.cs)、[FabVisibilityLayout](FabVisibilityLayout.cs)、[FabMotion](FabMotion.cs) |

两个固定基线的组件实现按原移植记录一致；平台行为仍需按 Core 复核，不可据此假定完整平台一致。
动画依赖版本取[中央版本](../../../../Directory.Packages.props)，当前接入见[公共指南](../../../../docs/GETTING_STARTED.md)。

## 已确认 API 与布局约束

[拆分前确认记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/FloatingActionButton/README.md)
保留 2026-10-03 维护者批准的尺寸化按钮类型、菜单 Button/Items 槽、受控
IsChecked/CheckedProgress/CheckedChangeRequested 与 AnimatedVisible。
原因是用 Avalonia 类型/属性表达 Compose 多入口，不是合并不同动画语义。

- 图标 FAB 的容器为 56/40/80/96 DIP，Small 外层分配 48；Extended 为 56/56/80/96 DIP 高
- 基类 `Icon` / `IconTemplate` 使用同一 presence 条件（Icon 或模板非空），模板-only 也进入图标路径；Extended FAB
  通过继承复用属性。标准 FAB 无图标时保持 Content/ContentTemplate 的原自定义内容路径，不把普通 Button 的附加属性搬入 FAB
- 图标 Default/Small、Medium、Large 提示尺寸为 24/28/36 DIP；Large 的 36 是 `FloatingActionButton.kt` 的修正，
  不回退到 FabLarge 原始 Token 32。显式 Width/Height 优先，`MaterialSymbol.DefaultSize` 不强制缩放任意 Control
- Large 图标 36 DIP、Medium/Large Extended 的 12/16 DIP 间距保留 Composable 修正；不把原 Token 32 与 16/20 改掉
- Default Extended 使用整数宽度、分开的展开/收起 spring 与 alpha，返回 Visible 的中断默认 spring；Expressive 分支保留浮点宽度进度、FastSpatial/FastEffects，完全收起才移除文字槽
- 最小交互空间及内部对齐读数遵循[共享决定](../../../../docs/DECISIONS.md#最小交互布局与工具栏对齐读数)，只预留布局空间

## 配置、运行状态与呈现

主题的 `FabSizeDefaultConverter` 只选择已经解析的变体值，公共属性的 Setter 保持 theme 优先级。
因此 CornerRadius、排版以及 Toggle 的函数默认值不会因 Size 的条件样式压过普通用户 Style。
默认 TokenSource 保存基线和引用关系，主题绑定随当前消费位置、资源替换、主题与挂载更新；
组件及布局没有 TokenResolver 或 Defaults 工厂回退。

普通 FAB 对应 `FloatingActionButton.kt` 的 Baseline `defaultMinSize` 与三档 `sizeIn`。
两条模板绑定分别选择 `ContainerWidth` 和 `ContainerHeight`，由 `FabLayout` 分轴取整、应用显式尺寸约束，
最后预留最小交互空间。原先自定义 `ContainerHeight` 会同时改动宽度，现在只影响高度。
工具栏继续用单一边长，Extended 的尺寸由 `ExtendedFabLayout` 处理，Toggle 继续使用进度函数。

Toggle 的三个公开函数属性是完整配置值。主题 `FabProgressFunctionConverter` 从动态端点组装函数，
保持 Float lerp 与 Oklab 颜色运算；闭合圆角仍在组装时由闭合容器尺寸除以二。
动画只更新 CheckedProgress，Refresh 读取函数结果写入 Surface 以及只读 IconSize / IconColor。
默认 icon hint 是独立配置，不随进度变化，也不强制改变任意 Icon / Content 的尺寸。
原始 FabLarge.IconSize=32 以及 Extended 的 16/20 图文间距不改写；独立 ContentIconSize /
ContentIconLabelSpace 保存上游 Composable 的 36 和 12/16 修正。
Toggle 初始圆角是上游的 16/20/28 常量，对应独立默认 Token，不伪造到 System Shape 的引用。

Visibility 规格、Toggle checked spring、Extended 各方向 spring 及菜单 reveal/stagger spring
由主题送入有效属性。`FabMotion` 仅把捕获的规格参数转换为 Float，阈值仍由动画量的单位决定。
当前运行的一段动画继续持有所捕获的规格，下次目标改变才消费新配置。默认值不重复写入属性元数据。
Nullable spring 表示主题配置尚未就绪；无效或缺失引用、零/非有限 spring 不得构造运行规格。
Visibility / Extended / Toggle 保留尚未提交的当前目标，配置恢复后经原共享下一帧调度重试；
菜单通过原 ruler/TargetValue 差异在布局中重试，不提前把目标标记为已提交。
Visibility 的公共 null 规格同样表示等待，两条通道同时就绪后才提交，不把 null 交给
Animatable 触发其内部默认 spring。detach 清理待提交状态，重新附着仍从当前公开目标初始化。

模板中手写的最外层 MultiBinding 明确使用 Template priority，内部属性的局部配置和 ClearValue
不会被绑定默认的 LocalValue 优先级遮住；ControlTheme Setter 内绑定仍由 Setter 确定优先级。
FabLabelClip.Gap 变化会失效自身测量缓存；修改间距 Token 会更新实际 label 位置和容器宽度。
Classic 稳态展开时按当前实测整数宽度同步保存值，避免旧动画宽度裁掉更新后的 label，
并让下次收起从实际显示宽度开始。依据固定 AndroidX/Core 的 `EnterExitTransition.kt`：
`trackActiveEnter` / `trackActiveExit` 在 Visible 稳态清除 active transition，`createModifier`
不再创建 sizeAnimation，measure 使用当前 measuredSize。这里不是额外的尺寸动画，也不是缺失规格回退。
在途展开重新测得完整宽度时，只重定向 classic 宽通道，保留当前整数值、向量速度和 alpha 任务。
这对应 `EnterExitTransition.measure` 每次以 fullSize 调用 DeferredAnimation，及固定 `Transition.kt`
的 `updateTargetValue` 仅在目标改变时重建动画。仅修改 spring Token 而宽度目标未变，不重启动画；
几何目标改变时才按当前 segment 选择规格，保留 Visible→Visible 的 400 spring 分支。
完成判断观察当前宽任务及原 alpha 任务；被尺寸重定向取消的旧宽任务不会使 transition 提前完成或永不完成。
待配置恢复的最新 extent 也参与完成条件。代次隔离反向/重新附着，settle 与 detach 都清除保存的任务引用。
未改变 ComposeAnimation 协议，也未新增公共 API 或通用动画调度器。
固定 elevation 进入/退出算法、Interrupted Visible→Visible 的默认 spring、整数居中及最小交互
48 DIP 保留为上游/已确认布局算法，不因出现常数而引入额外公共配置。

`FloatingActionButtonElevation` 作为完整配置，由主题多值绑定动态组装。

## 动画、输入与生命周期

Elevation 记录最后一个实际 press/focus/hover，而非仅从相同高度倒推状态。
Tonal elevation 固定使用配置 Default；更换配置只在当前交互的目标高度改变时 snap，
仅修改其他状态的高度不会提前结束正在运行的动画。
[Surface 高度绑定](../Surface/MaterialSurface.Elevation.cs) 随挂载作用域释放，不能让多个 FAB 共用运行状态。
交互流直接启动 elevation 动画，不额外排队一个重组帧；elevation 配置变更独立进入帧末提交。
运行值使用 Float Animatable，端点与中断值按 Dp 存储；共享 easing 求解器的精度边界保持不变。
`BindFrameCommittedValue` 先捕获本批显示高度，再执行 `ScheduleFrameCommit` 中的配置更新。
配置 snap 立即更新内部值，随后到来的交互从它启动；本帧 Surface 仍使用 effect 前捕获的值。
这是固定上游 `shadowElevation(...).value` 在重组中读取、`LaunchedEffect` 随后更新状态的顺序，
不是将配置和新交互一起延后一帧。共享决定见 [DECISIONS §26](../../../../docs/DECISIONS.md#26-重组消费的动画值与帧提交-effect)。
共享控制器仅在完整源事件结束时调用 FAB 的交互收集路径，构建 ripple 和属性更新不会伪造额外交互。
配置与交互分别对应固定上游 `updateElevation` / `animateElevation`；在等待配置提交时仍可处理真实交互。
中断沿用 Animatable 的当前值及最后帧时间。固定 Core 的自定义高度 2/4/6/9 DIP 用例在 64ms hover
读取约 6.295164 DIP，随后 press 的 80ms 采样约 6.180564 DIP；这些读数另有 headless 与双端探针覆盖。

普通与 Extended FAB 的 `InteractionSource` 直接连接共享交互控制器，null 使用私有源。
固定 `FloatingActionButtonElevation.animateElevation` 以 source 为 remember key，交互列表在 effect 内；
因此换源同时重建 indication 与 elevation animatable，从 Default 初始化，不复用普通 Button 跨源保留列表的路径。
开始对象按身份配对，外部交互不执行 Click。卸载断开订阅，重挂只接收未来事件。
固定 `FloatingActionButtonMenu.kt` 的 Toggle 与菜单项没有公开 interactionSource 参数，未增加对应 API。

Toggle 保留初始外层占位，内层朝逻辑 TopEnd 收缩；Oklab 颜色、动态圆角、固定阴影及显式
ripple 半径分别处理。内容按整数除法居中，图标尺寸按物理像素取整；反向 checked 按
AnimateAsState 取消并重启，不能用保留速度的普通 retarget 代替。
激活先发状态请求，后调用原生 Button；应用拥有 IsChecked，automation 的 IToggleProvider 同样只请求切换，禁用拒绝。

菜单保留底部开始的整数 stagger、条目独立 width/alpha、自然宽度和逻辑对齐。
增项在放置阶段初始化动画，条目 alpha 独立使其图层失效，不能依赖菜单总尺寸改变才重画。
受限列表使用内部 ScrollViewer/ScrollContentPresenter，保留原生滚轮、惯性与焦点带入视口，
收起期间关闭输入，Button 不滚动。显隐 alpha 为零才退出布局，部分透明时整层合成阴影和填充；
默认缩放枢轴在逻辑 BottomEnd 内缩一个物理像素，RTL 由视觉树镜像实现。

Button 命令、焦点与 activation 复用框架；[Enter 的共享适配](../../../../docs/DECISIONS.md#共享交互反馈与键盘激活职责)不改变本组件受控状态所有权。

## 显式容器形状

固定 AndroidX/Core FloatingActionButton.kt 的普通四尺寸及 Extended 纯内容/图标文字重载均公开 shape。FloatingActionButton.Shape 由 Extended 继承，两个模板传给共享 Surface（决定 §35）。
现有路径绘制、阴影、裁剪与 indication 能力已足够接入，不引入额外渲染层。默认 null 保留原 API，
无调用方迁移，不更改高度 collector、可见性或 Expanded 动画。切角是固定参数，展开过程中随实际
容器尺寸求值，不另加形状插值。固定 Toggle FAB 与菜单项没有公开 shape 参数，不扩大到这两种入口。

`FabShapeTests` 覆盖所有尺寸和普通/Extended、布局保持、真实激活、可观察形状修改、清除恢复、
百分比尺寸和卸载重挂；`fab-shape` 双端套件覆盖三种内容入口×四尺寸×三种形状，另测 RTL、约束、
暗色 tonal、收起、展开/反向、按压/取消、悬停与显隐反向。运行：
`./tests/VisualParity/parity.ps1 self-test -NoRestore --family fab-shape`。

<a id="已接受暂缺与历史依赖问题"></a>

## 图标着色与平台边界

维护者于 2026-10-04 确认 IconSize / IconColor 绑定入口。Toggle FAB 单独提供 Icon / IconTemplate，
无图标时仍显示 Content；其默认图标尺寸提示固定为 Default/Medium/Large 24/28/36 DIP，不绑定动画中的 IconSize。
`IconSize` / `IconColor` 仍是显式 opt-in：调用方可绑定图标尺寸和颜色以复现 animateIcon，不能自动动画任意 Content。
`ToggleFloatingActionButtonIcon` 为 IImage 提供整图着色。
固定两端 `ToggleFloatingActionButtonDefaults.animateIcon` 的 size 函数按 `roundToPx` 形成正方形固定约束，
color 函数对已录制层执行 SrcIn。本入口消费相同的 CheckedProgress、默认函数和物理取整，
通过已有 MaterialIcon 对 IImage 的实际绘制 alpha 施加整图 tint；可公开覆盖 Size / Color 函数。
绑定贡献在 Animation 优先级，卸载释放并恢复底层值；重挂只观察新的祖先 Toggle。
DrawingImage 的变更沿 MaterialIcon 已有 Invalidated 订阅传播；没有每帧轮询或额外时钟。

### 子树图层（本轮授权）

早期入口只接收 IImage。Avalonia 12.1.5（`5825bf8c66fba0c11e67c980d8ece6444576bffa`）的 VisualBrush 没有订阅任意源子树的绘制失效，BitmapCache 先栅格化再缩放，Effect 也不提供任意颜色滤镜。继续避开静态截图、逐帧重录和跨节点手动开关画布。

[IconLayer](ToggleFloatingActionButtonIcon.Layer.cs) 把真实控件和最后一道 SrcIn 放入同一私有 Panel。子树正常参与绑定、布局、透明度及局部失效。只有存在 `Child` 时才创建层，移除时释放父级和尺寸约束。子树内部不继承图标的半透明前景，以免重复乘上 tint 的 alpha。原有图片快捷写法和顶层图像语义保留。回退时可改回 Source 并撤销 Catalog 示例。

图层使用两处固定后端行为，升级 Avalonia 后须复查。

- `ServerCompositionVisual.Render.cs` 在绘制后代之前压入 OpacityMask，并在子树结束后弹出。私有 Panel 的白色遮罩使目标与背景分离，实际颜色在裁剪区内对整层应用一次。整个 Toggle 内容槽启用 `RequiresFullOpacityHandling`，使内容内部的半透明包装按层合成，避免遮罩和多个后代分别吃到同一个透明度。应用在祖先上显式选择相反的策略时，`RenderOptions.MergeWith` 保留该选择。此时仍隔离背景，半透明按宿主策略调制。
- `ImmediateRenderer` 使用 `PlatformDrawingContext` 导出位图时，对每个节点压入透明度，包括值为 1 的节点。此时单独对着色节点关闭整层透明度无效，因为祖先的选项优先。在这个没有裁剪、效果或透明度遮罩的私有末节点内，临时弹出它自己最后压入的透明度，绘制后在 `finally` 中原样恢复。两个动作在同一次调用内完成。录制和正常合成路径已省略该透明度，直接绘制。默认 SkiaOptions 及祖先分别设置两种整层策略时，窗口和 `RenderTargetBitmap.Render` 都检查中心颜色和外围背景。

双端使用固定 Core 的 `animateIcon` 和两个独立的半透明 Canvas，另采集实际 tint。观察回调以原颜色函数为 remember 键，避免重组时换回调导致缓存意外刷新。改前与改后子树和缩放两组共 18 张 Core 图像哈希一致。动态改动一个后代后，Core 的记录层在再次播放尺寸动画前仍显示原内容。本地继续即时重绘，和 DrawingImage 的决定相同。
缩放用例 64 ms 的两端 tint 均为 #FF8280AF。保留原比较结果和门槛。同一 800×720 设备画布、#FFA595D2 背景、半透明红蓝图层、0.75 倍缩放、0.5 组透明度，直接调用 Skiko 0.152.0-alpha02 与 SkiaSharp 4.154.0。去掉外部圆角裁剪时单色区同为 #FF9C90C9。加上 56 DIP 圆角矩形裁剪后分别为 #FF9D90C9、#FF9B8FC9，完整复现原图差值。SrcIn 直接绘制与混合颜色滤镜各自结果相同。本轮接受这个 CPU 栅格差异，不对特定色值修正，升级后重跑 `toggle-fab-icon.dynamic.scaled`。

`ToggleFabIconTests` 验证默认尺寸、过渡跟随、自定义函数、密度取整、重挂、底层值恢复及图片语义。
`toggle-fab-icon` 双端用例覆盖三尺寸、三图片来源、选中态、RTL、受限布局、半透明重叠图像、
默认/自定义动画反向、图片替换与 DrawingImage 形状变更。
运行 `./tests/VisualParity/parity.ps1 self-test -NoRestore --family toggle-fab-icon`。

在 `toggle-fab-icon` 的图片原位变更中，固定 Core 的 drawWithCache 可能在下次重录制前显示旧图。此入口沿用 MaterialIcon 的 DrawingImage.Invalidated 即时刷新约定。菜单 stagger 依赖 spring 预计时长的整数毫秒截断；需覆盖阈值与帧边界。

## 验证与边界

`FabInteractionSourceTests` 检查普通/Extended 的多 press 身份、最后交互高度、换源重置、原生取消及重挂。
双端 `fab-source` 覆盖三种内容入口、四尺寸、RTL、重叠及换源；几何和真实截图使用既有 FAB 测量，
另被动读取双方实际 Surface 阴影高度，不用模拟反馈代替组件。
源替换通过 `ScheduleFrameCommit` 一同更新收集器、旧源原生交互、indication 和 elevation，保留 `remember(interactionSource)` 的生命周期。首次挂载同步连接；同帧换回原源取消提交，卸载释放待提交句柄。

`fab-source` 的 replace-before-frame / replace-revert 检查换源前后事件的归属；configuration-interrupt / configuration-coalesce 分别对照配置变更时的中断以及同帧合并。高度读数、阴影图像与重叠波纹的 Core 重复性应分开检查。

[FloatingActionButtonTests](../../../../tests/Material3Expressive.Tests/FloatingActionButtonTests.cs) 覆盖尺寸、
显隐、状态请求/automation、颜色角色、图标绑定、整数放置、受限菜单焦点、detach / reattach。
[FloatingActionButtonTokenConfigurationTests](../../../../tests/Material3Expressive.Tests/FloatingActionButtonTokenConfigurationTests.cs)
覆盖普通 FAB 的分轴尺寸、显式约束与密度切换恢复，以及动态 Token、条件主题优先级、整函数覆盖、资源/主题替换和重挂载。
[Avalonia 用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/FloatingActionButtonCases.cs)与
[Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/FloatingActionButtonCases.kt)
覆盖四尺寸/内容重载、主题、约束、RTL、elevation、输入、展开/反向、Toggle、菜单增项和显隐。
`dynamic.menu.count` 需复核 append 事件提交当帧的菜单项读数。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~FloatingActionButtonTests
./tests/VisualParity/parity.ps1 self-test --family floating-action-button --require-match
./tests/VisualParity/parity.ps1 prepare-reference --family floating-action-button
./tests/VisualParity/parity.ps1 run --family floating-action-button --require-match
```

几何夹具不覆盖文字栅格。结果解释见 [VisualParity](../../../../tests/VisualParity/README.md)。

### 扩展按钮的内容约束与物理起点（本轮授权）

旧实现仅限制槽的 DesiredSize，显式宽高的控件仍按原值排列。固定 FloatingActionButton.kt 先减去边距，
Row 再按图标、Spacer、标签的顺序分配空间。现在用 [ChildConstraints](../../Foundation/ChildConstraints.cs)
约束实际内容并保留调用方属性。32 DIP 下默认图标与标签宽度均为 0，84 DIP 下分别为 24 与 12。
Expressive 版先按无界宽度取得自然尺寸作为动画终点，再按实际约束测量内部行。参考版使用 maxIntrinsicWidth，
自定义 Avalonia 控件若对无限宽度与自然宽度有不同处理需单独验证。物理起点按 place(0, 0) 与越界整数居中换算。

固定 EnterExitTransition.kt 用 LayoutDirection.Ltr 计算展开对齐，内部 Row 仍遵循本地文本方向。
原先镜像了整个标签并持续裁剪，造成 RTL 反向错误和显隐缩放边缘缺失。现在仅在经典尺寸动画中裁剪，
RTL 保持标签行物理左侧。共享 MaterialCenter 修复了原夹具自身的半像素取整方向。
`fab-shape.static.slots.*` 和 `dynamic.slots.*` 分别检查内部图标与标签。连同原始受限、反向与对照样本共 66 张图在原容差内，
插槽几何一致。可独立回退布局提交以恢复旧的测量和裁剪，保留探针。

## 切换按钮的端点工厂

固定 AndroidX 与 Core 的 FloatingActionButtonMenu.kt 相同。公开五个显式端点工厂，现有主题转换器也消费相同函数。长度沿用 Float 的 Dp lerp，可外推；颜色转换到 Oklab，进度截断在 0–1，再转回 sRGB。无参数、Medium 和 Large 的上游工厂在本地由 Size 与可覆盖主题 Token 提供。显式工厂只持有调用者传入的值。

`toggle-fab-endpoints` 对照选中、取消及 65ms 反向时的几何、进度与图像。

## 独立显隐布局

固定 AndroidX 与 Core 的 FloatingActionButton.kt 共享同一份 FabVisibleNode。FloatingActionButtonVisibility 提供相当于外层 animateFloatingActionButton 的内容宿主。普通 FAB、Extended FAB、Toolbar 内 FAB 和新宿主共用 FabVisibilityLayout，通过模板所有者读取同一组 Avalonia 属性。完全透明时跳过内容测量并隐藏模板图层，重新出现时恢复布局和输入。转换围绕 1 像素锚点按物理像素取整，水平逻辑方向沿用布局镜像。进行中的规格或对齐更新会重新提交当前目标。

自定义子控件的本地值由内部 ContentPresenter 隔离。显式 null 规格继续采用本组件已有的等待语义；清除本地值恢复主题规格。双端 fab-visibility 家族使用普通双层色块，采样显隐、途中反向和规格／枢轴改变。

### 换绑时机

本轮授权把现有的按帧合并、回到旧来源时撤销和卸载清理交给
[FrameInteractionSource](../../../../docs/DECISIONS.md#60-交互源换绑的提交时机本轮授权)。
FAB 仍在来源真正更换时重建 elevation 逻辑，普通按压和 hover 不等待下次换绑。

## Toggle 容器边缘（本轮授权）

固定两端 `FloatingActionButtonMenu.kt` 在绘制圆角背景前用同一圆角裁剪，阴影留在外层。此前复用了普通 Surface 的顺序，漏掉了背景边缘的一次裁剪。仅 Toggle 模板启用 [Surface 的内部开关](../Surface/INTERNALS.md#背景与裁剪的先后本轮授权)。在 `toggle-fab-icon.dynamic.scaled` 的 64 ms 帧中，四角的最大通道差从 22 降到不超过 2。可移除模板上的开关恢复旧边缘。此改动不改变轮廓、命中范围或阴影。
