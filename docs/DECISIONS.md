# 跨组件共享能力已确认决定

本文记录跨组件共享能力的已确认技术决定。组件私有机制、专属适配与确认依据严格随各组件的 `INTERNALS.md` 保存；架构基石见 [ARCHITECTURE.md](ARCHITECTURE.md)，测试端决定见 [VisualParity 测试目录文档](../tests/VisualParity/DECISIONS.md)。

---

## 1. 内缩焦点环的呈现与生命周期

- **状态**：生效中
- **决定方案**：通过可继承 `MaterialInteraction.FocusFeedback` 选择透明度或内缩焦点环模式，默认维持透明度；尺寸集中在不可变 `InsetFocusRingMetrics`，颜色可继承覆盖并在空值时消费实时次要色。独立内部呈现部件持有浮点动画器、子动画作用域、交互订阅与圆角环缓存。共享控制器提供配对指示事件，订阅者各自按桌面平台规则过滤焦点，原始交互仍驱动形状与高度。焦点环不占用唯一的 Surface 波纹挂载点；Surface 内置视觉子节点，Switch 在轨道单独承载。
- **原因与动机**：Switch 的焦点环与滑块波纹分属不同区域；原生焦点装饰层的显示与即时移除规则无法保留上游的输入模式过滤及退出弹簧。四角不等圆角由绘图上下文轮廓相减支持。纯视觉部件显式桥接继承上下文与资源通知，保留动态主题更新。
- **适用范围**：共享圆角呈现器支持矩形、圆角矩形与圆形。Slider 在组件层提供 4 DIP 外围空间和 Track 间距，呈现器订阅各端点已有的交互源。显式路径的焦点环另见 [§35](#35-surface-与-card-的显式路径形状)。
- **确认依据**：2026-10-17 维护者确认方案并要求实施。使用与覆盖边界见 [Interaction 说明](../src/Material3Expressive/Foundation/Interaction/README.md)。

---

## 2. 列表项的交互源与最小交互环境

- **状态**：生效中
- **决定方案**：提供公共 `MaterialInteractionSource`，使用按下、焦点、悬浮、拖拽开始对象与配对结束或取消事件；通过可继承的 `MaterialInteractiveSize.Minimum` 提供布局尺寸环境；Surface 增加内部关闭色调着色入口。
- **原因与动机**：ListItem 的外部拖拽、侧槽最小交互尺寸及自身颜色过渡需要这三项共享能力，组件内重复实现会割裂已有输入和绘制机制。
- **适用范围与影响**：ListItem 率先公开交互源，其他控件不自动增加新 API；最小尺寸接入已有相关布局机制，未设置时维持组件默认值。源不缓存状态，消费者维护自身存活事件；指示层重建只接收新事件，不影响独立形状状态。最小尺寸仅为布局环境，不增加自动触摸命中扩张，不改写组件绘制盒。关闭色调着色的入口保持内部可见。
- 维护者确认 ListItem 使用共享交互源和布局环境。布局自身决定是否发布对齐线，工具栏合并后代的读数。关闭最小尺寸强制后，`MinimumInteractiveComponent` 保留最近发布的线，父级读取时按当前约束修正。具体的固定宽度溢出见 [minimum-interactive-component 用例](../tests/VisualParity/Material3Expressive.Parity/Cases/MinimumInteractiveComponentCases.cs)。
- 时间输入和滚轮的侧栏时段按钮显式将预留空间用于触摸命中。固定 Avalonia 12.1.5 在区分设备前已完成命中计算，因此共享输入层只在本窗口原始触摸按下的预处理阶段修订目标。留白内按距视觉矩形的平方距离选择，同距按绘制顺序。直接命中、鼠标、笔及后续捕获、取消与释放沿原生路径。最后一个参与控件卸载时解除订阅。独立 Scrim 的接入见[决定 59](#59-小型控件的首次触摸本轮授权)。升级 Avalonia 时需复核原始输入顺序与内部签名。[ListItem 契约](../src/Material3Expressive/Components/ListItem/INTERNALS.md) · [时间选择器契约](../src/Material3Expressive/Components/TimePicker/INTERNALS.md)


---

## 3. 图标槽与默认尺寸

- **状态**：生效中
- **决定方案**：图标槽统一采用对象与数据模板成对入口，保留槽的语义前缀；IconButton 保留专门的 Symbol API。`SymbolExtension` 创建 `MaterialSymbol`，`MaterialSymbol.DefaultSize` 作为可继承的默认尺寸提示，由组件在图标呈现位置提供。
- **原因与动机**：原有枚举、手动构建控件和缺少模板的入口难以一致使用；单一尺寸提示避免额外图标准备层或复杂呈现框架。
- **范围与迁移**：`MaterialSymbol` 及派生控件在测量时读取默认尺寸，显式宽高优先。旧的 `MaterialIcon.DefaultSize` 调用迁移到 `MaterialSymbol.DefaultSize`。`MaterialIcon.Source` 接受 IImage，负责图像的 Fit、着色和无障碍语义。
- 数据模板可为空内容创建图标。模板可复用，每个呈现位置应拥有自己的控件实例。交互槽继续组合实际控件。[图标与尺寸规则](ARCHITECTURE.md#颜色图标与阴影)

---

## 4. Padding 消费向嵌套 Scaffold 传播

- **状态**：生效中
- **决定方案**：`MaterialWindowInsets.ConsumePadding` 为控件提供逻辑方向的已应用内边距输入，按固定上游规则逐层累加，转换为物理边并向后代传播。输入本身不自动应用内边距；Scaffold 按物理边扣除祖先消费量并钳制到零。
- **原因与动机**：原有物理厚度转换不包含祖先消费环境，无法独自保留 Scaffold 的嵌套窗口插桩语义。
- **适用范围与影响**：Scaffold 槽与内边距消费的共享入口，不扩展为通用系统栏或输入法框架，不改变既有导航栏或导轨的行为。
- **确认依据**：2026-10-03 维护者确认采用推荐 API 和共享 ConsumePadding。具体示例见 [Scaffold 说明](../src/Material3Expressive/Components/Scaffold/README.md)。

---

<a id="普通协程延时与动画帧时钟"></a>

## 5. 普通协程延时与动画帧时钟

- **状态**：生效中
- **决定方案**：ComposeAnimation 的根 `AnimationScope` 接入 .NET `TimeProvider`，子作用域和 Popup 继承；`DelayAsync` 使用同一时间源，并连接调用方及作用域取消。保留旧初始化重载默认使用系统时间。
- **原因与动机**：加载指示器并发运行弹簧与固定毫秒协程延时，延时并非底层动画核心求解器，不受动画帧或时长缩放控制。用补间动画或下一帧计时替代会改变循环及稀疏帧行为。
- **适用范围与影响**：普通协程等待与确定的测试时间源；不改写动画引擎算法，不引入完整 Compose 运行时。
- **确认依据**：2026-10-04 维护者在说明协程与动画职责后明确授权修改。

### 帧末目标提交边界

固定两端的 `CircularArrowProgressIndicator` 经 SideEffect 在本帧采样后提交透明度目标。`AnimationScope.WaitForFrameEndAsync` 复用根 FrameClock 和所属 UI Dispatcher。帧内调用等当前批次，帧间调用等下一批次，由调用方读取最新目标。批次结束与布局、渲染完成是不同的时机。等待随作用域或调用方取消。采样、帧间等待、重入与取消见[帧末提交测试](../modules/ComposeAnimation/ComposeAnimation.Test/FrameEndCommitTest.cs)。

---

<a id="最小交互布局与工具栏对齐读数"></a>

## 6. 最小交互布局与工具栏对齐读数

- **状态**：生效中
- **决定方案**：IconButton 和 Button 共用已有 `ButtonLayout`，尺寸 Token 提供可见容器的默认尺寸，外层默认分配至少 48 DIP；显式宽高与最小宽高保留调用方约束。`ButtonLayout` 与 `FabLayout` 提供内部最小交互对齐读数，Foundation 合并后代读数，浮动工具栏按上游平衡内边距规则动画补齐两轴留白差。
- **原因与动机**：原有小型图标按钮缺少外层布局分配，工具栏也无法读取可见容器和交互分配的差值。此处仅预留布局空间，不实现额外的触屏目标扩张。
- **适用范围与影响**：Button、IconButton、FAB 的内部读数与布局；颜色、描边及选择语义不随之改变。
- **确认依据**：2026-10-04 维护者接受浮动工具栏方案并要求完成相关回归。

---

<a id="dialog--popup-的窗口内宿主与模态职责"></a>

## 7. Dialog 与 Popup 的窗口内宿主与模态职责

- **状态**：生效中
- **决定方案**：组件各自持有原生 Popup，显式启用图层覆盖选项，接入当前顶层窗口的覆盖图层，不创建独立操作系统窗口，不引入中央管理器。内部模态呈现器复用客户区覆盖、焦点约束与还原、退出按键与清理；组件保留各自的状态与动画。基础 Dialog 区分打开目标与实际呈现状态，请求关闭事件交给调用方决定，退出动画期间保留模态层。
- **原因与动机**：复用弹层定位与承载，同时支持嵌套菜单和模态组件共享输入语义。
- **适用范围与影响**：基础对话框与模态宽导航轨；不替代导航轨的拖动与遮罩，不包含文本输入框。
- **确认依据**：2026-10-04 维护者明确选择覆盖图层宿主、拒绝独立窗口、认可组件独立持有弹层。接口与细节见 [Overlays 说明](../src/Material3Expressive/Foundation/Overlays/README.md)。

---

<a id="dialog-的平台宽度和-escape-时机"></a>

## 8. Dialog 的平台宽度和 Escape 时机

- **状态**：生效中
- **决定方案**：对话框默认启用平台默认宽度属性，按客户区短边自适应选择 320、440 或 580 DIP 平台上限；显式关闭该属性可保留宽内容行为。对话框系列对未处理的 Escape 按下事件发送关闭请求；内部控件已处理该按键时不重复发送。
- **原因与动机**：上游基线提供平台宽度限制，桌面端在按键按下阶段处理未消费的退出指令。
- **适用范围与影响**：各类对话框组件；不改变导航轨的动画和关闭时机。
- **确认依据**：2026-10-04 维护者批准默认平台宽度属性及对话框对齐按键按下时机。细节见 [AlertDialog 内部说明](../src/Material3Expressive/Components/AlertDialog/INTERNALS.md)。

---

<a id="dialog-的首帧与退出中重开"></a>

## 9. Dialog 的首帧与退出中重开

- **状态**：生效中
- **决定方案**：对话框按上游基线帧顺序启动动画；退出保留冻结内容和独立动画作用域，重开创建新入场，旧冻结层继续退出。入场中关闭时保留关闭重组帧的最终入场进度，退出时长按该进度比例缩减。
- **原因与动机**：双端用例确认，提前启动、取消旧退出层或提前截断入场会改变时序与叠层画面。
- **适用范围与影响**：通过位图冻结内容并启用整层透明度合成，保持背景与内容一起淡入淡出语义。
- **确认依据**：2026-10-04 维护者批准首帧对齐与保留旧退出层。

---

<a id="聚合-textstyle-与-token-层文字单位换算"></a>

## 10. 聚合 TextStyle 与 Token 层文字单位换算

- **状态**：生效中
- **决定方案**：通过不可变文字样式、文字角色绑定及派生标记扩展，让普通文本控件消费聚合排版，不引入公开的专用文本控件。默认样式合并环境，显式样式直接生效。相对单位在 Token 消费位置换算为像素，保持资源覆盖与字体缩放的动态性，样式对象本身仅保存像素值。
- **原因与动机**：保持样式选择、合并与提供默认值语义，同时通过属性优先级保留原生覆盖。
- **适用范围与影响**：聚合排版接口与当前可投影字段。使用方式见 [Typography 说明](../src/Material3Expressive/Foundation/Typography/README.md)。
- **确认依据**：2026-10-03 维护者认可接口方案并要求落地。

---

<a id="composeanimation-颜色转换与原始动画终值"></a>

## 11. ComposeAnimation 颜色转换与原始动画终值

- **状态**：生效中
- **决定方案**：在动画引擎中修正颜色转换器，保留公开接口，按上游转换路径保留矩阵计算、精度边界与通道存储。基于目标的动画保留原始起点和目标，结束时严格返回原目标，避免有损颜色往返改变终值。
- **原因与动机**：上游中间色彩空间转换可能微幅改变动画颜色，反向插值时暴露色值偏移。
- **适用范围与影响**：基础色彩动画接口，统一引擎依赖版本。
- **确认依据**：2026-10-03 维护者批准修复方案。

### 按进度混色（本轮授权）

原来双行顶栏、合成滚动参与者与 Toggle FAB 各自转换颜色。它们沿用数值动画常用的差值算法，
但两端 `Color.kt`、`MathHelpers.kt` 在 Oklab 空间按两个端点的权重相加，进度限制在 0 到 1。
固定桌面制品中 `#09FF0000` 到 `#AB0000FF` 的 1% 为 `#0BFD0B10`，原本地透明度为 10。
现在 [MathUtils.Lerp](../src/Material3Expressive/Foundation/MathUtils.cs) 统一按 Float 加权，
复用 ComposeAnimation 的转换器再打包。两条顶栏路径沿用相同曲线。

现有调用无需迁移。自定义端点函数需要完全复现旧颜色时，可保留原委托，
以 `start + (end - start) * t` 对转换后的四个分量插值。
此处只调整按进度混色，动画终值仍遵守本节的原值规则。
[桌面读数](../tests/Material3Expressive.Tests/FloatingActionButtonTests.cs) · [普通与合成像素](../tests/Material3Expressive.Tests/AppBarCompositionTests.cs)

### 长度和整数插值（本轮授权）

旧实现把有些 Float 标量和文字字重都按差值计算后取最终值。
固定 `MathHelpers.kt` 的 Float 与颜色分量共用加权公式，但允许外推。
例如 76 到 52 的 1% 从 75.760002 改为桌面实测的 75.759995。
`FontWeight.kt` 的 Int 路径先用 Double 计算并舍入偏移量，再加起点并限制到 1–1000。
[浮动标签](../tests/Material3Expressive.Tests/TextFieldTypographyTests.cs) 从 400 到 700 取 0.5% 时从 402 改为 401。
这只影响舍入边界及依赖它的后续取整。原生 Double 计算保留精度。
调用方式不变。需要旧值可继续用自定义端点函数，标签可直接指定本地字重。

---

<a id="共享交互反馈与键盘激活职责"></a>

## 12. 共享交互反馈与键盘激活职责

- **状态**：生效中
- **决定方案**：`MaterialInteractionController` 的键盘输入处理只维护交互反馈，激活由控件自身负责。共享控制器不拦截 Enter，不通过自动化接口代为执行点击，亦不维护组件类型排除名单。
- **原因与动机**：反馈接入不应改变应用命令的执行时机；接管按键会与原生空格键和导航项的键盘处理产生冲突。
- **适用范围与影响**：共享控制器的按键反馈接入遵循上述职责；普通按钮保留原生激活时机，空格键遵循原生点击模式。
- **确认依据**：2026-10-03 维护者要求移除共享控制器中非必要的按键拦截处理。

本轮授权修订自管按键控件的多键行为。保留各自的激活动作，共用与固定 `AbstractClickableNode` 一致的匹配和取消规则。原生 Button 和反馈控制器的职责不变。[证据、影响和回退](../src/Material3Expressive/Foundation/Interaction/README.md#交错按键迁移本轮授权)

---

### 悬停重检（本轮授权）

固定 Core 的 HitPathTracker 对同一个目标保留 hasEntered。禁用后再启用，指针仍在内部时，
Clickable 要等下次离开再进入才发出 HoverInteraction.Enter。更换目标时，桌面宿主在后续布局有机会
重新检查命中。原来共享控制器把以上两种情况都交给下一次 Move，导致重新启用过早恢复，重挂又漏掉原地按下。

现在只在呈现器卸载且原生指针仍在目标内时标记重检。移动可以重检，原地鼠标按下则在该帧采样后读取
是否还在目标内。离开、禁用或卸载会撤销旧检查，触摸按下不补鼠标悬停。不发送模拟移动事件。
外部源继续负责自己发出的交互。依赖重启后立即高亮的宿主可通过外部源显式控制。回退时恢复原来的
移动判定。两种情况的 [真实交互源对照](../tests/VisualParity/Material3Expressive.Parity/Cases/ListItemCases.cs)
和[按住切换](../tests/VisualParity/Material3Expressive.Parity/Cases/ListItemLongClickCases.cs)保留原命中路径。

后续重放 `icon-button.dynamic.content-ink.filled` 发现另一条路径。Avalonia 12.1.5 的
`PointerOverPreProcessor.SceneInvalidated` 在重新启用后从绘制触发 `PointerEntered`，时间戳为零且
属性为 `PointerPointProperties.None`。即使没有移动也会让旧 Hover 回来。只看标记会把移开遮挡物
后第一次真正命中的场景一同过滤。现在启用时用 `TopLevel.LastPointerPosition` 及包含禁用控件的
命中测试核对原目标，仅抑制该位置已有目标的这次刷新。外部事件、原生 `IsPointerOver` 和重新进入照常。
升级 Avalonia 时复核内部 getter、刷新事件及 `EnablingUnderTheMouseNeedsARealExitAndReentryToStartHover`
和 `OnlyTheTargetAlreadyUnderThePointerCanSkipTheSceneEnter`。调用方无需迁移。若回退，移除重新启用
时的检查，保留呈现器替换时的重检。

<a id="ripple-首次绘制几何与尺寸动画衔接"></a>

## 13. Ripple 首次绘制几何与尺寸动画衔接

- **状态**：生效中
- **决定方案**：波纹动画在首次绘制时锁定起始半径、原点与目标中心。Switch 启用内部跟随中心开关，其无界按压波纹每次绘制都跟随表面当前中心，与变化中的滑块及光圈保持同心；其他组件保留基线的中心锁定和有界漂移。
- **原因与动机**：首绘锁定的小尺寸中心会在滑块放大或移动后产生错位。
- **适用范围与影响**：波纹绘制计算与中心微调，不向外部暴露多余接口。
- **确认依据**：2026-10-03 维护者选择修复波纹差异；2026-10-04 维护者进一步确认滑块同心优化方案。

---

<a id="surface-圆角描边"></a>

## 14. Surface 圆角描边

本轮授权明确适用范围。普通表面与 [ToggleButton](../src/Material3Expressive/Components/ToggleButton/INTERNALS.md)
的零线宽都不绘制。Outlined 文本框显式请求一像素的零宽线，焦点环路径另有内侧清除操作。
非对称实色描边与焦点环共用物理圆角差集。通用路径的遮罩先在物理方向生成。
[像素证据和回退](../src/Material3Expressive/Components/Surface/INTERNALS.md#通用路径的物理像素本轮授权)

- **状态**：生效中
- **决定方案**：内部表面轮廓部件对均匀边框厚度直接移植基线的像素取整与内缩描边；描边作为内容上方的视觉层，不挤占内容布局尺寸。均匀圆角采用内缩算法，非对称圆角以外轮廓减去内缩轮廓进行绘制。非均匀厚度保留原生边框路径。
- **原因与动机**：深色静态用例表明原生边框不符合固定上游的像素取整与角部渲染。
- **适用范围与影响**：所有使用 Surface 描边的组件与动画过渡。
- **确认依据**：2026-10-03 维护者批准表面描边修正；2026-10-04 维护者批准补齐非对称圆角算法。

---

## 15. Surface 圆角求值与背景裁剪

- **状态**：生效中
- **决定方案**：内部以形状对象表达绝对像素与百分比圆角。普通像素值不提前截断，静态与动态轮廓都在求值插值后统一归一化。表面负责绘制阴影和背景，内部容器只裁剪内容，独立描边、交互层与色调继承保持原有层级。
- **原因与动机**：提前截断会导致大圆角动画偏离上游；背景置于自身圆角裁剪内会使边缘半透明混合产生重复叠加伪影。
- **适用范围与影响**：Surface 及其形状动画调用方。
- **确认依据**：2026-10-11 维护者审阅方案后要求实施。

---

<a id="core-desktop-原生焦点反馈"></a>

## 16. Core Desktop 原生焦点反馈

- **状态**：生效中
- **决定方案**：共享控制器观察所有原生焦点事件；指针按下反馈在原生处理之后观察，保留焦点到按下的交互顺序。同时按桌面端规则过滤指示层的焦点源：首次鼠标聚焦不进入状态层，已经显示的键盘焦点层保留到失焦；输入模式改变不合成虚拟焦点事件。
- **原因与动机**：上游移动端与桌面端对点击时获取焦点的默认行为不同，需对齐桌面端行为避免点击后错误恢复悬浮高度。
- **适用范围与影响**：所有接入共享控制器的组件交互反馈。
- **确认依据**：2026-10-04 维护者批准按桌面端基线修正共享焦点反馈。

### 桌面单指触摸的焦点和输入模式（本轮授权）

原实现沿用 Avalonia 12.1.5 的 `FocusManager.CanPointerFocus`，鼠标按下聚焦，触摸抬起聚焦，
并把每次按下和释放都视为切换到指针模式。固定 Core 的 `RootNodeOwner.skiko.kt` 只对带
button 的事件请求 Touch 模式。手指触摸不带 button。固定两仓的 `Clickable.kt` 均在按下交互前
检查是否请求焦点，Core 的 `RequestFocusOnClick.desktop.kt` 启用该分支，Android 实现关闭。

Windows、Linux 和 macOS 上，接入共享交互控制器的可聚焦原生 Button（含派生类）
接受触摸按下后，先发出原生指针聚焦请求，再发 Press。焦点回调中移除或禁用按钮会取消该次反馈。
触摸事件和这次聚焦都保留窗口当前模式。显式指针导航仍表示切到指针模式。
`toggle-button.dynamic.touch` 和 `touch-after-mouse` 分别验证首次聚焦状态层为 0.10 和 0。
`time-picker-pointer.dynamic.touch-tap.12h` 验证该模式也决定是否自动切到分钟。
依赖抬起时才做的操作应监听 Click。回退可撤销控制器的触摸聚焦和窗口的触摸过滤。

### 首次鼠标按下的悬停顺序（本轮授权）

Avalonia 12.1.5 的 `PointerOverPreProcessor` 会在按下前从命中元素向窗口逐级发出 Enter。
之前把它直接当作悬停，会让首次按住的按钮提前显示状态层，松开后焦点也会压过悬停高度。
固定 Core 的 `SyntheticEventSender.skiko.kt` 在没有上一个坐标时无法先合成移动，
`CanvasLayersComposeScene.skiko.kt` 在移动或手势结束时才更新悬停，布局变化也可能重发位置。

共享控制器仅在鼠标首次以左键按下进入窗口时等到移动、重排或释放再按当前位置判断。
原生编辑器失焦可能在按下当刻同步重排。固定 Core 的 `BaseComposeScene.measureAndLayout`
在布局完成后分派补发事件，`time-picker-side-control.dynamic.input.press.rtl.fixed` 中
33ms 的按下在 48ms 的首个合成帧才产生这次重排。此前按原生时刻处理会让状态层和阴影提前一帧。
首帧前的重排现在到该帧再按最新坐标判断。实际移动和释放仍立即处理，之后的重排不多等一帧。
自动化夹具可按渲染时钟推进，避免用强制布局模拟无布局变化的按住。
已经有鼠标位置时，即使前一位置在按钮外，仍按悬停、聚焦、按下的顺序处理。
不变更原生 `IsPointerOver`、焦点、捕获、点击和外部显式交互。
依赖首按顺序的交互源订阅者应分别处理焦点、按下和悬停。模拟传统移动后点击的测试应先发送移动。
验证入口为 `button.dynamic.first-press`、`toggle-button.dynamic.jump-press` 及
`FirstMousePressRechecksHoverOnlyWhileTheOriginalTargetIsActive`。回退可恢复直接转发首次 Enter。

---

## 17. AppBar 与原生滚动接入

- **状态**：生效中
- **决定方案**：标准 Scaffold 模板内置滚动作用域，自动引用实际呈现栏目的滚动行为。公开栏目状态以物理像素表达，正文输入接力和惯性由平滑滚动引擎接入，直接拖动栏目及其定位保留动画引擎驱动。作用域仅连接正文槽内唯一的主滚动视口，移出或替换时释放连接。
- **原因与动机**：保证标准栏目与正文滚动的紧密联动，同时支持模板自定义与生命周期管理。
- **适用范围与影响**：标准 Scaffold 与应用栏组件联动。
- **确认依据**：2026-10-04 维护者批准接入方案；2026-10-06 维护者确认行为与内部作用域的接口形式。

---

<a id="普通物理滚动与-appbar-的合成接入"></a>

## 18. 普通物理滚动与 AppBar 的合成接入

- **状态**：生效中
- **决定方案**：普通滚动容器使用自有主题与平滑滚动呈现器，顶栏与物理正文共享滚动事务、动态范围和视觉输出。顶栏只返回实际消费的位移，剩余量在同一帧交给正文；底栏观察正文消费并执行弹簧吸附。主正文内的嵌套滚动器独立滚动，到边界后下一笔输入才驱动正文与栏目。
- **原因与动机**：在保持原生控件契约的同时，提供物理惯性与无缝折叠联动。
- **适用范围与影响**：物理主视口、内置滚动行为与标准栏目模板。
- **确认依据**：2026-10-04 维护者明确授权实现；2026-10-05 维护者批准完成公开协议与辅助接口的命名规范化。

- **释放顺序（本轮授权）** 原合成端独立弹簧能在 UI 停顿时继续运行，却会跳过底栏和顶栏之间的余速传递，非 spring 甚至无法连接。固定两端的嵌套 post-fling 逐层等待。触摸及笔释放现在复用 [AppBarScrollScope 的后置阶段](../src/Material3Expressive/Components/Scaffold/Scrolling/AppBarScrollScope.Dispatch.cs)，依次完成底栏和顶栏吸附。正文惯性仍由合成器采样。栏自身的衰减和吸附需要 UI 帧，滚轮保留旧策略。回退见 [AppBar 维护说明](../src/Material3Expressive/Components/AppBar/INTERNALS.md#物理正文与合成连接)。
- **手动接管（本轮授权）** 原 `NestedScrollEnabled` 只影响直接调用 Input 入口的子控件。标准布局使用自定义吸附也能接入后，应用原有的手动转发可能与自动连接重复。协调器现在也遵循同一开关。关闭后主视口保留原生滚动，释放自动参与者。父级设 false 仅为排除某个子控件的应用，可改为只在该子控件设置，或显式给主视口设 true。回退可恢复首次注册时无条件附加。[迁移与接入](../src/Material3Expressive/Foundation/Input/README.md#嵌套滚动)
- **物理正文越界（本轮授权）** 固定 Core 桌面默认工厂为空，继续默认关闭。物理主视口可[显式开启](../src/Material3Expressive/Components/AppBar/README.md#验证边界)，所有参与者须同意。只把触摸和笔的剩余距离交给 SmoothScroll，保持业务状态与视觉拉伸独立。关闭开关回退，不改变自定义正文的消耗协议。[边界与验证](../src/Material3Expressive/Components/AppBar/INTERNALS.md#触摸越界和正文范围本轮授权)
- **物理正文缩放（本轮授权）** 旧参与者不能在 UI 更新前取得缩放后高度，故拒绝了缩放。现在合成器在同一请求内提供长度，视口高度由唯一的动态范围所有者计算。协调器只在所有已接入参与者同意时允许缩放，独立跟踪器默认不变。应用栏、下拉刷新、底部面板和浮动工具栏已接入。后三种只观察视口中的实际位移，不把缩放中心变化记成手势消费。[用法与回退](../src/Material3Expressive/Components/AppBar/README.md#验证边界) · [扩展契约](../modules/SmoothScroll.Avalonia/README.md#滚动参与者与缩放本轮授权)
- **搜索顶栏**：Scaffold 选择实际呈现的顶栏。`AppBarScrollScope.SearchScrollBehavior` 复用相同连接和物理正文，但搜索状态以 DIP 表示，按整笔 pre 消费、reverse post 剩余量和 contentOffset 生命周期计算。本轮授权将搜索的正文松手接入同一个 post-fling。正文先完成自己的衰减，搜索的自定义 fling 只处理余速。自定义 snap 在窗口时钟执行，合成端仍仅接收 spring。[搜索栏用法](../src/Material3Expressive/Components/SearchBar/README.md)

---

<a id="19-tween--bezier-精度历史保留与固定算法补齐"></a>

## 19. Tween、Bezier 与 Float 弹簧的精度

`CubicBezierEasing` 按固定两端的 `Easing.kt`、`Bezier.kt` 求根，保留 fastCbrt、1 ULP 的输入平移与垂直极值限制。使用内置 FloatConverter 时，`TweenSpec<float>` 保留 Float 纳秒比例、加权 lerp 和速度差分。`SpringSpec<float>` 按 `FloatAnimationSpec.kt`、`SpringSimulation.kt` 以 Float 做参数与位移运算，采样时间截为整毫秒，解析解用 Double 求值后输出 Float。

Avalonia 几何和自定义转换器可以依赖 Double 精度。`TweenSpec<double>`、Double 弹簧及其他向量转换器保留各自的插值和时间精度。已有公开签名和控制点相等性继续适用。依赖旧实现精确数值或亚毫秒 Float 弹簧行为的快照需重新核对。测量仍精确比较原始数值。

`RippleAnimation` 的公开坐标、边界和半径均为 DIP。控制器提供实际 density，波纹在物理像素中用 Float 计算距离、半径和中心，再换回 DIP 绘制。首绘锁定和 Switch 跟随中心的范围见 §13。验证入口为 `animation-tween`、`animation-spring`、`chip` 的动态形变和 `ripple`。[曲线回归](../modules/ComposeAnimation/ComposeAnimation.Test/EasingsTest.cs) · [波纹采样](../tests/VisualParity/Material3Expressive.Parity/Cases/RippleCases.cs)

---

## 20. 阴影坐标接入与固定原生曲线分支

固定 Skiko `0.152.0-alpha02` 的非 Ganesh 阴影细分器对曲线采用控制点和终点折线。路径坐标会影响轮廓分类、inset 和退回 blur 的条件。`ComposeShadowRenderer.Draw` 接收 DIP，在 renderer 内生成物理像素轮廓，并仅从当前变换矩阵中抵消 density。调用方自行预乘 density 会重复缩放。

本轮授权保留局部 DIP 边界和原最小边距。固定 Core 的窗口光源会随容器尺寸更新，Avalonia 可以复用未改变尺寸的子树。高 1800 DIP 的窗口撤掉底部 6 DIP 阴影后，原先固定四倍边距之外仍读到灰度 238。父级缩小到四分之一时也残留 252。现在由 [阴影模块](../modules/MaterialSkiaShadow/README.md#retained-shadow-bounds) 根据点光投影、模糊和逆变换扩展重绘范围。Surface 在正阴影高度期间订阅环境变化，独立绘制者可用 `ComposeShadowRenderer.ObserveViewport(owner)` 或继续自行刷新。仅在合成线程变化的矩阵不能由 UI 侧观测，单独验证。可回退对应批次恢复固定边距和原失效策略，不改变采样与着色。

本轮授权把 [ComposeShadowContract](../modules/MaterialSkiaShadow/ComposeShadowContract.cs) 的坐标、密度和高度换算提前到绘制记录。旧实现会用未验证的数值计算重绘范围，且 double 高度乘密度后可能溢出 float。保留 Skiko 的物理光源、着色和继承透明度顺序。调用方原来捕获超大视口的 OverflowException 时改捕获 ArgumentOutOfRangeException。范围及回退见[模块迁移](../modules/MaterialSkiaShadow/README.md#recording-and-numeric-inputs)。

[`surface` 的阴影用例](../tests/VisualParity/Material3Expressive.Parity/Cases/SurfaceCases.cs)检查 Surface 与 FAB 风格轮廓的实际阴影。[NativeShadowTests](../tests/VisualParity/reference/src/test/kotlin/NativeShadowTests.kt) 独立调用固定 Skiko，验证二次曲线与控制点折线、圆形 ambient 与 blur fallback 的像素。这些控件用例的证据适用于 Windows raster。另有 [Windows OpenGL 离屏对照](../modules/MaterialSkiaShadow/README.md#validation-boundary)，8 对阴影逐字节相等。其他驱动、图形后端和最终窗口合成仍需独立验证。依赖旧阴影外观的应用应重新核对截图。

---

<a id="文字样式基于原生继承"></a>

## 21. 文字样式基于原生继承

维护者批准 `MaterialText.Style` 使用 Avalonia 原生属性继承。控件只为当前样式中有值的字段建立 Style 优先级绑定，字段清空时撤销对应绑定。内容经过 ContentPresenter 时继续按原生继承父级传递。传入完整角色样式可替换一组字段。优先级、动态恢复和实际 Button/Rail 模板见[排版说明](../src/Material3Expressive/Foundation/Typography/README.md)与[排版回归](../tests/Material3Expressive.Tests/TypographyTests.cs)。

---

## 22. ComposeAnimation 的动画属性贡献

- **状态**：生效中
- **决定方案**：动效引擎驱动 Avalonia 属性时，采样必须以动画优先级贡献，严禁使用普通属性赋值。沿用单向采样绑定与独立撤销机制，释放后恢复底层绑定、样式或本地值，不覆盖原有属性源。
- **原因与动机**：普通赋值无法在动画结束后正确恢复控件先前的样式或绑定值，破坏了 Avalonia 属性系统的优先级覆盖契约。
- **适用范围与影响**：所有依赖动效引擎驱动属性的组件动画。
- **确认依据**：2026-10-14 维护者明确拒绝使用普通赋值，并确认必须采用动画优先级贡献形式。
- 源与目标类型不同时，`BindAnimatedValue` 的纯投影重载在同一次采样中将 Float 转为 double 或 Transform。SnackbarHost、ChipIconSlot 和 FloatingToolbar 随作用域释放动画贡献后，重新显示底层的最新值。

---

## 23. AnimatedVisibility 的协作式布局与状态所有权

- **状态**：生效中
- **决定方案**：显隐过渡状态由各效果宿主持有，模板布局仅负责连接并应用；模板替换时保留动效。可见性节点直接加入祖先作用域，目标隐藏时外层保持零占位，内部退出内容的完整几何予以保留。
- **原因与动机**：避免退出期间的实际收缩尺寸污染共享元素的最终目标，同时保留已有隐藏测量契约与动画中断连续性。
- **适用范围与影响**：可见性容器与相关过渡效果。
- **确认依据**：2026-10-16 维护者确认类型与调用顺序方案并要求实施。
- `AnimatedContent` 的 ContentSlotPanel 和 ContentViewport 以逻辑 LTR 坐标计算 Start/End，再由 Avalonia 镜像到 RTL。这保持了固定 Core `AnimatedContent.kt` 的逻辑对齐，适用于尺寸不同的进出槽。
- `AnimatedVisibility` 的效果层按 `EnterExitTransition.kt` 使用物理 offset 和 scale pivot，因此模板将动画层固定为 LTR，内容 presenter 单独继承宿主 FlowDirection。这保留了内容排版方向和退出几何。方向回归需读取实际 TransformToVisual，单看 Bounds 无法检出重复镜像。

---

## 24. 自定义内容的显式文字基线

固定两端 `Snackbar.kt` 与 `Tooltip.kt` 按内容的实际文字基线确定间距。Snackbar 与 RichTooltip 共用 `MaterialTextBaseline` 读取器，优先读取显式 First/Last，也识别原生 BaselineOffset、TextBlock 行和 ContentPresenter。自定义内容根可发布相对顶边的首末基线；消费者加入 Margin。清除覆盖恢复自动读取，变化时即使尺寸相同也须重新测量。

`BadgedBox` 知道自己放置锚点的位置，按 `Badge.kt` 转发锚点的文字基线、排除徽标，支持固定高度居中、嵌套和替换内容。缺少基线时沿组件各自的上游分支处理。[基线组合回归](../tests/Material3Expressive.Tests/TextBaselineIntegrationTests.cs)


**本轮授权的组合内容决定。** 以前因测量时无法推断自定义容器的排列而依靠显式值，
Catalog 也为普通的 Grid 手写了布局回调。固定两端 `AlignmentLine.kt` 定义首基线取最小、末基线取最大。
现在只观察被读取的组合内容根，按 Panel、Decorator、UserControl 中可见且已排列的子项实际位置合并。
首次排列或位置变化使结果改变时才通知祖先。脱离视觉树释放监听，明确给出的基线和组件自己的提供者优先。
对已注册内容呈现器的 ContentControl 只取实际内容，避免取到装饰文字或手算按钮内部留白。
原生 BaselineOffset 的非继承变更也更新消费者，以免同尺寸下旧的行位置滞留。
首测必须同步给出时继续用显式值。回退可恢复槽根的直接发布，详见[用法](../src/Material3Expressive/Foundation/Typography/README.md#自定义内容的文字基线)。

`badge-baseline.*.composite` 的 32 次采样中 28 次几何全等，像素全等或在原容差内。
清空锚点时，固定 `Badge.kt` 仍把未指定值放进映射；`LayoutNodeAlignmentLines.kt` 按坐标平移它。
4× 下首基线成了 −2147483520 px，提示正文或 Snackbar 动作高度降至 0。
本轮授权在合并前跳过缺失值，保留另一子项提供的 20 px 基线，另一槽维持 24 DIP。
保留两方向的四个差异样本。用显式锚点可避免进入此分支。

## 25. AnimatedState 的提交阶段与取消后重启

固定两端 `AnimateAsState.kt` 经 SideEffect 提交目标，`restartAnimation` 先取消旧 Job，清理速度与上一帧时间，再开始下一次 animateTo。保留这两个独立步骤才能重现反向轨迹。

- `AnimatedState` 默认使用 BeforeFrame 和 Continue。选择 AfterFrame 和 Restart 时，根帧末队列让旧动画完成本批采样，待取消清理后从新帧计时。导航栏／导轨及 CommandBar 的选择轨迹、搜索顶栏容器颜色和下拉箭头阈值透明度使用这一组合。下拉距离自身仍用可中断弹簧。
- 本轮授权将本地提交阶段扩展到 `AnimatedContent` 与 `Crossfade` 的 Content。与 `AnimatedVisibility` 共用 `FrameTarget<T>` 捕获与撤销规则，同一键的内容替换也按选定阶段提交。旧调用保持默认，迁移与回退见 [AnimatedContent](../modules/ComposeAnimation/docs/usage/components/animated-content.md)。
- `AnimatedVisibility.TargetCommitPhase` 只控制本地 Visible 请求。默认 BeforeFrame 即时提交，FloatingToolbar 显式使用 AfterFrame 合并本批请求，以对应 Core 布尔显隐组合的目标提交。显式 Source 仍拥有目标和时钟。帧末重入进入下一批，卸载或换源撤销排队的请求。
- 现有构造函数和工厂维持默认时序。原生 enabled 在非帧时刻可立即观察，Core 重组值按提交更新。两种读数在双端结果中分别保留。[导航选择回归](../tests/Material3Expressive.Tests/NavigationSelectionAnimationTests.cs) · [工具栏显隐回归](../tests/Material3Expressive.Tests/FloatingToolbarTransitionTests.cs)

## 26. 重组消费的动画值与帧提交 effect

固定两端的 FAB、Button、Card 和 Chip 在组合中读取高度，然后由 effect 提交目标。`BindFrameCommittedValue` 在根帧末队列捕获本批显示值，`ScheduleFrameCommit` 随后执行配置 effect。effect 可以立即改变运行时值，呈现值进入下一批。普通读取采样值的绘制路径继续使用 `BindAnimatedValue`。

本轮授权明确同一时钟、同一阶段、同批 effect 的登记顺序。固定两端的
`RememberEventDispatcher` 按加入顺序分发 side effect。本地曾用集合去重，撤销首项后复用空位，会让换源后登记的悬停先于换源执行，丢失输入。
改为有序去重，取消中间项需要移动后续项。跨时钟不承诺顺序。回退时先将有依赖的操作合并到同一回调，或等下个已提交帧再发送输入，再恢复旧集合。

首值立即呈现，重入留到下一批。释放作用域或句柄撤销待提交项并恢复底层属性。单个投影失败只撤销该项并报告错误，同批其余绑定和 effect 继续。提交时机独立于布局和渲染完成。

各组件保留高度目标的选择与取消顺序。Button 取消并等待旧 effect，Card 由目标高度反推状态，Chip 成功完成后更新 lastInteraction。公开 double 配置在组件内按 Float Dp 求值。FAB 的换源时序见[组件内部说明](../src/Material3Expressive/Components/FloatingActionButton/INTERNALS.md)。绑定顺序、重入、取消和异常见[帧提交测试](../modules/ComposeAnimation/ComposeAnimation.Test/FrameCommittedBindingTest.cs)。

## 27. Tooltip 并集轮廓与路径阴影入口

Tooltip 的容器与箭头取路径并集，再通过内部 `MaterialSurface.SetContainerGeometry` 共用于背景、内容裁剪和阴影。`ComposeShadowShape.FromPath` 在调用点复制路径命令和 conic 权重，调用方随后可释放原 SKPath。该入口适用于无独立描边、波纹或焦点环的呈现；共享 Surface 的形状管线见 §35。

阴影依据固定 Skia `1f14f1166a847cb0e148f981600bf1e3e6ca6e46` 的 SkShadowTessellator。非 Ganesh 三次曲线分支使用两个控制点和终点形成多边形，spot clip 在 t=5/16、11/16 取样。背景及裁剪保留原曲线。第二个 Move 会令细分失败，多轮廓需整体回退 blur，分别画阴影会改变重叠区域。透视不在支持范围。箭头尺寸、形状与定位见 [Tooltip 契约](../src/Material3Expressive/Components/Tooltip/INTERNALS.md)。

## 28. ExposedDropdownMenu 的字段焦点与同窗口弹层

固定 Core 的 Popup 有独立 focus owner，菜单导航期间父场景仍保留原 FocusInteraction。Avalonia 同窗口 overlay 与字段共享 FocusManager，字段的装饰焦点需与原生键盘焦点分别维护。

- **决定**：容器在可聚焦菜单存活期间，通过内部 TextFieldThemeDefaults.RetainPopupFocus 保留字段已有的 native FocusInteraction。它不合成新的 Focus，也不阻止实际键盘焦点转入菜单。模式切换先保留交互再移动焦点；关闭后等原生焦点恢复完成再释放保留标记，避免无意义的 Unfocus/Focus 对。
- **范围与清理**：仅 ExposedDropdownMenuBox 内标记为 primary 的 TextBox；禁用、换源、模板卸载仍按 TextField 原有配对清理，容器卸载/移除锚点清除标记。外部 source 不被替换，普通 TextBox、原生 ComboBox 和其他 Popup 不自动采用此策略。没有公共焦点协议或破坏性 API 迁移。

- 嵌套菜单的返回顺序沿用固定 Core。活动模态先向其内的 ExposedDropdownMenuBox 递交窗口返回，最上层菜单先处理。可编辑锚点保留键盘焦点并可消费 Escape。实现复用现有 Popup 层次和关闭请求。见[组件内部说明](../src/Material3Expressive/Components/ExposedDropdownMenu/INTERNALS.md)。

- 停靠、gap 和全屏搜索只为真正聚焦且与弹层共享 State 的输入保留 FocusInteraction。归还焦点后释放保留标记，输入控件识别这次恢复以避免再次展开。按 `SearchBar.kt`，指针收起后等待 100 ms 清焦，键盘收起保留焦点。[搜索栏内部说明](../src/Material3Expressive/Components/SearchBar/INTERNALS.md)

## 29. Carousel 路径描边

- 固定两端的 MultiAspectCarousel.MaskShape 即使接受圆角也生成 Outline.Generic。`Border.kt` 的该分支使用离屏双宽描边，稍微放大反向路径并清除外侧笔画。
- **决定**：SurfaceOutline 增加内部显式 UsePathOutline，复用 Foundation/Rendering/PathBorderMask 生成物理像素 alpha 遮罩，纯色描边按上游方式着色并直接裁取位图，其他画笔通过 opacity mask 绘制。保留 BorderCache 对原始布局尺寸与路径尺寸的不同处理，缩小时复用较大缓冲区；缓存键包含实际/原始尺寸、圆角、描边、density、颜色和填充模式，卸载释放位图。PathLayoutSize 保留原始布局尺寸对描边上限的影响。
- 两类 Carousel 都以完整项目布局盒和平移后的遮罩计算描边，支持 CornerRadius 和显式 ShapePath。颜色与画笔透明度只施加一次。复杂画笔及第三方后端仍需专项验证。[Carousel 契约与用例](../src/Material3Expressive/Components/Carousel/INTERNALS.md)


## 30. Pager 组件的吸附动画复用

ScrollField 和 Carousel 共用固定 Foundation SnapFlingBehavior 的 approach → snap 流程。`Foundation/Input/SnapFling.cs` 管理消费回调、衰减与吸附选择、速度和取消。组件各自拥有页面定位与吸附参数。ScrollField 使用整数可见阈值并观察 remaining distance 更新目标页，Carousel 使用 Float 规格和自己的模式选择。

## 31. 取消后立即重启动画的帧请求

FrameClock 只在有等待者时请求帧。当最后一个等待者取消且旧帧源任务已取消时，新注册可同步启动下一次请求。代次检查阻止旧 continuation 清空新状态；取消回调可能注册新的等待者，因此清理前须再次检查队列。仍在等待的帧源只接受一次请求。

帧投递及后台取消通过创建时所属的 UI Dispatcher 进行，每批依原优先级投递一次。Avalonia 12.1.5 在会话拆卸后首次读取全局 Dispatcher 时可能创建新实例，迟到的旧帧完成不能在后台线程做这项查询。[帧时钟回归](../modules/ComposeAnimation/ComposeAnimation.Test/FrameClockTest.cs)

## 32. 共享时钟直接推进与显式停止结果

- **依据**：维护者确认共享时钟直接推进动画，Task 等待运行结果。正常替换或卸载在调试器附加时也频繁发生，用状态返回可以避免逐帧处理 first-chance 取消异常。
- **决定**：Animatable、SuspendAnimation、Transition 和 InfiniteTransition 以可复用回调注册进入已有 FrameClock 批次。保留单源请求、单次 dispatcher hop、注册顺序、帧前/帧末提交与闲置零请求；不以每帧 Task/WhenAny 或固定 16ms Delay 驱动动画。一次性帧提交返回可内联恢复的 ValueTask<bool>；普通计时和信号等待返回 bool，竞争只发生在等待开始时。
- **结果与异常**：动画结果增加 Interrupted（替换/Stop/拒绝）、Canceled（调用方）、ScopeEnded。Snap 和 seek 返回 bool。真实采样、转换、帧源、用户回调和清理错误保留；无关 OCE 仍是故障，采样和清理同时失败时保留两个错误。兼容入口 NextFrameAsync 及未提供 interruptedResult 的通用 MutatorMutex 业务调用仍保留原取消契约，不在内部动画热路径使用。
- A replacement claims its priority before calling cancellation listeners. A listener that requests another run competes with that replacement. An accepted request or explicit stop during spec construction retires the older request before it can acquire the animation state.
- **顺序与上游边界**：停止先撤销后续采样，当前回调退出后清理，再释放互斥区、允许替换运行采样。保持起始时间、速度快照、播放倍率、弹簧/衰减算法、边界钳制和时钟批次；保留 TimePicker 的 100ms 选择等待。组件后续步骤显式检查停止，避免已卸载或被替换的旧操作继续切换、吸附或发布完成。这是 C# 异步控制流适配，不修改固定 Compose 动画参数或视觉目标。
- **迁移**：`var result = await value.AnimateToAsync(scope, target, cancellationToken: ct); if (result.EndReason != AnimationEndReason.Finished) return;`。按场景单独处理 BoundReached。不能再用 Task.IsCanceled 判断动画替换；ScrollField 的公开滚动入口返回 bool，Tooltip 的 ShowAsync 停止返回 false。新增结果签名需要调用方重新编译。

## 33. Pager 组件的桌面滚轮算法复用

- 本轮授权将 ScrollField、经典 Carousel、月条与日期纵列的输入路由、批量接收、等待和取消统一到 [ScrollInput](../src/Material3Expressive/Foundation/Input/ScrollInput.cs) 和 [NonTouchMotion](../src/Material3Expressive/Foundation/Input/NonTouchMotion.cs)。依据固定 Core 的 `MouseWheelScrollingLogic.kt`、`NonTouchScrollingLogic.kt` 和 `DesktopScrollable.desktop.kt`。空闲时后代优先，连续滚动时隧道路由优先。合计不足半个物理像素的首批输入不打断现有运动。差分速度、6 DIP 即时位移、最长 100 ms 线性动画与 50 ms 结束等待由同一处维护。移动和释放仍使用控件自己的状态机。
- 过去 `PointerWheelEventArgs` 缺少 AWT 元数据，统一按每格一单位计算。核对固定 Avalonia 的 Win32 入口，事件只提供了折算为格数的 Delta。[JDK 25.0.2 的 AWT](https://github.com/openjdk/jdk25u/blob/jdk-25.0.2%2B10/src/java.desktop/windows/native/libawt/windows/awt_Component.cpp#L2407-L2434) 在输入时读取系统行数、字符数或整页设置。本轮授权在原生 HWND 上同样用 [SystemParametersInfoW](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-systemparametersinfow) 读取，不更改系统设置。无元数据或读取失败时维持原值。换算后两轴绝对值相同时归纵轴。Windows 自由滚动默认平滑，其他平台可提供同符号的整数格数，以 0.001 的阈值比较精确量。平滑选择由一次输入序列的首事件决定。
- [MaterialScrollInput](../src/Material3Expressive/Foundation/Input/MaterialScrollInput.cs) 接受按事件提供设置的函数，可在祖先统一设置。返回 null 沿用平台。原生 Windows 应用若需回退到每格一单位，调用 `MaterialScrollInput.SetWheelSettingsProvider(window, _ => new WheelScrollSettings())`。自定义宿主用 `new WheelScrollSettings(Amount: 1, ByPage: true, Smooth: false)` 立即滚动整页。此设置只影响上述四类接收方。
- **影响**：Carousel 的三种 TargetedFlingBehavior 均在滚轮结束后接入现有吸附/衰减。键盘 PageUp/PageDown 则按固定 AndroidX/Core ScrollableNode 即时消费一个视口，不混用 fling。现有触摸、程序导航与辅助技术入口保持各自语义。

## 35. Surface 与 Card 的显式路径形状

维护者确认按固定的 `Surface.kt`、`Card.kt` 等形状入口共享轮廓能力。Surface 统一生成轮廓，让背景、内容裁剪、阴影、均匀边框和交互反馈使用同一快照。独立的 Tooltip 并集轮廓和 Carousel 描边入口继续遵循 §27、§29。

- `MaterialShape.CreateOutline(size, layoutDirection, density)` 返回闭合的物理 DIP 路径。逻辑切角和圆角支持绝对 DIP 或短边百分比，按当前尺寸、密度和方向解析；实际 1000 DIP 与旧 `CornerRadius` 的 Full 约定分别处理。`RoundedPolygonShape` 随尺寸独立缩放两轴，保留源多边形的物理方向。Surface 在轮廓消费点抵消 RTL 镜像，子内容继续使用原生布局方向。
- Shape 为空时沿用 `CornerRadius`。已知圆角走 RoundRect 分支，其他显式路径只接受均匀描边。通用描边沿用 §29 的 doubled stroke、逆路径 Clear 与整数缓存；焦点环执行 inset Clear（含零宽 hairline），按固定 ripple 的单一可重录图层回放两次最终外环。独立 Surface 焦点指示位于裁剪外，ListItem 的单一 ripple 位于裁剪内。形状、尺寸、方向或挂载点改变时重新求值，卸载时释放订阅与缓存。
- 各组件继续拥有自己的状态、动画和 indication 身份。Button、IconButton、ToggleButton、SplitButton、ListItem 与 Menu 的角形动画使用值快照；同族逐角插值，各自支持的异族按固定 `Interpolatable.lerp` 在中点切换，任意路径按实例身份切换。SplitButton 的 pressed 回退到 rest，选中层按当前轮廓绘制；SegmentedButton 只向形状计算传递逻辑方向，保留内容的物理放置。Chip 的显式 Shape 覆盖选择形变，清除后恢复。DragHandle 的三态切换保留当前 ripple/hover；ListItem 自己管理 indication。
- **本轮授权补充负半径边界。** 原来先计算弹簧再按短边缩放，和上游相同地假定插值结果非负。两端合法的 152→7 DIP 会越过零。固定 Core 在 144 ms 拒绝负值，本地圆角和切角却把 −1.521 DIP 交给轮廓。现在两条路径共用 [CornerShape.FitSide](../src/Material3Expressive/Foundation/Interaction/CornerShape.cs)，生成轮廓时把负角归零后再按短边等比缩小同侧两角。原始进度、速度、中途反向和公开属性不变。若上游改变此边界，复查 [ToggleButton 复现](../src/Material3Expressive/Components/ToggleButton/INTERNALS.md#一致性边界)，回退只需去掉两处非负限制。
- 形状接在拥有容器的控件上。DropdownMenu（含 Exposed）、Group 和专用菜单项分别拥有容器、组状态及项目状态形状。Snackbar 的槽和 Data 入口、普通及 Extended FAB、FloatingToolbar 及其配套 FAB、AlertDialog 和日期/时间 Dialog 均把形状交给各自的 Surface；BasicAlertDialog 由调用方组合。内置下拉刷新指示器的继承形状、Baseline 菜单项的形状是本地便利入口。普通 FAB 的 Shape 不扩展到 Toggle FAB 或 FAB 菜单项。
- RTL 键盘首次触发时，固定 Core 的起点为物理零点。尚无指针位置且未自定义位置映射时，指示层从本地右上角映射回 owner；已有指针的中心与导航项映射各自生效。Snackbar 退出层只在 opacity 正常完成且未取消时移除，宽槽按逻辑起点对齐。IconButton 的非空 `Content` 或 `ContentTemplate` 优先于 `Symbol`，依赖旧图标显示的调用方应清除这两个值。

共享轮廓的回归入口见 [MaterialShapeTests](../tests/Material3Expressive.Tests/MaterialShapeTests.cs) 和 VisualParity 的 `material-shape`。组件形状、输入与状态的范围分别见 [Surface](../src/Material3Expressive/Components/Surface/INTERNALS.md)、[ListItem](../src/Material3Expressive/Components/ListItem/INTERNALS.md) 和 [Menu](../src/Material3Expressive/Components/Menu/INTERNALS.md)。

## 36. 组件横向排列能力

固定 Foundation `Arrangement.kt` 的 Horizontal 算法由 `MaterialHorizontalArrangement` 表达。不可变排列对象同时提供 DIP 间距和排列策略；`Arrange` 接收密度、整数物理总宽和子项宽、FlowDirection，写入物理左坐标。内置与 Absolute 排列保留整数量化、反向遍历、单项及溢出规则；SpacedBy 支持负间距、逐项截断与组对齐。组件负责测量和抵消原生镜像，自定义算法由调用方负责。[排列回归](../tests/Material3Expressive.Tests/HorizontalArrangementTests.cs)

Chip 的旧枚举改为 Foundation 中的同名共享成员，原有六种 XAML 字符串仍有效。独立菜单的 Expressive/Checkable/Selectable 项及原生 Expressive MenuItem 的主内容行可设置排列，null 保留各自默认间距；尾槽内部、Baseline 和 MenuBar 仍使用自己的布局。

<a id="buttongroup-arrangement-迁移2026-11-09"></a>

### ButtonGroup Arrangement 迁移

旧枚举、`Spacing`、`SpacingAlignment` 合并为一个排列对象，间距同时参与权重和溢出计算。
默认 `SpacedBy(12)` 通过 `Comp.ButtonGroup.HorizontalArrangement` 提供；覆盖原 Spacing Token 的调用方也须提供完整对象。ConnectedButtonGroup 保留独立的 Spacing。[ButtonGroup 用法](../src/Material3Expressive/Components/ButtonGroup/README.md)

<a id="bottomappbar-arrangement-迁移2026-11-09"></a>

### BottomAppBar Arrangement 迁移

固定 `AppBar.kt` 的 FlexibleBottomAppBar 接受任意 Horizontal。`BottomAppBar.HorizontalArrangement` 及两个排列 Token 使用共享类型，原 `AppBarArrangement` 的常量改用同名共享成员，独立 Spacing 改为 SpacedBy。保留 Start/SpaceBetween 默认值以及原有槽与滚动职责；该能力仅覆盖横向排列。[AppBar 用法](../src/Material3Expressive/Components/AppBar/README.md)

## 37. 色调高度环境

固定 `ColorScheme.kt` 的 `LocalTonalElevationEnabled` 默认开启。对应的继承附加属性 `MaterialTonalElevation.IsEnabled` 控制子树中 MaterialSurface 的色调着色。累计高度和阴影各自计算，后代显式启用着色时使用完整累计高度。内部非 Surface 容器的门控优先于环境开关。[色调高度回归](../tests/Material3Expressive.Tests/TonalElevationEnvironmentTests.cs)

## 38. 物理 Insets 并集与自动留白容器

固定 Foundation `WindowInsetsPadding.kt` 以实际布局祖先决定消费。沿用 §4 的继承与重挂机制，同一元素先将逻辑 `ConsumePadding` 相加，再与物理 `ConsumeInsets` 逐边取并集。`MaterialWindowInsetsPadding` 使用剩余物理 Insets 布局，再向子树发布消费量。调用方传入完整的 Insets。系统读数的默认来源见 §72。[共享留白回归](../tests/Material3Expressive.Tests/WindowInsetsPaddingTests.cs)

- NavigationBar、ShortNavigationBar、NavigationRail 与普通 WideNavigationRail 在内容作用域发布消费，模板负责布局。底部 AppBar 的 Actions/FAB/CustomContent 继承容器消费。双行顶栏依照 `AppBar.kt` 分别发布上行四边和下行左右的消费；内容根按 §73 跟随实际呈现行，保留自己的 add/union。[导航回归](../tests/Material3Expressive.Tests/NavigationInsetsTests.cs) · [顶栏回归](../tests/Material3Expressive.Tests/TopAppBarInsetsTests.cs)
- ModalWideNavigationRail 的 inline 内容继承声明祖先；固定 Core 的 Dialog 在独立 SceneLayer 内，弹层根消费从零开始，重放 owner 自己的 add/union。Header 与移动的项目绑定到实际呈现作用域，移出或卸载时解绑。其他属性继承和状态身份保留。[ModalRailInsetsTests](../tests/Material3Expressive.Tests/ModalRailInsetsTests.cs)
- 三种 DrawerSheet 均保留请求的 `WindowInsets`，按剩余量布局。固定 `NavigationDrawer.kt` 在原内容树中绘制 ModalNavigationDrawer，Sheet 继承声明祖先已消费的 Insets。[NavigationDrawerInsetsTests](../tests/Material3Expressive.Tests/NavigationDrawerInsetsTests.cs)

## 39. 物理滚动共享参与与异步释放

一个物理视口由内部 `MaterialScrollCoordinator` 管理。pre 位移沿视觉祖先由外向内执行，正文后 post 由内向外执行，各层只看剩余量。AppBar 管理范围和合成输出，其他组件分别拥有自己的状态与算法，单个参与者注册或移除时保留其余参与者。[参与顺序回归](../tests/Material3Expressive.Tests/MaterialScrollCoordinatorTests.cs)

- 同一轮释放贯穿 pre-fling、正文惯性和 post-fling。先在 UI 上按序送达之前的位移，再等待 pre 消费速度，正文以余量启动惯性。碰边或自然衰减后排空最后的位移，再由内向外发出 `postFling(consumed, available, cancellationToken)`。consumed 只累计正文和更内层 post 的速度，各层完成后才进入 idle/settling。合成线程不等待 UI。新输入、取消、重配或卸载使旧事务失效；非法消费或异常由 UI 的 `ScrollReleaseFailed` 报告，无订阅者时重新抛出。原两参数重载及无消费者的直接路径继续可用。[SmoothScroll 的接口、来源及包迁移](../modules/SmoothScroll.Avalonia/README.md)
- PullToRefresh 只自动接入唯一纵向物理视口，也支持显式策略。两种入口共用固定 `PullToRefresh.kt` 的 Float 像素距离、0.5 倍率、张力和严格越阈值规则。协议边界以 Double 钳制舍入误差，整笔消费返回原 Double 值。状态替换保留累积距离，取消旧本地操作；旧代次回调不能写入新状态。BottomSheet 用 post-fling 的实际余速吸附。FloatingToolbar 在与正文最近的共同视觉祖先处观察累计消费，用可用速度吸附，自身不消费位移。[释放生命周期](../tests/Material3Expressive.Tests/PullToRefreshReleaseLifetimeTests.cs) · [面板与正文滚动](../tests/Material3Expressive.Tests/BottomSheetScrollTests.cs)
- 纵向 touch/pen 采用固定 Core 的 18 DIP slop，首笔越阈值后投递剩余位移。本轮授权将原由刷新、面板及工具栏各自设置的阈值交给共享正文连接。单独连接应用栏时旧策略漏掉 24 DIP 初次移动的 6 DIP 余量。显式本地值优先，需恢复平台阈值可在 presenter 上设置本地值 `VerticalTouchSlop = null`。最后一个连接断开时恢复原属性来源。已开始的拖动丢失捕获时，有异步释放消费者的视口按零速度释放，对应 Core `processDragCancel`。普通滚轮按固定 Core 的默认行为跳过 pre-fling，原生滚轮惯性沿用 §18 的桌面适配。
- 视口可能随面板移动。模块保留根坐标，每笔输入把前后位置投影到同一当前局部空间计算拖动量。连接了 Material 协调器的纵向手势按原始根坐标估速。未提供估速器时沿用 SmoothScroll 的累计位移。依照固定 Core 的释放边界，UP 不入样本，末次 MOVE 距释放超过 40 ms 时速度清零；使用共享正文时的估速见 [§78](#78-绝对位置的速度估算本轮授权)。正文惯性原先沿用 SmoothScroll 指数衰减，纵向拖动范围由 [§50](#50-嵌套正文的纵向释放) 修订。

## 40. 应用默认排版使用自动行高

非 Popup 的 TopLevel 从 BodyLarge 派生样式并设置 `LineHeight=NaN`。Avalonia 的固定行高会在仅增大 FontSize 时裁剪字形；自动值使用字体度量，其余字段继续跟随角色资源更新。固定 AndroidX `MaterialTheme.kt` 提供完整 bodyLarge，`Text.kt` 单独覆盖字号时保留样式行高。维护者确认此桌面适配，默认段落高度可以偏离 BodyLarge 的 24 DIP。

显式角色、组件排版和祖先固定行高继续生效。在这些环境中放大字号时，可同步设置行高或选择自动值；父容器的高度约束仍然有效。[排版说明](../src/Material3Expressive/Foundation/Typography/README.md) · [排版回归](../tests/Material3Expressive.Tests/TypographyTests.cs)

## 41. MaterialResource 复用子源的原始值

同一主题的控件会反复读取相同的 Token，缓存子源的命中值可避免重复遍历和颜色角色求值。
每个 `MaterialResource` 在首次成功读取时创建缓存，以 Token 和主题变体的实例为键。只记录命中，原样保存字面值、引用或派生描述。消费端继续从自身位置逐跳解析，因此祖先可以覆盖引用链中的任一键。

可变 `ITokenSource` 在提供的键或值发生变化后发出 `Changed`。收到通知或子源集合增删、替换、重排时，资源实例先清空全部条目，再广播资源变化，以便订阅者立即读到新值。

## 42. Compact 布局密度预设

`CompactDensityTokenSource` 由调用方显式加入 `MaterialResource`，
提供固定 Compose 基线以外的布局选项。它按资源作用域覆盖已有组件键，适用于明暗主题。
该预设缩减字段和列表项的高度与留白、小型 Button 和 ToggleButton 的视觉尺寸，以及 AlertDialog 内容留白。
字体排版和按钮的最小交互布局保持 Standard 值。

Compact 以组件键表达布局职责。Standard 通过 `TokenRef` 保留原有局部覆写关系，引用链中的每一跳从消费控件的资源作用域查找。TextField、ComboBox 闭合字段、NumericUpDown 和 ButtonSpinner 复用字段键。

维护者允许桌面显式选择 Compact 时减少弹层选项行的交互占位。默认 Expressive ComboBox 和 AutoCompleteBox 建议行使用各自的 40 DIP 下限。Vertical／Expressive 菜单和 CommandBar 溢出命令共享纵向交互下限 44 DIP。MenuBar 的最小宽度和交互高度仍读取原有 Menu 键，其视觉高度键在 Standard 引用 `Comp.ButtonSmall.ContainerHeight`，在 Compact 取 40 DIP。

GroupBox、浮动工具栏、CommandBar 主栏分隔符和导航栏位通过容器留白收紧布局。维护者选择保留树标题和表格数据行的可点高度，以及原生日期／时间选择器闭合按钮的 56 DIP 下限。[组件与变体覆盖表](COMPACT_DENSITY.md)

## 43. 状态式文本输入的输出区段样式

维护者批准 Filled、Outlined 及 Search 在 `OutputTransformation` 内共用 `TextFieldBuffer.AddStyle(TextFieldSpanStyle style, int start, int end)`。支持可空字重与纯色前景，区段使用显示文本的 UTF-16 下标。在输出回调中添加的样式只属于本次格式化结果。

本轮授权扩展到 `TextFieldState.Edit` 和普通状态框的输入过滤器。旧限制保护了临时输出，但固定 Foundation 两仓均启用字符样式，且桌面制品实测可保存恢复。
当前草稿保存源区间，历史按固定桌面继续重放文字与选区。密码提案仍禁止样式，避免改变揭示判据。
本轮授权将同一规则用于段落样式。采用 `AddParagraphStyle` 避免与简写字符样式重载歧义。
编辑后产生的部分交叉区间只在排版时分片，避免丢失草稿或引发参考端的异常。
见[段落边界与布局](../src/Material3Expressive/Components/TextField/INTERNALS.md#段落边界与布局本轮授权)。
旧快照默认无样式，降级应用应保留含新字段的原件。详见[状态与回退](../src/Material3Expressive/Components/TextField/INTERNALS.md#草稿字符样式本轮授权)。

带有效区段的转换按源选区复制和剪切，并向自动化 Value 提供源文本。既有无样式转换继续导出显示值。固定桌面 Core 的复制取显示选区，项目选择使带样式的预订编号可直接用于应用绑定、剪贴板和自动化。边界规则与上下游依据见 [TextField 的实现记录](../src/Material3Expressive/Components/TextField/INTERNALS.md#输出转换的字符样式)。

## 44. 无限效果与无限帧的策略入口

本轮授权决定。固定 UI `InfiniteAnimationPolicy.kt`、动画核心 `SuspendAnimation.kt` 及
`InfiniteTransition.kt` 拦截无限帧，Material3 `LoadingIndicator.kt` 还拦截两条任务的启动。
原先只用 DurationScale 无法同时跳过形变、普通延时和旋转。策略在 AnimationScope 上配置和继承，FrameScope 只供运行时读取生效选项，
可异步观察、推迟或跳过操作。有策略时才为帧使用可等待入口，默认保留 §32 的直接采样。
初版在 FrameScope 增加了设置器与执行方法，公开成员回归暴露了这项越界。只有宿主配置策略，效果与取帧共用 SuspendAnimation 的执行入口。
不配置策略即可沿用原行为。签名、取消和用法见[动画模块](../modules/ComposeAnimation/docs/usage/animation-scope.md#拦截无限动画)。

## 45. 默认窗口动画环境按需建立

本轮授权决定。原先要求所有窗口在加载内容前初始化，避免默认时钟抢在注入时钟前启动。
应用的多个窗口都在重复这一调用，框架创建的文件选择器甚至需要模板探测缺少时钟的异常。
普通 TopLevel 首次 `Get` 或 `GetRoot` 现在按需创建唯一环境，弹层沿用所有者时钟。
显式注入、关闭后的取消、未挂载时拒绝取用、重复初始化报错均保留。可在加载内容前继续显式初始化，
依赖异常探测的调用方直接改为 `GetRoot`，见[接入说明](GETTING_STARTED.md#mainwindowaxamlcs)。

保留控件作用域按最近祖先继承倍率、策略和取消的契约。仅凭同窗口移动就取消父子关系，
会失去已配置的子树策略，且改变 Lookahead 和弹层生命周期。共享业务状态继续从窗口根创建独立子作用域。

## 46. 组件依赖与滚动宿主

本轮授权。原先为复用模板、手势和输入路径，较底层的组件会识别特定消费者。起点的程序集引用形成三组环，扩展一个消费者会同时改动提供方与使用方。固定上游中，按钮高度和点击反馈由各组件配置，Surface 绘制传入的高度。嵌套分发的接入点需要了解当前宿主的实际栏和正文。

- [Surface](../src/Material3Expressive/Components/Surface/INTERNALS.md) 读取宿主选定的配置属性，持有本次挂载的动画。普通按钮与 FAB 的高度算法保持独立。更具体的宿主声明优先，移除配置后恢复模板值。
- [Scaffold](../src/Material3Expressive/Components/Scaffold/INTERNALS.md) 组合应用栏、搜索栏和正文。栏的直接拖动只通过 `IAppBarDragScope` 中断、登记和清理。外层至内层预消费、正文、内层至外层后消费顺序不变。命名空间、公开类型和模板部件名不变。
- [TextField](../src/Material3Expressive/Components/TextField/INTERNALS.md) 使用编辑客户端和显示投影能力，密码框持有敏感状态和揭示策略。共享单行视口只读取排版所需的度量。

上述方向分别由组件本身提供，无需维护全局组件映射。公开接线不需迁移。需要回退时分别撤销对应批次，保留其行为回归。恢复旧的依赖方向会再次触发组件依赖检查。

## 47. 横向锚点拖动的输入归属

本轮授权重审抽屉因抢占子控件输入而暂停滑动的决定。此前消除行在按下的隧道阶段登记，
跳过已处理的单次移动后仍可能在下一次抢占，原生文本选区、滑块轨道和仅消费首次移动的后代都有失败复现。
固定 AndroidX 与 Core 的 `AnchoredDraggable.kt` 在主阶段处理拖动。Avalonia 的捕获、Handled 和
Thumb 的 DragStarted 各有独立语义。现在 `Foundation/Input/HorizontalDrag` 等子控件处理完按下后
再登记，只跟踪原指针，后代消费移动即退出候选。使用物理 X 与 LSQ2 速度，RTL 只反向一次。
松手或取消由拥有捕获的状态结算，程序操作先结束旧输入，不能让旧指针改写新状态。

组件单独决定按下共享和接管时机。消除行保留普通行按钮起拖，抽屉仅共享自身遮罩按下。
抽屉的兼容开关及回归入口见[抽屉](../src/Material3Expressive/Components/NavigationDrawer/INTERNALS.md#指针输入与生命周期)；
消除行的迁移见[用法](../src/Material3Expressive/Components/SwipeToDismissBox/README.md)。

## 48. 桌面语言选择和数字占位符

本轮授权。原来保留 SearchBar 和 BottomSheet 的 CultureInfo.Parent 规则是为兼容各自的旧行为。
固定 Core 的 Strings.skiko.kt 和 adaptive 同名入口均以 language 和 region 选表。
zh-Hant-HK 的父链遗漏 zh-HK，导致上述两个控件读英文而同屏菜单读中文。
现按[共享规则](ARCHITECTURE.md#桌面翻译)选一张完整译表，语言别名仅由 MaterialTranslations 处理。
原表的 id 与 in、he 与 iw 文本完全相同。保留组件分别维护键和翻译的边界。
匹配原英文名称的自动化脚本应改用稳定 AutomationId，或显式指定 Name。

固定译表 Lt.kt 的 TimePickerMinuteSuffix 只有 %d，桌面 formatString 仅替换带下标的参数。
本轮授权按实际分钟数朗读，例 `45 min.`。窗格补回反引号函数名对应的 as、in、is 各 15 条文案。
原调用不变，整组回退可撤销对应译表提交，不单独还原语言选择或别名数据。

## 49. Double 属性上的 Compose Float 弹簧

本轮授权决定。Avalonia 的 Crossfade 等入口接受 Double 规格，直接用默认 Double 求解会保留亚毫秒并改变中断时的速度。
以两端 `SpringCases` 和 [刷新图层探针](../tests/VisualParity/Material3Expressive.Parity/Cases/PullToRefreshCases.cs) 为依据，
可对源自 Compose Float 的属性使用 `ToAnimationSpec(useFloatPrecision: true)`。运行时通过
`SpringSpec<T>.UseFloatPrecision` 复用 FloatConverter 的计算，仍保留 SpringSpec 身份和中断规则。
按 Double 设计的现有入口保持原精度。删除显式选项即恢复原行为，不能用放宽测量精度代替。
动画运行时的停止结果不变。公开签名只返回 Task 的组件需转换停止状态，例如
[下拉刷新](../src/Material3Expressive/Components/PullToRefresh/INTERNALS.md) 将中断转换为其原先承诺的任务取消。

## 50. 嵌套正文的纵向释放

本轮授权修订。原方案沿用 SmoothScroll 参数和合成时钟以便接续普通视口的触摸运动。
固定 Core 的 `Scrollable.desktop.kt` 明确选择样条，`AbstractScrollableNode.kt` 中的
`DefaultFlingBehavior.performFling` 以物理像素累积距离，超过半像素未消费即中止。
原 `pull-refresh-host.reverse` 受绘制次数影响，停止在约 695 DIP，参考到达 880 DIP。

- [MaterialScrollCoordinator](../src/Material3Expressive/Foundation/Input/MaterialScrollCoordinator.cs) 在手势开始时取得密度与窗口时钟。连接的单轴触摸和笔释放在 pre-fling 之后用同一 ComposeAnimation 样条，按 `Scroll.kt` 的顺序，先交付未取整的位移，再在正文内累积物理像素余量。先给整段样条取整会丢失父层的实际消费量。合成线程继续负责位移分发与碰边余速。[模块入口及验证](../modules/SmoothScroll.Avalonia/README.md#仓内扩展)。
- 该规则适用于共享正文的 AppBar、下拉刷新、BottomSheet 和 FloatingToolbar。应用显式设置 `ScrollPresenter.ScrollInertiaDecayRate` 后仍走原路径。普通未连接视口、缩放、滚轮不受影响。回退可设置原默认值 0.865536561006143，或移除 Material 提供的采样函数。
- 虚拟时间下同一时间戳的重复绘制不增加里程。原先等首个新时间戳再起步，搜索栏松手后比 Core 慢一帧。输入队列中同步完成的释放以当次时间为起点，挂起等待刷新等动画的释放仍从下一帧开始。回退可省略 `StartAtRelease`。搜索栏正反向、下拉刷新分别核验同步释放、延后释放、自由滑动和触边，实际多屏切换、笔和触控板需目标设备。自定义密度变化从下一次手势生效。

## 51. 内嵌 Roboto 的中间字重（本轮授权）

旧的数字项目直接切换字重，避免 Avalonia 12.1.5 把 499 解析到 Bold。用实际字库重现错误后，将字形选择移到持有三份静态文件的 [RobotoFontCollection](../modules/MaterialTypography.Roboto/RobotoFontCollection.cs)。固定 Core 的 `FontMatcher.kt` 对 400、500、700 三档先向 500 查找中间值，超过 500 时向上查找。只覆盖这个集合的 Roboto 名称。新增实体字重时同步更新 [边界测试](../tests/Material3Expressive.Tests/RobotoWeightTests.cs)，不改变系统字体和其他集合的匹配。

[ScrollFieldNumber](../src/Material3Expressive/Components/ScrollField/README.md) 与 TimeScroll 恢复 `ScrollFieldDefaults.Item` 的连续插值。使用内嵌字体并请求非标准字重的外部调用方也会看到正确的 Medium 或 Bold。原先依赖具体静态文件时可直接指定 400、500 或 700。回退此批同时恢复数字项目的离散策略和 Avalonia 默认字形搜索。保留真实过渡字重与物理字形两套断言。

## 52. 系统回退字体与数字绘制（本轮授权）

Avalonia 12.1.5 的 `FontCollectionBase.PreferExactKey` 只接受字重完全匹配的升级，`BuildTypefaceWithSynthesis` 可以把先前的相邻字形缓存为请求字重。固定 Core 的 Skiko 会在当前系统字体家族中重新查找最佳匹配。Windows 的 Segoe UI 在连续请求 400、450、499、500 时最后应取 600，曾仍取 400。

[FallbackWeights](../src/Material3Expressive/Foundation/Typography/FallbackWeights.cs) 复用原编辑器基于可见区间纠正字形的处理。保留显示字符串、覆盖样式和实际字体家族，只有系统字体向 Skia 请求匹配的物理字重。内嵌字体由各自集合处理，普通纯文本也能按同样的规则重排。外部调用方可显式指定所需字体家族和物理字重。需要保留原生 `MaterialTextBlock` 排版时用 `UseNativeLineMetrics`。回退此批恢复原编辑器专用解析和原生回退规则。

固定 Core 的 `SkikoText.nonAndroid.kt` 采用灰度抗锯齿。灰度抗锯齿现由 [MaterialTextBlock](../src/Material3Expressive/Components/Text/INTERNALS.md#文字渲染本轮授权) 在构造时统一设置。数字额外将整行记入绘图区，防止 `GlyphRunImpl` 用未缩放、不同抗锯齿的边界更新画面时漏掉缩小前的顶部墨迹。验证采用真实窗口的 Headless 渲染前后像素一致性和原双端阈值。

## 53. Pager 的自动位置保存（本轮授权）

原有手动快照已包含逻辑位置，但每次页面重建都要求业务代码订阅、保存并重新应用。固定 `CarouselState.Saver` 和 `DefaultPagerState.Saver` 的持久数据只有页码、Float 页内比例和当时的页数。恢复后由当前项目数或循环的 100,000 页取代原计数。

[PagerSaveState](../src/Material3Expressive/Foundation/Input/PagerSaveState.cs) 由应用持有。给 [Carousel](../src/Material3Expressive/Components/Carousel/README.md) 或 [ScrollField](../src/Material3Expressive/Components/ScrollField/README.md) 的 `SavedState` 属性赋值即启用自动保存，计数为零代表尚无有效快照。不同页面使用各自的保存对象。控制器和模板不得保存用户输入、数据项、焦点、指针和运动速度到这个对象。应用负责决定保存位置和是否跨进程持久化。未设置属性的调用方保持原有行为。回退或禁用时使用原 `CapturePosition` 与对应的恢复接口，原有 JSON 格式不变。

## 54. 排版角色的行距继承（本轮授权）

之前用控件自身的 `MaterialText.Style` 区分指定排版角色和独立行高。固定 `Button.kt`、`ToggleButton.kt` 经 `ProvideContentColorTextStyle` 为后代提供同一角色。原本地标签可以继承 24 DIP 行高，但会裁掉行距。中文时段标签的 4 倍图在固定桌面端需要 24.5 DIP，原本地排版只保留 20.25 DIP。

[MaterialText](../src/Material3Expressive/Foundation/Typography/MaterialText.cs) 将角色所指定的行高一并传递。普通文字只有与生效行高相同的投影才参与居中策略。控件的独立设置、重新挂载和继承撤销仍由原生优先级处理。自动按钮标签沿用普通文字的裁剪、回退和基线。回退可恢复原生标签及本地样式判定。按需保留原生行高见[文字迁移](../src/Material3Expressive/Components/Text/README.md#行距迁移本轮授权)。

本轮授权将同一段落算法用于 [独立行高的编辑器](../src/Material3Expressive/Components/TextField/INTERNALS.md#独立行高与编辑行本轮授权)。状态字段和安全字段以行高投影是否存在区别直接构造的新样式和对输入角色的局部修改。保持原生文字输入与源索引。旧应用可[恢复角色行距](../src/Material3Expressive/Components/TextField/README.md#独立行高迁移本轮授权)。

本轮授权补入[显式行距策略](../src/Material3Expressive/Foundation/Typography/README.md#行距策略本轮授权)。
仅凭投影行高无法表达单侧裁剪与指定比例。共享段落度量处理真实布局、单行视口和公开读数，已移除原先视口内的独立推算。
浮动标签按固定 `ParagraphStyle.lerp` 和 `SpanStyle.lerp` 在进度 0.5 处切换行距策略和字体特性。
旧标签丢失的 OpenType 特性现在会生效，如需回退可在两个端点移除特性或显式设置相同值。

## 55. 分页和日历的触控板平移（本轮授权）

固定 Core 的 `TrackpadScrollingLogic.kt` 与 `MouseWheelScrollingLogic.kt` 共用输入优先级和差分速度。Pan 有确定的起止边界，零位移起点不抢占子项，跨越 50ms 仍保持输入所有权。位移直接按密度换算，按历史顺序进入同一主轴队列，松开时移交惯性和吸附。普通日历纵列只为平移和拖动追加惯性。

Avalonia 12.1.5 的 `ScrollGesture` 只有冒泡事件，无设备时间戳，且原生识别器有自己的惯性。用动画根单调时钟补时间，观察到 `ScrollGestureInertiaStarting` 后继续接收平台位移，到 End 只做零速吸附。原生提供精确时间和历史事件的宿主用 [RaisePan](../src/Material3Expressive/Foundation/Input/README.md#触控板平移) 保留隧道和冒泡两阶段。换绑、卸载、禁用、取消或明确接管均终止旧手势。已取消手势的迟到结束事件不应重新开始滚动。仅给出滚轮的驱动仍走 §33，不猜测手势类型。要恢复此前的自定义手势处理，宿主停止转发 Pan 并在子级处理自己的 ScrollGesture。

## 56. 滚动祖先的指针归属（本轮授权）

原有 SmoothScroll 用 `IScrollable` 识别已取得捕获的子滚动器，分页控件没有适合该接口的二维范围。父级若更早达到自己的起拖阈值，或者在分页已起拖后重新捕获，都会丢失部分位移。现在由 [IScrollGestureSource](../modules/SmoothScroll.Avalonia/README.md#仓内扩展) 在按下时保留有效方向。同一手势由最内层有效识别器计算阈值，父级接收未用位移。未实现此接口的第三方控件保留旧路径。

指针越出可点击子项时，交互控制器仍取消点击和波纹。原先释放捕获会在尚未达到 18 DIP 时同时通知所有祖先丢失捕获。现有等待同一触摸或笔指针的最近滚动祖先时把捕获移给它，鼠标不变。回退时可撤销本批接口及其四个实现，代价是重新出现跨子项拖动中断。检查 `PagerNestedScrollTests` 的小步、大步与正交拖动。

## 57. 分页与日历的嵌套滚动（本轮授权）

§18 规定了物理视口之间的链式滚动，但自绘分页与日历并非物理视口。原先它们捕获输入后会丢弃碰边时未消费的同一笔余量。应用固定版 `NestedScrollNode.kt`、`AbstractScrollableNode.kt`、`Scrollable.kt` 和 `LazyLayoutPager.kt` 的分发顺序，两个固定仓库的相关主流程一致。

[MaterialScrollInput](../src/Material3Expressive/Foundation/Input/MaterialScrollInput.Nested.cs) 沿视觉祖先寻找连接。祖先从外到内预消费，子项消费余量后从内到外依次做后消费。传给后消费的已使用量不含预消费。速度使用相同顺序。上下文中的方向为物理内容方向，单位为像素和像素每秒，逻辑位置和 RTL 的符号转换只在 [ScrollInput](../src/Material3Expressive/Foundation/Input/ScrollInput.cs) 边界进行。释放的移动标为非用户输入。直接位置设置和原始增量不递归分发。

作为父级时，经典轮播和滚轮选择器按固定 `Pager.kt` 的 `DefaultPagerNestedScrollConnection` 处理未吸附的页面。用户输入先在相邻吸附点之间消费，子项剩余位移由空闲分页器接收。惯性触边会取消该次滚动。父级消耗同轴余速，只以零速执行自己的吸附。禁用手势时不接收。方向、余量与禁用条件见 [PagerNestedScrollTests](../tests/Material3Expressive.Tests/PagerNestedScrollTests.cs)。

应用栏作用域、底部面板与下拉刷新直接接收纵向分发。由现有行为决定各自的预消费、后消费和吸附，自动分发只在边界换算单位。固定 AndroidX/Core `SearchBar.kt` 在非反转布局中只要截断后的偏移发生变化就消费整笔，下一笔才进入正文，区别于按实际位移消费的底部面板。与正文并列的浮动工具栏由应用在合适的父级显式接入。各组件原有的 `IsScrollConnected` 仍只反映物理视口接线。

物理 `ScrollViewer` 可通过现有 Offset 属性接收剩余量，其原生滚动与其他物理视口间的既有关系不变。按行等逻辑单位滚动的视口没有通用的物理换算，需提供自己的连接。日历纵列与接收余速的物理视口共用 [默认衰减](../src/Material3Expressive/Foundation/Input/ScrollDecay.cs)。原有调用方无需迁移。回退到本控件独立消费可在控件或祖先上设置 `MaterialScrollInput.NestedScrollEnabled="False"`。示例见[桌面输入](../src/Material3Expressive/Foundation/Input/README.md#嵌套滚动)。

## 58. 物理滚动的同步遮罩（本轮授权）

原先为避免 UI 布局滞后，Catalog 以局部模板绕过 SmoothScroll。固定两端 MultiAspectCarousel.kt 在绘制时读取同一位置。SmoothScroll 主动限制布局频率，移动速度和位置由合成线程持有。只从 LayoutUpdated 读 TranslatePoint 会把两个时刻的坐标放在一帧。

[InteractionTracker](../modules/SmoothScroll.Avalonia/src/SmoothScroll.Avalonia.Interaction/InteractionTracker.cs) 的 ObserveComposition 可独立订阅和释放物理位置与缩放。它不改变输入所有者。[ScrollPresenter.TryBindScrollMask](../modules/SmoothScroll.Avalonia/src/SmoothScroll.Avalonia.Controls/ScrollPresenter.Mask.cs) 将同一位置投影到专用裁剪层与内容层，调用方只能传入数值和不读取 UI 对象的轮廓生成函数。模板必须保留内容的合成 Translation 给该绑定。UI 仍更新命中快照。逻辑滚动没有物理位置，不建立绑定。

Avalonia 12.1.5 没有可动画的 Clip setter。直接设置服务器属性后需通过该版本 ServerCompositionVisual.OnFieldsDeserialized 标记失效。这项内部依赖限于已开启私有接口的 SmoothScroll 控件模块。升级要用 `PhysicalMaskAndParallaxFollowTheSameFrame` 检查非布局帧、命中和释放后的像素，不能只检查编译。平台提供公开的等价更新后删除该访问器。

[轮播](../src/Material3Expressive/Components/Carousel/README.md) 是首个调用方。内置形状捕获不可变参数，两个线程使用同一轮廓生成代码。第三方 MaterialShape 可能读取 UI 属性，任意画刷也可能引用控件，因此继续在 UI 接收物理位置后重绘。原生模板和布局给定的 DrawInfo 都可独立使用，也是回退入口。

## 59. 小型控件的首次触摸（本轮授权）

固定版 ViewConfiguration.minimumTouchTargetSize 为 48 DIP，与 Material 的最小布局尺寸相互独立。NodeCoordinator.distanceInMinimumTouchTarget 比较距真实矩形的平方距离，HitTestResult 优先直接命中，同距保留先检查的上层。

既有时段按钮已预留布局空间。Scrim 没有这份空间，短边小于 48 DIP 时原先只能在矩形内开始手势。Avalonia 12.1.5 的 CompositionDrawListVisual 遇到 ICustomHitTest 时允许在自身布局矩形外查询。由[共享搜索](../src/Material3Expressive/Foundation/Input/ReservedTouchTarget.cs)只在本窗口原始 TouchBegin 时开启这次额外查询。使用渲染树实际顺序、可见性和祖先裁剪，已有按钮、已登记控件及独立的可聚焦输入目标优先。后续消息由原生触摸设备投递。不会在其他组件上自动扩张。

Scrim 复用同一矩形判断首次触摸与移动。旧调用可通过 `ExpandTouchTarget="False"` 保留只从绘制区域开始。时段按钮继续使用自己的预留区与表面，没有迁移要求。升级 Avalonia 需复查 PreProcess 顺序、ICustomHitTest 的层次裁剪以及 TouchDevice 的捕获目标。边缘、排序和取消测试见 [ScrimTests](../tests/Material3Expressive.Tests/ScrimTests.cs) 与 [TimeSideControlTests](../tests/Material3Expressive.Tests/TimeSideControlTests.cs)。

## 60. 交互源换绑的提交时机（本轮授权）

IconButton 和 FAB 的原生输入、外部交互和 indication 均以 Compose 组合连接。旧实现中 FAB 帧末替换，
IconButton 在属性写入时立即替换。固定 AppBarDsl 与 IconButton 的按压中换绑样本在 65 ms
无帧重绘仍有原波纹，首次提交帧才消失。原生按压和 Hover 同样到该帧才取消。统一使用
[FrameInteractionSource](../src/Material3Expressive/Foundation/Interaction/FrameInteractionSource.cs)，
首挂立即连接，之后合并帧间赋值，卸载取消提交。普通输入事件仍直接分发。若必须在同一个操作中发出反馈，
调用方应复用之前已连接的源，或在换绑提交后再发出事件。

该能力只管理订阅切换。IconButton 先让形状观察者接收旧原生按压的取消，再替换 indication，
保留形变和外部按压观察者的记忆。FAB 保持原有按来源重建 elevation 的规则。未将纯 indication、
拖动所有权或业务状态替换改成延迟操作。回退时保留 FAB 的提交约定，只需将 IconButton 的
属性变化恢复为同步换绑，并恢复原生取消的单独延迟。

本轮随后扩展到 Button（含 Toggle、Split）、可点击 Card 和 Chip。旧写法让原生属性变更和实际订阅立即同步。
固定两端的 `Button.kt`、`Card.kt`、`Chip.kt` 在组合中更换订阅。原用例每次换源后都先送帧，
无法判断两帧间的归属。新增 `card.dynamic.elevated.source-between-frames` 和
`chip.dynamic.input.morph.source-between-frames` 同时切换、向旧源发结束、向新源发开始，
800 ms 时 Core 高度回到 2 DIP，旧实现仍是 5 DIP。

现在共享入口持有订阅，先向旧源交还成对的原生取消，核实视图仍在再接入新源。结束事件的目标取自取消前，
回调内卸载也不会漏发后续事件。组件仍决定哪些状态跨源保留。原生按钮的形状已有帧提交，不再次推迟原生取消。
[迁移示例](../src/Material3Expressive/Foundation/Interaction/README.md#运行中更换交互源本轮授权)。
回退本次扩展时恢复这三类的即时连接和原来的按钮形状延迟，保留旧源事件的快照及卸载保护。
用 [FrameInteractionSourceTests](../tests/Material3Expressive.Tests/FrameInteractionSourceTests.cs) 核对。

## 61. 共享过渡状态的提交（本轮授权）

`Transition.kt` 的 `rememberTransition` 在重组时读取 `MutableTransitionState.targetState`。
原生绑定需要在目标写入时立即得到请求，而 TooltipBox 的动画应先完成正在采样的旧帧。
早先接受了动画也同步改目标的差异，导致悬停后 64 ms 背景和缩放都提前。

本轮授权增加 [RunFrameCommittedAsync](../modules/ComposeAnimation/docs/usage/animation-scope.md#帧末读取共享过渡状态本轮授权)。
在单次运行中延迟共享状态向动画目标的同步，复用宿主帧末队列。构造时和直接 UpdateTarget
都立即同步，调用方仍能立刻读取 TargetState。运行结束恢复同步并释放调度器，保持 D19 的状态
与作用域分离。带有 MutableTransitionState 的宿主可按需选用，回退改回 RunAsync。
普通绑定和其他过渡无须迁移。

本轮授权扩展到 DeferredTransitionState。起初帧末队列只比较目标值，挂起目标可能改变而原目标不动。
固定版 `rememberTransition` 在同一批次读取两者，双页预览松手时要保留上一帧实际摆放的位置。
现在按目标、是否挂起及挂起值一起判定。沿用 `RunAsync` 的调用方仍即时同步。

## 62. 显隐尺寸的像素投影与提交（本轮授权）

旧投影只挂在工具栏指定的弹簧上。固定 `EnterExitTransition.kt` 的返回段由框架另选弹簧，
而 `VectorConverters.kt` 在每段都产生 IntSize。现由 [AnimatedVisibility](../modules/ComposeAnimation/docs/usage/components/animated-visibility.md#尺寸采样与槽内容替换本轮授权)
在启用布局取整时统一处理采样，保留速度向量和调用方自定义规格。直接替换宿主 Content 仍释放旧作用域。
固定两端 Transition 中断 tween 时按 IntSize 取 1px 阈值。原先构造通道时即缓存 0.5 DIP，
在 4× 屏相当于 2px，会过早停止。本轮改为实际中断时按当前密度取阈值并使用 Float 采样。
IntOffset 的滑动与对齐也沿用此规则，保留负值，半像素向正无穷取整。内置滑动与伸缩弹簧声明时还没有
密度，在规格向量化时解析 1px 阈值。显式规格不变。窗格单栏取消预览第 18 帧的白色间距由约 4px 恢复为 11px。
普通 DIP 仍取 0.5。要单独恢复该差异可还原中断规格的创建逻辑及阈值表中的布局分支。
回退及外部调用见上述使用说明。

首版把 AfterFrame 的延迟扩展到所有内容尺寸。固定 Core 的 `docked-search-bar.dynamic.remeasure`
在测量时直接读新高度，这种延迟会晚一帧，已撤销。现在仅[内容槽](ARCHITECTURE.md#动画中的应用内容槽)
在帧末提交应用数据和换入的控件尺寸。要回退槽时机可恢复普通 ContentPresenter，代价是替换提前影响旧段。

固定两仓 EnterExitTransition.kt 将 alpha 作用在图形层。停靠搜索 256 ms 时自绘分隔线沿用
原色 #79747E，而 Core 已混合为 #918C96。Avalonia 12.1.5 在压入该视觉的 RenderOptions 前
已压入 Opacity。由 [EnterExitLayout](../modules/ComposeAnimation/docs/usage/components/animated-visibility.md#子树淡入淡出本轮授权)
在半透明期间为其直接子级启用整层合成，实测 #908B95，通道误差从 24 降为 1。动画端点仍继承上层策略。

## 63. 镜像与滚动退出位置（本轮授权）

固定 `FloatingToolbar.kt` 在 onGloballyPositioned 中用 positionInParent 和父尺寸确定收起边缘。
过去依据 Arrange 内的 TranslatePoint(0, 0)，当父级保持物理坐标且子级启用镜像时，读到的是另一端。
普通父级单独变宽也可能不再安排内层布局，沿用旧值。现在在布局完成时用[物理坐标](ARCHITECTURE.md#物理坐标与镜像)重算。
菜单与搜索定位也共用物理起点。Tooltip 保留排除锚点自身变换的上游规则。
进度指示器与对话框只共用镜像判定。回退先恢复各调用点对祖先的遍历，再恢复旧滚动限位计算。

固定两端的 NavigationItem.kt 对 Start 图标直接转发位置，Top 图标按物理坐标做偏移。
原实现把 180 DIP 宽的 RTL 项中物理 x=25 当作 x=155，窄指示器里的反向镜像无法抵消。
本轮授权把自定义位置映射的输入和输出都统一为物理坐标。首次键盘激活取可点击区域的物理零点，
有指针后取中心。公开交互事件仍使用 Avalonia 的本地坐标。回退到旧控制器会恢复不同宽度时的偏移错误。

## 64. 导航项的共享边界（本轮授权）

[导航项](../src/Material3Expressive/Components/NavigationItem/INTERNALS.md)集中持有四种导航的按压偏移和
跨组件的选择轨迹、模板订阅与位置枚举。原先普通轨漏了两个宽度的独立取整，短栏和宽轨分别复制实测宽度算法。
共享代码无须知道具体导航控件类型，实际引用由编译后的组件依赖检查覆盖。只调整类型归档时无需迁移调用。

## 65. 桌面拖动起点与采样（本轮授权）

旧组件分别保存 0.125 与 18，部分用严格大于判定并在起拖前记录速度。固定 Core 的
ComposeSceneMediator.desktop.kt 将 18 DIP 投影到窗口密度。DragGestureDetector.kt 用 1/144 的鼠标比例，
单轴累计量达到阈值即起拖，首个剩余量可以是 0。Draggable.kt 的 isDraggableVelocityTrackerFixEnabled
在固定版本为 false，速度只采集按下与实际拖动事件。

[PointerSlop](../src/Material3Expressive/Foundation/Input/PointerSlop.cs) 统一 DIP 距离、轴向判定及首段扣除。
以物理像素工作时传密度。二维范围滑块、钟面和滚动宿主只取各自所需的距离，
平台手势识别器的间接路径继续使用原生阈值。直接拖动应用栏按指定轴判定，越过前的微动不影响释放速度。
[对照](../tests/VisualParity/Material3Expressive.Parity/Cases/PointerVelocityCases.cs)从 100 经 99.9375 到 91 DIP，
旧结果 −835.93，固定端和修正后都是 −281.25 DIP/s。仅走到 99.875 时也有一次终止事件。

[MouseDragObserver](../src/Material3Expressive/Foundation/Input/MouseDragObserver.cs) 只在捕获鼠标拖动时观察当前命中路径，
目标或命中子项相对于鼠标移动后重复最后一个速度样本。分隔手柄另提交一次 0 位移。祖先移动也能改变这个相对位置，
触摸和笔不重复，结束或取消时退订。省略它会使应用栏与窗格分别维护同一 Skiko 命中更新规则。

调用方若按位移累计业务数据，应容许首个增量为 0，不能据此推断未起拖。无需改属性或接线。
回退此批可恢复旧起点、速度样本和分散常量，双端捕获的桌面环境保持不变。

## 66. 直接内容的尺寸约束（本轮授权）

过去依赖原生 Stretch 和 DesiredSize，避免改写子项设置。Avalonia 12.1.5 的 `Layoutable.ArrangeCore`
会再用显式宽高，DesiredSize 已被截小也会溢出。[双端用例](../tests/VisualParity/Material3Expressive.Parity/Cases/ContentConstraintCases.cs)
验证固定 Core 的 32×24 内容在 120×64 的 Surface 中变成 120×64，在 Card 的 Column 中仍为 32×24。
上限收至 28×20 时两者都缩小。旧最小交互夹具的 38.5 DIP 子项也应服从 29 DIP 的上限。

[ChildConstraints](../src/Material3Expressive/Foundation/ChildConstraints.cs) 在直属父子关系内只为冲突的最小值或最大值
提供可撤销的 Animation 优先级值。宽高绑定和本地值保留，即使 DesiredSize 没变，宽高与边距改变也会重新计算。
移出当前父级时释放。覆盖中的同一 Min/Max 属性遵循 Avalonia 优先级，低优先级变化可能到再次测量或撤销时才可见。
此机制只接入独立 Surface、交互表面、Card 的内容呈现器、CardColumn、权重宿主、MinimumInteractiveComponent 和
[ButtonGroup 的可见项目](../src/Material3Expressive/Components/ButtonGroup/INTERNALS.md#可见项目的分配本轮授权)。
最小交互留白不放大内容。其他模板、第三方容器、主动使用 RenderTransform 的越界绘制保留自己的策略。

直接内容依赖旧的居中效果时，增加一个自主管理对齐的容器，交互表面也可指定内容对齐。
需要超宽内容时加滚动容器。回退本批恢复原生溢出和 CardColumnItem 的内部高度缓存，调用方的原始尺寸无需还原。

### 按钮模板的尺寸同步

先前 13 处 ButtonLayout 逐个绑定最小值，12 处同时绑定宽高，均漏掉上限。
显式 124×68 的按钮经父级约束到 78×50 后，绘制和点击区域仍可能按 124×68 布局。
本轮授权把六个同名模板绑定集中到 `ChildConstraints.BindToOwner`，ButtonLayout 和内容呈现器统一使用，
各模板的对齐和容器默认尺寸仍由组件决定。数值步进按钮也随显式宽高变化，其默认 40/48 留白策略不变。
无需修改公共属性。若内容需要越界，须由独立弹层承载。回退绑定迁移可恢复散布在模板中的旧逻辑，
前一批直接内容的尺寸策略仍可单独保留。

### 交互留白与物理居中

本轮授权用 `MaterialInteractiveSize.ContentBounds` 合并 ButtonLayout、FabLayout 和独立最小交互容器的两步计算。
固定 `InteractiveComponentSize.kt` 在实际测量宽度内向正方向取整，`Placeable.kt` 在父级压缩时另加整数商。
45 px 的按钮在 48 px 的交互下限内得到 2 − 1 = 1 px，RTL 同样从物理左侧计算。居中的原生内容沿用
`MaterialCenter.CenteredBounds`，奇数差值不再按偶数舍入。原本只让路径形状修正宽度变化后的波纹原点，
但 `CommonRipple.kt` 并不按形状区分坐标系。绘制时按布局镜像处理，用户显式变换仍由合成器处理。

居中位置可能变化一物理像素，在同时压缩和镜像时原有 2 px 反向偏差也会消失。调用方不需改 API，
自定义模板可删除为旧取整添加的补偿。回退该批可还原三个布局路径、分形状判断和原生自定义内容居中。

## 67. 缩放与半透明层的像素边界（本轮授权）

固定 `SnackbarHost.kt`、`Tooltip.kt`、`Menu.kt` 把缩放和 alpha 放在同一层。
Core 的 `SkikoGraphicsLayer.nonAndroid.kt` 只在需要整体合成时分配离屏缓冲。Avalonia 的整体透明度包含子树外部阴影，
曾使提示条和富提示框的阴影超出缓冲。菜单原先开关 ClipToBounds，最近像素舍入又会裁掉缓冲内的分数边缘。
固定 4× 双端采集确认，普通菜单反向原有 1188 个像素的通道差超过 4，富提示框中断有 75398 个。

[ScaledLayerClip](../src/Material3Expressive/Foundation/Rendering/ScaledLayerClip.cs) 按实际轴心分别计算四边，
仅在 alpha 小于 1 时把离屏边缘向外扩到设备像素。它只负责该层的边界。订阅、裁剪随动画作用域释放。
私有模板层已有显式 Clip 时保留其形状和原生矩形约束，不覆盖用户的路径。
两组复查均逐像素相等。若需回退可逐个入口撤销绑定，菜单恢复原 ClipToBounds 判定。
此处只覆盖像素对齐布局、整体合成与按帧替换的正比例缩放，不推广到 ModulateAlpha、任意旋转或多重嵌套变换。

外层的 `OverlayPopupHost` 和 `LayoutTransformControl` 独立裁剪，原生菜单虽无阴影仍会截断弹簧放大。
4× 的 RTL Baseline 在 160 ms 放大到 1.017953 时有 4164 个像素的通道差超过 4，开放两层包装后归零。
[OverlayOverflowStyle](../src/Material3Expressive/Foundation/Overlays/OverlayOverflowStyle.cs) 供 XAML 与 C# 共同使用，
只改窗口内弹层，不改变系统 PopupRoot 的窗口边界。回退时可以在 Popup.Styles 单独恢复所需的裁剪。

## 68. 弹层的系统边距与物理坐标（本轮授权）

§7 保留窗口内宿主。过去只按客户区布局，宿主没有传递平台边距的入口。固定 Core 的 Dialog.skiko.kt 将 systemBars 和 ime 按边取并集，ComposeSceneLayerMeasurePolicy.kt 先用完整窗口确定平台宽度档位，再与扣除边距的约束求交。Dialog 将视口与内容的两个 IntSize.center 相减，遮罩不缩小。实际位置使用物理坐标，RTL 只抵消原生镜像，不调换系统读数。

[PlatformWindowInsets](../src/Material3Expressive/Foundation/Rendering/MaterialWindowInsets.Platform.cs) 在挂载期间订阅实际窗口。按 Avalonia 12.1.5 的 AndroidInsetsManager 源码，OccludedRect 已排除导航栏的高度。以客户区底边减矩形的顶边能覆盖整块遮挡。关闭状态、浮动和无交集时无额外避让。宿主覆盖值优先，边距按设备像素取整。弹层建立独立消费根，重新应用自身的 ConsumePadding 和 ConsumeInsets，关闭时解除。§38 的内联消费和显式宿主留白仍有效。

原生零边距下保留原尺寸规则。奇数物理尺寸的中心按上述算法定位。若应用已经自行避让，可按[迁移说明](../src/Material3Expressive/Foundation/Overlays/README.md#系统安全区与软件键盘本轮授权)单独关闭对应开关。需要回退整体修改时可恢复原 DialogLayout 宽度约束和快照 Grid。两个 overlay-insets.dialog 场景的 10 帧双端测量和图像完全相同。Headless 覆盖非对称边距、键盘开关、冻结层和 1×、1.25×、2× 布局，真实设备输入法过渡另验。

固定 Core 的 Popup.skiko.kt 只读取系统栏。PopupLayout 将锚点转到安全区坐标，候选算法在此计算，最终可选裁剪后平移回客户区，系统栏与输入遮挡层仍按物理方位。之前独立菜单把完整窗口直接交给提供器，在带系统栏的窗口会越界。由 `UsePlatformInsets` 控制，可[恢复原坐标系](../src/Material3Expressive/Components/Menu/README.md)。overlay-insets.menu 两例各 5 帧验证边距变化和键盘独立性。

停靠搜索和全屏搜索也由该观察器提供窗口读数。停靠搜索按 Popup 的规则使用系统栏，独立的 imePadding 另计。全屏搜索直接消耗 safeDrawing，窗口外的页面消费不跨越独立场景。两种结果由各自组件布局使用，同一平台输入不能在基础层统一相加或取最大值。[搜索验证和迁移依据](../src/Material3Expressive/Components/SearchBar/INTERNALS.md#全屏安全区本轮授权)

## 69. 窗口返回与可选连续预览（本轮授权）

固定 AndroidX 的 AndroidDialog.android.kt 通过始终注册的回调等待应用决定关闭，源码明确排除了系统接管的预测动画。固定 Core 的 Dialog.skiko.kt 与 Popup.skiko.kt 使用 OnBackClickEventHandler。Avalonia 12.1.5 的 TopLevel 把系统完成、平台快捷键和 XButton1Down 转成 BackRequested，没有连续输入。

原先依赖窗口订阅先后，父 Dialog 会先于普通前台菜单处理返回，背景抽屉也会先于 Dialog 处理。改为从实际 OverlayPopupHost 的顺序选择接收者。可聚焦的菜单挡住父层，禁止关闭时只消费事件。非聚焦编辑锚点和展开首帧继续由所属 Box 处理。应用要一次收起多层时，应在子层请求中显式更新其他目标。

[OverlayBackGesture](../src/Material3Expressive/Foundation/Overlays/OverlayBackGesture.cs) 为宿主主动提供的连续进度增加可取消预览，单个手势绑定单个实际弹层。同步派发期间保留当前会话，避免回调内重入后旧会话清掉新预览。方向和位移按手势第一次采样折算，组件按自身布局规则选择需要的读数。复用固定 Material3 返回曲线和已有退出端点。Dialog 的可视进度为当前入场进度乘以一减去变换后的手势进度。关闭时冻结当前可见帧。菜单保留可读性，只向原缩放端点靠近。取消或拒绝关闭时立即恢复当前入场状态。这两种连续效果是本轮产品决定，未声称为桌面上游动画。全屏搜索复用同一手势入口，按固定 SearchBar.kt 独立计算表面、输入与内容几何，[测试桥](../tests/VisualParity/reference/src/main/kotlin/cases/FullScreenBackLayout.kt) 单独提供固定桌面制品缺少的进度输入。未提供手势的宿主无需迁移，回退可移除手势转发并继续使用原来的 BackRequested 和 Escape。

[模态底部面板](../src/Material3Expressive/Components/BottomSheet/INTERNALS.md)和[模态宽导轨](../src/Material3Expressive/Components/WideNavigationRail/INTERNALS.md#连续返回与取消本轮授权)使用同一宿主入口。缩放、取消、部分收起和退出由各组件按上游处理。宿主已有组件级进度接线时只选择一条路径。

[定向检查](../tests/Material3Expressive.Tests/OverlayBackTests.cs) 覆盖嵌套、拒绝、取消、双窗口、重开、系统或宿主完成和卸载。实际设备进度来源仍由平台宿主提供。

## 70. 窗口级捕获保护（本轮授权）

固定 AndroidX 的 AndroidDialog.android.kt 和 AndroidPopup.android.kt 能在单独的原生窗口上设置 SecureFlagPolicy。Core 桌面没有该属性。这里的 Dialog 和独立下拉菜单共用当前客户区，单个弹层没有可独立保护的原生窗口。Avalonia 12.1.5 未提供跨平台保护接口。

默认继承宿主策略。显式 RequireCaptureProtection 要求在打开前确认整个 TopLevel 的保护。只允许增加限制。窗口可能承载多个弹层，移除控件也不代表显示器已合成下一帧，因此不提供 SecureOff，也不在最后一个弹层退出时还原窗口标志。通过本库申请成功的窗口不再为新退出的 Dialog 创建 RenderTargetBitmap。需要隔离影响时应使用专门的窗口。撤回本轮选择可在新窗口保留默认值。[接入、失败和回退](../src/Material3Expressive/Foundation/Overlays/README.md#窗口捕获保护本轮授权)

内置实现检查 [GetWindowDisplayAffinity](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-getwindowdisplayaffinity) 的返回值，保留 WDA_MONITOR 和 WDA_EXCLUDEFROMCAPTURE。没有既有限制时请求 [SetWindowDisplayAffinity](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwindowdisplayaffinity) 的 WDA_EXCLUDEFROMCAPTURE 并读回确认。旧版系统可能按 WDA_MONITOR 生效。未知标志、无法读取和设置失败均不能用作已生效的证据。该能力依赖系统合成，适用范围为系统支持的一部分捕获路径。

[回归](../tests/Material3Expressive.Tests/WindowCaptureProtectionTests.cs) 包含自有隐藏窗口的系统标志读回，Headless 覆盖拒绝、重试、嵌套、异常和回调撤销请求。另在本机两个未显示的真实 Avalonia 12.1.5 Window 上调用两次公开接口，目标读回 0x11，另一窗口仍为 0。未读取屏幕，未验收第三方工具、非 Windows 系统和真实设备回调。

## 71. 嵌套弹层的挂载与释放（本轮授权）

§7 允许在同一窗口叠放弹层。原先每个声明在建立模板时立即打开。Avalonia 12.1.5 的 PopupOverlayLayer.MeasureOverride 直接遍历实时子项，外层首次测量期间打开内层会改变该集合，导致首次呈现抛出异常。

[OverlayMount](../src/Material3Expressive/Foundation/Overlays/OverlayMount.cs) 只延后位于 OverlayPopupHost 内且尚未 Loaded 的首次打开。每个声明最多保留一次待处理更新。Loaded 重新读取请求，卸载撤销等待。已加载的连续操作及独立弹层不插入额外帧。

Dialog 关闭时把呈现树留在窗口外。过去为了支持换模板而延迟回挂，即使隐藏也会使内部弹层重新挂载。TemplatedControl.ApplyTemplate 清理原模板根的 TemplatedParent 时，Dialog 同步释放该模板移到窗口外的槽位，避免显式控件在下一模板与旧模板间有两个可视父级。改变模板不撤销 IsOpen，关闭保留调用方的内容。回退时可恢复独立声明的旧打开路径，让应用在外层 Loaded 后自行打开内层。回归见 [OverlayMountTests](../tests/Material3Expressive.Tests/OverlayMountTests.cs)。

关窗时顺序相反。Avalonia 12.1.5 的 TemplatedControl.OnDetachedFromLogicalTree 在触发窗口的 DetachedFromLogicalTree 前已进入 VisualLayerManager，后者先卸载弹层。StyledElement 在通知子项前缓存计数，此时删除同层的内层宿主会越界。ModalPresenter 随实际宿主订阅弹层自己的 DetachedFromLogicalTree，在遍历前关闭呈现且不恢复焦点。取消 Window.Closing 不触发清理。若回退本段，宿主须在确认关窗后事先收起嵌套弹层。

## 72. 窗口边距的默认来源与选边（本轮授权）

原先内联主题的零值适配了没有系统栏的桌面。固定 AndroidX 与 Core 的各组件 Defaults 实际会选择系统栏或安全绘制区的特定边，窗口有遮挡时零值会漏掉留白。§68 的平台读数在 Material 主题挂载的每个 TopLevel 上订阅一次，沿继承链发布系统栏和输入法的物理值，主题卸载或窗口关闭时释放。独立弹层定位器仍按自己的窗口生命周期读取。§38 独立负责扣除已消费的部分。

- [WindowInsetsExtension](../src/Material3Expressive/Foundation/Rendering/WindowInsetsDefaults.cs) 只用于需要平台默认值的主题 Setter。各组件在自己的模板选择边，Start 由消费控件的流向决定。Safe 逐边取系统栏和输入法较大者。显式物理值保持原方向。
- 兼容已有 Thickness Token 和非零资源覆盖。基线零 Token 启用自动选边，过去用零 Token 强制无边距的调用方改在控件属性或应用 Style 设 `0`。窗口统一关闭可用 `MaterialWindowInsets.SetSystemBarsOverride(window, default(Thickness))`，键盘单独使用 `SetSoftwareKeyboardOverride`。传 null 恢复平台读取。无平台读数时仍为零。
- [主题与消费测试](../tests/Material3Expressive.Tests/WindowInsetsDefaultsTests.cs) 验证应用栏、搜索、Scaffold、导航栏、轨道和抽屉的选边，跨窗口换挂、缩放及显式覆盖。导航正文保留独立的消费规则。内层最小高度在扣除未消费边距后套用 `defaultMinSize`，规则见[导航栏实现说明](../src/Material3Expressive/Components/NavigationBar/INTERNALS.md#外层最小高度与边距本轮授权)。

## 73. 已消费边距沿实际布局传播（本轮授权）

§4 使用逻辑父级支持挂载前的继承。直接内容控件的逻辑父级可能跨过若干模板层。新回归中，普通与模态面板里的嵌套留白控件都重复请求了整组 (13,7,5,11)。固定 Foundation 的 `InsetsConsumingModifierNode` 沿布局祖先寻找消费节点。`PaddingScope` 因此在有视觉父级时先从该父级取值，未挂载时回退到逻辑关系，卸载时断开。独立弹层消费根仍有效。

移除曾用于逐槽指定父级的内部 `BindConsumptionParent`。ItemsControl 的直接项和自动生成的容器都可能绕过所在行的继承路径。仅在容器与 owner 消费不同时，由 ContainerPrepared 为新容器启动自己的 PaddingScope，后续移动、重用和卸载与普通控件一致。顶栏不再为此枚举槽位和重新测量。宽导轨的前景色继承另有职责。

模板内已经处理边距的调用方可删除手工抵扣。需要恢复原来独立计算的内容，可把第二段额外间距明确放到普通 Padding，避免把它作为同一组安全区再次请求。[模板换挂和嵌套测试](../tests/Material3Expressive.Tests/WindowInsetsPaddingTests.cs)

## 74. 多个视图使用同一动画状态（本轮授权）

固定版 Compose 用组合生命周期持有协程和状态。这里应用可以把同一个状态交给多个已挂载视图。
原先六个状态各自记录消费者。三个允许多窗口的实现始终沿用首个窗口的时钟，关闭它后其他窗口无法再发起动画。
抽屉还会从最后加入的视图获取规格，导致时钟和主题来源分离。

`StateAnimationHost` 按挂载时的窗口记账。同一窗口仍有视图时保留原作用域。其最后一个视图离开才释放。
允许转交的抽屉、滑动删除和宽导轨使用剩余窗口重新建立作用域，旧时钟的操作结束。宽导轨按已有的重挂规则恢复保存的目标。
抽屉接下来发起的开合使用提供时钟的首个视图的规格。搜索栏、下拉刷新和导航套件沿用单窗口约束，全部卸载后可换窗。
只在同一个 UI 线程共享。需要互相独立或指定不同主题时每个视图创建各自的状态。
回退时可保留各视图独立状态，再撤回共享宿主的提交。`StateAnimationHostTests` 覆盖重复挂载、拒绝异窗、
同窗延续、两个实际 Headless 窗口交接及旧操作的结束。

### 同一状态对应不同宽度（本轮授权）

固定 `NavigationDrawer.kt` 和 `SwipeToDismissBox.kt` 分别按各自布局更新一套物理锚点。
原实现允许共用状态，所有布局直接写这套锚点。120 DIP 的关闭抽屉遇到 360 DIP 的第二次布局会被判为打开，
宽行还会从窄行读到错误的拖动上限和方向。

`DragCoordinates` 以第一个完成布局的视图为基准，开始拖动时按实际输入视图换算位移和速度，
并使用它的方向、密度与阈值。其余视图按宽度比例显示，再在本地完成 RTL 和取整。来源离开时按剩余视图已知的尺寸交接。
同窗口的动画继续，跨窗口换时钟时撤销未完成的移动并恢复上次稳定位置，保留仍在其他窗口的手势。
视图交接不替代同一视图 resize 的上游重定向逻辑。不同步显示同一项目时应分配独立状态，
这也是退回旧版本前避开歧义的办法。`SharedDragLayoutTests` 用两种宽度验证手势、交接和事件。

## 75. 单个尺寸与四边厚度（本轮授权）

原来 Card、Chip 和 SegmentedButton 各用一个 MultiBinding 把描边宽度装进 Thickness，
GroupBox 还引用了 Card 内部转换器。单独绑定会抛出 Double 到 Thickness 的 InvalidCastException。
Avalonia 12.1.5 的 MultiBindingExpression 创建子表达式时传入空目标属性，最终目标有明确的类型。

由 TokenBindingConverter 在直接绑定 `MaterialTokenKey<double>` 到 `Thickness` 时构造均匀厚度。
资源缺失或实际类型错误返回 UnsetValue，已有 Thickness 原样传递。尺寸参与组合时仍由消费端决定边、间距和顺序。
例如 SegmentedButton 同一个 OutlineWidth 既决定行内重叠距离也决定边框，不需要为两处提供不同类型的资源。
应用原有多重绑定仍可使用。若需兼容旧版本，保留显式转换器或使用独立的 Thickness 属性。
见 `TokenBindingTests.ScalarThickness_UsesTheTargetTypeAndFollowsTheLiveAlias` 和
`GroupBoxThemeTests.OutlinedGroupsAndCards_TrackTheSameWidthAndPreserveOverrides`。

## 76. 配对事件的收集范围（本轮授权）

原来把未识别的事件都视为新的开始。文本拖放加入事件流后，卡片和 Chip 共享这一来源时会从正在拖动的 9 DIP 高度回到 2 DIP。退出拖放后，滑块还会一直保留无关对象。
固定两端的 `Card.kt`、`Chip.kt` 只将按压、聚焦、悬停、控件拖动计入高度，`Button.kt` 不观察拖动，`Slider.kt` 的拇指不观察悬停。`Label.kt` 不观察聚焦。按压布尔值仍按 `PressInteraction.kt` 对每条事件重新求值，换源时的记忆归各调用方。

共享事件只按开始对象的身份配对，每次结束移除一个实例，保留重叠顺序。文本拖入和离开仍发给订阅者，不会打断这些反馈。现有发布者无须改动。需要驱动控件拖动时发出 `DragStart` 及其 `DragStop` 或 `DragCancel`。回退到旧版本时将文本拖放与控件反馈分配给不同来源。回归入口为 `SharedSource_DragOrderingAndSourceReplacement_PreserveElevationWithoutActivation`、`ExternalSource_OrdersOverlappingInteractions_AndPreservesCollectorAcrossReplacement` 和 `ThumbDoesNotRetainDropTargetsOrHoverAsActiveStarts`。

## 77. 随视觉挂载存活的动画（本轮授权）

原先 `Get(owner).CreateChild()` 的好处是父作用域结束时自动回收所有工作。但视觉树移动时，
旧作用域按约定延迟到帧前重建。已在新容器创建的动效也会被一起结束。移走 Card 后卸掉旧容器，
再悬停会访问已释放的子作用域。Chip 的阴影也可能丢失。普通子任务仍需要这种随父级取消的规则。

每次挂载重新建立的动画用 [AnimationScope.CreateAttachment](../modules/ComposeAnimation/docs/usage/animation-scope.md#一次视觉挂载本轮授权)。
该子作用域在离树、显式释放或关窗时结束。清理旧祖先时按每个控件的实际挂载位置确认归属，
在同一时钟内暂时交给目标窗口，控件作用域重建后重新继承其策略。窗口之间移动只在新挂载创建新任务。
挂载时遇到尚未排空的父链，先跳过即将被替换的部分。加载指示器在启动时读取无限动画策略，
旧策略一旦跳过启动，事后重建作用域也无法让指示器转动。普通 `Get` 和旧任务仍按原顺序排空。
需要等待坐标稳定、恢复旧值或重新采样的宿主继续使用原有作用域和重建通知。

仅提交一次、属于当前挂载的操作用 `visual.ScheduleFrameCommit(...)`。
在宿主重建通知里分头排队会破坏原登记顺序，也可能遗失等待中的输入。控件重载使用当前窗口的同一队列，
离树即撤销。模板、分支或交互源提前失效时仍由调用方撤销。作用域重载保留随作用域结束的规则。
回退时恢复普通子作用域，在各宿主的 `ScopeChanged` 中重建动效并补交待处理的操作。
验证见 [AnimationScopeRebuildTest](../modules/ComposeAnimation/ComposeAnimation.Test/AnimationScopeRebuildTest.cs)
与 [FrameInteractionSourceTests](../tests/Material3Expressive.Tests/FrameInteractionSourceTests.cs)。

## 78. 绝对位置的速度估算（本轮授权）

原先仅 Material 手势需要桌面 LSQ2，放在 Foundation/Input。显隐动画手动交接也要按
`DeferredEnterExitTransition.kt` 追踪缩放与平移。动画库无法反向引用 Material。
将只依赖数值和时间戳的[单轴实现](../modules/ComposeAnimation/ComposeAnimation.Runtime/Lsq2VelocityTracker.cs)
移入现有 Runtime 依赖，公开 `Lsq2VelocityTracker`，Material 各输入端直接调用。
原类型为内部类型，对外无旧名称需要迁移。调用方仍选择样本、单位和停止条件。

固定桌面 `PlatformVelocityTracker.desktop.kt` 选 LSQ2。Core 的单参数
`VelocityTracker1D(false)` 却选 Impulse，同一减速曲线末速度可从 −446.874 变成 +628.117。
[测试](../modules/ComposeAnimation/ComposeAnimation.Test/Lsq2VelocityTrackerTest.cs)的样本取自
`VelocityTracker1D(false, Strategy.Lsq2)` 的实测结果。指针抬起时额外检查最后移动到松手
是否超过 40 ms。仅采样位置的动效没有这条检查。差分滚轮仍由 Input 的 Impulse 实现处理。
本轮授权将连接的纵向触摸与笔手势也接入该算法。原 SmoothScroll 以累计位移做双精度拟合，并把非零速度限制在 50–8000 DIP/s。
固定 `PlatformVelocityTracker.kt` 以 `originalEventPosition` 的物理像素做 Float 拟合。实测 250→82 DIP、密度 4 时应为 5999.9946 px/s，
从零累计得到 6000.009 px/s。相同栅格下，搜索栏的内容偏移末值已能区分两者。
[模块接口](../modules/SmoothScroll.Avalonia/README.md#仓内扩展)只负责提供输入样本，避免滚动引擎反向依赖 Runtime。
移除协调器工厂的 `VerticalTouchVelocity` 可恢复原估算。若撤销共享，先迁移动画交接与滚动估速，再把原类型与各手势字段迁回 Foundation。

## 79. 令牌别名与派生深度（本轮授权）

过去用一条五个键的查找上限阻断循环。按钮样式、字号、相对字距、缩放连用时，给缩放添加一个应用别名就会让按钮回退到 16 DIP，同一作用域的 LabelLarge 仍能直接读到 21 DIP。
[TokenResolver](../src/Material3Expressive/Foundation/Tokens/TokenResolver.cs) 保留原来各自允许的四次连续别名和四层嵌套计算。每个派生参数重新从消费点找别名，沿调用栈只递减剩余计算层数。
不缓存解析后的值，不为每次查找分配集合。纯别名、纯派生及两者混合形成的环仍返回失败。

原来恰好超限的混合链会开始生效。应用如需撤销样式请删除本地覆盖或显式设回原值。回退可恢复共享计数，应用先把缩放别名换成数值。
[按钮回归](../tests/Material3Expressive.Tests/TypographyTests.cs) 对照直接读取、实际标签和偏好切换，[边界回归](../tests/Material3Expressive.Tests/TokenResolverTests.cs) 覆盖混合链及旧的上限。

## 80. 弹簧参数与透明度失效（本轮授权）

AndroidX 与 Core 固定版本的 `SpringSimulation.kt` 要求非负阻尼和正刚度，`MotionScheme.kt` 使用 Float。
这些比较自身不能排除非有限数，刚度 setter 还比较了旧值。本地只比较符号也会漏过正无穷和部分 NaN。
例如双精度最大值作为刚度时，资源能绑定到按钮，在单精度下刚度却变成无穷。

- [Spring.IsValid](../modules/ComposeAnimation/ComposeAnimation.Runtime/Spring.cs) 同时供运行时与主题使用。
  直接构造及修改运行时规格遵守有限值限制，向量化时按精度检查各维。纯 Double 保留其范围。
  `SpringSpec<T>` 的默认值仍表示未指定阈值。[外部调用迁移](../modules/ComposeAnimation/docs/usage/runtime/animation-specs.md)
- [Material 的 SpringSpec](../src/Material3Expressive/Foundation/Motion/SpringSpec.cs) 按主题可能驱动的 Float 属性判断。
  直接提供和标量派生两种来源等价。零阈值沿用默认值，允许零阻尼。要求自然停稳的使用方仍能单独限制零阻尼。
- [TokenResolver](../src/Material3Expressive/Foundation/Tokens/TokenResolver.cs) 对无效主题弹簧和非有限的 `WithAlpha`
  返回解析失败。原先溢出的透明度可能静默变为透明或完全保留原色。有限透明度仍截到 0 至 1 后乘原色的 alpha。

应用应改用有效数值。要暂时撤销绑定，可删除覆盖，或使用指向未定义键的引用阻止露出外层定义。
控件对缺失值原有的等待、元数据默认值或立即到位策略保持不变。回退时先恢复消费侧的范围检查，再撤回解析器和运行时判断。
[实际颜色绑定](../tests/Material3Expressive.Tests/TokenBindingTests.cs) 与 [按钮状态恢复](../tests/Material3Expressive.Tests/SurfaceConfigurationReadinessTests.cs) 可各自定向验证。

## 81. 虚拟化期间的方向焦点（本轮授权）

轮播已经移植了固定两仓的 `TwoDimensionalFocusSearch.kt`。年份网格原来先取最近一行，随后按列号排序。
在宽网格中禁用 2026 与 2027，2023 向下时固定实现会选中 2029，本地却停在 2028。
跨出视口时按行一次生成三个候选也会改变可选顺序。日期查找曾扫描任意多个不可选月份。

[LazyLayoutFocus](../src/Material3Expressive/Foundation/Input/LazyLayoutFocus.cs) 持有一次搜索的初始矩形，
共享候选比较和额外项数上限。每个控件仍然拥有自己的视口与临时项，不引入共享列表基类。
不改变外部调用签名。若回退，先撤销日历接入，再把算法移回轮播。按行跳转与越界查找的差异将重新出现。

## 82. 线形进度和范围滑块的语义边界（本轮授权）

原来两处都按本地 10 DIP 扩展可读区域，适用于每侧可以表示为整数像素的缩放比例。固定两仓 `internal/AccessibilityUtil.kt` 在扩展前用 `roundToPx` 取整一侧，再把两倍的像素值让给语义节点。125% 下每侧是 13 px。原写法两侧合计少 1 px。

[SemanticsBounds.Expand](../src/Material3Expressive/Foundation/SemanticsBounds.cs) 在控件局部沿指定轴扩展，再转换到视觉根。线形进度条沿纵轴，范围滑块的两个独立节点沿横轴。焦点环额外空间在上游语义修饰符之外。圆形进度、原生单值 Slider、原生 ProgressBar 均保留原有节点。若需回退，仅将共享函数的单侧距离恢复为 10 DIP。系统读屏软件的最终展示需另验。

## 83. 原生布局动效与显式预测（本轮授权整合 0.5.0）

旧的局部预测树给动画控件提供独立的目标几何，但原生面板只能发布一组实际布局结果。
本轮按远端 `601e60c1` 分离目标的所有权。面板计算目标矩形时，独立帧驱动用 `BoundsMotion`，
已有时间线用 `BoundsTracker`。原生面板的槽位动效用 `MotionSlot` 预留终点、按当前帧分配子项。
列表的每个留存容器拥有自己的起点。`Sheet` 统一处理挂载视图的手势和已提交开合状态。
共享过渡仍负责配对、保留退场内容和绘制覆盖层。

[固定上游](upstream-baseline.json)的 `compose/ui/ui/src/commonMain/kotlin/androidx/compose/ui/layout/LookaheadScope.kt`
分离目标和趋近测量。仅在有限视口内需要共享预测结果的子树使用 `LookaheadRoot`。
显式树在真实布局前发布目标，原生子树终止于 `LookaheadBoundary`。固定分配可以直接预测，固有尺寸需要原生测量。
本轮保留物理内边距、装饰内容尺寸和格式化文本预测。对照的测试使用原生 Decorator、ContentPresenter 和 TextBlock。

`LayoutConstraints` 与 `IConstrainedLayout` 独立传递上下限。对同一最大尺寸的重新测量保留最小值，
显式传入 `Size` 或直接改用其他最大尺寸才清除本次请求。窗格按
`compose/material3/adaptive/adaptive-layout/src/commonMain/kotlin/androidx/compose/material3/adaptive/layout/AnimateBoundsModifier.kt`
的 `BoundsTracker` 独立保留位移和尺寸起点，以 Float 纳秒采样，再逐边取整。

参考[原生布局](../modules/ComposeAnimation/docs/usage/components/native-layout.md)、
[预测布局](../modules/ComposeAnimation/docs/usage/advanced/custom-lookahead-containers.md)
和[升级及回退](GETTING_STARTED.md#composeanimation-050-迁移本轮授权)。
