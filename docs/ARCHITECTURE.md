# 架构与共享能力

本文描述系统核心分层、共享引擎与基础技术契约，为全库的只读技术规范。具体控件的实现、上游基线映射与内部差异，严格保存在各组件目录下的 `INTERNALS.md` 中；跨组件的共享能力已确认决定见 [DECISIONS.md](DECISIONS.md)。

---

## 整体分层与目录职责

组件之间按实际职责单向依赖。宿主负责组合它知道的子组件，公共呈现器接收配置和局部行为，基础层不能依赖具体组件。
`dotnet test tests/Material3Expressive.Tests --filter FullyQualifiedName~ComponentDependencyTests` 从已编译程序集的类型引用和 PDB 源路径检查反向依赖及环，失败信息列出每条边的类型。范围是有源码定位的 C# 类型，纯声明、资源键、反射、XAML 模板与外部消费者仍需查调用方和对应夹具。见 [本轮边界决定](DECISIONS.md#46-组件依赖与滚动宿主)。

| 位置 | 核心职责 |
| --- | --- |
| [Baseline/](../src/Material3Expressive/Baseline) | 颜色调色板、形状、字体、状态、高度与动效的初始默认资源定义。 |
| [Tokens/](../src/Material3Expressive/Tokens) | 强类型 Token 键定义，分为参考级、系统级与组件级三层键。 |
| [Foundation/](../src/Material3Expressive/Foundation) | 跨组件复用的核心支撑能力，包含输入、交互、动效、排版、渲染、弹层与 Token 解析器。 |
| [Components/](../src/Material3Expressive/Components) | 具体控件的实现、主题样式与模板。由各组件目录下的 `README.md` 与 `INTERNALS.md` 自行维护。 |
| [Primitives/](../src/Material3Expressive/Components/Primitives) | 常见原生基础控件（如文本标签、窗口、网格分割条等）的 Material 默认样式。 |
| [MaterialTheme.axaml](../src/Material3Expressive/MaterialTheme.axaml) | 主题总装配入口，合并基础资源并引入各组件样式。 |

### Foundation 子系统职责

- **Input**：内部手势、速度追踪及 Pager 组件共享的 SnapFling 吸附执行流程；组件保留各自的页面定位与规格。Drawer 与 SwipeToDismissBox 通过 `HorizontalDrag` 共享单指捕获、阈值、方向及释放。宿主决定可共享按下的内容，状态决定锚点与结算。触摸及手动动画交接共用 [Lsq2VelocityTracker](DECISIONS.md#78-绝对位置的速度估算本轮授权)，滚轮使用 DifferentialVelocityTracker 的差分 Impulse 算法，不能互换。ScrollField 与经典 Carousel 的逻辑位置可通过 [PagerSaveState](DECISIONS.md#53-pager-的自动位置保存本轮授权) 自动保存，真实放置仍由各自布局决定。两者与月条和日期纵列共用 [ScrollInput](DECISIONS.md#33-pager-组件的桌面滚轮算法复用) 的输入接收、平台换算和运动调度。各组件保留滚动所有权、边界和吸附策略。触摸归属和嵌套余量分别见 [指针归属](DECISIONS.md#56-滚动祖先的指针归属本轮授权) 与 [嵌套滚动](DECISIONS.md#57-分页与日历的嵌套滚动本轮授权)。
  直接拖动按固定 `Draggable.kt` 的 `preProcessVelocity` 采样。调用 `VelocityTracker.Begin/Move` 时同时传入轴向根坐标和根窗口的屏幕原点，单位均为物理像素。按下后阈值以内的移动也参与速度拟合，窗口移动只修正速度样本，拖动位移仍由组件计算。释放仅检查最后一次移动是否已超过 40 ms。当前控件跟踪单个活动指针，尚未移植多指间的速度历史切换。[触摸与窗口移动回归](../tests/Material3Expressive.Tests/DraggableVelocityTests.cs)
- **Tokens**：Token 身份模型、资源树级联组合、引用链路解析与多重绑定转换。
- **Typography**：文字角色聚合、动态继承合并与文字度量换算。
- **Interaction**：指针与按键事件接入、状态层驱动、波纹动画编排与内缩焦点环呈现。
- **预留区域的触摸命中**：`Foundation/Input/ReservedTouchTarget` 供具有独立视觉表面和已分配留白的按钮显式接入。时间选择侧栏的接入依据与原生捕获边界见[共享决定](DECISIONS.md)和[时间选择器维护说明](../src/Material3Expressive/Components/TimePicker/INTERNALS.md)。
- **Motion**：Material 动效参数转换与过渡规格桥接。
- **Rendering**：可变字体图标渲染、几何路径生成与颜色算法桥接。
- **Overlays**：窗口内对话框宿主、模态遮罩与弹层管理。

物理 ScrollViewer 的合成接入由内部 `MaterialScrollCoordinator` 统一占用一个 SmoothScroll
参与槽。按视觉祖先顺序执行 outer→inner pre、正文、inner→outer post；AppBar 独占范围与合成输出，
PullToRefresh 只拥有自己的距离与刷新状态。累计消费不重复包含 pre。仓内 SmoothScroll 模块的异步
释放事务先排空位移快照，再在 UI 调用 pre-fling，完成后把剩余速度交回原惯性；新输入、取消和卸载
使旧事务失效。普通栏没有释放消费者时保持原同步路径。范围与依据见 [决定 §39](DECISIONS.md#39-物理滚动共享参与与异步释放)。
有 post-fling 消费者时，同一事务继续经过正文惯性，以真实剩余速度从内向外调用 UI post-fling，
全部完成后才发 idle/settling。BottomSheet 自动连接其唯一纵向物理正文，锚点与 Float 位移由组件拥有，
确认、状态与吸附留在原 SheetState，不新增第二套滚动或动画引擎。
FloatingToolbar 在工具栏与正文最近共同视觉祖先处观察已消费位移，并在正文释放后调用既有吸附行为；
它不消费正文位移。触摸坐标按同一当前视口变换重投影，避免面板随拖动移动时丢失下一笔位移。
释放时间超过最后移动 40ms 时速度为零，判定复用固定 Core 的停止边界；快速惯性的原平台参数保持。

---

## 桌面翻译

[MaterialTranslations](../src/Material3Expressive/Foundation/MaterialTranslations.cs) 根据 Core
Strings.skiko.kt 的 `localeTagChain` 按语言和地区、语言、英语选取整张表。脚本标签不覆盖地区。
例如 zh-Hant-HK 选择 zh-HK，zh-Hant-MO 没有地区和语言表则选择英语。不要在组件内再次遍历 CultureInfo.Parent。
组件把本组字符串放在自己的 `*Strings.json`，英文对象的键声明所需子集。无需编辑公共字符串枚举。

在根目录执行下列只读检查。源仓路径可替换，版本取自 upstream-baseline.json。

```powershell
./scripts/SyncDesktopStrings.ps1 -CoreRepo D:\source\compose-multiplatform-core
```

为已有组件增加固定 Material 键时，先在该组件英文对象中加入键，使用同一命令追加 `-Update` 后检查差异。
脚本读取三套固定 l10n 映射。普通组件使用 Material3，窗格使用 adaptive-layout，文字上下文菜单使用
Desktop UI 的 platform。统一识别转义语言名及 printf 参数。
它只更新已有译表，遇到未知本地键或未适配的上游格式会报错。测试入口为 MaterialTranslationTests。
内部主题可用 `{m3:ThemeText Text.ContextMenuStrings, Copy}`，参数是组件下译表相对名及键。
[ThemeTextExtension](../src/Material3Expressive/Foundation/ThemeTextExtension.cs) 在资源或模板实例化时读取当前 UI 语言。
只共享原表，不缓存首次查询的语言或某个窗口的实例。已创建的静态菜单需重建主题才会切换语言。
原生控件本身没有对应 Material3 角色时，面向用户和辅助技术的本地措辞放在本组件的 `*Automation.json`。
这些词不参与 Core 同步，也不要求其他组件同时增加相同键。需要为某一语言提供完整的一组键，缺少语言时使用英文。
需要继续支持原生 `DynamicResource` 键时，使用 `ThemeTextResources` 作为该组件的资源字典。
表的键就是既有的资源名。实例化时复制当前语言的词条，保留应用、窗口、控件的局部覆盖能力。
[MaterialTranslationTests](../tests/Material3Expressive.Tests/MaterialTranslationTests.cs) 按嵌入资源发现本地表，核对键集、空值与格式参数个数。
日期历法数据的维护方法另见 [DatePicker](../src/Material3Expressive/Components/DatePicker/INTERNALS.md)。

## Token 与主题资源系统

应用和测试用 `new MaterialTheme()` 或 XAML 的 `<styles:MaterialTheme />` 装配完整主题。
在同前缀的测试程序集先加载时，Avalonia 12.1.5 的 AssemblyDescriptorResolver 可能将未显式加载的库解析为测试程序集。
只验证局部样式时用 [ComponentStyles.Load](../tests/Material3Expressive.Tests/ComponentStyles.cs)，它从主题类型取得程序集再解析路径。
[MaterialThemeTests](../tests/Material3Expressive.Tests/MaterialThemeTests.cs) 独立核验已加载控件库的公开 avares 入口。

Token 系统采用对象引用作为唯一身份标识，支持动态解析与局部覆盖：

- **键模型**：`MaterialTokenKey<T>` 采用实例引用作为键身份，名称仅作诊断用途。
- **资源组合与通知**：`MaterialResource` 优先查询后加入的源，按 Token 和主题变体实例复用源提供的原始值。子源发出 `Changed` 或子源集合变动时，该实例先清空缓存，再向 Avalonia 广播失效通知。见[决定 §41](DECISIONS.md#41-materialresource-复用子源的原始值)。
- **默认主题装配**：`MaterialTheme.axaml` 显式保留样式和令牌源的顺序。新增样式或默认令牌源后可运行 `dotnet test tests/Material3Expressive.Tests --filter FullyQualifiedName~MaterialThemeTests`，核对装配是否完整、默认键是否存在重复提供者。`CompactDensityTokenSource` 由使用方按需添加。
- **令牌解析**　`{m3:Token}` 从使用者所在位置逐个查找引用和派生参数。每个参数可连续跟随四个别名，派生计算可嵌套四层。兄弟参数各自解析。缺少目标、循环或超限时撤销绑定值，不跳过最近的定义。无效主题弹簧和非有限派生透明度遵循[同样的失效与恢复规则](DECISIONS.md#80-弹簧参数与透明度失效本轮授权)。见[决定 79](DECISIONS.md#79-令牌别名与派生深度本轮授权)。
- **绑定目标类型** 直接把 `MaterialTokenKey<double>` 用于 `Thickness` 属性会得到四边等宽的值。非对称厚度使用 `MaterialTokenKey<Thickness>`。组合绑定里的数值仍是 double，按业务次序转换。见[决定 75](DECISIONS.md#75-单个尺寸与四边厚度本轮授权)。
- **绑定优先级合约**：模板内使用 `{m3:Token}` 时默认赋予模板级优先级；手写多重绑定时，外层必须显式声明优先级，避免中间态覆盖低优先级样式。用代码创建的消费控件通过 [LocalTokenBinding](../src/Material3Expressive/Foundation/Tokens/LocalTokenBinding.cs) 在本地值优先级绑定 Token 或组合多个尺寸。没有资源树的行列定义仍从所属网格解析。

---

## 窗口 Insets 消费

已消费的窗口边距沿实际布局父级传播，见[决定 73](DECISIONS.md#73-已消费边距沿实际布局传播本轮授权)。
`MaterialWindowInsets.ConsumePadding` 把逻辑 Padding 累加到祖先消费；`ConsumeInsets` 对物理四边取并集。
两者只传播事实。`MaterialWindowInsetsPadding` 实际应用祖先尚未消费的 Insets，再向子树发布消费，
对应 Foundation windowInsetsPadding。Scaffold / AppBar 读取同一环境；普通/Flexible BottomAppBar 也向内容发布自身消费；NavigationBar、ShortNavigationBar、普通 NavigationRail、普通 WideNavigationRail
也会应用并向真实内容发布消费。三种 NavigationDrawerSheet 应用剩余 Insets 并向内容发布消费，
ModalNavigationDrawer 的内联 Sheet 继承祖先消费。搜索顶栏发布完整消费；普通双行顶栏分别在上行发布全部边、下行发布水平边。
直接内容走视觉父级。ItemsControl 的容器可能跳过面板继承，如果面板与 owner 的消费不同，使用 `ContainerPrepared += MaterialWindowInsets.PrepareItemScope`。控件自己的 add/union 顺序不变。
其他组件需按其上游明确接入。
同一元素同时提供两种消费时先 add 再 union；复杂顺序用嵌套元素表达，不从控件位置猜测消费。
ModalWideNavigationRail 的内联栏继承声明祖先消费，独立 Dialog 弹层从零消费根开始；
调用方直接设在栏上的 ConsumePadding/ConsumeInsets 在两处各自执行。Header 与移动项目的消费跟随实际呈现作用域。卸载时由 PaddingScope 解除旧订阅。
内联布局通过 [WindowInsetsDefaults](../src/Material3Expressive/Foundation/Rendering/WindowInsetsDefaults.cs) 继承实际窗口的系统栏与键盘读数，在组件主题用 `{m3:WindowInsets ...}` 选择需要的边。显式控件属性可覆盖，包括零值。见[决定 72](DECISIONS.md#72-窗口边距的默认来源与选边本轮授权)。

窗口内对话框、菜单、Tooltip、自动补全与停靠搜索从 [PlatformWindowInsets](../src/Material3Expressive/Foundation/Rendering/MaterialWindowInsets.Platform.cs) 订阅 TopLevel，窗口的 SystemBarsOverride 与 SoftwareKeyboardOverride 可分别覆盖平台值。弹层声明用 SetSceneInsets 在呈现期间切换消费根，关闭时恢复继承。参见[决定 68](DECISIONS.md#68-弹层的系统边距与物理坐标本轮授权)。内联用法与验证见 [Scaffold](../src/Material3Expressive/Components/Scaffold/README.md#自动应用窗口-insets)。

## 物理坐标与镜像

[VisualCoordinates](../src/Material3Expressive/Foundation/VisualCoordinates.cs) 沿视觉树累计 Avalonia 实际引入的镜像。
`HasMirroredCoordinates` 判断本地 X 轴相对指定祖先的方向，默认沿到根。`PhysicalOriginIn` 将视觉对象
物理左上角变换到祖先，从祖先物理左侧起算，包含应用设置的 RenderTransform。起点与控件实际大小分开处理。
`ReflectLayoutMirror` 在同一控件的本地坐标和物理坐标间双向转换，可保留边界外的按压原点。
交互控制器向组件的 `PressPositionMapper` 提供物理坐标，返回值按实际反馈宿主宽度再换回本地坐标。
普通反馈仍用 TranslatePoint 直接跨控件映射。只有需要固定 Compose 的物理坐标时才转换。Tooltip 等需要跳过锚点自身变换的场景从父级选起点。
窗口切换、FlowDirection 变更及原生坐标策略的例外不能通过读取一个 RTL 标志推断，见[决定 63](DECISIONS.md#63-镜像与滚动退出位置本轮授权)。

[SemanticsBounds](../src/Material3Expressive/Foundation/SemanticsBounds.cs) 供对应上游 `IncreaseHorizontalSemanticsBounds` 或 `IncreaseVerticalSemanticsBounds` 的自动化节点使用。传入实际语义主体和扩展轴，不改变布局、输入或焦点环的范围。[决定 §82](DECISIONS.md#82-线形进度和范围滑块的语义边界本轮授权)

## 横向内容排列

`MaterialHorizontalArrangement` 提供固定 Foundation Horizontal 的物理像素排列，当前由 Chip、ButtonGroup、BottomAppBar、独立及原生 Expressive 菜单项、DateRangePickerHeadline 消费。
内置六种分布、Absolute、带正负间距与逻辑对齐的 SpacedBy，以及不可变派生实现；Spacing 在测量时解析为像素，
Arrange 输出各子项物理左坐标。组件仍负责自己的槽存在规则、权重/最小尺寸和 RTL 原生镜像转换，不是公共通用 Row。
配置、迁移和范围见 [决定 §36](DECISIONS.md#36-组件横向排列能力)。

## 排版系统

排版层通过角色聚合与就近合并提供统一的文字规格：

- **角色聚合**：使用 `MaterialText.Style` 指定文字排版角色，按需将字体族、粗细、行高与字号批量投影到目标控件。
- **应用默认排版**：非 Popup 的 TopLevel 使用 BodyLarge 派生样式，将行高覆盖为自动值，允许普通文字随原生字号变化重新测量。显式角色及组件提供的 Token 行高保持不变，适配边界见 [DECISIONS §40](DECISIONS.md#40-应用默认排版使用自动行高)。
- **默认值级联**：容器上的 `MaterialText.Style` 只为有值的字段提供原生继承属性。部分样式可覆盖单个字段，清空字段后恢复祖先值。见[排版优先级](../src/Material3Expressive/Foundation/Typography/README.md#选择合并和优先级)。
- **单位换算**：排版配置统一以设备独立像素存储，比例缩放与相对单位在解析消费点执行换算，不替换原生文本排版引擎。
- **字距与分行**　[GlyphSpacing](../src/Material3Expressive/Foundation/Typography/GlyphSpacing.cs) 在硬换行与连写片段需要更正时为显示段落和编辑器准备原生字形。每次排版独占一份缓存，按段落绝对起点写入。 [显示与命中](../src/Material3Expressive/Components/Text/INTERNALS.md#字距与段落宽度本轮授权) · [编辑与遮蔽](../src/Material3Expressive/Components/TextField/INTERNALS.md#连写与显示坐标本轮授权)
- **文字绘制**　[GlyphDrawing](../src/Material3Expressive/Foundation/Typography/GlyphDrawing.cs) 为普通段落与编辑器的显示投影计算字形位置及阴影。文字选项和阴影走[样式投影](../src/Material3Expressive/Foundation/Typography/README.md#字形阴影本轮授权)。新增字段时用 `AllStyleFieldsMergeBindAndReachInheritedText` 检查合并、绑定与继承，再单独验证端点插值和实际绘制。
- **段落度量**　[ParagraphLine](../src/Material3Expressive/Foundation/Typography/ParagraphLine.cs) 在物理像素下计算塑形段的原生行位置、目标行框和绘制基线。文字控件负责测量、绘制和交互，编辑器负责把需要的行框写入原生布局。角色行高及独立行高的范围见 [§54](DECISIONS.md#54-排版角色的行距继承本轮授权)。
- **字形与字素**　[GlyphCluster](../src/Material3Expressive/Foundation/Typography/GlyphCluster.cs) 保留塑形后原有的字形顺序和字节比例，供编辑器着色和段落查询共用。[GraphemeBounds](../src/Material3Expressive/Foundation/Typography/GraphemeBounds.cs) 按 UTF-16 来源组合可见的完整字素。密码投影只传显示字形、遮蔽后的显示串及必要的 UTF-16 边界表，不向排版层提供原文。
- **文字基线**：自定义槽根通过 `MaterialTextBaseline.First/Last` 发布相对自身顶边、排除 Margin 的 DIP 基线，供对齐该内容的布局消费；属性不继承，变化使祖先重新测量。共享读取器处理显式值、原生文字、内容呈现器及内部可选提供接口；BadgedBox 通过该接口仅转发锚点的测量基线。显式覆盖优先。Panel、Decorator、UserControl 的组合基线按可见子项的实际排列位置合并，布局后按需重新测量祖先。ContentControl 只从已注册的内容呈现器转发，不猜测模板内部类型和留白。用法见 [Typography](../src/Material3Expressive/Foundation/Typography/README.md#自定义内容的文字基线)。

---

## 颜色、图标与阴影

- **颜色算法**：通过接入颜色工具算法生成调色板，`ColorScheme` 将算法计算结果桥接到系统 Token。
- **可变字体图标**：由底层图标库提供字体轴支持，`MaterialSymbol` 作为统一控件入口。`MaterialSymbol.DefaultSize` 作为可继承的尺寸提示属性，由各组件在呈现位置提供默认值，显式宽高优先。
- **窗口捕获保护**　需要系统捕获限制的 Dialog 或独立菜单在打开前显式申请，由 [WindowCaptureProtection](../src/Material3Expressive/Foundation/Overlays/WindowCaptureProtection.cs) 处理平台读回及宿主接入。保护作用于整个窗口，失败时不挂载弹层，见[决定 70](DECISIONS.md#70-窗口级捕获保护本轮授权)。
- **虚拟化列表的焦点**　[LazyLayoutFocus](../src/Material3Expressive/Foundation/Input/LazyLayoutFocus.cs) 按固定的二维距离规则从已布局容器选择候选，并提供超出视口时可追加的项数上限。容器决定临时项的生成顺序、布局与回收。[输入约定](../src/Material3Expressive/Foundation/Input/README.md#视口内外的焦点搜索)
- **返回进度与前台弹层**　Material3 组件共用 [PredictiveBack.Transform](../src/Material3Expressive/Foundation/Input/PredictiveBack.cs) 的范围校验与固定 BackHandler.kt 曲线。各组件持有其位移、缩放和取消语义。自适应导航的比例和曲线属于独立的 ThreePaneScaffoldScene.kt。窗口返回的优先级由 [OverlayBack](../src/Material3Expressive/Foundation/Overlays/OverlayBack.cs) 读取实际宿主顺序，控件无需登记全局栈。
- **窗口内弹层溢出**　呈现阴影或弹簧放大的 Popup 用 `OverlayOverflowStyle.Install(popup)`，XAML 内的 Popup.Styles 直接放 `<m3:OverlayOverflowStyle />`。仅开放 OverlayPopupHost 和模板 LayoutTransformControl 两处包装的裁剪，显式调用方样式优先。见[决定 §67](DECISIONS.md#67-缩放与半透明层的像素边界本轮授权)。
- **缩放与整体透明度**　对于布局已对齐像素、逐帧替换 ScaleTransform 的专用层，在父级启用整体透明度，并以 `ScaledLayerClip.Bind(scope, layer)` 接入离屏边界。保持组件的轴心和生命周期。适用条件及回退见[决定 §67](DECISIONS.md#67-缩放与半透明层的像素边界本轮授权)。
- **阴影绘制**：基于 Skia 图元绘制阴影，支持平面的线段、二次曲线与局部轮廓；Surface 传入 DIP 几何，MaterialSkiaShadow renderer 统一生成物理像素路径并从 CTM 消去 density。固定原生曲线分支、blur fallback 与平台验证范围见 [决定 §20](DECISIONS.md#20-阴影坐标接入与固定原生曲线分支)。

---

Avalonia 能直接更新合成器中的画刷。自行缓存 Color 或 Opacity 的绘制代码需要重算快照。
在画刷属性改变时用 [BrushSnapshotObserver.Track](../src/Material3Expressive/Foundation/Rendering/BrushSnapshotObserver.cs)
替换纯色画刷的弱订阅，回调重新计算有效颜色或调用 InvalidateVisual。复制渐变或平铺参数时传入
`includePatterns: true` 同时跟踪渐变点、集合、变换和画笔源属性。源对象内部的任意子树变化不在快照订阅范围内。
原生绘制直接传递画刷时无需额外监听。示例见[时间选择器](../src/Material3Expressive/Components/TimePicker/INTERNALS.md#表盘画笔和透明度本轮授权)。

## 表面容器与轮廓几何

`MaterialSurface` 是全库统一的承载容器，承担背景、边框、阴影与圆角过渡：

- **色调高度环境**：`MaterialTonalElevation.IsEnabled` 是默认 true 的继承开关，对应固定上游 LocalTonalElevationEnabled。关闭只跳过 Surface 色的着色，仍累计嵌套高度，不影响阴影；后代可显式重开。组件专属的非 Surface 着色门控保持独立。

- **绘制管线**：底层先绘制阴影与背景几何，中间层处理内容与裁剪，顶层叠加交互反馈与内缩描边，避免内容圆角与阴影产生重叠伪影。
- **几何与形状插值**：形状支持绝对像素与百分比混合定义，在动画过渡中按比例归一化，各绘制层共享同一轮廓。
- **Tooltip 路径并集**：内部几何入口让 Tooltip 的容器和箭头共用背景、内容裁剪及路径阴影；不改变测量，也不扩展圆角描边/交互契约。阴影快照及多轮廓回退见 [决定 §27](DECISIONS.md#27-tooltip-并集轮廓与路径阴影入口)。
- **描边处理**：均匀圆角采用内缩算法计算外框，非对称圆角通过内外轮廓布尔相减绘制，保证高精度对齐。
- **路径型圆角描边**：内部 SurfaceOutline 的显式路径分支用于 Carousel 的 MaskShape，保留上游通用路径的离屏双宽描边、反向路径擦除及整数像素缓存边界。默认 Surface 描边不切换；适用范围见 [决定 §29](DECISIONS.md#29-carousel-路径描边)。
- **合成线程轮廓**。内置形状在 UI 线程通过 [CaptureOutline](../src/Material3Expressive/Foundation/Rendering/MaterialShape.cs) 取得只持有逻辑角或不可变曲线数据的绘制函数。合成线程按当前矩形向 `IGeometryContext` 写入，与 UI 的 `CreateOutline` 共用绘制和单位换算。第三方形状可在 `CreateOutline` 内访问控件，只能在 UI 线程调用。
- **显式路径形状**：`MaterialShape` / `CutCornerShape` / `RoundedCornerShape` 由 Surface 提供共享绘制，Card、Button、IconButton、ToggleButton、SplitButton、普通/Extended FAB、FloatingToolbar、Chip、PullToRefreshIndicatorBox、DragHandle、SegmentedButton、ListItem、Snackbar、PlainTooltip/RichTooltip 及独立 Menu 容器/组/项按各自上游入口接入。`RoundedPolygonShape` 将仓内 MaterialShapes 的预设或自定义多边形接入同一入口，按两轴缩放并以控制点边界居中。可观察形状返回闭合 DIP 路径；共享快照供背景、内容裁剪、阴影、均匀描边和交互反馈消费。ListItem/Menu 的圆角与切角同族逐角插值，混合类型按固定 Interpolatable 的中点规则选取端点；百分比随短边重算，RTL 在消费点抵消原生镜像；null 保留既有圆角路径。范围与焦点图层语义见[决定 §35](DECISIONS.md#35-surface-与-card-的显式路径形状)。

---

## 交互反馈与状态驱动

当上游在重组期间发出清理事件、本地原生回调必须同步发出时，内部可用 `FromComposition` 标记这条事件。
事件流本身仍同步。仅已验证的组合消费者在下一帧应用视觉结束。普通输入和外部发出的事件不带此标记。
当前范围限于 [RangeSlider 与标签](../src/Material3Expressive/Components/Slider/INTERNALS.md#生命周期与帧提交本轮授权)。

- **事件流模型**：`MaterialInteractionSource` 提供 UI 线程上的配对事件流，结束事件引用开始对象，订阅从后续事件开始。`MaterialInteractionController` 将原生输入接入该流，通过内部 `IInteractionPresenter` 读取呈现参数并通知绘制。组件独立维护形状、高度等收集状态，源替换和模板重建的生命周期见各组件内部契约。
- 配对与筛选由 [MaterialInteractionEvent](../src/Material3Expressive/Foundation/Interaction/MaterialInteractionSource.cs) 负责。用 `UpdateActive` 和关注的 `InteractionState` 更新按到达顺序排列的列表。只跟踪按压时用 `UpdatePresses`，在每条事件上读取当前结果。上游明确使用计数器的控件保留计数语义。[取舍与迁移](DECISIONS.md#76-配对事件的收集范围本轮授权)
- **状态层与波纹**：状态层按存活顺序选择交互，并以开始对象身份判断动画重启，同类型的新交互也会重新启动动画。波纹动画独立持有子生命周期，按压释放与取消时执行平滑淡出。
- **焦点环机制**：`MaterialInteraction.FocusFeedback` 提供透明度与内缩焦点环两种模式，独立呈现器负责动画与四角不等圆角绘制。Surface / Switch 切换模式时重建 indication；CheckBox / RadioButton / ListItem 更新同一 ripple 配置，保留活动反馈。配置与缓存契约见 [Interaction](../src/Material3Expressive/Foundation/Interaction/README.md)。
- **直接内容的尺寸约束** 在对应 Compose `Box` 或 `Column` 的直接测量边界调用 `ChildConstraints.Apply`，然后按原路径测量。默认只限制上限，传播下限时显式传入最小尺寸。扣除 padding，子项自身的 margin 由共享实现处理。仅在已核对的容器使用，边界与迁移见[决定 §66](DECISIONS.md#66-直接内容的尺寸约束本轮授权)。
- **最小交互留白**：`Sys.MinimumInteractiveSize` 在 Standard 下为 48 DIP，在 [Compact](COMPACT_DENSITY.md) 下为 28 DIP。已有组件键通过 `TokenRef` 取默认值。直接使用共享下限的布局在消费点绑定默认尺寸，以免遮住祖先显式设置的 `MaterialInteractiveSize.Minimum`（含 0）。该下限预留布局空间，绘制边界由内容决定。自定义内容使用 `MinimumInteractiveComponent`，布局后的子树可经 `MaterialInteractiveSize.TryGetAlignmentLines` 读取左、上对齐线。
  通过 `MaterialInteractiveSize.Minimum` 建立可继承的布局环境，为触摸与无障碍操作预留外层空间，不强行扩张绘制边界。自定义内容使用 `MinimumInteractiveComponent`，布局后的子树可经 `MaterialInteractiveSize.TryGetAlignmentLines` 读取左、上对齐线。独立的首次触摸扩张仅由明确接入 ReservedTouchTarget 的控件提供，见[规则与边界](DECISIONS.md#59-小型控件的首次触摸本轮授权)。

---

## 动效运行时接入

**动效来源（本轮授权）** 以前默认资源、无主题回退和测试宿主分别填写弹簧参数，切换主题的测试常只改一个速度。
[MotionScheme](../src/Material3Expressive/Foundation/Motion/MotionScheme.cs) 分别对应固定两端
`ExpressiveMotionTokens.kt` 和 `StandardMotionTokens.kt`。
[MotionTokenSource](../src/Material3Expressive/Baseline/Motion.cs) 从同一项规格派生标量和 `SpringSpecRef`，
使无主题回退与默认值共享来源，局部标量仍在消费位置解析。两套规格可随各自的上游文件独立升级。
[显式选择 Standard](GETTING_STARTED.md#主题与定制) 时，按资源作用域设置整套，避免在组件内重写数值。
`PaneMotion.kt` 和 `PaneExpansionState.kt` 自行指定刚度及阈值，数值碰巧相同的参数保留在窗格实现中。

动画系统统一接入底层动画引擎：

- **作用域生命周期**：普通窗口按需建立唯一根时钟，自定义时钟通过 `AnimationScope.Initialize(topLevel, source)` 在首次使用前注入；控件通过 `AnimationScope.Get(owner)` 接入。`CreateChild(...)` 用于跟随父作用域结束的独立动效。每次挂载都重新创建、离树即释放的状态用 [CreateAttachment](../modules/ComposeAnimation/docs/usage/animation-scope.md#一次视觉挂载本轮授权)，避免重建旧父级时丢掉刚接入的新状态。
- 应用持有的状态需要跟随多个视图时，`StateAnimationHost` 持有挂载视图及窗口子作用域。默认仅接受同一窗口。允许转交的状态用 `Detach` 返回值识别旧时钟已释放，重置自己的运行资源。局部呈现、手势和回调仍由视图管理。见决定 74。
- 面板已计算目标时使用[原生布局动效](../modules/ComposeAnimation/docs/usage/components/native-layout.md)。需要共享目标的有限子树使用[显式预测](../modules/ComposeAnimation/docs/usage/advanced/custom-lookahead-containers.md)。最小约束可单独传递，见[决定 83](DECISIONS.md#83-原生布局动效与显式预测本轮授权整合-050)。
- **属性输出**：`scope.BindAnimatedValue(target, property, source)` 以 Animation 优先级贡献采样；源/目标类型不同时使用带纯 `project` 的重载。释放恢复底层值。`SubscribeValue` 适用于绘制失效或普通运行时字段，不用它直接覆写动画目标的 Avalonia 属性。
- **重组消费的显示值**：`BindFrameCommittedValue` 与 `ScheduleFrameCommit` 共用现有帧末队列，先捕获本批显示值，再执行配置 effect；effect 的写入进入下一批。FAB 高度使用它区分运行时 snap 与已提交显示值，普通直接绘制消费不迁移。不是完整重组或渲染完成屏障。
- **规格转换** 模板中可能暂时缺值或由本地属性直接设置的 Material 弹簧，统一用 `spec.IsReady` 或可空模式 `spec is { IsReady: true }` 判断。组件仍决定缺值时如何处理、是否要求正阻尼，以及在目标值单位下使用哪个阈值。范围与迁移见[决定 80](DECISIONS.md#80-弹簧参数与透明度失效本轮授权)。
- **释放保证**：控件从视觉树断开或模板重建时，必须释放关联的子作用域，避免后台时钟泄漏。
- **无限动画拦截**：`FrameScope.InfiniteAnimationPolicy` 按作用域继承，覆盖 `InfiniteTransition` 和无限规格的帧请求。由多个任务组成的无限效果在发起处用 `RunInfiniteOperationAsync` 包裹，见[拦截无限动画](../modules/ComposeAnimation/docs/usage/animation-scope.md#拦截无限动画)。
- **帧末目标提交**：`AnimationScope.WaitForFrameEndAsync(ct)` 在帧内调用时等待当前采样批次结束，帧间调用时等待下一批次结束；不额外推进动画帧，随作用域及调用方取消。它不等待布局或渲染，也不提供 Compose 重组运行时。下拉刷新箭头通过下述 AfterFrame 模式提交透明度目标。
- **保留状态的提交模式**：`AnimatedState.Create(owner, value, AnimationCommitPhase.AfterFrame, AnimationInterruptionMode.Restart)` 对应固定上游 animateAsState 的帧末提交及先取消后重启。默认重载保留帧前提交与速度接续。导航选择轨迹和搜索顶栏颜色显式采用新模式；不是统一延迟所有动画，具体边界见 ComposeAnimation 的 animated-state 使用说明。
- **动画推进与停止**：每窗口共享 FrameClock 通过可复用注册直接采样，Task 仅表示运行结果。替换、调用方取消、Scope 结束分别返回 `Interrupted`、`Canceled`、`ScopeEnded`，真实错误继续报告。顺序流程先检查结果再启动下一步；一次性提交用 `WaitForNextFrameAsync`/`WaitForFrameEndAsync` 的 bool，长时间信号等待用 `WaitForSignalAsync`。帧批次、速度接续和清理先于接管的顺序不变，见决定 32。

### 动画中的应用内容槽

固定 Core 在组合时读取应用状态，在测量时读取布局状态。布尔显隐只控制可见目标的提交。
工具栏两侧和停靠搜索结果的模板使用 [FrameCommittedContentPresenter](../src/Material3Expressive/Foundation/FrameCommittedContentPresenter.cs)
连接 `Slot` 与 `SlotTemplate`。动画中通过 `ScheduleFrameCommit` 在旧段采样后呈现同批最后一份数据。
替换现有 Control 时立即释放旧视觉对象，暂存原测量值并遵守新约束，帧末失效测量。
首次挂载、换动画作用域或空闲时直接使用当前值，卸载取消排队。
现有子项触发的重测保持即时。普通内容容器无须使用此入口。

---

## 弹层与滚动体系

[OverlayFocus.TabStops](../src/Material3Expressive/Foundation/Overlays/OverlayFocus.cs) 从实际挂载的视觉树中取可见、启用、可聚焦的 Tab 停靠点。
逻辑父级可能仍是弹层外的声明控件。相同 TabIndex 保持视觉树次序。菜单自行决定循环，带动作提示则允许回到锚点和页面。

- **弹层宿主**：模态弹窗通过顶层窗口的 `PART_VisualLayerManager` 接入统一的覆盖图层，共享遮罩与输入阻挡行为。可能嵌在其他弹层内的声明在新建宿主前调用 `OverlayMount.DeferNestedOpen(this, UpdatePresentation)`，回调重新读取当前请求。见[决定 71](DECISIONS.md#71-嵌套弹层的挂载与释放本轮授权)。
- **平滑滚动**：为滚动容器提供物理惯性支持，滚动条与视口测量保留原生行为，通过统一的增量接入点处理位移积分。
- **视口联动**：应用栏和搜索顶栏通过同一滚动作用域与主物理滚动视口协同，共享动态范围和合成输出。搜索保留整笔预滚动消费与反向布局分支，普通应用栏沿用实际位移消费；Scaffold 只连接正文中唯一的主视口。具体接入范围见决定 18。
