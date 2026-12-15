# Carousel 内部机制与维护说明

## 1. 上游基线与职责映射

[固定基线](../../../../docs/upstream-baseline.json) 中，AndroidX 的 Material3 使用 `androidx.commit`，Foundation 与 UI 使用 `androidx.composeCommit`，桌面端使用 `composeMultiplatformCore.commit`。
两端 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/carousel/` 下的九个源文件逐一核对相同，包含 `CarouselParallaxScrollEffect.kt`。
Foundation 的 `Pager.kt`、`PagerState.kt`、`LazyLayoutPager.kt`、`ContentInViewNode.kt`、`UpdatableAnimationState.kt`、`BringIntoViewRequestPriorityQueue.kt`、`Draggable.kt`、`ComposeFoundationFlags.kt`、`Border.kt` 和 `border/BorderLogic.kt` 在两端也相同。

| 上游职责 | 本地位置 |
| --- | --- |
| `calculateItemInfo` / `getMaskIntensity` | `MultiAspectCarouselItemDrawInfo.Calculate` |
| `Strategy.kt lerp`、UI util `MathHelpers.kt lerp` | 有界输入及 Float 插值 |
| `CarouselParallaxScrollEffectState(LazyListState/LazyGridState)` | 实际视口测量 / `UseItemCrossAxisSize` / 显式 `DrawInfo` |
| `carouselParallaxScrollEffect` / `MaskParallaxNode` / `MaskShape` | `MultiAspectCarouselItem` / `CarouselMaskShape` / `Carousel.axaml`，复用 MaterialShape 和 SurfaceOutline |
| `Arrangement` / `multiBrowseKeylineList` / `uncontainedKeylineList` / `heroKeylineList` | `CarouselArrangement` / `CarouselKeylines` |
| `KeylineList` / `Strategy` / `getSnapPositionOffset` | `CarouselKeylineList` / `CarouselStrategy` |
| 三种 Horizontal Carousel / `carouselItem` | `HorizontalCarousel.Variant` / `CarouselPanel` / `CarouselItem` |
| `CarouselState.Saver` / 初始 currentItemOffsetFraction | `CarouselPosition` / `CapturePosition` / `RestorePosition` |
| `LazyLayoutBeyondBoundsProviderModifierNode` / `PagerBeyondBoundsState` / Core `RootNodeOwner.handleFocusKeys` | `CarouselPanel.MoveFocus` / `HorizontalCarousel.OnKeyDown` |
| `PagerMeasure.measurePager` / `createPagesBeforeList` / `createPagesAfterList` | `CarouselPanel.Virtualization`：页范围、容器生成/回收与焦点页保留 |
| `PagerState.performScroll` / `PagerMeasureResult.copyWithScrollDeltaWithoutRemeasure` | `CarouselScrollPosition` / `CarouselPanel.LayoutStateAt` |
| `SnapFlingBehavior` / `PagerSnapLayoutInfoProvider` / `CarouselDefaults` | `CarouselFling` / panel 的 approach、snap 计算 / `FlingMode` |
| Core `DragGestureNode` / `Lsq2VelocityTracker` | `HorizontalCarousel.Input` / 现有共享 `Lsq2VelocityTracker` |
| `pagerSemantics` / `PagerScrollScope.calculateDistanceTo` | `HorizontalCarousel.Automation` / panel 的 Pager 位移分支 |
| Core `MouseWheelScrollingLogic` / `ScrollableNode.onKeyEvent` | 共享 `ScrollInput` / `HorizontalCarousel.Input` / `OnKeyDown` |
| `ContentInViewNode` / `BringIntoViewRequestPriorityQueue` / `DefaultPagerBringIntoViewSpec` / `UpdatableAnimationState` | `HorizontalCarousel.Focus` |

## 2. 关键机制与架构契约

MultiAspect 主轴尺寸不随遮罩变化；内容在原尺寸中绘制，再在固定遮罩内平移。遮罩边框在内容之后绘制，Canvas 使其不参与固有尺寸计算。
列表的宽高比使用视口交叉轴尺寸，网格使用项交叉轴尺寸。两端越界时优先处理起始边。越界距离除以项目主轴长度得到 `MaskProgress`，钳制到 [0, 1] 后同时用于遮罩和视差插值。不可见或主轴长度为零时，遮罩和进度归零。
固定上游在宽高比等于 1、16/9 时回到 1/4 分支，此不连续性保留。`Size` 取 `max(0, MaskEnd - MaskStart)`。
`size == 0` 的遮罩回退到完整内容边界，视口负责遮住不可见项；不能以此改变布局或销毁用户内容。

模板内 presenter 独立承担视差，保留用户内容自己的 RenderTransform。模板重建更新部件；LayoutUpdated / ScrollChanged 订阅随挂载释放。
MultiAspect 的边框通过 `remember(index, state, shape)` 取得轮廓，裁剪节点在参数变化时更新自己的 `MaskShape`。本地两者都跟随形状替换及实例属性变化。边框缓存缩小时保留原分配，纯色位图以像素源矩形及 DIP 目标矩形绘制；内容单独 clip，外层控件不裁掉边框缓存的末缘采样。路径描边还保留原始 mask 左上角：反向擦除的 scale 中心位于缓存坐标，其前置 translate 顺序不能改为先把路径归零。
公开 ActualDrawInfo 通过 DirectProperty 通知。显式 DrawInfo 优先；清除后重新读取实际几何，不把旧快照当作当前布局。

经典三变体的间距与内容留白均默认零。CenteredHero 的 `preferredItemWidth` 对应现有 `ItemWidth`，与 MultiBrowse 一样用作目标宽度。排列从尺寸为正的非锚点中取首个最大项作为焦点，空列表或无效 pivot 返回空列表。
经典路径先在物理像素中分配 keyline，保留 Float 的计算顺序、加权 lerp 和 Kotlin 的 roundToInt；最终排列及 mask 才换回 DIP。项目内容始终按大项目尺寸测量，遮罩随 keyline 插值，不能用压缩内容代替。主轴 padding 由 Strategy 分摊尺寸并恢复原 unadjustedOffset，交叉轴 padding 才作为普通布局留白。

虚拟页范围由遮罩前的整数 Pager 网格和含尾部 spacing 的可见区间决定；固定 Carousel.kt 为 MultiBrowse/Hero 指定两侧各两页，Uncontained 为零。
布局、最大滚动距离及吸附使用完整 Items.Count，不能使用已创建容器数。页内位置和 snap 只遍历当前可见页，不扫描整个数据集。
生成容器经原生 ItemContainerGenerator 的 prepare / prepared / clear 生命周期复用；直接 CarouselItem 只卸载，不能 clear 用户 Content。
离开范围会真正 detach，结束内容自己的动画和交互作用域。焦点页保留到 LostFocus 后的下一次布局；自动高度读取当前实现页与保留页。
ScrollIntoView 在首次布局后同步创建目标容器；普通 ScrollToItem 仍在下一次布局呈现。集合或 ItemTemplate 更新重新 prepare 数据。
保留页的布局对应 `calculatePagesOffsets`：可见页之前/之后的额外页连续放置，即使其索引有空洞；keyline 平移仍使用真实索引。不能用远处索引乘步长替代保留页位置。

Tab 搜索沿默认页范围逐次增加一页，上限是 `2 * max(1, viewport / (pageSize + spacing))`；成功或失败都同步释放临时范围。焦点本身使目标页保留。窗口继续处理搜索失败后的离开/回绕，RTL 的 Next/Previous 仍按逻辑页序。固定 Core `RootNodeOwner.skiko.kt` 只默认映射 Tab/Shift+Tab（以及 Enter/Exit），没有左右键映射。原先尝试给左右键默认移动的实验已按这份平台源码撤回，双端 `nav-next` 保留为无移动断言。

本轮授权新增 `TryMoveFocus`。方向搜索按固定两端的 `TwoDimensionalFocusSearch.kt` 对物理矩形投影，比较轴向重叠、远边和截断后的加权距离。左右查找可申请临时页，上下只查已放置项。按 `LazyLayoutBeyondBoundsState.kt` 与 `PagerMeasure.kt`，视口前额外钉住的索引升序排列，依次从常驻页前沿向前放置。整个查询使用开始时的矩形，避免临时布局改变起点。焦点被其他代码转移时停止搜索。边界返回 false，外层窗口接管后续请求。

程序式方向移动使用 Avalonia 的 Unspecified，不合成按键或激活键盘装饰。实体 Tab 继续使用 Tab，保留平台的可见焦点提示。三个 `nav-move` 系列场景 75 帧图像和观测全等。另测 `uncontained.ltr.nav-reverse` 的 Tab 值、页面和滚动位置相同，Avalonia 为可聚焦的普通 Control 添加了平台焦点框，固定 Core 的裸 focusable 没有这个框。本轮保留可访问性提示，应用自定义了焦点绘制时可给该内容指定自己的 `FocusAdorner`。

**原生键盘导航**：Avalonia 12.1.5 公开 `IFocusManager.FindNextElement` 与实际窗口的 Tab 路径不同；在虚拟页中，前者可能返回回绕目标，后者找到页内目标。组件局部绑定内部 `KeyboardNavigationHandler.GetNext`，只查询目标，实际焦点仍由原生 Focus 建立；用 `DynamicDependency` 保留裁剪目标，缺失方法明确失败。查询期间内部面板临时使用 Contained 导航，结束即释放，不阻止窗口离开。这样保留 TabIndex、组内遍历、自定义导航与子控件消费键盘的能力，而不复制整套 Avalonia 导航。此内部依赖须随 Avalonia 升级重跑测试；不推广为全库公共抽象。

首尾吸附位置随项目索引变化，不使用统一步长取代 `getSnapPositionOffset`。RTL 只翻转排列，不翻转内容内部绘图。模板独立承担遮罩与路径边框，不覆盖用户内容的变换。
经典 Carousel 的 `carouselItem` 在圆角 maskClip 和 maskBorder 外还施加矩形 keyline 裁剪；它与 MultiAspect 的外层不裁剪不同，不能省掉，否则小项目边框的末缘采样越界。

滚动保留物理整数位置和未消费的小数累加器；小位移沿用 Pager 的增量页内比例与当前页，不每帧无条件重选最近项。程序动画先按可见页数量预跳转，再按固定 CarouselState 计算带首尾 snap 差的位移；该版本并未扣掉当前 offsetFraction，故中途改向保留此行为。

Fling 分为 decay approach 与 spring snap 两阶段，接续速度及帧时刻、边界未消费量、低速 400 DIP/s 判定、56 DIP 位置阈值和半页阈值均沿用上游。复用 ComposeAnimation 的 spline decay、SuspendAnimation 和子作用域；无额外计时器。Animation 优先级输出保留底层 ScrollOffset 绑定；取消与卸载保留当前显示位置并释放作用域。

Core `CanDragCalculation` 排除鼠标；触屏／笔在主轴越过 18 DIP 后捕获指针，保留超出阈值的位移。`isDraggableVelocityTrackerFixEnabled` 与 `isDragNodeOffsetDoubleCountingFixEnabled` 均开启。活动指针从 DOWN 开始采样，包含越过阈值前的 MOVE。速度采样使用相对按下时的根窗口屏幕位移修正坐标，滚动量仍使用根窗口内的位移。拖动事件通过共享 InteractionSource 配对，禁用／捕获丢失终止手势，程序导航和卸载取消旧手势与动画。配置变更的取消回弹使用已有 `ScheduleFrameCommit`，对应 Core 在重组后启动副作用；正常释放与捕获丢失不延迟，后续导航或卸载会撤销待提交回弹。

水平滚轮按固定 Core `OneDimensionalScrollValueAdapter` 选择主轴，RTL 在消费前转为逻辑方向。已开始的滚轮序列在 Tunnel 优先接收，否则在 Bubble 等待后代；静止时不能消费的方向继续传递。共享 ScrollInput 保留批量合并、物理像素阈值、线性余量和差分速度，完成后调用原 Carousel fling；无鼠标 DragInteraction。导航和卸载取消旧滚轮运动，不让旧 timeout 启动迟到的 fling；Animation 优先级贡献保留 ScrollOffset 绑定。

PageUp/PageDown 对应固定 AndroidX/Core `ScrollableNode.onKeyEvent`，由聚焦后代冒泡到 Carousel；Ctrl、KeyUp 和已消费事件不处理。每次按键消费物理像素取整后的视口宽度，RTL 反转，不追加吸附。

焦点及显式 BringIntoView 请求按包含关系排序，不相交的新请求替换旧请求；帧后根据真实布局更新目标，保留速度的默认 float spring 对应 UpdatableAnimationState。使用分页网格而非 Carousel focal keyline 纠正位置，RTL 保留 layoutAwareFirstOffset 和最后物理滚动方向。最后方向仅在实际整数像素位移非零时改变；小数修正不能翻转目标。禁用用户滚动不阻止焦点滚入，正在进行的用户拖动/滚轮优先；导航和卸载取消旧请求。动画使用既有帧作用域和 Animation 优先级绑定。

Avalonia 的 GotFocus / RequestBringIntoView 接入相同协议，routed 请求没有可等待的调用方。坐标取自 CarouselPanel 的物理布局，外层容器仍能处理请求。

视口缩小按 ContentInViewNode.onRemeasured 检查旧布局中的焦点矩形；RTL 预先扣除视口尺寸差，只有原本最大可见且现在被遮挡的焦点启动跟随。显式请求优先于跟随目标，焦点离开、导航、卸载或变为最大可见时结束跟随。尺寸/步长/吸附位置变化保留旧当前页与页内比例，按新的 Pager 网格取整重建位置；不能保留旧绝对像素偏移而改变所选项目。放大视口不启动新的跟随动画。

`CarouselState.dispatchRawDelta → PagerState.performScroll` 复用同一个 CarouselScrollPosition 累加器与
CarouselPanel 分页几何。未被范围限制时返回输入，发生限制时返回实际整数像素消费量；调用边界换算 DIP。
在动画期间直接写同一呈现通道，保留速度、作用域和 IsScrollInProgress。原生公开入口沿用 ScrollToItem
的已布局前提，以取得真实视口、密度及锚点。位置与页内比例在返回前发布，图形在布局绘制阶段更新。

位置恢复沿用相同的 Pager 整数网格重建公式，先约束项目索引，再取整 snap 与 fraction 的差值；
不先把两项分别取整。恢复请求取消当前交互与动画，在首个非空且有效的 measure 消费一次，
空集合和模板重建保留待恢复值；外部 ScrollOffset 或导航取代它。CapturePosition 读取待恢复值或最近布局发布值。

Core 的 afterFrame 不等同于本地强制完成一次全部布局：增量 Pager placement 延后到 draw；强制重测先应用整数页位置，图层平移仍沿用上一轮 draw。滚入循环在消费前保留真实目标矩形，按是否重测补上实际页位移，在该阶段判定请求并计算下一目标，之后才完成本地可视布局。此顺序由双端逐帧跟踪确认；直接使用最终可视矩形会令 RTL MultiBrowse 少滚一页。整数页的 RTL 排列先于 Float 图层平移，不重新结合表达式。

Pager 的绝对页坐标与实际视口 offset 分开计算边界；无法复用增量布局时，按当前页与 fraction 重建位置并重测。fraction 的半页钳制仍保留，不能仅累加物理 offset，否则 Uncontained 末端惯性会越过参考最终位置。

## 3. 已确认决定与已知差异

`CarouselPosition` 保存逻辑索引与页内比例，恢复时从当前 Items.Count 取得项数。Compose 的 PagerState 在 save 时另存临时计数，随后由 itemCount lambda 替换；Avalonia 的集合由 ItemsControl 提供。应用可序列化位置，恢复不继续上次的滚动速度或动画。本轮授权的 `SavedState` 以 [PagerSaveState](../../Foundation/Input/PagerSaveState.cs) 保存同一份数据及当前页数。空集合、无效视口和待恢复期间禁止覆写，恢复仍由 `CarouselPanel` 根据首个有效策略定位。

MultiAspect 通过内容控件承载 modifier，视口由宿主拥有。新上游在布局状态上按索引查询同一份效果数据。本地控件已有 `DrawInfo` / `ActualDrawInfo`，由各项持有当前快照，自定义布局可直接提供结果。
为兼容已有调用，`MultiAspectCarouselItemDrawInfo` 保留六参数构造、解构及旧的 `MinSize`、`MaxSize` 字段。`MinSize` 不限制实际遮罩尺寸。新增的 `MaskProgress` 参与记录值比较，仅进度改变也会触发通知。双端采集使用真实进度，上游不再提供最小尺寸读数。
显式路径描边沿用[共享轮廓](../../../../docs/DECISIONS.md#29-carousel-路径描边)。本地内容变换参与命中测试；Compose 的绘制平移不改变 semantics / 输入坐标，复杂交互和真实辅助技术需专项核验。

MultiAspect 自动接入主题的物理平滑滚动及原生视口。Catalog 与 `multi-aspect-carousel.smooth` 使用前者，原有双端场景保留独立的 ScrollContentPresenter 对照。经典三变体由 `HorizontalCarousel` 持有布局，使用 VirtualizingPanel 保留当前实现的页；访问远处容器前先 `ScrollIntoView`。

### 预取（本轮授权）

Core 的 `PrefetchScheduler.skiko.kt` 在桌面委托给 `NoOpPlatformPrefetchScheduler`，所以保持默认关闭。开启后按固定 `PagerState.kt` 的 `notifyPrefetch` 对超过半个物理像素且符合释放手势方向的滚动，越过已放置范围再取一页。MultiBrowse 和 Hero 的常驻范围各多两页，Uncontained 无额外常驻页。`PageRange` 同时用于布局、焦点和预取。桌面没有 Compose 的帧预算，按预计下一步能否到达页边缘选择 Background 或 Loaded，手势方向仅在本次释放期间有效。

[CarouselPanel.Prefetch.cs](CarouselPanel.Prefetch.cs) 在逻辑树中准备和测量，不创建可见或可聚焦副本。方向、集合、约束或宿主改变时释放无效请求。到达预取页时重用原容器，放置后照常通知 Prepared。应用若依赖模板只在正常布局时创建，可保留默认值。测试覆盖反向、关闭、换源、卸载、准备期间取消及模板复用。

`IScrollProvider` 将大、小增减都映射为一项分页，百分比映射到逻辑滚动范围。分页消费 Pager 的 `calculateDistanceTo`，与 CarouselState 程序导航的距离独立。禁用用户滚动隐藏该 provider，禁用控件拒绝操作。

`CarouselMaskShape` 记忆上游 mask 轮廓、订阅可变实例并保存路径快照。经典 mask/border 随 density 与挂载生命周期记忆。MultiAspect 的 clip 与 border 均随参数更新。卸载或模板重建释放订阅。

显式路径按遮罩尺寸生成、按真实 FlowDirection 解析逻辑角，再平移到 mask 起点；CarouselMask 本身绕过 Avalonia 镜像，不重复反转路径。Foundation 默认启用 `BorderLogic` 和 `isBorderMatchesOutlineBoundsFixEnabled`。Generic 分支依据轮廓路径的实际边界判断线宽、填充与缓存尺寸。桌面端使用 ImageBitmap，保留路径原点及反向擦除。MaskShape 的 addOutline 不复制源的 EvenOdd 填充，使用新路径默认 NonZero；MultiAspect 空路径回退完整矩形，经典 GenericShape 保留空路径。不能把这些规则改成 Surface 的直接路径消费规则。

平移与惯性的边界见[共享决定](../../../../docs/DECISIONS.md#55-分页和日历的触控板平移本轮授权)。

经典三变体作为父级和子级均接入[分页的嵌套滚动](../../../../docs/DECISIONS.md#57-分页与日历的嵌套滚动本轮授权)。

[本轮授权的合成接线](../../../../docs/DECISIONS.md#58-物理滚动的同步遮罩本轮授权)使用内容根相对位置、边距和缩放，两个线程共用 MaskLayout.At。MultiAspectOutline 的轮廓算法和 SurfaceOutline 共用 PathBorderMask。边框缓存跟随挂载期，显式 DrawInfo 后恢复自动模式仍可复用先前的大位图。沿曲线先给 Alpha8 着色再采样，反转操作会使 Fan 的 RTL 边缘色差达到 5。模板替换、属性变更、卸载或显式 DrawInfo 解除订阅。

固定版 LazyListMeasure 和 LazyGridMeasure 在项末尾的正间隔仍可见时保留该项。StackPanel 与 Grid 分别用子项和行列判断末端。负间隔由上游 minOffset 抵消。自定义排列及逻辑视口可用显式 DrawInfo。


滚轮算法和设备元数据边界见[桌面滚轮决定](../../../../docs/DECISIONS.md#33-pager-组件的桌面滚轮算法复用)。

**未经验证**：实际触屏、精确滚轮／触控板硬件、辅助技术、跨平台栅格、非均匀/非纯色描边以及第三方虚拟化宿主的适配。双端失败如实保留，不修改基准或容差。

## 4. 验证入口

`CarouselShapeTests` 和双端 `carousel-shape` 覆盖两轴、约束、粗描边及形状替换。本轮授权下复核 CenteredHero、MultiBrowse 的四个非对称圆角方向组合，原容差下均通过。MultiBrowse LTR 在焦点导航中放大视口，旧实现曾连续五帧偏移 0.5 至 0.75 DIP。固定 Core 的 `UpdatableAnimationState` 在 `afterFrame` 读取刚消费滚动的网格。本地先以 Normal 优先级结算这笔位移和剩余距离，再让 Render 布局更换吸附网格。回退该顺序会恢复上述中间帧偏移。`GrowingViewportDuringFocusUsesTheGridThatConsumedTheFrame` 固定了双端 grow 的连续位置及终点。Uncontained 重复翻页及取消焦点导航仍需区分边缘与实际几何。

虚拟化的 `carousel.measuredPageIndices` 读取 Pager 实际测量的可见页与视口前后的额外页，排除已停用的组合槽。`carousel-focus-search` 检查稀疏可聚焦项以及两个视口的搜索上限。Uncontained 的焦点接受结果取决于目标页是否仍在活动页中；使用 `carousel-focus` 的 previous / reverse 复核。

- `MultiAspectCarouselTests`：宽高比与边界、双轴滚动、不变布局尺寸、换内容与用户变换、显式读数、卸载重挂。
- `MultiAspectCarouselCases.cs` / `.kt`：真实 Compose LazyRow/LazyColumn 与横纵网格，读取 `calculateItemInfo(index)` 的遮罩、视差和进度。横纵 × LTR/RTL × 六个宽高比分支，以及滚动、尺寸、圆角变化、边框和超宽项。
- Catalog：`CarouselDemo`。
- `CarouselTests` 和 `CarouselCases.cs` / `.kt`：经典三变体、RTL、首中末项目、少量集合、内容 padding、窄视口、分数尺寸、程序动画、fling、触屏事件与辅助技术分页；参考调用真实固定 Core 组件。

本轮授权。原来只看主体几何会提前丢掉尾部间距尚可见的项。固定两端 `LazyListMeasure.kt` 与 `LazyGridMeasure.kt` 在排除前一项或行前加上间隔。自动测量对同轴 StackPanel、Grid 取实际尾距，明确传入的 DrawInfo 不变。列表和网格在 107/108 的边界测试及 `static.offset-128`、`static.offset-250` 双端全等。需要完全由宿主决定可见性时可继续提供 DrawInfo。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~MultiAspectCarouselTests
./tests/VisualParity/parity.ps1 self-test --family multi-aspect-carousel
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~CarouselTests
./tests/VisualParity/parity.ps1 self-test --family carousel
./tests/VisualParity/parity.ps1 self-test --family carousel-fling
./tests/VisualParity/parity.ps1 self-test --family carousel-touch
./tests/VisualParity/parity.ps1 self-test --family carousel-semantics
```

### ScrollableState 距离扩展

固定两端 Foundation gestures/ScrollExtensions.kt 的 scrollBy 与 animateScrollBy 经过默认优先级的 scroll 块。按距离动画不执行项目预跳；它与按项目动画共用逐帧位移累加、绑定、取消及清理过程，每帧从目标轨迹减去此前已消费量，动画结束返回物理 Float 消费量换算的 DIP。直接滚动也经过相同的所有权区间。拖动或滚轮接收器持有用户优先级时拒绝请求，进行中的 fling 可被普通程序滚动替换。为保留既有调用约定，按项目的 Task 继续在中断时正常结束；新增按距离 API 使用取消的 Task 对应 Compose 协程中断。

`StopScrollAsync` 按指定优先级取得所有权。打断拖动后仍执行零速度吸附，对应 `Draggable.kt` 的 processDragCancel；停止动画则保留当前位置。

滚轮处理器持有 UserInput 优先级直到退出。高优先级停止会清除已排队的位移、取消进行中的帧或等待，返回的 Task 在接收器完成清理后结束。该路径由真实滚轮行为测试覆盖。
双端 `carousel-stop` 检查中断、触摸优先级、滚轮和后续帧。

### 首次布局前的程序导航

固定 CarouselState.scrollToItem 调用 PagerState.scrollToPage；PagerState.scroll 先 awaitScrollDependencies。AwaitFirstLayoutModifier 在尚无 layoutInfo 时共享等待，节点放置后解锁；等待者取消不结束其他请求，节点移除后可在后续挂载完成。AndroidX 和 Core 的上述两个 Foundation 文件均核对 Git blob 相同。

CarouselPanel 在首次实际排列后释放共享等待，后续布局失效不重新等待。布局结束后在 UI dispatcher 恢复调用，确保跳转结果同帧可读。同步 DispatchRawDelta 和显式 FlingAsync 要求视口已测量，异步布局边界由 `carousel-first-layout` 覆盖。
