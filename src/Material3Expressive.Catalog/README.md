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
- [卡片](CardSamples.axaml) 在自己的名字范围内切换列权重。参见 [CardSamplesTests](../../tests/Catalog.Tests/CardSamplesTests.cs)。

原来不同示例共享主窗口的字段和事件，修改局部展示也需要编辑窗口。沿用已有 CardSamples 的 StackPanel 根元素和 16 DIP 间距，
各文件只持有自己使用的元素。复制过示例或用测试工具查找元素时，先取对应示例，再在该示例上用原来的名称调用 FindControl。
Catalog 是不打包的可执行项目。原先用于编译 XAML 的 `MainWindow.CaptionPresetSizes` 移到 `TextSamples.CaptionPresetSizes`，
仓内仅该示例引用，使用控件库的程序不需要更改。回退时把该组元素、资源和事件一起放回窗口，更新名称查找起点和静态引用。
