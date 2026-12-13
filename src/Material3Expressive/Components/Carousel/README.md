# Carousel

`HorizontalCarousel` 提供 MultiBrowse、Uncontained 和 CenteredHero 三种横向布局，支持数据模板、项目跳转、滚轮、键盘分页和动画。`MultiAspectCarouselItem` 为不同宽高比的内容添加视口边缘遮罩和视差，可放在横向或纵向列表、网格及自定义滚动布局中。

## 基础用法

经典布局使用有限的视口宽度，并按需给项目设置圆角：

```xml
<m3:HorizontalCarousel xmlns="https://github.com/avaloniaui"
    xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
    Width="400" Height="160" ItemWidth="240" ItemSpacing="8">
  <m3:CarouselItem CornerRadius="24" Background="SkyBlue"><TextBlock Text="Mountains" Margin="24" /></m3:CarouselItem>
  <m3:CarouselItem CornerRadius="24" Background="Coral"><TextBlock Text="Coast" Margin="24" /></m3:CarouselItem>
  <m3:CarouselItem CornerRadius="24" Background="LightGreen"><TextBlock Text="Forest" Margin="24" /></m3:CarouselItem>
</m3:HorizontalCarousel>
```

MultiAspect 不拥有滚动容器。在已加载 MaterialTheme 的应用中，为它声明原生物理滚动视口模板，再放入内容项：

```xml
<ScrollViewer xmlns="https://github.com/avaloniaui"
              xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
              xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
              Width="320" Height="160"
              HorizontalScrollBarVisibility="Hidden" VerticalScrollBarVisibility="Disabled">
  <ScrollViewer.Template>
    <ControlTemplate TargetType="ScrollViewer">
      <ScrollContentPresenter Name="PART_ContentPresenter"
          Content="{TemplateBinding Content}" ContentTemplate="{TemplateBinding ContentTemplate}"
          Offset="{TemplateBinding Offset}" CanHorizontallyScroll="True"
          CanVerticallyScroll="False" ClipToBounds="True" />
    </ControlTemplate>
  </ScrollViewer.Template>
  <StackPanel Orientation="Horizontal" Spacing="8">
    <m3:MultiAspectCarouselItem Width="240" Height="160" CornerRadius="24" Background="SkyBlue">
      <TextBlock Text="Landscape" Margin="24" />
    </m3:MultiAspectCarouselItem>
    <m3:MultiAspectCarouselItem Width="100" Height="160" CornerRadius="24" Background="Coral">
      <TextBlock Text="Portrait" Margin="12" />
    </m3:MultiAspectCarouselItem>
  </StackPanel>
</ScrollViewer>
```

## 变体与属性

- `HorizontalCarousel.Variant` 选择 `MultiBrowse`（默认）、`Uncontained`、`CenteredHero`。
- `ItemWidth` 分别表示首选宽度、项目宽度和大项目最大宽度；省略时使用可用宽度。布局可能根据视口和项目数量调整实际宽度。
- `MinSmallItemWidth` / `MaxSmallItemWidth` 调整 MultiBrowse 小项目的首选范围，默认 40 / 56 DIP。
- `ItemSpacing` 是项目间距；`ContentPadding` 的左右值表示逻辑起始／末尾留白，RTL 时交换物理侧。上下值为内容区域留白。
- `ScrollOffset` 可绑定连续的逻辑滚动距离；`MaximumScrollOffset`、`CurrentItem` 和 `CurrentItemOffsetFraction` 是只读布局结果。
- 布局完成后可用 `double used = carousel.DispatchRawDelta(32);` 直接移动逻辑距离（DIP），返回实际消费量。
  正值向后续项目移动，RTL 的调用方也使用同一符号。连续小数位移会累积为物理像素；边界处可能只消费一部分。
  该入口可在拖动或动画中使用，不取得滚动所有权，也不会在释放时触发吸附。
- 布局完成后调用 `ScrollToItem(index)` 或 `await AnimateScrollToItemAsync(index)`；后者可传 `IAnimationSpec<float>` 和取消令牌。新的导航会取消旧动画，卸载也会取消。
- `CapturePosition()` 保存当前项目及页内比例；`RestorePosition(position)` 可在挂载前或重新加载页面时调用，第一次有效布局按当前视口、项目尺寸和集合重建位置，不要求保留原 ScrollOffset。
- 触屏／笔拖动使用 18 DIP 阈值，释放后按 `FlingMode` 吸附或衰减。`Default` 为 MultiBrowse / CenteredHero 选择 `SingleAdvance`，为 Uncontained 选择 `NoSnap`；也可显式选择 `MultiBrowse` 多项惯性吸附。
- `FlingAsync(velocity)` 接受逻辑方向的 DIP/s，返回未消费速度。`SnapAnimationSpec` / `DecayAnimationSpec` 可替换 fling 规格，规格内部值使用物理像素；不影响程序导航的单独规格。
- 水平滚轮输入自动合并并平滑滚动，结束后使用当前 `FlingMode`；纵向输入留给外层滚动区。RTL 自动反转逻辑方向，静止时首尾向外的事件可继续传递。
- 当项目内的控件持有键盘焦点时，PageUp / PageDown 按一个视口宽度即时滚动，不额外吸附；Ctrl 组合键和子控件已处理的按键不接管。
- 项目内的控件获得焦点或调用 `BringIntoView()` 时，自动按 Pager 分页网格弹簧滚入。可以直接调用内容按钮的 `Focus()`，无需先导航；`UserScrollEnabled="False"` 也允许焦点滚入。新导航和用户拖动会取消旧的滚入动画。
- 视口缩小时，原本可见的焦点内容会继续滚入可见范围；放大视口不主动启动焦点动画。尺寸变化按当前页和页内比例重新计算位置，保持当前项目。
- `UserScrollEnabled` 控制手势和键盘分页；程序导航不受影响。`IsScrollInProgress` 包括拖动和动画。`InteractionSource` 发布配对的 `DragStart` / `DragStop` / `DragCancel`，结束事件引用原开始对象。
- 辅助技术可通过原生滚动接口前后翻页或设置滚动百分比；`UserScrollEnabled="False"` 同时移除用户分页操作。Catalog 提供实际调用这一接口的前后翻页按钮。
- `CarouselItem.DrawInfo` 发布当前遮罩尺寸、最小／最大尺寸和局部遮罩矩形，可绑定实现内容淡化等效果。
- `CarouselItem.Shape` 和 `MultiAspectCarouselItem.Shape` 接收 `MaterialShape`，支持 `CutCornerShape`、`RoundedCornerShape` 及自定义路径；null 使用原 `CornerRadius`。逻辑角自动适配 RTL，百分比以当前遮罩的短边计算。

`MultiAspectCarouselItem` 的属性：

- 横向默认；纵向设置 `Orientation="Vertical"` 并启用视口纵向滚动。
- 未指定 `Viewport` 时，使用最近 ScrollViewer 的内容呈现器；可显式指定其他裁剪视口。
- 列表按视口的交叉轴尺寸计算宽高比；网格项设置 `UseItemCrossAxisSize="True"`，使用内容项自身的交叉轴尺寸。
- `CornerRadius` 设置遮罩圆角；`BorderBrush` / `BorderThickness` 绘制遮罩边框，不占用内容空间。
- 边框首次启用时记住圆角，后续 `CornerRadius` 更新仅更新内容遮罩；移除并重新启用边框才重新取形状。这保留固定版本的边框生命周期。
- 只读、可绑定的 `ActualDrawInfo` 提供当前遮罩起点、终点、尺寸和视差距离，单位为 DIP。

## 内容槽与定制

位置可与页面数据一起保存，也支持 `System.Text.Json` 往返。恢复会取消旧的拖动、惯性和导航动画：

```csharp
CarouselPosition saved = carousel.CapturePosition();
var nextPageCarousel = new HorizontalCarousel { ItemsSource = destinations };
nextPageCarousel.RestorePosition(saved);
```

`CarouselPosition.Item` 为非负索引，`OffsetFraction` 为 -0.5 到 0.5 的有限 float；
需要在重建页面时自动记住位置，可在视图模型持有 `Material3Expressive.Foundation.Input.PagerSaveState`，每个轮播单独创建一个，新旧视图依次绑定到同一个 `SavedState`。它随有效布局更新，使用 `JsonSerializer.Serialize` 可一并保存页码、偏移和当时的页数。要开始查看其他集合，换用全新实例。原有 `CarouselPosition` 格式保持有效。

应用需要指定初始页内位置时可直接 `new CarouselPosition(3, .25f)`。
集合为空时保留待恢复位置，首个非空布局按当前集合约束索引和边界；项目数来自目标控件，
不会用保存时的数据集覆盖新的 ItemsSource。之后显式写 ScrollOffset 或导航会取代待恢复请求。
捕获读取最近一次布局结果，刚更改尺寸或位置时应先完成布局。Catalog 提供保存、回到开头与恢复按钮。

`HorizontalCarousel` 支持 `ItemsSource`、`ItemTemplate` 和 `ItemContainerTheme`，按视口创建并复用 `CarouselItem`。在容器主题中设置 `CornerRadius`、`BorderBrush`、`BorderThickness`；内容保留完整宽度，仅改变可见遮罩。可在内容中放图片、文字或按钮。

较大集合使用数据和模板，避免预先创建全部控件：

```xml
<m3:HorizontalCarousel ItemsSource="{Binding Destinations}" Height="160" ItemWidth="240">
  <m3:HorizontalCarousel.ItemTemplate>
    <DataTemplate><TextBlock Text="{Binding Name}" Margin="24" /></DataTemplate>
  </m3:HorizontalCarousel.ItemTemplate>
</m3:HorizontalCarousel>
```

`Destinations` 为应用数据集合；使用编译绑定时为模板声明实际数据类型。项目自己的持续状态应放在数据中，不能依赖容器永久存在。
MultiBrowse / CenteredHero 还保留可见分页两侧各两个项目，Uncontained 只保留可见分页；持有键盘焦点的项目在焦点离开前保留。
未显式设置高度时，高度由当前创建的项目决定。

迁移：`ContainerFromIndex(index)` 现在可以返回 null。需要操作远处项目时，挂载并完成首次布局后调用
`carousel.ScrollIntoView(index)`，再取得容器；仅查询当前容器使用 `GetRealizedContainers()`。
`ScrollToItem` 和 `AnimateScrollToItemAsync` 仍使用原有索引和吸附位置，后者完成前不要假定目标容器已创建。
直接声明的 CarouselItem 离开范围时会卸载，返回后复用原控件与内容；不要把它的旧 Bounds 当作当前显示坐标。

`MultiAspectCarouselItem.Content` / `ContentTemplate` 可承载图片、文字和交互控件。`Background` 和内容一起产生视差，边框保持在遮罩上；子控件自己的变换与绑定不被替换。

切角与百分比角可以直接在项目上声明；同样适用于 `CarouselItem.Shape`：

```xml
<m3:MultiAspectCarouselItem Width="240" Height="160" Background="SkyBlue"
    BorderBrush="Navy" BorderThickness="2">
  <m3:MultiAspectCarouselItem.Shape>
    <m3:CutCornerShape TopStart="40%" TopEnd="8" BottomEnd="24" BottomStart="0" />
  </m3:MultiAspectCarouselItem.Shape>
  <TextBlock Text="Coast" Margin="24" />
</m3:MultiAspectCarouselItem>
```

经典项目的遮罩和边框分别记住首次使用的形状实例，替换 `Shape` 在重新挂载后生效；修改该实例的可观察属性仍会更新轮廓。
MultiAspect 替换 `Shape` 会立即改变内容遮罩，已存在的边框仍保留首次实例；移除描边再启用会采用新形状。
自定义路径在当前遮罩尺寸中生成后平移到遮罩起点，不自动拉伸。显式形状要求均匀 `BorderThickness`。
遮罩组合使用非零填充规则；自定义镂空应使用反向内轮廓，不能依赖奇偶填充。

网格项目应明确启用自己的交叉轴尺寸，例如在横向滚动的 Grid 内：

```xml
<m3:MultiAspectCarouselItem Grid.Row="1" Grid.Column="2"
    UseItemCrossAxisSize="True" CornerRadius="20" Background="SkyBlue">
  <Image Source="{Binding Thumbnail}" Stretch="UniformToFill" />
</m3:MultiAspectCarouselItem>
```

显式提供读数：

```csharp
using Material3Expressive.Components;

item.DrawInfo = MultiAspectCarouselItemDrawInfo.Calculate(
    viewportStart: 0, viewportEnd: 320,
    itemOffset: -40, mainAxisSize: 240, crossAxisSize: 160);
// 恢复自动测量：
item.DrawInfo = null;
```

同一次计算的参数必须使用相同坐标系和单位；赋给控件的结果使用 DIP。自定义布局负责在滚动、尺寸、可见项变化时更新读数。

## 使用限制与注意事项

经典容器支持触屏／笔拖动、水平滚轮、Tab / Shift+Tab、PageUp/PageDown 及程序导航，鼠标左键拖动不启用。原生滚轮事件采用当前平台的默认单位换算；设备专用触控板 Pan/惯性和嵌套滚动尚未实现。普通纵向滚轮不会改为横向浏览，鼠标用户也可用外部滑块绑定 `ScrollOffset` 或导航按钮。Tab / Shift+Tab 会逐页查找下一可聚焦内容，最多额外搜索两个视口的页数，找到后释放临时页并保留焦点页。到达边界后由窗口继续原生导航；内容自己的 TabIndex、导航组和已消费按键保持有效。此搜索不因 UserScrollEnabled=false 而关闭。固定 Core 桌面端未给左右键设置默认焦点遍历，本地保持相同约定。

已有项目持有焦点时，应用可调用 `carousel.TryMoveFocus(NavigationDirection.Left)`。Left、Right、Up、Down 使用屏幕物理方向，Next 和 Previous 按 Tab 顺序搜索。到达边界、没有合适目标或焦点在其他容器时返回 false。只在需要的按键或手柄命令中调用，避免接管文本编辑器等子控件已处理的输入。

未创建的内容不能直接通过 Focus() 获得焦点，应先滚入。请勿在滚动方向无限测量的容器中使用。

`CarouselItem` 的遮罩与边框都记住首次形状，与 MultiAspect 生命周期不同；布局中的遮罩位置和尺寸仍持续更新。在吸附点直接调用单项 fling 可以消费速度但不换页。中途重定向程序动画按固定移植基线计算位移，可能保留起始页内偏移；需要精确定位时调用 `ScrollToItem`。

MultiAspect 自动测量针对 UI 布局坐标随滚动更新的视口。全局 Material ScrollViewer 使用合成线程平滑滚动，不能把其 UI 坐标当作逐帧最终显示坐标；当前使用上面的原生物理 presenter，或由自定义宿主显式提供同步的 `DrawInfo`。该组件不更改全局滚动主题。

`MultiAspectCarouselItem` 不拥有滚动、吸附、惯性或分页状态；滚动和键盘焦点仍由宿主及内容处理。视口必须裁剪溢出内容，沿滚动轴提供有限尺寸。

Catalog 的 Carousel 窗口同时演示三种经典布局、10,000 项数据集合与远距离跳转，以及 MultiAspect 的两轴滚动、交互内容、RTL、圆角切换和边框。移植范围与验证见 [INTERNALS.md](INTERNALS.md)。

### 按距离滚动

`ScrollByAsync(distance)` 立即滚动，`AnimateScrollByAsync(distance, animationSpec, cancellationToken)` 使用指定规格或默认 float spring。距离以逻辑 DIP 表示，正值指向后续项，LTR、RTL 相同。等待完成得到实际消费量。两者均可在首次布局前调用，放置后开始消费距离；UserScrollEnabled 为 false 时也可调用。

```csharp
double consumed = await carousel.AnimateScrollByAsync(120, cancellationToken: token);
```

在活动拖动或滚轮输入期间发起请求，会得到取消的 Task。新程序滚动、后续输入、卸载或取消令牌均可中断动画；若在事件处理器中等待，可捕获 OperationCanceledException。需要在当前运动中直接注入位移时使用 DispatchRawDelta。

`await carousel.StopScrollAsync()` 停止正在执行的动画或惯性滚动，并保留当前位置。拖动与滚轮操作拥有用户输入优先级；要中断它们，传入 `MutatePriority.UserInput` 或 `PreventUserInput`。触摸拖动中断后，轮播会以零释放速度按当前策略吸附。可以再次停止该吸附，或立即发起新的滚动。Catalog 中的“停在当前位置”演示了这一操作。

### 布局前导航

窗口构造或数据绑定时可以调用 `await carousel.ScrollToItemAsync(240, token)`。它等待首次放置，再按当时的集合和视口定位，返回时可读取更新后的 CurrentItem。等待期间取消不会改变页码。同步 ScrollToItem 适用于已测量的轮播。Catalog 的万项虚拟列表在窗口构造时请求第 241 项。

ScrollByAsync、AnimateScrollByAsync 和 StopScrollAsync 同样支持等待首次布局。AnimateScrollToItemAsync 对空集合或已位于目标且偏移为零立即完成，其余情况等到布局再计算预跳与动画。未挂载且以后不再显示的轮播，应取消调用方的令牌。

### 可选预取

对创建代价较高的数据模板，设置 `carousel.IsPrefetchEnabled = true` 可在滚动中提前准备和测量下一页，常驻布局以外最多多保留一页。模板及其绑定可能在页面显示前运行。只有正式放置后才会发布容器和接受键盘焦点。默认关闭，运行中可随时关闭以释放预留页。

原生 Windows 窗口现在跟随系统滚轮设置。调整每格单位、整页和平滑行为见[桌面输入](../../Foundation/Input/README.md#滚轮)。
