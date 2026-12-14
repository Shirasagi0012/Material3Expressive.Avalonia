# Material3Expressive.Catalog

从[仓库根目录](../../README.md)运行 `dotnet run --project src/Material3Expressive.Catalog`。
[MainWindow](MainWindow.axaml) 按浏览顺序放置示例。页面内的示例与独立窗口各自管理输入、临时状态和布局。
要调试一个示例，可以用 [Catalog.Tests](../../tests/Catalog.Tests) 把它单独放在窗口里，减少加载其他控件和动画的成本。

## 页面内示例（本轮授权）

- [文字](TextSamples.axaml) 在同一个名字范围内编辑标题、选择宽度、试排、展示行基线和字形阴影。
  [TextSamplesTests](../../tests/Catalog.Tests/TextSamplesTests.cs) 实际修改文案和宽度，比较三种字号策略和局部样式。
- [悬浮按钮](FloatingActionButtonSamples.axaml) 与[选择控件](SelectionSamples.axaml) 分别持有交互源。
  [HoverPreview](HoverPreview.cs) 只负责记住每个示例发出的开始事件及接收它的源。
  原来替换源会直接丢弃开始对象，外部观察者一直保留悬停。
  按固定两端 Hoverable.kt 的 updateInteractionSource 和 onDetach，换源前和卸载时给原源补发同一对象的退出事件。
  旧版观察者若自行补发退出应移除该处理。回退到旧事件规则会使共享源再次残留悬停。
  [InlineDemoTests](../../tests/Catalog.Tests/InlineDemoTests.cs) 同时覆盖整个窗口与单独移除、重新插入示例。
- [Chip](ChipSamples.axaml)、[分段选择](SegmentedButtonSamples.axaml)和[图标开关](IconButtonSamples.axaml) 分别响应本组的选择事件。
  原先点击 Chip 时会覆盖显式的联系人图标，启动时已经选中的 Chip 却没有勾号。现在选中样式给每个实例独立的默认勾号，
  显式 LeadingIcon 继续优先。如需恢复点击后替换图标的效果，可在示例的 Click 中赋本地值。控件库未改变图标优先级。
- [Scaffold](ScaffoldSamples.axaml) 在自身卸载时取消显示和排队的消息。以前只有窗口关闭才会取消，导致重挂后仍显示已移除示例的旧消息。
  需要跨页面保留请求时，调用方可以像旧例一样由窗口持有取消源并在关闭时取消。
  示例底栏和[导航栏](NavigationBarSamples.axaml) 在各自的容器上处理 [Click](BarSelection.cs)，只修改当前目标所在的导航栏。
- [滑块](SliderSamples.axaml)、[嵌套对话框](DialogSamples.axaml)及[徽标](BadgeSamples.axaml) 的状态只在本实例使用。
  [滑块回归](../../tests/Catalog.Tests/SliderSamplesTests.cs) 验证恢复时保留当前范围配置与回调，
  [关闭顺序](../../tests/Catalog.Tests/DialogSamplesTests.cs) 和[辅助名称](../../tests/Catalog.Tests/BadgeSamplesTests.cs) 可单独运行。
- [按钮与分裂按钮](ButtonSamples.axaml)、[分隔线](DividerSamples.axaml)、[表面高度](SurfaceSamples.axaml) 各自保留样式和绑定。
  原本分散的按钮、图标与开关已按用途归组。按名称定位仍使用原控件名，按旧位置浏览时请从对应的标题进入。
- [卡片](CardSamples.axaml) 在自己的名字范围内切换列权重。参见 [CardSamplesTests](../../tests/Catalog.Tests/CardSamplesTests.cs)。

原来不同示例共享主窗口的字段和事件，修改局部展示也需要编辑窗口。沿用已有 CardSamples 的 StackPanel 根元素和 16 DIP 间距，
各文件只持有自己使用的元素。复制过示例或用测试工具查找元素时，先取对应示例，再在该示例上用原来的名称调用 FindControl。
Catalog 是不打包的可执行项目。原先用于编译 XAML 的 `MainWindow.CaptionPresetSizes` 移到 `TextSamples.CaptionPresetSizes`，
仓内仅该示例引用，使用控件库的程序不需要更改。回退时把该组元素、资源和事件一起放回窗口，更新名称查找起点和静态引用。

主页的 [导航栏布局诊断](../Material3Expressive/Components/WideNavigationRail/INTERNALS.md#跟踪诊断入口)
通过 `--trace-rail-layout` 显式启用，默认关闭。

## 独立窗口（本轮授权）

[DemoWindows.Entries](DemoWindows.cs) 每行给出按钮标题、可选启动参数和构造函数。添加窗口只需在此添加一行。
每次点击各自创建由当前主窗持有的窗口。复选框的路径效果只在[复选框示例](SelectionSamples.axaml)中演示，按其实际所属窗口打开。

旧实现把按钮名单和启动工厂分开维护，三个底部面板只有启动参数。现将窗口按钮集中到首页顶部，
按标题忽略大小写排序并自动换行，键盘遍历顺序随之改变。
`--bottom-sheet`、`--modal-bottom-sheet`、`--bottom-sheet-scaffold` 等既有参数及大小写规则不变。
指定多个有效参数时，仍按声明先后选择第一个匹配项。只调整显示顺序时不要重排启动优先级。
[DemoWindowTests](../../tests/Catalog.Tests/DemoWindowTests.cs) 对照启动和点击、二次打开、参数冲突与标题唯一性。
外部按标题查找或按参数启动的工具可继续使用，按页面位置操作的脚本应改为按标题查找。
回退时恢复主窗的逐项按钮和启动表，保留三个面板按钮即可避免入口再次遗漏。
