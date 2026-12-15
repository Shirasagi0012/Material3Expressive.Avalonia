# Others 实现说明

使用入口见 [README](README.md)。本组以 Avalonia 的默认模板作为通用控件的结构基线。
文本选区手柄的颜色和轮廓另见下方的 Compose 源码对照。

[Infrastructure.axaml](Infrastructure.axaml) 在宿主 TopLevel 上启动[窗口边距观察](../../../../docs/DECISIONS.md#72-窗口边距的默认来源与选边本轮授权)。PopupRoot 沿用弹层自己的定位与消费规则。

## 来源与固定版本

Avalonia 的固定版本见 [Directory.Packages.props](../../../../Directory.Packages.props)。
下表的 Fluent 模板位于 Avalonia 的 `src/Avalonia.Themes.Fluent/Controls/`。
原有基础模板对照 tag `12.1.2`，树节点、表格与键盘焦点框对照 tag `12.1.5`。

| Fluent 文件 | 本地文件 | 说明 |
| --- | --- | --- |
| `ItemsControl.xaml` | [Layout.axaml](Layout.axaml) | 原样，无资源 |
| `HeaderedContentControl.xaml` | [Layout.axaml](Layout.axaml) | 去掉 `Padding=3` |
| `Label.xaml` | [Layout.axaml](Layout.axaml) | 去掉 `Padding=3` |
| `TransitioningContentControl.xaml` | [Layout.axaml](Layout.axaml) | 原样 |
| `Carousel.xaml` | [Layout.axaml](Layout.axaml) | 原样 |
| `TabStrip.xaml` | [Layout.axaml](Layout.axaml)、[TabStripIndicator.cs](TabStripIndicator.cs) | 原生 `ItemsPresenter` 和默认 `WrapPanel`，栏级下划线 |
| `TabItem.xaml`、`TabStripItem.xaml` | [TabRow.axaml](../TabRow/TabRow.axaml) | 原生标题/内容契约配合 Material 标签项外观 |
| `PipsPager.xaml` | [PipsPager.axaml](PipsPager.axaml) | 12.1.5 的页点列表及导航按钮契约，使用 Material 配色 |
| `SplitView.xaml` | [SplitView.axaml](SplitView.axaml) | 12.1.5 的窗格占位、内容部件、遮罩与尺寸过渡，使用 Material 配色 |
| `ContentPage.xaml` | [ContentPage.axaml](ContentPage.axaml) | 12.1.5 的正文与命令栏部件，使用 `Surface` 和 `OnSurface` |
| `DrawerPage.xaml` | [DrawerPage.axaml](DrawerPage.axaml) | 12.1.5 的 SplitView 与抽屉槽位，使用 Material 栏、窗格与遮罩 |
| `NavigationPage.xaml` | [NavigationPage.axaml](NavigationPage.axaml) | 12.1.5 的导航、命令栏与模态部件，使用 Material 栏与图标 |
| `CarouselPage.xaml` | [CarouselPage.axaml](CarouselPage.axaml) | 12.1.5 的原生 Carousel 宿主，复用 Material 页面底色 |
| `TabbedPage.xaml` | [TabbedPage.axaml](TabbedPage.axaml) | 12.1.5 的原生 TabControl 与前后正文槽，复用 Material 标签头、状态层与分隔线 |
| `WindowNotificationManager.xaml`、`NotificationCard.xaml` | [Notifications.axaml](Notifications.axaml) | 12.1.5 的原生通知堆叠、内容呈现与关闭契约，使用 Material 配色和排版 |
| `ManagedFileChooser.xaml` | [ManagedFileChooser.axaml](ManagedFileChooser.axaml) | 12.1.5 的托管文件选择与覆写确认，复用 Material 控件 |
| `TreeView.xaml` | [Layout.axaml](Layout.axaml) | 原样（背景透明） |
| `TreeViewItem.xaml` | [TreeViewItem.axaml](TreeViewItem.axaml) | 原生部件配合 Material 行状态 |
| `RefreshContainer.xaml` | [Layout.axaml](Layout.axaml) | 原生部件，指示器覆盖层裁剪到容器边界 |
| `RefreshVisualizer.xaml` | [RefreshVisualizer.axaml](RefreshVisualizer.axaml)、[RefreshVisualizerHost.cs](RefreshVisualizerHost.cs) | 静止 Material 表面与刷新进度环，拉动内容沿用原生 `PART_Root` |
| `PopupRoot.xaml` | [Infrastructure.axaml](Infrastructure.axaml) | 画刷改 Token，去掉字体设置 |
| `EmbeddableControlRoot.xaml` | [Infrastructure.axaml](Infrastructure.axaml) | 同上 |
| `ThemeVariantScope.xaml` | [Infrastructure.axaml](Infrastructure.axaml) | 画刷改 Token |
| `AdornerLayer.xaml` | [Infrastructure.axaml](Infrastructure.axaml) | 默认键盘焦点框沿用双描边，配色复用 Material 焦点环 |
| `DataValidationErrors.xaml` | [DataValidationErrors.axaml](DataValidationErrors.axaml) | 12.1.5 的内联错误布局，文字采用 Material Token |
| `FlyoutPresenter.xaml` | [FlyoutPresenter.axaml](FlyoutPresenter.axaml) | 12.1.5 的普通弹层视口，使用 Material 表面 |
| `Window.xaml` | [Window.axaml](Window.axaml) | 画刷改 Token，去掉字体设置 |
| `WindowDrawnDecorations.xaml` | [WindowDrawnDecorations.axaml](WindowDrawnDecorations.axaml) | 12.1.5 的客户端装饰部件，使用 Material 配色和状态层 |
| `SelectableTextBlock.xaml` | [TextSelection.axaml](TextSelection.axaml) | 选择色改 Token，复制菜单使用 [Core Desktop 平台译表](../Text/ContextMenuStrings.json) |
| `TextSelectionHandle.xaml` | [TextSelection.axaml](TextSelection.axaml) | 12.1.5 的锚点部件，手柄采用 Compose Android 轮廓 |
| `GridSplitter.xaml` | [Splitter.axaml](Splitter.axaml) | 画刷改 Token |
| `TableView.xaml`、`TableViewRow.xaml`、`TableViewColumnHeader.xaml`、`TableViewCell.xaml` | [TableView.axaml](TableView.axaml) | 表格视口、行和列头部件，列头和单元格共用内容内边距 |

表格以 Avalonia `12.1.5`（`5825bf8c66fba0c11e67c980d8ece6444576bffa`）的
`src/Avalonia.Controls/TableView*.cs`、`Presenters/TableView*Presenter.cs` 和上表对应 Fluent 模板为依据。

### 原生标签项契约

- 选择、容器生成及键盘事件沿用 Avalonia 12.1.5 的 `TabItem`、`TabStripItem`、`TabStrip` 和
  `TabControl`。两个标签项均有各自的隐式主题。TabStripItem 保留 `PART_ContentPresenter`，
  `TabStrip` 仍由原生 `ItemsPanel` 确定布局与方向键路径。
- 原生标签选择会将方向键触发的 `GotFocus` 标为已处理。两个标签项的 Material 表面仍观察
  自身的这条焦点通知，使键盘焦点反馈与原生选择同时生效。
- 颜色、尺寸和排版基于固定 Compose 的 `Tab.kt`、`TabRow.kt` 及既有
  [TabRow Token 和模板](../TabRow/INTERNALS.md)。TabStripItem 使用全宽下划线，在纵向面板中仍位于
  每项底边。隐式 TabItem 复用命名标题模板，默认使用短指示器，位于横栏标签底边或竖栏标签的
  对应逻辑侧。Material TabControl 在水平栏统一绘制指示器，侧栏复用单项样式。
  本轮授权后，侧栏及独立项可以用 `IndicatorTemplate` 替换短线，见 [TabRow](../TabRow/README.md)。
- TabStrip 在布局完成后使用实际选中容器的底边。首次定位、水平折行、已选项随布局变更以及
  虚拟化容器重新生成时直接就位。同一行和纵向单列的选择切换使用 Material 空间弹簧，重定向时保留速度。
  [`BoundsMotion`](../../../../modules/ComposeAnimation/docs/usage/components/native-layout.md#animate-a-computed-rectangle)
  只更新覆盖层变换。相同目标的重复布局保持当前进度。覆盖层接管默认下划线时以透明度抑制绘制，仍保留测量贡献。

  选中容器缺失、显式自定义主题或移除覆盖层时恢复项主题的绘制。

### 分页导航模板契约

- Avalonia 12.1.5 的 `PipsPager.cs` 负责选择、页数、按钮边界状态和滚动动画。
  `PART_PipsPagerList` 绑定原生的 `TemplateSettings.Pips` 与 `SelectedPageIndex`，使用具体
  `ScrollViewer`、非虚拟 `StackPanel` 和零间距。原生滚动先查找选中容器来计算偏移，
  因此关闭 ListBox 的 `AutoScrollToSelectedItem`，由分页控件统一定位。默认 ListBox 和
  ScrollViewer 主题提供裁剪视口，分页模板仅启用当前轴的隐藏滚动条。
- 固定 AndroidX 的 Wear Material3 `PageIndicator.kt` 提供圆形页点及两级内容色参考。
  `Comp.PipsPager` 的未选和选中圆点在 Standard 下为 6 和 10 DIP，在 Compact 下为 4 和 8 DIP。
  两者分别采用 `OnSurfaceVariant` 与 `Primary`。前后按钮复用 Material 文字按钮与 XSmall 图标按钮尺寸，键盘焦点使用 `Secondary` 描边。
  切换时同时更新项的宽高，使原生列表的 `SizeChanged` 触发 `UpdatePagerSize` 重新计算可见范围。
- `NativePipsPagerThemeTests` 与 Fluent 对照验证横竖方向、RTL、按钮、选中项及裁剪视口。
  用户缩减页数并移除选中项时，原生列表先回写 `-1`，Avalonia 12.1.5 会将选择重置到第一页。

### SplitView 模板契约

- Avalonia 12.1.5 的 `SplitView.cs` 通过 `SplitViewTemplateSettings` 提供四种模式的占位及闭合尺寸。
  模板保留 `PART_PaneRoot`、`PART_PanePresenter`、`PART_ContentPresenter`，以及 200 ms 展开和
  100 ms 收起的原生尺寸过渡。左右布局由 Avalonia 随 `FlowDirection` 镜像。
- 原生控件处理 Escape、外部指针释放及关闭取消。浮层模式打开时，正文上的遮罩接收指针命中，
  `UseLightDismissOverlayMode` 控制遮罩是否绘制。窗格底色使用 `Sys.Color.SurfaceContainer`，
  遮罩复用 `Comp.Scrim.ContainerColor`。窗格内容保留原生焦点路径。
- `NativeSplitViewThemeTests` 在纯 Material 窗口中验证布局、尺寸过渡、内容回收、真实输入和明暗渲染，
  并用 Fluent 对照原生布局与输入契约。

### ContentPage 模板契约

- 依据 Avalonia `12.1.5`（`5825bf8c66fba0c11e67c980d8ece6444576bffa`）的
  `src/Avalonia.Controls/Page/{ContentPage,Page,SafeAreaPaddingExtensions}.cs` 和上表对应模板。
  `ContentPage.OnApplyTemplate` 要求 `PART_ContentPresenter` 为原生 `ContentPresenter`，并查找
  可选的上下命令栏部件。`UpdateCommandBars` 更新两栏的内容与可见性，正文部件填充剩余空间。
- `Page` 在 `Padding` 或 `SafeAreaPadding` 变化时更新正文。`ContentPage` 在启用自动安全区时逐边取
  两者的较大值，关闭时直接使用 `Padding`。原生控件将结果写入正文部件，两个命令栏沿页面边缘停靠。
- `NativeContentPageThemeTests` 在纯 Material 环境验证部件及正文的实际边界、动态槽位、键鼠、明暗和本地覆盖。

### DrawerPage 与 NavigationPage 模板契约

- `DrawerPage` 通过 `PART_SplitView` 应用摆放方向、模式、长度和抽屉底色。`IsOpen` 与
  `IsPaneOpen` 双向绑定。默认遮罩使用 `Comp.Scrim.ContainerColor`，由原生 `PART_Backdrop`
  处理指针按下。设置遮罩时，内层 SplitView 的透明命中层把按下交给 DrawerPage；
  清空遮罩后仍由 SplitView 原生的外部释放路径关闭。
- Avalonia 12.1.5 的外部指针释放先改变 SplitView 的 `IsPaneOpen`，再经双向绑定写回 DrawerPage。
  `Closing` 取消时，`IsOpen` 保持开启，SplitView 当次仍收起；固定 Fluent 模板可复现相同状态。
- `NavigationPage` 使用原生前后 presenter 及独立模态 presenter。两种默认 `PageSlide`、
  导航生命周期、取消和安全区分配由 Avalonia 管理。栏使用 Material 小型 AppBar 的默认高度、
  排版和配色，保留各页附加的高度、命令栏、自定义返回内容及 Inset/Overlay 布局。
  短栏的折叠样式放在顶栏 presenter 的作用域，使放入槽中的 `CommandBar` 响应原生
  `:nav-bar-compact` 状态；固定 Fluent 模板中同一槽位的标签不会折叠。
- `NavigationPageMenuIcon` 是原生代码按名称查找的 `StreamGeometry`。导航栈根页由原生代码用它创建
  `PathIcon` 并更新自动化名称。抽屉依据原生 `:detail-is-navpage` 隐藏顶部、底部栏和紧凑开关。
  固定的 Fluent 模板在底部摆放时仍显示底栏，Material 模板在该方向也消除重复栏。
- 两种页面的栏高都引用 `Comp.AppBar.SmallExpandedHeight`。返回按钮最小宽度取 `Sys.MinimumInteractiveSize`。
  抽屉开关及窄栏采用 `Comp.NativePage.DrawerToggleSize`，取消交互留白时仍保留图标和开关。标题留白、返回按钮内距与展开长度取 `Comp.NativePage`。窄栏开关的实际宽高仍绑定 `CompactDrawerLength`，
  导航栏和正文占位仍使用原生 `EffectiveBarHeight`，保留页面覆盖和安全区。
- `NativePageNavigationThemeTests` 用 Fluent 对照原生行为，核对安全区、实际 presenter 与正文边界、
  高度断点、命令栏槽、导航及模态过渡和取消。菜单与返回的图标以 Light/Dark Skia 像素验证。

### CarouselPage 与 TabbedPage 模板契约

- Avalonia 12.1.5 的 `CarouselPage` 把集合、页面模板、面板、过渡与手势开关交给原生 `PART_Carousel`。
  页内 Carousel 复用现有模板，内部视口使用原生 `ScrollContentPresenter` 及手势识别器，
  让轮播面板在原生手势路由中认领滑动。
  `TabbedPage` 通过 `PART_TabControl` 生成 `TabItem`，同步子页的标签与图标并管理选择和页面生命周期。
  原生 `TabControl` 可在两个正文 presenter 间交换当前呈现者。
- 页内标签栏使用四向停靠和等分排列，左右方向按标签内容测量栏宽。它在正文相邻边绘制分隔线和选中指示器。
  页内 `PART_SelectedPipe` 呈现 `IndicatorTemplate`，单个标签可设置自己的模板。页级模板的绑定持续更新生成的标签，
  避开固定原生版本只向尚无有效值的容器写入模板的限制。页内只绘制这一个指示器。
- 固定 Fluent 对照中，两种宿主的 `Padding` 均未计入布局。`CarouselPage` 的 `SafeAreaPadding` 不传给子页，
  子页自己的安全区和 `Padding` 仍作用于正文。`TabbedPage` 把标签所在边的安全区留在内层宿主的 `Margin`，
  把相对边传给当前子页，并在两个层级保留垂直于停靠边的两侧安全区。
- 固定 Fluent 与 Material 均可复现同一集合变更边界。移除 Carousel 当前项之前的一页时，原生 Carousel
  更新索引并继续显示该项，外层 `CarouselPage` 可能保留旧索引并清空 `SelectedPage`，直到下一次实际选择。
- `NativeSelectingPageThemeTests` 覆盖实际正文、选择与生命周期、集合变更、模板与过渡、四向布局、禁用、键盘焦点，
  以及生成标签的动态图标、指示器、明暗像素和显式主题。

### 刷新指示器模板契约

- Avalonia 12.1.5 的 `PullToRefresh/RefreshContainer.cs` 决定指示器所在边及拉动轴尺寸（默认 100 DIP），
  `RefreshVisualizer.cs` 把 `Control` 内容放入 `PART_Root`，并驱动内容组成层的位置、旋转、透明度和缩放。
  `RefreshRequested`、完成 deferral 及自定义 `Visualizer` 和 `Content` 仍走原生入口。
- 固定 AndroidX 与 Compose Multiplatform 的 `pulltorefresh/PullToRefresh.kt` 中，`PullToRefreshDefaults.Indicator`
  使用 40 DIP 圆形表面、`SurfaceContainerHigh`、`OnSurfaceVariant` 和 Level2 阴影（非 `Idle` 时启用），
  并在刷新态切换为 16 DIP、`2.5` DIP 线宽的不确定 `CircularProgressIndicator`。
- 模板通过 [RefreshVisualizerHost.cs](RefreshVisualizerHost.cs) 将静止的 `PART_Surface`（`ApplyTonalElevation = false`）
  与原生 `PART_Root` 解耦，避免圆形表面与阴影随原生的内容动画一起旋转、变半透明或放大。
  默认 `Content` 为 16 DIP、与 `CircularProgressIndicator` 线宽一致（`2.5` DIP）的圆弧箭头路径（`Stretch="None"` 保持旋转中心居中）。
  `RefreshVisualizerHost` 仅观察公开的 `RefreshVisualizerStateProperty`、`ContentProperty` 与 `ForegroundProperty`：
  使用默认箭头且进入 `Refreshing` 时，将 `PART_Root.Opacity` 置为 `0`（保留 `PART_Root` 尺寸供原生偏移计算），
  并在 `PART_Surface` 内按需挂载不确定 `CircularProgressIndicator`，离开 `Refreshing` 时卸载以避免空闲帧开销；
  非 `Idle` 时启用 `Comp.PullToRefresh.Elevation`。替换 `Content` 为自定义控件时隐藏 `PART_Surface`，完整保留原生行为。
  `Foreground` 可显式覆盖箭头与刷新进度环颜色，`Background` 保留原生根部件的画刷入口。
- 指示器覆盖层裁剪在宿主边界内，隐藏空闲时已被原生代码移到边界外的默认内容。
  正文沿用独立的 `PART_ContentPresenter`。
- 已知边界：Avalonia 12.1.5 的 `RefreshInfoProvider`、`InteractionRatio` 与 `PullDirection` 均为 `internal`，
  原生拉动仍沿用 100 DIP 槽高、线性隐式动画和固定箭头旋转，不做反射或内部状态侵入；
  需要连续箭头弧长展开、张力曲线、弹簧回弹及与 SmoothScroll 协同的完整 M3/Expressive 下拉刷新请使用 `PullToRefreshBox`。
- `NativeRefreshVisualizerThemeTests` 覆盖四个原生方向、deferral、空闲/刷新状态下的阴影与 `CircularProgressIndicator` 切换、
  主题变体、`Foreground` 实时覆盖和自定义 `Content` 替换与恢复。
  `native.primitives` 的 Refresh 示例从按钮发起刷新。Headless 中，独立 Material ScrollViewer
  的触摸拖动可能被 SmoothScroll 的操作捕获；原生滚动呈现器的同一动作可发起刷新。
  实际桌面的触摸、笔和合成器动画仍需验证。

### 客户端窗口装饰契约

- 依据 Avalonia `12.1.5`（`5825bf8c66fba0c11e67c980d8ece6444576bffa`）的
  `Window.ComputeDecorationParts`、`TopLevelHost.Decorations.cs`、`Chrome/WindowDrawnDecorations.cs`
  和上表对应的 Fluent 模板。平台请求与 `WindowDecorations` 共同决定各层是否启用。
  `WindowDecorationsTheme` 仍可指定显式主题，系统边框和应用自身标题栏仍按原生窗口配置呈现。
- `WindowDrawnDecorationsTemplate` 分别提供 Underlay、Overlay 和 FullscreenPopover。
  底层的 `PART_TitleBar` 提供标题栏命中角色，覆盖层呈现可省略的窗口标题和原生 caption 按钮。
  标题文字允许指针经过，覆盖层的其余留白保持透明。全屏浮层由宿主在窗口上沿触发。
  帧、阴影外距和标题栏高度消费框架计算的有效值。默认 30 DIP 标题栏、45 × 30 DIP 按钮、
  1 DIP 帧和 8 DIP 阴影外距沿用 Fluent，按钮顺序随 Avalonia 布局在 RTL 镜像。
- 原生代码按部件名连接按钮和自动化属性，按平台可用动作与窗口能力更新可见性和启用状态。
  每个按钮的 `WindowDecorationProperties.ElementRole` 供平台命中测试。
  八向尺寸边缘由宿主提供，平台现有的非客户区输入处理决定拖动、双击与系统菜单行为。
  `Window.Icon` 经 `Window.SetEffectiveIcon` 转交平台，固定版 Fluent 客户端标题栏只呈现标题文字。
- 现有 Material Surface、Outline、排版及按钮状态 Token 提供明暗配色。
  标题面和文字通过逻辑祖先 `Window.IsActive` 响应激活状态。边框只描边，外阴影和标题面不会填充客户区。
  最小化、最大化、还原、全屏与关闭的图标由模板内路径绘制。
- `NativeWindowDrawnDecorationsThemeTests` 经 headless 平台回调注入部件请求，覆盖客户端内缩、
  标题栏命中角色、显式主题、透明合成，以及 caption 的实际指针输入。真实系统边框、拖动、
  调整尺寸、标题栏双击、系统菜单、合成器阴影和 DPI 行为仍需在真实桌面验证。

### 树节点模板契约

- 固定版本的 `src/Avalonia.Controls/TreeViewItem.cs` 用 `PART_Header` 计算滚入视口的范围，并监听
  `PART_HeaderPresenter` 的双击。`PART_ItemsPresenter` 保留原生 `ItemsPanel`，根据 `IsExpanded` 显示子节点。
- 非聚焦的原生 `ToggleButton` 双向绑定 `IsExpanded`，消费左键手势。空节点隐藏按钮并保留图标槽宽度。
  `Comp.TreeViewItem` 控制标题下限、文字、留白和图标槽宽。槽宽由独立容器保留，折叠和叶节点对齐。
  缩进沿用 `TreeViewItemIndentConverter` 的 16 DIP 层级步长，由 Avalonia 镜像到 RTL 的起始侧。
  方向键仍由 Avalonia 处理，LTR 和 RTL 均用右键展开、左键收起。
- Header 单独承载选中色、状态层及禁用内容透明度。节点自身保留普通前景的原生继承，选中前景只设置在
  Header 呈现器上。调用方显式指定的焦点装饰以 Header 行为模板目标。

### 默认键盘焦点框

- Avalonia 的 `VisualLayerManager` 为窗口、弹出根和覆盖层提供 `AdornerLayer`。原生 `Control`
  在 Tab、Shift+Tab 或方向导航聚焦时查找对应图层，将焦点框挂到控件或其模板焦点目标，
  并在失焦时移除。显式 `FocusAdorner`（包括 null）优先于图层默认值。
- `FocusAdornerTemplate` 保留 Fluent 的 2 DIP 外框和 1 DIP 内框，取用焦点环已使用的
  `Sys.Color.Secondary` 和 `Sys.Color.OnSecondary`，从装饰层所在宿主解析明暗配色。
  焦点框沿用原生图层的定位与裁剪，且不参与命中测试。
- Material 主题提供自身焦点反馈时，通过主题的 `FocusAdorner=null` 避免重复绘制。
  树节点 Header、表格行及选择器中自带焦点反馈的控件沿用各自的状态层或描边。调用方仍可显式指定装饰。

### 表格模板契约

- `PART_ScrollViewer` 和 `PART_ItemsPresenter` 供原生 `ListBox` 和 `ItemsControl` 使用。专用滚动主题中，
  `TableViewColumnHeadersPresenter` 和正文 `ScrollContentPresenter` 同属该滚动器的模板。
  列头先按有限视口宽度计算 `ActualWidth`，行的 `PART_CellsPresenter` 复用列宽。列头布局
  应用同一个滚动器的 `-Offset.X`，它在正文视口之外，因此纵向位置固定。
- `PART_Resizer` 是原生 `Thumb`。列头监听其拖动并写入像素列宽，句柄启用状态绑定到
  `CanUserEffectivelyResize`。固定版本的列头没有排序入口。
- 列头容器与行共用默认内边距。表格自身的 `Padding` 在共同外框上生效，使两者保有相同的
  横向原点。可见滚动条使用 Material 的独立布局槽，正文保留原生滚动呈现器与手势识别器。
  `Comp.TableViewCell.RowPadding` 同时决定调整列宽手柄的上下延伸范围。表格和树的文本样式在 Standard 下保持空值以继承原生排版，Compact 在容器上提供 BodyLarge。局部设置的字号和行高优先。
- 列头和单元格默认复用 `Comp.TableViewCell.ContentPadding`。单元格继续使用
  `ContentControl` 的默认模板，列指定的 `CellTheme` 和 `HeaderTheme` 由 Avalonia 应用。

### 数据验证模板契约

- 此主题提供 Avalonia 12.1.5 的原生内联验证呈现。Compose 字段通过 `isError` 表达错误状态，
  通过 `supportingText` 插槽呈现辅助文字。
- 原生 `DataValidationErrors` 从模板父控件取得默认 `Owner`，也接受显式 owner。错误区读取
  owner 已经由原生 `ErrorConverter` 处理过的 `Errors`，由 `HasErrors` 控制显隐。默认模板按原生
  集合顺序逐项呈现并换行，使用 `Sys.Color.Error` 和 `BodySmall`。错误区隐藏时释放其间距。
- 显式 `ErrorTemplate` 继续收到整个错误集合，局部样式或显式 `Theme` 可以覆盖默认值。
  正文继续使用 `PART_ContentPresenter`。控件的自动化 peer 优先读取 `AutomationProperties.HelpText`，
  为空时读取原生验证错误。ComboBox 仍由 Material 字段为这个属性提供 `ErrorMessage` 默认值。
- Material ComboBox、原生 DatePicker 和 TimePicker 的模板已有验证宿主。TextField 和
  SecureTextField 由字段处理错误色和 `SupportingText`。NumericUpDown 使用内部字段的错误色，
  CalendarDatePicker 继续把附加错误转发给内置 TextBox，日期解析继续走原生 `DateValidationError` 事件。
- `NativeDataValidationErrorsThemeTests` 在纯 Material Window 中覆盖真实选择绑定、错误更新与恢复、
  显式覆盖、主题变体和既有消费方。新版 Catalog 的 `--page combo-box`（`native.combo-box`）
  中，Delivery Method 选择 Express 会显示错误，选择 Standard 或 Pickup 会清除。

### 普通 Flyout 模板契约

- Avalonia 12.1.5 的 `Flyout` 创建普通 `FlyoutPresenter`，绑定 `Content` 和 `ContentTemplate`，
  打开时应用 `FlyoutPresenterTheme` 和 `FlyoutPresenterClasses`。缺少专用主题时，`ContentControl` 的
  默认模板也能呈现内容。隐式 Material 主题沿用 Fluent 模板的原生 `ScrollViewer`、
  `PART_ContentPresenter`、尺寸上下限、对齐和滚动条覆盖入口。
- 表面复用 `MaterialSurface`、`Sys.Color.SurfaceContainerHigh`、`Sys.Color.OnSurface`、
  `Sys.Shape.Medium` 和 `Sys.Elevation.Level2`。内边距取 12 DIP，让自定义内容四周留白一致。
  用户设置的边框厚度同时给视口留出描边空间。Presenter 的 8 DIP 外边距为窗口式宿主预留
  阴影绘制空间，Avalonia 的 popup 定位器按扣除该外边距后的可见表面对齐锚点。
  Presenter 允许阴影溢出，内容由表面轮廓与滚动视口裁剪。
- 原生 `PopupFlyoutBase` 和 `Popup` 管理宿主、定位、焦点进入和外部点击关闭，`FlyoutPresenter`
  接收冒泡的 Escape。日期和时间选择器的 presenter、`MenuFlyoutPresenter` 和 `ContextMenu`
  通过各自的类型主题保有专用模板。
- `NativeFlyoutPresenterThemeTests` 覆盖纯 Material 窗口的输入、布局、主题变体和原生覆盖。
  新版 ControlCatalog 的 `--entry native.primitives` 中，使用 Window Overlays 示例检查普通 Flyout。
- Headless 中的窗口内宿主实时更新主题种子色。独立 `PopupRoot` 的已打开弹层会实时切换明暗，
  种子色在弹层重新打开时更新。

### 触摸文本选区手柄

- 固定 AndroidX 的 `MaterialTheme.kt` 在 `rememberTextSelectionColors` 将 `Primary` 用作手柄色。
  Foundation 的 `SelectionHandles.kt`、`AndroidSelectionHandles.android.kt` 与
  `AndroidCursorHandle.android.kt` 定义 25 DIP 高的圆形与方角组合，光标轮廓由同一形状旋转得到。
  透明 40 × 40 DIP 命中区取自 `BasicTextField.kt`。固定 Compose Multiplatform Core 的
  `SelectionHandles.desktop.kt` 走 Skiko 的圆点和竖线布局，`DesktopCursorHandle.desktop.kt` 为空。
  此主题采用 Android 轮廓来适配 Avalonia 将三个手柄统一锚定到文字行底部的契约。
- Avalonia 12.1.5 的 `TextSelectionCanvas.cs` 由 `TextPresenter` 挂到
  `TextSelectorLayer`。它根据实际字形 run 方向定位，`TextSelectionHandle.cs` 提供
  `:caret`、`:start`、`:end` 并根据 `PART_Indicator.Bounds.Center.X` 计算横向偏移。
  模板将指示点放在中心、右边或左边，绘制轮廓与透明命中区使用相同的物理对齐。
  专用选择层以 LTR 继承方向承载物理坐标，避免整个窗口设为 RTL 时 Canvas 再次镜像。
  光标显示时限、指针捕获、端点拖动和上下文菜单定位由原生代码执行。
- 手柄从 `TextSelectorLayer` 所在作用域解析 `Sys.Color.Primary`。窗口的明暗或资源变化会更新
  已显示的手柄。字段局部的 `ThemeVariantScope` 与画刷覆盖只作用于该作用域内的内容。
- Headless 的窗口内上下文菜单可能覆盖手柄。独立 `PopupRoot` 中的字段可以长按选词，
  但该根没有启用原生选择层。原生上下文菜单在独立根打开后，拖动导致菜单关闭时可以清除原字段的选区。
  这些宿主行为在 Fluent 对照中同样出现。
- `TextSelectionHandleThemeTests` 覆盖纯 Material 下的触摸点按、长按、端点拖动、
  RTL 窗口定位和选择层配色。

### 窗口通知模板契约

- 本轮授权将关闭按钮的默认辅助名称移入 [NotificationAutomation.json](NotificationAutomation.json)。按 `CloseButton` 找部件，保持原生点击关闭，应用可覆盖名称。

- 对照 Avalonia tag `12.1.5` 的 Fluent、Simple 模板及 `src/Avalonia.Controls/Notifications/` 下的
  `WindowNotificationManager.cs` 与 `NotificationCard.cs`。管理器仍安装在窗口的 `AdornerLayer`，
  用 `PART_Items` 持有原生卡片实例。底部位置反向排列，管理器和堆叠面板的空白区域透传输入。
- 原生 `Close()` 设置 `IsClosing`。Material 模板淡出期间停止鼠标命中，在末帧设置 `IsClosed`。
  原生管理器收到 `NotificationClosed` 后执行 `OnClose` 并移除对应卡片。关闭按钮使用
  `NotificationCard.CloseOnClick`。完全替换默认卡片主题时，自定义主题须在离场完成后设置 `IsClosed`。
- Fluent 用顶部色条区分通知类型，Simple 用整卡颜色。Material 用 `SurfaceContainerHigh` 和
  `OnSurface`，色条分别用 `Primary`、`Tertiary`、`Secondary` 和 `Error` 表达信息、成功、警告与错误。
- `Comp.Notification` 在管理器、卡片和内容模板中分别解析。最小高度作用于内容区，卡片还需容纳顶部色条、
  边框和关闭按钮。原生页面、页点和通知的默认布局键由 [PrimitiveLayoutTokenSource](PrimitiveLayoutTokenSource.cs) 提供。

### 托管文件选择器模板契约

- 以 Avalonia tag `12.1.5` 的 `ManagedFileChooser.xaml` 与 `src/Avalonia.Dialogs/` 为依据。
  `PART_QuickLinks` 保留快捷位置行的逻辑祖先关系，供原生指针处理识别单击导航。
  `PART_Files` 是 `ListBox`，绑定原生选择集合及模式，沿用虚拟化、键盘选择和预选滚动。
  文件列表使用原生 `ScrollContentPresenter` 同步响应虚拟化面板的定位请求，滚动条仍由 Material 绘制。
  这让原生列表在打开时完整显示远离初始视口的预选行，与 12.1.5 的 Fluent 对照一致。
- 路径、筛选器、隐藏文件、文件名和确认动作绑定原生 ViewModel。列头和列表行共用列宽及 `Comp.ListItem` 的起止留白，
  由 Material 列表、输入框、选择框及按钮主题呈现。文件大小复用 Avalonia 的格式转换器。
  本轮授权将 `StringManagedFileChooser…` 的默认英文迁入 [FileChooserAutomation.json](FileChooserAutomation.json)。
  原有资源键保持动态查找。应用仍可替换，文件名仅传入格式参数，不能成为格式模板。
- Avalonia 创建的选择器窗口与应用窗口一样按需取得动画环境。模板使用普通 Border，不负责探测或初始化时钟。
- 托管提供者创建居中的原生 `Flyout`。它提供 Material 浮层表面，确认控件呈现实际文件名，
  通过原生确认和取消命令完成交互，并保留 `IsDefault` 与 `IsCancel`。

## 资源映射

| Fluent 资源 | Material Token |
| --- | --- |
| `SystemControlForegroundBaseHighBrush` | `Sys.Color.OnSurface` |
| `SystemRegionBrush` | `Sys.Color.Surface` |
| `SystemControlBackgroundAltHighBrush` | `Sys.Color.SurfaceContainer` |
| `SystemAltMediumLowColor`（GridSplitter 底） | `Sys.Color.OutlineVariant` |
| `SystemAccentColor`（GridSplitter 预览） | `Sys.Color.Primary` |
| `SystemControlErrorTextForegroundBrush`（内联验证） | `Sys.Color.Error` |
| `TextControlSelectionHighlightColor` | `Comp.FilledTextField.SelectionColor` |

`Sys.Color.SurfaceContainer` 用于替换 Fluent 的 `SystemControlBackgroundAltHighBrush`：Fluent 的
"AltHigh" 在浅色下是 `#FFFFFFFF`、深色下是 `#FF000000`，而 M3 的 `Surface` 本身就是该角色，因此
`TransparencyBackgroundFallback` 取 `Surface`；`SystemBarColor` / 内嵌根背景取相邻容器色以保持可见
层次。这是本地适配，没有 Material3 上游可对照。

## 已确认选择

- **不新增 Comp token**：按维护者 2026-10-15 决定，Fluent 资源直接引用已有 `Sys.Color.*`，
  不为本组新建 `Comp.Others.*` 键或 `ITokenSource`。理由：这些控件没有 Material3 规范取值，
  新增 Component 层会制造没有上游依据的 API。桌面密度按[决定 §42](../../../../docs/DECISIONS.md#42-compact-布局密度预设)单独处理，树节点和表格各自提供布局和排版键，颜色仍使用已有资源。
- **不保留 Fluent 字体设置**：`Window` / `PopupRoot` / `EmbeddableControlRoot` 不再设置
  `FontFamily` / `FontSize`。Material 的 BodyLarge 基线与 Roboto 通过原生继承生效，若在这些宿主上
  设置会覆盖应用排版。已在 README 与 [Typography](../../Foundation/Typography/README.md) 说明。
- **不保留 Fluent 专有默认值**：`HeaderedContentControl.Padding`、`Label.Padding`（均为 3）不搬入。
  `TableViewCell.Padding` 在 Standard 中保留 6,0，Compact 取 4,0，用于默认列头与单元格内容的对齐。
- **选择色复用 TextField**：`SelectableTextBlock.SelectionBrush` 取 `Comp.FilledTextField.SelectionColor`
  （`Primary` 40% alpha），与 TextField 一致，而不是新增 sys 选择色。
- **`TopLevel.SystemBarColor` 不设 Token**：该属性类型是 `SolidColorBrush?`，而 Token 解析结果是
  `Color`，`TokenBindingConverter` 只在目标为 `IBrush` 时转换，直接赋值会在样式应用时抛
  `InvalidCastException`。因此本组不设置 `SystemBarColor`，保留 Avalonia 默认。

## 一致性边界与验证

- 原有基础模板可按 Avalonia 12.1.2 Fluent 源码对照上表。表格使用 12.1.5 的原生部件契约，
  Material 的系统颜色和状态层提供浅色、深色及行状态外观。
- 表格外观使用 Material 系统 Token，行为依据 Avalonia 原生控件契约。
- 未经验证：真实桌面上的窗口外观、系统栏颜色、Popup 阴影、触屏与高 DPI 组合。
- 表格的无 Fluent 验证见 `NativeTableViewThemeTests`，覆盖原生呈现、选择、键盘、列宽拖动、
  行虚拟化、双轴滚动、窄列文本省略、主题变体和局部覆盖。
- 树节点的无 Fluent 验证见 `NativeTreeViewItemThemeTests`，覆盖手写及生成层级、模板和面板覆盖、
  滚动、双向缩进、指针和键盘操作，以及 Header 状态的作用范围。
- 原生标签项的无 Fluent 验证见 `NativeTabThemeTests`，覆盖内容槽、容器主题优先级、
  指针和键盘、纵横排列、RTL、明暗主题及指示器。
- 窗口通知的无 Fluent 验证见 `NativeNotificationThemeTests`，覆盖实际 AdornerLayer、计时、鼠标、
  显式关闭、容量淘汰、卡片移除与堆叠收缩、明暗渲染及显式主题覆盖。
- 托管文件选择器的独立宿主见 `ManagedFileChooserThemeTests`。它通过 `UseManagedSystemDialogs()`
  和窗口的 `StorageProvider` 打开真实的 Avalonia 托管选择器，在临时目录中验证输入和保存结果。
- 回归入口：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter "FullyQualifiedName~ProgressBarThemeTests"
dotnet build src/Material3Expressive.Catalog/Material3Expressive.Catalog.csproj
```

窗口模板的 `PART_VisualLayerManager` 通过 `MaterialTemplate_ProvidesHiddenIndicatorPartWithoutErrors` 等实际调用方检查。
