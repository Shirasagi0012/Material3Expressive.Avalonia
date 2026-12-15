# SearchBar

`SearchBar` 与独立停靠、带间隙或全屏展开控件通过同一个 `SearchBarState` 组合收起表面和搜索呈现。`DockedSearchBar` 保留布尔展开状态的原位容器；`SearchBarInputField` 提供配套单行输入。查询与展开状态由应用管理。

## 基础用法

先加载 `MaterialTheme`。

```xml
<m3:DockedSearchBar xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                    x:Name="Search" IsExpanded="{Binding IsExpanded}" CollapseRequested="CollapseSearch">
  <m3:DockedSearchBar.InputField>
    <m3:SearchBarInputField Text="{Binding Query, Mode=TwoWay}" PlaceholderText="搜索"
                           IsExpanded="{Binding IsExpanded, ElementName=Search}"
                           ExpansionRequested="OpenSearch" SearchRequested="SubmitSearch" />
  </m3:DockedSearchBar.InputField>
  <ScrollViewer>
    <StackPanel Margin="16" Spacing="8">
      <Button Content="第一个结果" />
      <Button Content="第二个结果" />
    </StackPanel>
  </ScrollViewer>
</m3:DockedSearchBar>
```

`OpenSearch` 将视图模型的 `IsExpanded` 设为 true；`CollapseSearch` 设为 false；`SubmitSearch` 使用当前 `Query` 发起搜索。Catalog 的 **Docked search** 提供完整接线、查询过滤和选择结果示例。

独立弹层使用同一个状态实例，收起和展开输入使用不同控件实例：

```xml
<Window.Resources>
  <m3:SearchBarState x:Key="SearchState" />
  <m3:TextFieldState x:Key="QueryState" />
</Window.Resources>
<Grid>
  <m3:SearchBar State="{StaticResource SearchState}">
    <m3:SearchBarInputField State="{StaticResource SearchState}"
                           EditingState="{StaticResource QueryState}" PlaceholderText="搜索组件" />
  </m3:SearchBar>
  <m3:ExpandedDockedSearchBar State="{StaticResource SearchState}">
    <m3:ExpandedDockedSearchBar.InputField>
      <m3:SearchBarInputField EditingState="{StaticResource QueryState}" State="{StaticResource SearchState}"
                             PlaceholderText="搜索" SearchRequested="SubmitSearch" />
    </m3:ExpandedDockedSearchBar.InputField>
    <ScrollViewer><ItemsControl ItemsSource="{Binding Results}" /></ScrollViewer>
  </m3:ExpandedDockedSearchBar>
</Grid>
```

输入字段自动展开共享状态，也可调用 `await state.AnimateToExpandedAsync()`；选中结果后调用 `await state.AnimateToCollapsedAsync()`。Escape 和弹层外按下自动收起；结束后恢复之前的焦点。弹层声明本身不占布局空间。Catalog 的 **Search popup** 展示过滤、选中、主题及 RTL 切换，可用 `--search-popup` 单独启动。

停靠弹层默认跟随锚点。设置 `ClippingEnabled="True"` 后，靠近窗口边缘时会整体向内移动，以保留输入和结果区域。带间隙变体使用透明遮罩时遵循同一规则；有色遮罩覆盖窗口时，输入和结果仍相对遮罩按锚点定位。

停靠弹层默认在系统栏内定位，另在表面外侧为软键盘留白。宿主已完成其中某一步时，分别设置
`UsePlatformInsets="False"` 或 `UseSoftwareKeyboardInset="False"`。两项都关闭可恢复先前的客户区坐标和高度。
本轮授权下，替换停靠模板时请保留包裹 `PART_Surface` 的 `PART_KeyboardPadding` Border，
将显式宽高和上下限绑定在这层。全屏搜索仍通过 `WindowInsets` 控制内部留白。

`UsePlatformDefaultWidth="True"` 可限制停靠弹层宽度。窗口短边不足 480 DIP 时上限为 320 DIP，达到 480 / 600 DIP 后分别为 440 / 580 DIP，均受实际可用宽度约束。有色遮罩随弹层一起限宽；按下遮罩外部遵循 `DismissOnPointerOutside`。全屏搜索始终使用整个客户区。

带间隙弹层使用 `SearchBarState.CreateWithGap()` 创建共享状态，再将上例的 `ExpandedDockedSearchBar` 替换为 `ExpandedDockedSearchBarWithGap`，两个插槽的写法相同：

```xml
<m3:ExpandedDockedSearchBarWithGap State="{StaticResource SearchState}"
                                  DropdownGapSize="2" DropdownCornerRadius="12"
                                  DropdownScrimColor="#52000000">
  <m3:ExpandedDockedSearchBarWithGap.InputField>
    <m3:SearchBarInputField State="{StaticResource SearchState}" PlaceholderText="搜索"
                           Text="{Binding Query, Mode=TwoWay}" />
  </m3:ExpandedDockedSearchBarWithGap.InputField>
  <ScrollViewer><ItemsControl ItemsSource="{Binding Results}" /></ScrollViewer>
</m3:ExpandedDockedSearchBarWithGap>
```

全屏使用 `ExpandedFullScreenSearchBar`；保留独立胶囊输入的全屏变体使用 `ExpandedFullScreenContainedSearchBar`。输入槽显式 Stretch，避免原生控件自身对齐限制它填满插槽：

```xml
<m3:ExpandedFullScreenContainedSearchBar x:Name="FullScreenSearch" WindowInsets="0">
  <m3:ExpandedFullScreenContainedSearchBar.InputField>
    <m3:SearchBarInputField State="{StaticResource SearchState}" PlaceholderText="搜索"
                           HorizontalAlignment="Stretch" VerticalAlignment="Stretch"
                           Background="{m3:Token {x:Static m3:MaterialTokens+Comp+SearchBar.ContainerColor}}"
                           Text="{Binding Query, Mode=TwoWay}" />
  </m3:ExpandedFullScreenContainedSearchBar.InputField>
  <ScrollViewer><ItemsControl ItemsSource="{Binding Results}" /></ScrollViewer>
</m3:ExpandedFullScreenContainedSearchBar>
```

```csharp
var state = SearchBarState.CreateContained();
CollapsedSearch.State = state; // 页面中负责打开搜索的 SearchBar
FullScreenSearch.State = state;
```

普通全屏使用 `new SearchBarState()`；contained 工厂使用 FastSpatial 和独立的延迟内容淡入。需要自定义规格时仍使用 `SearchBarState` 的完整构造函数。返回按钮或选择结果后调用 `AnimateToCollapsedAsync()`。Catalog 的 **Search popup with gap**、**Full-screen search**、**Contained search** 提供完整示例，对应启动参数 `--search-gap`、`--search-full-screen`、`--search-contained`。

四种新版展开容器提供可绑定的 `DismissOnPointerOutside`，全屏与 contained 还提供 `DismissOnEscape`、`DismissOnBack`，默认均为 true，
运行中修改立即作用于后续请求。它们分别控制弹层边界外的指针按下、未处理的 Escape 与宿主返回请求；
不会阻止应用直接调用 `State.AnimateToCollapsedAsync()`。例如保留搜索草稿，要求用户明确返回：

```xml
<m3:ExpandedFullScreenSearchBar State="{StaticResource SearchState}"
                               DismissOnEscape="False" DismissOnBack="False"
                               DismissOnPointerOutside="False" />
```

输入和结果槽按前面示例提供，返回按钮调用状态的收起方法。停靠与间隙变体沿固定上游内部返回处理器始终响应 Escape/返回，不提供这两个开关。
`WithGap` 的有色遮罩属于弹层内部的可点击内容，
仍在点击释放时关闭，不受 `DismissOnPointerOutside` 控制；将 `DropdownScrimColor="Transparent"` 后，外部按下才由该开关控制。
全屏覆盖客户区，因此同一窗口内通常没有可供点击的“弹层外”区域。

普通停靠和带间隙停靠搜索默认接管键盘。若希望保留页面输入框的焦点，设置 `IsPopupFocusable="False"`。未处理的 Escape 和返回仍可收起搜索。全屏搜索始终接管键盘。停靠弹层的 `ConsumePointerInputOutside` 未设置时跟随 `IsPopupFocusable`。将 `ConsumePointerInputOutside="False"` 后，底层按钮可以收到同一次按下、释放和点击；`DismissOnPointerOutside` 独立决定是否同时请求关闭。有色遮罩属于弹层，点击遮罩仍由遮罩处理。
Catalog 各新版搜索窗口提供外部点击策略开关，全屏窗口同时启用 Escape 开关。

搜索顶栏可代替上述收起表面，继续和独立展开弹层共享状态：

```xml
<m3:AppBarWithSearch x:Name="SearchAppBar" State="{StaticResource SearchState}">
  <m3:AppBarWithSearch.NavigationIcon>
    <m3:IconButton Symbol="Menu" AutomationProperties.Name="导航" />
  </m3:AppBarWithSearch.NavigationIcon>
  <m3:AppBarWithSearch.InputField>
    <m3:SearchBarInputField State="{StaticResource SearchState}" EditingState="{StaticResource QueryState}"
                            PlaceholderText="搜索组件" m3:MaterialTextField.LeadingIcon="{m3:Symbol Search}" />
  </m3:AppBarWithSearch.InputField>
  <m3:IconButton Symbol="Settings" AutomationProperties.Name="设置" />
</m3:AppBarWithSearch>
```

`NavigationIcon` 是起始插槽，直接子项是末尾操作。Catalog 的 **Search app bar** 展示搜索过滤、主题/RTL、直接拖动和正文滚动联动，使用 `--search-app-bar` 启动。

收起栏支持键盘聚焦、输入及向下键展开。收起表面拦截原生输入法会话，展开后的编辑器接管平台输入。两个编辑器共享 `EditingState` 时，选中建议后收起栏会显示同一查询，并保留选区。

## 变体与属性

各搜索容器的 `Shape` 接受 `RoundedCornerShape`、`CutCornerShape` 或自定义 `MaterialShape`；
null 使用原有 `CornerRadius`。`AppBarWithSearch.Shape` 定义内部搜索表面，
`ExpandedDockedSearchBarWithGap.DropdownShape` 单独定义结果区，null 使用 `DropdownCornerRadius`。
`SearchBarInputField.Shape` 同时定义输入背景和键盘焦点环，可与外部搜索表面独立配置。

```xml
<m3:SearchBar>
  <m3:SearchBar.Shape><m3:CutCornerShape TopStart="20" BottomEnd="20" /></m3:SearchBar.Shape>
  <m3:SearchBarInputField PlaceholderText="搜索">
    <m3:SearchBarInputField.Shape><m3:CutCornerShape TopStart="20" BottomEnd="20" /></m3:SearchBarInputField.Shape>
  </m3:SearchBarInputField>
</m3:SearchBar>
```

全屏两种变体都用当前 `Shape` 裁剪输入。动画表面在默认与显式形状之间切换时同步更新，
输入焦点不变。两种显式形状之间替换时，表面继续使用进入显式分支时的轮廓，重开或密度变化后重新取得。
显式形状（包括 50% 圆角）在进度达到 0.5 时切换为矩形。默认 Full 从 28 DIP 连续收为矩形。
Catalog 搜索弹层示例提供“切角 / 默认形状”切换。若需整次打开沿用默认外观，可在关闭后再设置 `Shape`。

`MaterialInteraction.FocusFeedback="InsetRing"` 为新版输入启用键盘内缩焦点环；可继承容器配置，圆角跟随输入的 `CornerRadius`，描边颜色和尺寸沿用共享焦点环配置。Catalog 搜索弹层示例可切换焦点反馈。

新版输入通过 `State` 配合独立弹层：Tab 聚焦保留收起状态，文本长度增加或按 ↓ 展开；已展开时 ↓ 将焦点移到下方建议。点击释放也会展开已聚焦输入，指针聚焦则立即展开。键盘模式收起保留焦点，指针模式收起后等待 100ms 清焦；重新展开会取消清焦。`IsReadOnly` 保留展开与导航，`IsEnabled=false` 阻止原生输入。`SearchRequested` 仍由应用处理，不自动收起。

收起和展开输入各用一个控件实例，并把 `Text` 双向绑定到同一查询。首次挂载或更换 `State` 时若已经展开，该输入不会启动“文本增长时展开”的观察；这通常对应弹层内输入。外部 `InteractionSource` 的 Release 也会请求展开，Cancel 不会。更换源后，新版输入的点击观察在下一个动画帧末切换；setter 返回时不要假定新源已有订阅。

- `IsExpanded` 控制结果显隐；中途反向保留当前动画值。
- 输入字段获得焦点时发出 `ExpansionRequested`，Enter 发出 `SearchRequested`；两者不代写查询或展开状态。将两个控件的 `IsExpanded` 绑定到同一状态。
- 输入字段从展开变为收起且交互源当时处于聚焦状态时，100ms 后清除窗口焦点；重新展开和卸载取消待执行任务。焦点变化本身不会启动这个延迟。
- `CollapseRequested` 在未被子控件处理的 Escape 按下时发出请求；应用应将 `IsExpanded` 设为 `false`。事件不会自行改变该属性。
- `Background`、`Foreground`、`CornerRadius`、`DividerColor` 定制表面和分隔线；`TonalElevation`、`ShadowElevation` 默认均为零。
- Standard 的首选宽度为 360 DIP，结果区域至少 240 DIP，最多为窗口高度的三分之二。较小窗口或父级约束会进一步限制高度。

以上布尔属性和高度规则属于 `DockedSearchBar`。新弹层由 `State` 控制，宽度来自收起表面，Standard 下**整个弹层**最小 240 DIP、最大窗口高度的三分之二。收起表面由其内容决定大小。`Progress` 范围为 0–1，`CurrentValue` 在底层进度不大于 .02 时变为 Collapsed；`TargetValue` 与 `IsAnimating` 用于观察目标和运行状态。反向操作会取消先前操作，并保留当前值和速度。方法接收 `CancellationToken`；被替代或卸载的操作可能以取消结束。

启用 [Compact](../../../../docs/GETTING_STARTED.md#compact-布局密度) 后，搜索输入框的首选宽度为 240 DIP，最小高度为 32 DIP。`DockedSearchBar` 结果区与 `ExpandedDockedSearchBar` 整体的最小高度均降至 140 DIP。搜索顶栏在输入框上下各留 2 DIP，放大字号或使用较大的操作按钮时随内容增高。

| 展开控件 | Standard 尺寸与外观 | 关闭交互 |
| --- | --- | --- |
| `ExpandedDockedSearchBar` | 整体最小 240 DIP，最大窗口高度 2/3；含分隔线 | 外部任意鼠标按钮按下、Escape |
| `ExpandedDockedSearchBarWithGap` | 最大窗口高度 1/2；默认 2 DIP 间隙、12 DIP 结果圆角；无分隔线 | 有遮罩时主按钮点击释放；`DropdownScrimColor="Transparent"` 时外部任意按钮按下；Escape |
| `ExpandedFullScreenSearchBar` | 表面从锚点扩展至客户区；含分隔线 | Escape、应用返回按钮或选中结果 |
| `ExpandedFullScreenContainedSearchBar` | 全客户区表面淡入；输入左右 8 DIP、顶部 4 DIP；无分隔线 | 同上 |

全屏的 `WindowInsets` 为物理左/上/右/下安全边距。两种全屏搜索默认取当前窗口安全区与停靠键盘遮挡的逐边最大值。可以分别关闭 `UsePlatformInsets` 和 `UseSoftwareKeyboardInset`，也可以显式提供 `WindowInsets`。顶部边距随进度插值，左右和底部边距保留上游布局顺序。全屏内的空白区域不会触发外部关闭。contained 表面默认 SurfaceContainerLow，输入颜色由输入槽配置。

全屏和 contained 支持[窗口连续返回](../../Foundation/Overlays/README.md#连续返回本轮授权)。应用已经获得平台手势时，在起始和移动点调用 `gesture.Update(progress, fromLeftEdge, touchY)`。取消恢复展开布局，完成时保持最后一帧的边缘和位移并收起。手势不会覆盖搜索自身的 `State.Progress`。禁止返回时也会结束预览。不提供手势的窗口仍可直接发送系统返回。

本轮授权下，页面祖先消费的边距不再抵扣独立弹层的安全区。需要恢复原来扣减效果的应用，把原有的 `MaterialWindowInsets.ConsumePadding` 或 `ConsumeInsets` 数值也设置在全屏搜索声明上。子内容收到本弹层的累计消费。非零的 `FullScreenWindowInsets` 主题值仍优先于自动值。主题默认的全零值启用自动计算；需要无留白请显式设置 `WindowInsets="0"`，或在控件样式中设置同一属性。

`new SearchBarState(SearchBarValue.Expanded)` 可初始化展开状态；`SnapToAsync(fraction)` 可在挂载前设定进度。动画需要挂载到窗口。默认展开采用 SlowSpatial，收起采用 DefaultSpatial；构造函数也可接收 ComposeAnimation 的自定义动画规格。

`CreateWithGap(initialValue)` 改用 DefaultSpatial 展开、FastSpatial 收起，内容进入为 50ms 延迟后的 100ms 淡入，退出为 100ms 淡出；`CreateContained(initialValue)` 的主进度两个方向均为 FastSpatial。两个工厂的运动配置继续响应主题 Token。

`AppBarWithSearch` 的 `Background` 必须为纯色或 null，`SearchBarContainerColor` 单独配置内部搜索表面。两个 nullable 的 `ScrolledContainerColor` / `ScrolledSearchBarContainerColor` 为 null 时保留对应基础色。导航/操作颜色通过各自 `*ContentColor` 配置；子控件显式前景色优先。基础应用栏背景为透明哨兵时，elevation 应用在搜索表面，否则应用在外层。`CornerRadius` 只配置搜索形状，`ContentPadding` 为逻辑方向，`WindowInsets` 为物理方向并排除祖先消费。

搜索顶栏还会向输入、导航和操作槽发布已经消费的 `WindowInsets`；槽内的
`MaterialWindowInsetsPadding` 应继续接收完整 Insets，避免调用方手工扣减或重复留白。
Catalog 可切换模拟 Insets，并在设置图标槽中演示嵌套消费。

可选 `SearchBarScrollBehavior` 提供 enter-always 策略，挂载后支持直接拖动栏区域。标准 `Scaffold` 会自动连接正文中唯一的主 `ScrollViewer`：

```xml
<m3:Scaffold x:Name="Screen">
  <m3:Scaffold.TopBar>
    <m3:AppBarWithSearch>
      <m3:AppBarWithSearch.ScrollBehavior><m3:SearchBarScrollBehavior /></m3:AppBarWithSearch.ScrollBehavior>
      <m3:AppBarWithSearch.InputField><m3:SearchBarInputField PlaceholderText="搜索" /></m3:AppBarWithSearch.InputField>
    </m3:AppBarWithSearch>
  </m3:Scaffold.TopBar>
  <Border Width="{Binding Bounds.Width, ElementName=Screen}" Height="{Binding Bounds.Height, ElementName=Screen}"
          Padding="{Binding ContentPadding, ElementName=Screen}"
          m3:MaterialWindowInsets.ConsumePadding="{Binding ContentPadding, ElementName=Screen}">
    <ScrollViewer HorizontalScrollBarVisibility="Disabled"><ItemsControl ItemsSource="{Binding Results}" /></ScrollViewer>
  </Border>
</m3:Scaffold>
```

主视口需使用库的物理滚动主题、填满扣除 `ContentPadding` 的正文区域；内嵌滚动器独立处理自己的输入。
不支持原生 snap points、逻辑滚动、固定高度正文或额外变换时保留视口自身滚动。
正文惯性由平滑滚动器拥有。触摸或笔松开后，`FlingAnimationSpec` 处理正文留下的速度，随后按 `SnapAnimationSpec` 吸附。
本轮授权增加非 spring 规格的自动连接。已有标准布局若为此手动转发滚动或松手事件，请移除重复转发。需要保留手动转发时可[关闭该视口的自动联动](../../Foundation/Input/README.md#嵌套滚动)。
滚轮仍使用合成端的 spring 吸附。非 spring 规格只作用于拖动释放和显式调用。
自定义宿主仍可按顺序调用下列方法。

```csharp
var scrolling = new SearchBarScrollBehavior();
SearchAppBar.ScrollBehavior = scrolling;
float preConsumed = scrolling.OnPreScroll(availableY);
// 宿主将 availableY - preConsumed 交给内容滚动，然后报告实际结果。
float postConsumed = scrolling.OnPostScroll(contentConsumedY, remainingY);
float remainingVelocity = await scrolling.OnPostFlingAsync(availableVelocityY, cancellationToken);
```

距离以 DIP、速度以 DIP/s 表达，向下为正。`State` 保留 scroll offset、limit 和 content offset；limit 随完整栏高更新，修改 limit 不主动重新夹取现有 offset。`CanScroll=false` 门控新嵌套滚动回调，已启动的吸附继续运行；直接拖动使用 behavior 首次挂载时的 CanScroll 值，后续修改不会改变它。需要改变直接拖动开关时替换 behavior，可复用同一个 `SearchBarScrollState`。`ReverseLayout` 控制反向布局的消费分支。末端无需吸附时返回零；其他情况下 fling 方法返回衰减剩余速度，不能把它当作已消费速度。一个 behavior 仅绑定一个挂载顶栏，替换、卸载或新的直接拖动取消已有吸附。

`IsAnimating` 只反映主进度动画；使用较长的自定义内容动画时，它可能先变为 false，而展开/收起方法返回的任务仍未完成。`SnapToAsync` 不改变内容动画，目标进度恰为 1 时 `TargetValue` 才为 Expanded。内部关闭在弹层移除时取消剩余动画，`Progress` 可能保留不大于 .02 的小正值；需要等待完整归零时，由应用调用并等待 `AnimateToCollapsedAsync()`。

## 在原位置展开到全屏

将 `InlineSearchBar` 放入宽、高有界的 Grid 区域。收起时它按输入槽的自然尺寸布局，展开时占满该区域。输入槽始终是同一个控件，查询和选择可以保留。结果槽随展开进度创建和释放。Catalog 的 **Inline full screen** 演示输入请求、结果选择和 Escape 收起。

```xml
<m3:InlineSearchBar IsExpanded="{Binding SearchOpen}" CollapseRequested="CloseSearch">
  <m3:InlineSearchBar.InputField>
    <m3:SearchBarInputField IsExpanded="{Binding SearchOpen}"
                            PlaceholderText="搜索目的地" ExpansionRequested="OpenSearch" />
  </m3:InlineSearchBar.InputField>
  <ScrollViewer><ItemsControl ItemsSource="{Binding Destinations}" /></ScrollViewer>
</m3:InlineSearchBar>
```

`AppBarWithSearch` 和 `InlineSearchBar` 默认避开左右和顶部系统栏。如需原来的零留白，设 `WindowInsets="0"`。
由宿主在两个请求处理器中更新 `SearchOpen`。`WindowInsets` 指定窗口边距，输入槽上方保留尚未消费的顶部边距与 8 DIP 间距。展开进度可从只读属性 `ExpansionProgress` 观察。

## 内容槽与定制

`InputField` / `InputFieldTemplate` 承载输入区，`Content` / `ContentTemplate` 承载结果。旧 `DockedSearchBar` 的输入始终可见；独立弹层中的两个槽都随弹层创建和释放。容器不会创建默认输入框、自动过滤或自动滚动；长结果请包裹 `ScrollViewer`。普通停靠和普通全屏的分隔线由容器提供。

可在局部资源覆盖 `MaterialTokens.Comp.SearchBar`，例如 `DefaultWidth`、`MinimumResultsHeight`、`ContainerColor` 和 `DockedContainerShape`。需要自定义整体布局时替换控件模板。

输入字段复用 `MaterialTextField.Placeholder`、`LeadingIcon`、`TrailingIcon` 及对应模板，保留原生 TextBox 的 Text/Selection/IME。默认输入背景透明、无指示线，图标向内偏移 4 DIP，首选宽度范围 360–720 DIP；父级可缩小它。`Foreground`、`Background`、`PlaceholderForeground` 等原生属性可覆盖默认颜色。无障碍默认名称和展开状态使用固定 Core 的本地化文案，显式 `AutomationProperties.Name` / `ItemStatus` 优先。

`InteractionSource` 可观察输入的焦点与按压，也可与外部装饰共享；默认 null 使用模板私有源。它与 `MaterialTextField.InteractionSource` 是同一属性：

```csharp
var interactions = new MaterialInteractionSource(); // Material3Expressive.Foundation.Interaction
Query.InteractionSource = interactions;
interactions.Interaction += interaction => Debug.WriteLine(interaction.GetType().Name);
```

外部 Focus 参与收起时的判断，但不改变原生键盘焦点、不发出 `ExpansionRequested`。展开请求仍来自输入控件实际获得焦点。替换源不回放焦点，也不会重新启动或取消已经开始的清焦延迟；配对、替换和原生编辑边界见 [TextField](../TextField/README.md)。Catalog 的 **Docked search** 显示实际交互事件。

## 使用限制与注意事项

`SearchBarInputField.State` 非空时直接控制共享状态；`IsExpanded` 和 `ExpansionRequested` 仅在 `State=null` 时生效。输入字段用于无标签、无错误状态的单行搜索。自动滚动仅连接标准 Scaffold 的主正文；自定义宿主使用上述显式回调并按真实嵌套滚动顺序调用。

独立弹层位于同一窗口内，形状通过 `Shape` 或 `CornerRadius` 配置。收起输入的原生输入法会话和停靠弹层的键盘避让已接入，系统键盘及连续返回事件的实际派发仍需设备验证。一个状态应配对同一窗口内一个收起表面和一个展开弹层。仅移动已存在的收起表面不会立即重定位静止弹层；重新打开或进度/窗口尺寸更新时读取最新位置。结果模板在弹层移除时释放，业务状态应保存在视图模型中。

同一窗口存在多个展开的布尔 `DockedSearchBar` 时，Escape 请求交给视觉树中最后一个可见的容器，其结果在退出动画完成后移出视觉树。独立弹层则由当前顶层弹层处理 Escape。

查询结果可以作为一批数据赋给 `DockedSearchBar.Content`，并用 `ContentTemplate` 显示。开闭过程中，同一帧内多次发布的数据只呈现最后一批，结果区在当前动画采样后采用新高度。已挂载子项自身的高度变化仍会立即触发重测。Catalog 的 Docked 示例用这一方式筛选建议；滚动区域由模板持有。

内部移植差异和验证范围见 [INTERNALS.md](INTERNALS.md)。

状态式输入合并同一次 UI 调用中的文字修改：先输入再撤销不会触发展开。更换 `State` 后，帧提交前的文字是新观察器的初始值；其后的长度增长才触发展开。

## 保存和恢复搜索状态

页面离开时调用 `state.Save()`，在重建的页面把同一个新状态交给收起表面、输入和展开弹层。例如：

```csharp
var saved = state.Save();
var restored = new SearchBarState(saved);
bar.State = input.State = popup.State = restored;
```

快照分别保存展开比例和结果内容淡入比例。恢复时停在保存的画面，下一次展开或收起从这里开始。带间隙及 contained 的默认动效分别用 `SearchBarState.CreateWithGap(saved)` 和 `SearchBarState.CreateContained(saved)` 恢复。使用自定义动效的页面可在构造时重新传入四个规格。查询字符串仍由应用保存。

顶栏滚动可用 `new SearchBarScrollState(behavior.State.Save())` 重建，再交给新滚动策略。快照中的滚动限位、顶栏偏移、正文偏移均沿用控件的 DIP 单位。

### 原位搜索栏的连续返回

宿主收到系统返回手势后，可在 `InlineSearchBar` 展开时逐样本调用 `bar.TryUpdateBackProgress(progress, fromLeftEdge, touchY)`。进度为 0 到 1，边缘为物理左/右，`touchY` 是窗口内的 DIP 坐标。取消调用 `await bar.CancelBackProgressAsync()`；完成调用 `bar.CompleteBackProgress()`。与 Escape 相同，应用通过 `CollapseRequested` 决定是否将 `IsExpanded` 改为 false。Catalog 的 Inline full screen 页提供预览与这两种结束操作。

## 在收起和展开的输入之间共享选区

为两个搜索输入设置同一份 `EditingState` 即可保留查询及选区。展开状态仍由 `State` 或 `IsExpanded` 管理。

```xml
<Window.Resources>
  <m3:SearchBarState x:Key="Search" />
  <m3:TextFieldState x:Key="Query" />
</Window.Resources>
```

在收起栏和弹层各自的 `SearchBarInputField` 上设置 `State="{StaticResource Search}" EditingState="{StaticResource Query}"`。提交请求中从 `EditingState.Text` 读取已通过输入规则的查询。两处可以设置同一 `InputTransformation`。Catalog 的 **Search popup** 使用这一配置，选择结果会把查询替换为组件名，并把插入符放到末尾。

搜索输入默认使用 `TextFieldLineLimits.SingleLine`，按 Enter 发出 `SearchRequested`。需要多行查询时可给收起与展开的输入同时设置 `TextFieldLineLimits.MultiLine(1, 3)`，此时 Enter 写入换行。Catalog 的搜索弹层提供“多行查询”开关。程序可始终从 `EditingState.Text` 获取原始查询，包括粘贴的换行。

收起和展开的输入可以分别指定 `OutputTransformation`。例如显示带分隔符的预订编号时，从 `EditingState.Text` 提交原始编号。回调与选区规则见[状态式文本框](../TextField/README.md)。

### 应用栏和间隙弹层的提交时机

本轮授权调整了全屏关闭时的应用栏透明度和带间隙搜索的结果滑出时机。
发出关闭请求后，`TargetValue` 立即可读，应用栏中的收起输入和结果滑动目标随下一帧提交。
旧的手动时钟代码若要断言视觉效果，请在请求后送一帧。应用代码继续等待
`AnimateToCollapsedAsync()` 完成即可。回退此批时同时恢复收起栏的即时透明度和结果槽的原提交阶段。
