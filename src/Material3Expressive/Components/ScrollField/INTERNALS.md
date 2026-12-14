# ScrollField 内部机制与维护说明

## 1. 上游基线与职责映射

AndroidX `f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`、Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e` 的
`compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/ScrollField.kt` 相同。
桌面 Pager 依据同一 Core 提交的 Foundation `pager/PagerState.kt`、`PagerMeasure.kt`、
`gestures/snapping/PagerSnapLayoutInfoProvider.kt`、`SnapFlingBehavior.kt` 与 `SnapPosition.kt`。

| 上游职责 | 本地实现 |
| --- | --- |
| `rememberScrollFieldState` / `ScrollFieldState` | `ScrollFieldState`：100,000 页、当前周期定位、目标与当前选项 |
| `VerticalPager` 的固定页与中心吸附 | `ScrollFieldPanel`：可见页按身份实现、整数物理像素布局 |
| `animateScrollToPage` / `performScroll` | State：远距离预跳、默认 spring、局部整数位置与小数累积 |
| `ScrollFieldDefaults.Item` | `ScrollFieldNumber`：FastSpatial 字号、字距、字重、行高与颜色动画，使用本地数字符号 |
| Core `MouseWheelScrollingLogic` | `ScrollFieldState` 负责消费和吸附，`ScrollInput` 负责路由，`NonTouchMotion` 负责合并、阈值、插值和等待 |
| `clearAndSetSemantics` / `setProgress` | 字段 peer：单节点 RangeValue、目标页范围与选项描述 |

## 2. 关键机制与架构契约

选项数必须为正。初始页面为 `50,000 - 50,000 % itemCount + coercedIndex`，保持有限虚拟页范围。
选项 setter、点击和动画均相对于当前页的周期计算；点击下一周期的零选项可能返回本周期起点，不能改成最近路径。
方向键则从目标页面增减，因此连续按键能在未完成的动画上继续导航，且在选项边界循环。

页面高度由 Float `200f / 3f` 换算成整数物理像素；中心位置分别做整数除法 `viewport/2 - page/2`。
只实现可见页，页面身份不随当前选项换成槽位身份。背景圆角不裁剪项目，Pager 裁剪主轴，横轴保留上游的 30dp 阴影空间。
所有距离运算使用页面索引和局部偏移，避免 50,000 页附近的 Float 绝对位置精度损失。
默认数值项目的两条 AnimatedState 都使用帧末提交、取消后重启；默认颜色也使用 FastSpatial。
动画贡献在卸载时释放。自定义模板只收到选中状态，不强加默认数字动画。
本轮授权把存活页选中通知从下一次测量提前到状态发布，保证移动越过中点当帧即可请求更新。新页仍从当前值建立。以固定版键盘改选为例，64ms 改选、80ms 初始采样、96ms 首次绘制变化。依赖测量后才收到通知的模板可以在自身布局完成后读取布局值。回退可把更新移回测量，代价是动画起步晚一帧。

点击承载复用 ClickableSurface 的输入，专用页面模板把内容与反馈 Surface 并列，保留 clickable Box 的不裁剪内容语义；不增加最小交互布局留白。页不能通过键盘独立聚焦。页面和独立数字的中心放置均用 `MaterialCenter` 对应 `Box(contentAlignment = Alignment.Center)`。奇数个剩余物理像素由 `BiasAlignment` 向正方向舍入。场景中的宿主采用相同的生产布局，不改动读数。
固定版 `clickable` 无显式源，首次输入才创建 indication，`RippleNode.onRemeasured` 才释放待处理按压。本轮授权由页面为共享控制器开启 `LazyIndication`，首次进入或按压在帧末完成初始化。快速抬起仍保留待播放的波纹，之后的按压立即处理，卸载取消未提交工作并清除标记。常规按钮保留原时序。
状态一次只挂载一个字段。替换或卸载中止其运动，不影响旧状态保留的当前值。即便在卸载期间换绑也清空页面，页的选项编号与点击闭包都属于创建它的状态。
字段的 InteractionSource 只对应上游显式 focusable，不能把内部 Pager 的 drag 或项目 press 混入它。
触摸超过 18 DIP slop 后捕获，鼠标按钮不拖动。吸附复用共享 SnapFling，atMost(1) 的 approach 为零，
snap 使用 400 stiffness 与 1 物理像素阈值，程序导航仍使用默认 Float spring。
吸附 remaining distance 回调按 PagerWrapperFlingBehavior 更新目标页，不能只等当前位置跨过中点才更新目标。
输入保持 UserInput 优先级；默认异步导航遇到输入会取消。显式 SelectedOption 请求取消当前滚动并定位，
但不取消仍按下的指针手势；后续位移重新进入 UserInput。滚轮接收任务也保留取消期间新到达的事件。

滚轮采用 6dp 即时阈值、1dp/ms 线性速度、100ms 最大动画和 50ms 结束等待；等待事件期间保持帧请求，
通过动画根 TimeProvider 处理超时。每帧合并待处理 Delta；沿用 AnimationState 的时间戳进行连续重定向。
速度采用差分 Impulse 算法，不能复用触摸的 LSQ2 绝对位置算法。事件坐标与速度在物理像素中计算。
非整页时 Windows 的长度/20、Linux 的 sqrt(length)、macOS 的 10dp 换算分别保留。平台元数据、无元数据回退和重新配置见[桌面滚轮决定](../../../../docs/DECISIONS.md#33-pager-组件的桌面滚轮算法复用)。

## 3. 已确认决定与已知差异

字段拥有独立状态和模板上下文；`TimeScroll` 复用同一字段，依赖旧内部节点的模板迁移见 [时间选择器维护说明](../TimePicker/INTERNALS.md)。
共享 SnapFling 提取范围见 [共享决定 §30](../../../../docs/DECISIONS.md#30-pager-组件的吸附动画复用)。

固定 ScrollField.kt 的 rememberScrollFieldState 通过 rememberPagerState 使用 DefaultPagerState.Saver。
本轮授权的 `SavedState` 由视图在挂载和状态换绑时恢复。已接入状态的 `LayoutChanged` 才会写回，避免主题 setter 早于挂载覆盖待恢复值。应用传入的 `ScrollFieldState` 保持身份，动画和输入归属随恢复取消。见 [Pager 保存规则](../../../../docs/DECISIONS.md#53-pager-的自动位置保存本轮授权)。
`CapturePosition` / `Restore` 供应用保存虚拟页和 Float 页内比例。固定 100,000 页数由字段提供；
业务选项数由重建方提供，因此更换选项数时使用已恢复页对新数量取余。目标、速度及输入所有权属于旧实例。
双端 scroll-field-restore 使用真实 Compose SaveableStateRegistry 的保存和重建，读取页面标记位置与实际选项。

本轮授权修订旧的离散字重决定。[内嵌字形匹配](../../../../docs/DECISIONS.md#51-内嵌-roboto-的中间字重本轮授权) 已能阻止 Medium 误选为 Bold。
按固定 Core `FontWeight.lerp` 与 `MathHelpers.kt` 将 Float 进度钳制后提升为 Double 插值、就近取整，恰好一半向正无穷取整。使用 `MaterialTextBlock` 的行框和基线，原有数字项目的主题键保持不变。

平移与惯性的边界见[共享决定](../../../../docs/DECISIONS.md#55-分页和日历的触控板平移本轮授权)。

本轮授权。作为父级和子级均接入[分页的嵌套滚动](../../../../docs/DECISIONS.md#57-分页与日历的嵌套滚动本轮授权)。ScrollField 需要循环页面和选择器语义，Carousel 使用按策略变化的间距与锚点。当前没有独立的通用分页布局调用方，保留各自的布局，把输入、嵌套分发、保存、吸附等共同规则放在 Foundation。
未经验证：实体触摸、非 Windows 滚轮及操作系统辅助技术客户端。
本轮授权依据 [回退字重和绘制](../../../../docs/DECISIONS.md#52-系统回退字体与数字绘制本轮授权) 修正数字行框、物理字重和缩小时的墨迹残留。`en-us.reverse`、`ar-eg.reverse` 和 `fa-ir.select` 共 51 个样本的 408 项文字观测一致，图像在原容差内。首次按压的 `touch-fast.ltr`、`touch-backward.ltr` 和 `touch-small.rtl` 已逐帧相同。
程序赋值的即时布局与 Compose 请求重测/重组的提交边界可能产生差异；双端用例保留请求后的立即采样。
未为这些范围接受近似效果或改变比较容差。

## 4. 验证入口

- `tests/Material3Expressive.Tests/ScrollFieldTests.cs`：状态、虚拟化、方向键、反向/取消、模板、周期边界、自动化与生命周期。
- `ScrollFieldCases.cs` / `.kt`：真实双端自定义几何内容，覆盖明暗、RTL、高度、窄约束、项目数与动画轨迹。
- `./tests/VisualParity/parity.ps1 self-test --family scroll-field`；默认数字的栅格不在该无文字套件内。
- `scroll-field-touch`：快速/停顿/小幅/反向真实触摸、拖动中的异步导航与强制定位，LTR/RTL；首次按压通过惰性创建的指示器延迟到放置后生效，重复按压沿用同一指示器。
- `scroll-field-wheel` 检查滚轮事件合并与反向，`scroll-field-navigation` 检查方向键与点击跨周期选项；两者均覆盖 LTR/RTL。
- `scroll-field-number`：真实默认数字、三种 locale、选中与反向动画；文字内容、字重和 Float 插值逐项检查，栅格差异不作通过处理。
- Catalog `ScrollFieldDemo` / `--scroll-fields`。

## 首次放置前的程序导航

`ScrollFieldState` 按 `PagerState.awaitScrollDependencies` 等待首次放置，状态可先请求再指定给字段。放置完成后在 UI 调度器恢复，避免 Arrange 期间修改页面集合。调用与同步赋值的区别见 [ScrollFieldState.cs](ScrollFieldState.cs)。原先在挂载前捕获 InvalidOperationException 的调用方可传入 CancellationToken 并等待结果。

`NavigationBeforeMountUsesPlacedPagesAndSupportsIndependentCancellation` 与 `scroll-field-first-layout` 检查放置前、放置帧、运动中及结束后的任务、页面坐标和取消。

数字选中时的颜色、字号和前景色绑定使用同一[挂载作用域](../../../../docs/DECISIONS.md#77-随视觉挂载存活的动画本轮授权)。
旧实现的两个 AnimatedState 随控件作用域重建，前景色绑定却只跟随原作用域，移到新父级后会提前露出调用方的基础色。
本轮授权让本次挂载同时接管三者，仍在卸载时恢复原前景和文字样式。
