# Compact 布局密度

库提供两套预设。默认的 **Standard** 跟随[固定 Compose 基线](UPSTREAM_BASELINE.md)。**Compact** 面向键盘和鼠标操作的桌面应用，缩小交互布局、排版、图标与圆角，同时为复杂内容保留自然测量空间。希望保留较大触摸区域时，可以在对应区域继续使用 Standard，或单独提高交互下限。

## 试用与接入

- `dotnet run --project src/Material3Expressive.Catalog -- --density` 并排显示两组可操作的设置表单，标出实际高度。勾选 **125% text** 可单独放大文字。
- `dotnet run --project examples/ControlCatalog -- --page foundation.theme-color` 打开 **Color & Density**。全局开关会更新当前控件和后续打开的页面。右侧局部 Compact 示例保持紧凑。
- 在应用、窗口或局部资源中加入 [CompactDensityTokenSource](../src/Material3Expressive/Tokens/CompactDensityTokenSource.cs)。[XAML 示例](GETTING_STARTED.md#compact-布局密度) · [设计决定](DECISIONS.md#42-compact-布局密度预设)

### 局部调整与还原

下面让一个区域使用 Compact，并加大其中按钮的交互占位。`scope` 是已经使用 Material 主题的容器。

```csharp
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;

var density = new MaterialResource();
var compact = new CompactDensityTokenSource();
scope.Resources.MergedDictionaries.Add(density);
density.Children.Add(compact);
scope.Resources[MaterialTokens.Comp.Button.MinimumInteractiveSize] = 36d;

// 撤销局部调整，重新使用 Compact 的默认值。
scope.Resources.Remove(MaterialTokens.Comp.Button.MinimumInteractiveSize);

// 回到外层密度。外层未启用 Compact 时即为 Standard。
density.Children.Remove(compact);
```

同一 `MaterialResource` 内后加入的 `ITokenSource` 优先。可以在预设之后叠加自己的源，也可以直接覆盖少量资源键。每一跳 `TokenRef` 都从消费控件所在位置查找。如果某个组件键已设成具体值，调整它原来引用的键不会再影响这个组件。[解析与覆盖顺序](ARCHITECTURE.md#token-与主题资源系统)

### 从早期预设升级

已启用 Compact 的视图会自动采用新的桌面尺寸。对包含触摸操作的区域，可在父控件设置 `m3:MaterialInteractiveSize.Minimum="48"`，同时检查有自己命中几何的分页、树和表格。以下几处定制也需要留意。

- [MaterialSymbol](../src/Material3Expressive/Components/Icon/README.md) 未指定槽位时，`DefaultSizeProperty` 的原始值为 `NaN`。读取有效提示请用 `MaterialSymbol.GetDefaultSize(symbol)`。
- [普通 FAB](../src/Material3Expressive/Components/FloatingActionButton/README.md) 分别读取 `ContainerWidth` 和 `ContainerHeight`。过去只改高度来调整两轴的调用方应同时设置宽度。
- [CommandBar](../src/Material3Expressive/Components/CommandBar/README.md) 现在会为超出指示器的大图标预留完整空间。使用自定义大图标时，Standard 的主栏也可能增高。
- [TableView](../src/Material3Expressive/Components/Primitives/README.md) 的行和固定列头共同读取 `Comp.TableViewCell.RowPadding`。旧静态资源 `MaterialTableViewRowPadding` 仍提供 Standard 值。

### 表面、交互区域和文字各自测量

- `Sys.MinimumInteractiveSize` 为使用共享最小交互布局的控件提供默认下限，Standard 为 48 DIP，Compact 为 28 DIP。Button、Chip、DragHandle 和 Menu 有各自的引用键。支持 `MaterialInteractiveSize.Minimum` 的控件优先读取显式继承值，包含 0。设为 0 只取消这层额外留白，控件自身的最小尺寸仍有效。
- 例如 Small Button 在 Standard 下表面高 40、外层高 48，在 Compact 下两者都是 30。Compact Chip 的表面高 26、外层高 28。表格行、分页点、日历格和滚动条等有独立几何，不能用共享下限推断每个命中区域。
- 系统文字角色按 `sp` 设置，保留 `Sys.TypeScale.FontScale`、字体和字重。下表的普通和强调角色使用相同的字号与行高。在局部作用域中，普通文字可能仍继承外部已解析的排版。在容器上设置 `m3:MaterialText.Style="{m3:Typography BodyLarge}"` 可以从该区域重新解析角色。[排版用法](../src/Material3Expressive/Foundation/Typography/README.md)
- 独立字体图标、无固有尺寸的 `MaterialIcon` 和原生 `PathIcon` 的默认框为 18 DIP。图标槽可另给尺寸提示，显式宽高按轴优先，位图和自定义内容仍按自己的约束测量。形状采用更小的圆角半径，保留 `None` 和 `Full` 的语义。

| 文字角色（字号 / 行高，sp） | Large | Medium | Small |
| --- | ---: | ---: | ---: |
| Display | 40 / 48 | 34 / 42 | 28 / 36 |
| Headline | 24 / 32 | 21 / 28 | 18 / 24 |
| Title | 17 / 24 | 14 / 20 | 13 / 18 |
| Body、Label | 13 / 18 | 12 / 16 | 11 / 14 |

## 组件覆盖

下表列出 Compact 代表性默认值，单位为 DIP。实测高度受字体、换行、父约束和显式属性影响。各变体的精确值见[预设源码](../src/Material3Expressive/Tokens/CompactDensityTokenSource.cs)和[组件文档](COMPONENTS.md)。

| 组件族 | Compact 下的布局 |
| --- | --- |
| Button、ToggleButton、ButtonGroup | 从 XS 到 XL 表面高 26 / 30 / 36 / 48 / 64，图标 16 / 18 / 20 / 24 / 32。组内间隔、图标留白和压缩下限同步调整。 |
| IconButton、SplitButton、SegmentedButton、Chip | Small 图标按钮 28，分裂按钮沿用各档的宽度及最小值规则，分段按钮 28，Chip 图标 16、头像 20。 |
| FAB、Extended FAB、Toggle FAB、FAB Menu | 四档 FAB 32 / 40 / 48 / 56。扩展按钮调整文字和图标间距，菜单项高 36。 |
| CheckBox、RadioButton、Switch | 复选和单选标记 16，外层默认 28。开关轨道 36×22，默认布局槽 36×28，按压及选中滑块跟随轨道。 |
| Slider、RangeSlider、DragHandle、ScrollBar | 滑块手柄 3×24、轨道厚 8。拖柄静止时 3×24。交互及展示滚动条厚 6 / 3。 |
| TextField、StateTextField、SecureTextField、NumericUpDown、ButtonSpinner | 单行无标签字段首选最小 160×32，默认字体下 Filled 内标签约高 38、Outlined 缺口标签约高 39。步进按钮和图标槽使用 28。 |
| ComboBox、AutoCompleteBox、ExposedDropdownMenu、SearchBar | 闭合字段复用 TextField，短选项与建议行 28。搜索输入首选 240×32，顶栏高 36。 |
| Menu、ContextMenu、MenuFlyout、DropdownMenuPopup | 菜单栏、Baseline 和 Expressive 短行 28，辅助文字可撑高，分组标题下限 24，图标 18。 |
| CommandBar、FloatingToolbar | 主栏图标或横排命令高 32，堆叠 38，溢出短行 28。原生宽度估算仍为更多按钮预留 48。浮动工具栏交叉轴 40。 |
| ListItem、ListBox、TreeView、TableView、文件选择器 | 单行至三行 32 / 44 / 60，Legacy 与分段列表共用行高。ListBox 短行 32，树标题和表格默认短行约 26。文件选择器跟随字段、列表与表头布局。 |
| Expander、GroupBox | 展开标题下限 32，容器内容左右留白 8。GroupBox 上下留白 6、标题间距 4。 |
| NavigationBar、ShortNavigationBar、NavigationRail、WideNavigationRail、NavigationDrawer、NavigationSuite | 导航栏 48 / 44，窄轨宽 52，宽轨收起宽 56、展开宽 164–248，抽屉自动宽 180–248。Suite 跟随当前导航形式。 |
| AppBar、TabRow、TabControl、TabStrip | 小顶栏高 44，底栏 48，Flexible 底栏 44。单行标签页 34–36、上下图文至少 54，滚动标签最小宽 58。 |
| DatePicker、DateRangePicker、DatePickerDialog | 单日历宽 268，左右各留 8，七列各 36，行高 32。年月选择、范围输入和对话框操作区使用相应的紧凑尺寸。 |
| TimePicker、TimeInput、TimePickerDialog、ScrollField | 钟面直径 208，普通时间字段 64×60，滚轮项高 38。Vibrant 的周期选择、切换按钮和弹窗布局分别适配。 |
| 原生 DatePicker、TimePicker、CalendarDatePicker、Calendar | 闭合字段下限 32。滚轮项 32，日历内容宽 252，日期行高 32。 |
| AlertDialog、BottomSheet、Scaffold | 对话框默认宽 232–480，留白 14。底部面板最大宽 512、默认露出 36。Scaffold 的 FAB 留白 10。 |
| Snackbar、Tooltip、Badge、通知 | Snackbar 单行 36、双行下限 48，简单提示下限 32×20，富提示收紧正文与动作区。徽标下限 5 / 14。原生通知卡片默认宽 300，密度由窗口或通知管理器的资源决定。 |
| ProgressIndicator、LoadingIndicator | 普通线形 160×3，普通圆形与波浪圆形直径 28 / 36。加载指示器容器 32、活动图形 26。 |
| 原生页面、PipsPager | 抽屉默认宽 240，返回与展开操作跟随交互布局。分页项 18，普通与选中圆点 4 / 8。 |
| PaneScaffold、PaneScene | 默认分栏拖柄的命中区为 28×28。`MinTouchTargetSize` 单独控制最小命中宽度，切换时重新排列拖柄，保留窗格锚点。 |
| Card、Surface、Carousel、ScrollView、SwipeToDismissBox、PullToRefresh | 使用相应的形状、交互留白与子组件尺寸。窗口断点、轮播关键线、滚动和手势阈值保持各自定义。 |

Density 不改变屏幕 DPI、系统输入类型、用户自定义模板、显式宽高或应用自己的布局间距。双端 VisualParity 以 Standard 为 Compose 对照。Compact 以真实控件测量、命中、焦点、RTL、放大文字和运行时切换测试为依据。
