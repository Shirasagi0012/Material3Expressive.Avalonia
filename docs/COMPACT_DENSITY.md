# Compact 布局密度

桌面应用可在应用、窗口或局部资源中加入 `CompactDensityTokenSource`。ControlCatalog 的 **Color & Density** 提供全局开关和局部预览；切换到具体组件页可以操作同一套控件。[接入示例](GETTING_STARTED.md#compact-布局密度)

下表按默认模板说明各组件族的布局。**直接**表示预设覆盖组件键，**继承**表示复用字段、菜单项等子组件，**保留**表示该部位采用 Standard 几何。自定义内容按自身尺寸测量。表中单位为 DIP，最小高度允许内容继续撑高。

| 组件与变体 | Compact 的作用 |
| --- | --- |
| TextField、StateTextField、SecureTextField、NumericUpDown、ButtonSpinner | **直接／继承**。Filled、Outlined 的字段最小高度 56→48，上下留白跟随标签布局；安全字段和数值编辑器复用字段主题。步进按钮保留独立图标尺寸。 |
| ComboBox、AutoCompleteBox、ExposedDropdownMenu | **直接／继承**。闭合字段跟随 TextField。默认 Expressive ComboBox 的短选项和 AutoCompleteBox 建议行各为 40。Baseline ComboBox 短行为 48。可编辑及只读 ExposedDropdownMenu 的锚点和弹层分别跟随所用字段、菜单项主题。 |
| Menu、ContextMenu、MenuFlyout、MaterialMenuFlyout、DropdownMenuPopup | **直接**。Vertical 弹层、级联子菜单和弹层内的 Expressive 普通、Checkable、Selectable 项使用 44 的交互下限，含辅助文字的行按内容增高。Standard／Vibrant 配色共用几何。Baseline 短行、独立于弹层的菜单项、组标题和分隔线保留原尺寸。MenuBar 顶层维持 40 的视觉下限和原交互宽高。 |
| ListItem、ListBox | **直接／继承**。标准及分段列表的一至三行下限为 48／64／80，上下留白为 8；Legacy 列表跟随行高。原生 ListBoxItem 复用单行下限和上下留白。 |
| Button、ToggleButton、ButtonGroup、Snackbar | **直接／继承**。Small 的视觉容器 40→36，默认交互布局仍为 48。Repeat、Hyperlink、DropDown、组内按钮与 Snackbar 文字动作复用相应主题。其他显式大小等级、Snackbar 容器与关闭按钮保留专用尺寸。普通／Connected 按钮组保留排列间距，避免改变加权分配及按压时相邻动作的可点宽度。 |
| IconButton、SplitButton、SegmentedButton、Chip、FloatingActionButton | **保留**。图标／切换按钮各宽度和大小、原生与 Material 分裂按钮、单选／多选分段按钮、四种 Chip、普通／扩展／切换 FAB 和 FAB 菜单均有自己的操作表面与命中几何。 |
| CommandBar、FloatingToolbar | **直接**。CommandBar 主栏收紧分隔符左右留白，Stacked／Inline／Icon 命令仍按原尺寸分配。溢出普通／切换命令跟随菜单 44 的交互下限。横／纵浮动工具栏沿主轴两端各省 4，交叉轴仍至少 64。显式 Padding 优先；自定义 Shape 用原有容器留白保护边缘命中。 |
| GroupBox、Expander | GroupBox **直接**收紧上下留白和标题间距，有标题时节省 12，无标题时节省 8。Expander **保留**整个可点击的标题行和方向相关的展开布局。 |
| NavigationRail、WideNavigationRail、NavigationSuite | **直接／继承**。窄栏收紧标题到首项以及相邻目的地之间的空白；宽栏与模态宽栏收紧顶部、标题及收起时的项间留白。展开与收起项目的命中尺寸各自保留。自适应 Suite 按实际选用的导航组件呈现。 |
| AppBar、SearchBar、NavigationBar、ShortNavigationBar、NavigationDrawer、TabRow | **继承／保留**。搜索输入跟随字段，AppBarRow 溢出项按实际菜单主题呈现。普通／Flexible／双行及底栏的滚动范围、Docked／WithGap、全屏／Contained 及原位展开搜索的位置关系、导航栏分配、抽屉页宽与目的地、固定／可滚动及原生 TabControl／TabStrip 的命中与滚动几何沿用原值。 |
| DatePicker、DateTimePicker、TimePicker、ScrollField | **继承／保留**。单日与范围的文字输入、CalendarDatePicker 编辑框及部分日历导航按钮随字段或按钮主题。原生 DatePicker／TimePicker 闭合按钮保留 56；月历网格、小时／分钟选择、钟面、滚轮及 ScrollField 页高保留专用尺寸。 |
| AlertDialog、DatePickerDialog、TimePickerDialog、BottomSheet、Tooltip | AlertDialog **直接**收紧内容留白和正文至按钮区的距离。BasicAlertDialog 与面板正文**继承**所放内容。日期弹窗、普通／Vibrant 时间弹窗、BottomSheet 的锚点与拖动把手、简单／富文本提示的位置和箭头**保留**专用几何。 |
| Primitives 原生主题 | **继承／保留**。托管文件选择器与原生页面使用的字段、列表、按钮、命令栏可分别跟随预设。TreeView 标题行保留 40 和 24×24 箭头，TableView 数据行与固定表头保留原有上下留白；应用可以局部设置树节点 MinHeight 或数据行 Padding。窗口／PopupRoot、页面导航、分隔条、文本选择把手、分页器、刷新器及通知卡片保留自己的结构。 |
| Card、Surface、Scaffold、PaneScaffold、PaneScene、WindowSizeClass、Carousel、ScrollView、ScrollViewer、SwipeToDismissBox | **继承／保留**。内容按自己的主题布局；容器、断点、窗格锚点、轮播关键线、视口与手势阈值沿用原值。 |
| CheckBox、RadioButton、Switch、Slider、DragHandle、ScrollBar | **保留**。标记、轨道、手柄、滚动条及其输入区域各自使用原有尺寸。 |
| Text、Icon、Badge、Divider、Scrim、ProgressIndicator、LoadingIndicator、PullToRefresh | **保留**。文字与图标大小、分隔线、遮罩、指示器及刷新距离分别由排版、图形与交互资源控制。 |

局部定制时，覆写消费控件实际使用的组件键。每一跳 `TokenRef` 都从该控件重新查找；父层已为组件键指定具体值时，子层只改旧引用目标不会改变该组件。子层可覆写同一组件键，或将它重新引用到自己的键。[预设决定](DECISIONS.md#42-compact-布局密度预设) · [Token 解析](ARCHITECTURE.md#token-与主题资源系统)
