# BottomSheet 内部机制与维护说明

## 1. 上游基线与职责映射

固定 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`、
Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。两端 commonMain `BottomSheet.kt` 相同，逻辑以 AndroidX 为准。

| 上游职责 | 本地对应 |
| --- | --- |
| `BottomSheet` / `BottomSheetImpl` | `BottomSheet`、模板、`BottomSheetLayout` |
| `BottomSheetScaffold.kt` / `StandardBottomSheet` | `BottomSheetScaffold`、布局及 BottomSheet 的内部 standard 分支 |
| `ModalBottomSheet.kt` / Core `ModalBottomSheet.skiko.kt` | `ModalBottomSheet`、既有 `ModalPresenter` 与 `Scrim` |
| `SheetDefaults.kt` / `SheetState` | `SheetState`、`BottomSheetTokenSource` |
| Core Foundation `AnchoredDraggable.kt` / `SnapFlingBehavior.kt` | `SheetState` 私有锚点与 fling 算法 |
| Core 桌面 `Draggable.kt`、backhandler | 鼠标/触屏输入、窗口 Escape |
| Core skikoMain `l10n/*.kt` | `BottomSheetStrings.json` |

固定两端 SheetDefaults.kt 的 BottomSheetDefaults.DragHandle 在 Surface 外先加 22 DIP
纵向 padding，再提供本地化描述，内部 Box 指定首选尺寸。`BottomSheetDragHandle` 将颜色、
显式形状与默认圆角交给同一个 MaterialSurface，自动化包围盒读取该表面。三种面板沿用
BottomSheetDefaultDragHandle 资源键，外层 BottomSheetHandle 继续提供操作。
预留空间由 `Comp.BottomSheet.DragHandlePadding` 通过手柄自身的 Padding 提供。Compact 缩短该空间和
Scaffold 的默认 peek，展开锚点与正文占位仍根据实际测量同步。手势阈值、窗口 Insets 和回退动画参数独立于密度。

## 2. 关键机制与架构契约

- 锚点顺序为 Hidden、PartiallyExpanded、Expanded；等距时后者优先。内部 Float 物理像素，公开 DIP。
  固定基线 deterministic 标志为 true：partial = full − min(full/2, sheet)，expanded = max(0, full − sheet)。
  短内容的两个展开锚点合并，后续尺寸变更将原 partial 目标提升为 expanded。
  CreateLegacy 映射固定 SheetState(skipPartiallyExpanded, …) 构造入口：内部标志固定为 false，
  partial 仅在 sheet > full/2 且允许时建立，位置为 full/2；尺寸变化时不执行合并锚点提升。
  初始 partial 缺少位置时仍按公共 newTarget 规则退到 expanded 或 hidden。两种策略共享原状态机。
- CurrentValue 对应 settledValue；IsVisible 使用已跨越的锚点。带目标程序化动画与无目标 fling 保持各自语义。
  显示/展开使用 SpatialDefault，隐藏/部分收起使用 EffectsFast；fling 使用 SpatialDefault，限制跨越目标，保留剩余速度规则。
  低速非零位移阈值默认 56 DIP，速度阈值 125 DIP/s；接近底边的向下 fling 在 125 DIP 范围内平方衰减，保留速度下限。
- Surface 允许弹簧越过顶部锚点，按 overflow 扩大表面并反向缩放内层内容。ContentInsets 先扣除已消费值，再传播实际消费。
  控件外层占满有限宿主，内部 Surface 自然高度并居中；这是 Avalonia 用于承载偏移布局的组件内部包装。
- 复用动画子作用域、MaterialSurface、Lsq2VelocityTracker 和 MaterialWindowInsets，不引入公共共享锚点框架。
  同一状态一次挂载一个组件；卸载或换状态取消所有任务。鼠标 slop 0.125 DIP，触屏 18 DIP；子内容先消费移动事件。
- 手柄点击不受 GesturesEnabled 禁止，默认 TooltipBox + PlainTooltip；关闭完成后通知，调用 HideAsync 本身不产生关闭回调。
- 按住手柄时，面板在指针移动的隧道阶段判断拖动阈值。首次移动就越出手柄时，面板可以在按钮释放捕获前接管拖动。
  正文仍在冒泡阶段判断，让子控件先处理移动。两条路径共用原有阈值与位移计算，见 `MouseDragDismissesOnceAndDisabledGesturesKeepTheHandleClickable`。
- 父级取消候选拖动时仅释放自己的 capture；子按钮持有的捕获不被手势开关取消，保留原来的 Click 周期。
  原生 Thumb 的移动事件不置 Handled，容器改由其 `DragStarted` 结束候选手势，保留 Slider 原生输入职责。

- Standard 分支仅由 Scaffold 模板设置内部 StandardPeekHeight，不公开通用布局策略。
  锚点依次 partial、hidden、expanded；partial = full − peek，expanded = full − sheet。
  初次布局或稳定 partial 时允许 peek=0 的模糊 partial；peek 等于 sheet 高度时排除 partial；
  sheet=0、peek=0 或 Hidden 已启用时添加 hidden。该规则不复用树内面板的 deterministic 合并/提升逻辑。
  CurrentValue / IsAnimationRunning 改变时重新布局，以移除不再允许的零 peek 模糊锚点。
  Hidden 锚点在恢复非零 peek 时消失，保留原 offset、CurrentValue 和 TargetValue；后续 Show 请求再选择实际存在的展开锚点，避免 NaN 污染布局。
- Scaffold 先量面板、顶部栏，再以扣除顶部栏后的高度量正文，最后量 Snackbar。
  绘制顺序正文、顶部栏、面板、Snackbar；部分展开时 Snackbar 跟随实际 offset，其他状态放到宿主底部。
  ContentPadding 仅发布底部 peek，正文自行应用与消费；默认 SnackbarHost 连接组合状态中的队列。
- Standard 手柄在 Expanded 时按 Hidden 是否启用选择隐藏或 partial；直接拖动不受 CurrentValue==Hidden 禁止，
  fling 不应用树内面板的底边衰减，也不发出 DismissRequested。标准面板不安装返回键处理。

- Modal 复用零布局声明、窗口内 overlay Popup 与 ModalPresenter；后者隔离焦点、仲裁最上层返回并恢复原焦点。
  内层 BottomSheet 不再单独接收窗口返回，避免同次 Escape 同时收起与隐藏。展开且有 partial 时先收起，其余可见状态请求隐藏。
  IsOpen 对应是否保留上游 composition：程序 HideAsync 和 DismissRequested 均不擅自写回它，应用在关闭通知中设 false。
  首次出现 expanded 锚点后在下一帧调用 ShowAsync；已恢复的可见目标保留，随后程序隐藏不会重新触发自动显示。
  状态替换、模板替换和卸载结束本次呈现及动画。本轮授权按真实挂载管理状态动效和遮罩。
  旧实现在 owner 动画作用域重建时关闭并重开窗口以重绑动画，导致 `IsOpen` 未变而
  `IsPresented` 连续变化两次，内容也会误卸载。现在保留本次呈现、内容和正在进行的动效。
  应用可监听 `IsOpen` 判断打开请求，需要重新呈现时显式关闭再打开。回退可恢复重建时关闭再异步打开。
  模板完成 attach/detach 后再将内容移入 Popup。
- 模态内容预消费的 top inset 是 offset 物理像素取整数，再与祖先已消费值逐侧取最大；默认 TonalElevation 为 0。
  固定版 ModalBottomSheet 将正文与遮罩设为同一遍历组，Scrim 的 traversalIndex 为 1。原模板按绘制顺序声明，导致 ControlAutomationPeer 先读关闭动作。本轮授权下将 PART_Scrim 声明在正文后，ZIndex=-1 保持其绘制及命中位置。自定义模板可按此顺序迁移，恢复原声明顺序和默认 ZIndex 即可回退。见 SheetPrecedesScrimInAutomationWhileTheScrimStaysBehindForInput。
  ScrimColor=null 省略遮罩绘制与点击，透明色仍可点击。点击开关不影响 Escape；CloseSheet 来自固定 Core 的 86 份本地化表。
- 遮罩目标在状态写入后的下一重组帧合并，使用 DefaultEffects。固定两端 `AnimateAsState.kt` 的
  `restartAnimation` 先取消旧 job 再 animateTo，旧任务会清除速度和 LastFrameTime；本地使用既有 Animatable 的
  StopAsync → AnimateToAsync 保留此顺序，不能用保留中断速度的 AnimatedState 等价替换。

## 3. 已确认决定与已知差异

- 手柄悬停与按压（本轮确认）。固定两端的 `DragHandleWithTooltip` 将 `clickable` 放在含留白的外层，悬停状态层和完全展开的按压波纹都会覆盖整个矩形。
  按维护者选择，三种面板将手柄外层的悬停和按压透明度设为零。默认模板在按钮可用且 `IsPointerOver` 或 `IsPressed` 为真时
  将横条切换为 `OnSurface`。自定义模板自行呈现这两种反馈。点击、拖动、焦点和提示仍使用原区域。
  `BottomSheetTests.HoveringAndPressingHandlePaddingHighlightOnlyTheGrip` 检查明暗主题下的像素、提示和点击。
- 宿主可向 BottomSheet / ModalBottomSheet 提交连续返回事件。树内 BottomSheet / BottomSheetScaffold 不包含模态行为。
- `MaterialScrollCoordinator` 在 pre-fling 后分发正文惯性和 post-fling，见[物理滚动共享参与与异步释放](../../../../docs/DECISIONS.md#39-物理滚动共享参与与异步释放)。
  BottomSheet.Scroll.cs 的 compositor participant 仅保存 Float 像素 offset/锚点并执行同一 raw-delta clamp；
  有序快照在 UI 调用 SheetState.ApplyScrollOffset，不改变 settled/current anchor 或 velocity。
  程序状态变更以代次同步到 participant，过期快照不覆写新状态；确认回调和吸附动画仍在 UI。
  默认只自动发现唯一纵向物理视口，三种面板共用同一连接；AutoConnectScroll=false 保留原手动宿主。
  上游 Column 对无权重子项传剩余有限高度，本地新增内部 BottomSheetContentLayout 替代无限主轴 StackPanel，
  使默认 ScrollViewer 可直接使用；普通短内容仍按自然高度测量。触摸/笔由正文负责 slop、捕获和速度，
  面板不并行启动第二条直接拖动；鼠标左键直接拖动维持原行为。
- 手柄通过虚拟动作子节点向 Avalonia 辅助技术公开多个命名动作，见下文。
- 未经验证：真实触屏、多指、DPI 切换、非 Windows 桌面、屏幕阅读器及多面板返回仲裁。

- 复用 TooltipBox 已确认的动画目标提交时序差异，确认范围见 [Tooltip INTERNALS](../Tooltip/INTERNALS.md#3-已确认决定与已知差异)。不将此结论扩展到其他视觉差异。
- **本轮授权下复核**。固定两端的 `SheetDefaults.kt` 在表面和正文两个 graphicsLayer 上用各自的物理高度计算拉伸比和倒数。两个分支现共用 Stretch。普通与模态的 reverse 在 96 ms 为 354.8744201660156 DIP，重定向后 192 ms 为 473.60418701171875 DIP，全部 offset 读数相同。固定值与中断后速度见 `ReverseCarriesTheSampledFloatVelocityIntoTheNextSpring`。
- **保留原生矩阵精度**。原先将残差笼统归为弹簧数值误差。本轮把 offset、逐层变换、合成后的坐标和栅格分开核验。Core localToRoot 每层映射 Float 顶点，Avalonia TranslatePoint 先合并 Double 矩阵。普通及 Scaffold 展开共 5 帧报告的外框或正文边缘存在约 0.00002 DIP 的坐标差。这 5 帧图像逐像素全等。实测缩放值和本地点按 Core 顺序映射，320 ms 的 Scaffold 正文高度精确复现 319.9999694824219 DIP，原生合成得到 319.9999904237734 DIP。见 `OverflowLayersReproduceCoreCoordinatesBeforeDoubleMatrixComposition`。
  按指定子项边缘补偿父层系数会改变整棵内容树的实际比例，且不能同时保持任意后代顶点。保留 Float 层参数与原生 Double 投影。未修改比较器、采样或精度，使用原始坐标的两例仍报告 different。若平台支持逐层 Float 坐标变换，可用这两例及带 Insets 的返回测试重审。

<a id="本轮双端验证记录"></a>

## 4. 验证入口

`bottom-sheet-legacy` 比较两种宿主的半屏边界、程序展开、运行中改高及 Scaffold 的 peek。
越界回弹的原生坐标差见上面的逐层验证。

- `BottomSheetTests` 检查手柄自然尺寸、外框约束、辅助技术边界与换高后的锚点。
  `sheet-drag-handle` 覆盖自然尺寸、RTL、自定义切角与半透明色、固定大外框和高度小于留白。
- `AnchoredContainerInputTests` 与双端 `anchored-child-input` 检查关闭父手势时保留子按钮捕获及原生 Thumb 拖动。
- `BottomSheetTests` / `BottomSheetScaffoldTests` / `ModalBottomSheetTests`：锚点、程序化与拖动、拒绝、中断、卸载、嵌套滚动消费，及模态自动显示、恢复状态、返回/外部点击策略、焦点恢复、换状态、Inset 预消费与遮罩反转。
- `BottomSheetScrollTests` 验证真实正文触摸、消费顺序、取消吸附、有限高度、开关、状态/内容替换与三个宿主接线；
  双端 `bottom-sheet-scroll` 从真实触摸输入采集面板 offset、正文 offset、current/target 和过渡图像。
  该接线的真实桌面合成时序及多层滚动设备仍需验证，行为通过不等于所有 fling 图像轨迹一致。
- 双端 `BottomSheetCases.cs` / `BottomSheetCases.kt`，族名 `bottom-sheet`。
- Catalog：`dotnet run --project src/Material3Expressive.Catalog -- --bottom-sheet`。
  常驻面板使用 `--bottom-sheet-scaffold`，模态面板及独立遮罩使用 `--modal-bottom-sheet`。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~BottomSheet
./tests/VisualParity/parity.ps1 prepare-reference --family bottom-sheet
./tests/VisualParity/parity.ps1 run --family bottom-sheet
```

<a id="2026-11-09-显式形状入口"></a>

### 显式形状

固定 AndroidX 的 BottomSheet / ModalBottomSheet 的 shape 与 BottomSheetScaffold 的 sheetShape 均直接交给 Surface；Core common 的对应入口采用同一语义。
Shape 非空优先，null 回退原有 CornerRadius；逻辑方向、可变形状订阅、阴影和裁剪由 Surface 负责。
动画缩放仍应用在 Surface，子内容逆向缩放，锚点独立。`SheetShapeTests` 与双端 `bottom-sheet` 覆盖可变形状、运行时替换和恢复。

<a id="2026-11-09-手柄命名无障碍动作"></a>

### 手柄命名无障碍动作

固定 BottomSheet.kt 的 DragHandleWithTooltip 提供 dismiss 与按当前状态选择的 expand/collapse；
BottomSheetScaffold.kt 额外要求 anchors.size > 1，并仅在 !skipHiddenState 时提供 dismiss。
`HandlePeer` 缓存三个虚拟 ActionPeer，按上述条件投影可用动作，
保留父节点 Invoke / ExpandCollapse。动作只调用原状态协议；失效后的旧 peer 引用再次调用也重新检查可用性。
不新增可视子控件或键盘停靠点。名称复用既有固定上游本地化表，禁用/换 State/锚点/当前状态变化使树失效。

保留上游确认顺序：标准 Scaffold collapse/dismiss 先查询 confirm，再无条件启动会二次确认的状态操作；
普通面板 dismiss 通过原 Dismiss 流程，完成后发请求。无 API 迁移，辅助技术树增加命名子节点。
`SheetAutomationTests` 验证动作变化、失效 peer、禁用、veto、父关系、Scaffold 隐藏策略与 dismiss 回调。
`bottom-sheet-semantics` 使用两端真实自动化/semantics 动作启动状态动画，并比较实际输出；不以直接赋状态代替调用。

### 连续返回手势

固定 AndroidX 与 Core 的 `BottomSheet.kt` 同时定义进度变换、以窗口底边为支点的缩放和子内容纵向补偿。按原始进度应用 cubic(.1,.1,0,1)，最大横向缩小 48dp、纵向 24dp，各以实际像素尺寸为限。内容补偿读取扣除 Insets 后的尺寸，外层仍叠加越过顶锚点时的已有缩放。取消以默认 spring 回到原形；完成时有 partial 锚点的展开面板同时恢复比例并部分展开，隐藏分支保留手势比例，包括应用拒绝隐藏的情况。模态入口沿用窗口返回的最上层仲裁。Scaffold 的常驻面板沿用原行为。

固定 Core 的 Skiko handler 将导航事件交给 Compose 导航分发器。Avalonia 的窗口按键只提供完成事件，连续进度由掌握手势的宿主提供；未在真实移动系统导航上验证。

`bottom-sheet-back` 对照连续进度、取消和完成的状态、锚点、关闭请求和过渡几何。

### 子菜单与连续返回（本轮授权）

ModalBottomSheet 在前台且没有接受返回的子菜单时才跟踪连续手势。由 OverlayBack 查询同层宿主优先级。与抽屉和内联搜索共用 PredictiveBack.Transform，仍按 BottomSheet.kt 独立计算整体和内容缩放。

## 物理边距和消费根（本轮授权）

固定两端 `SheetDefaults.kt` 对独立面板选择 safeDrawing.Bottom，模态选择上下，`BottomSheetScaffold.kt` 的 StandardBottomSheet 没有这层留白。常驻模板保留历史非零 Token 覆盖。Core ModalBottomSheetDialog 关掉 Dialog 级的平台和 IME 避让。`ModalBottomSheet.kt` 单独合并当前 offset 对顶部的预消费。测试在采样时读取 `SheetWindowInsets`，首次回调可能早于锚点初始化。

旧规则先把请求当逻辑边，再用 Border 布局，无祖先时两次镜像恰好抵消。固定 Foundation 的 `windowInsetsPadding` 用物理 left、top 定位。新增 `bottom-sheet.static.insets.parent-rtl` 实测父级逻辑 (8,3,2,6) 与请求 (13,7,5,11) 时，子内容 x 为 51，消费 (13,7,8,11)。原实现在 x=45 发布 (5,7,13,11)，旧断言沿用了该错误。现在模板直接复用 `MaterialWindowInsetsPadding` 和[呈现父级](../../../../docs/DECISIONS.md#73-已消费边距沿实际布局传播本轮授权)，布局不再换算边距。迁移见[用法](README.md)。

`bottom-sheet.static.window.parent-modal` 在 480 DIP 窗口和 80 DIP 键盘下，浮层顶部偏移为 32，内容最终消费 (0,32,0,80)。普通面板继续扣除页面消费。回归还覆盖手柄与正文再次申请相同边距、替换内容、关闭再开与键盘切换。

## 窗口手势转发（本轮授权）

原有面板入口依赖宿主选择当前面板。窗口已能识别前台菜单和模态层，故把 `ModalBottomSheet` 注册到同一返回路由。直接入口和窗口入口均只变换一次原始进度，复用同一个 Animatable、取消动画与提交分支。BackRequested 处理器同步结束跟踪，未交给面板处理的手势才需要恢复。子菜单覆盖或禁用返回时，旧会话失效。`OverlayBackTests` 分别验证原生完成与手工提交，以及关闭前从展开退到部分展开的顺序。回退见[直接接入](README.md#预览系统返回)。
