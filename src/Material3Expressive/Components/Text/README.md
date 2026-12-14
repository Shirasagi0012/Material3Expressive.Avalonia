# MaterialTextBlock

用于显示标题、说明和长度可变的正文。可为多行文字预留空间，避免相邻控件随短文案上下移动。

## 基础用法

```xml
<m3:MaterialTextBlock xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
                      Text="配送说明" MinLines="3" TextWrapping="Wrap"
                      m3:MaterialText.Style="{m3:Typography BodyMedium}" />
```

## 变体与属性

`MinLines` 默认为 1，`MaxLines` 为 0 时表示不限行数。两者均设置时，最小行数须小于或等于最大行数。
行高、字形和行距决定预留高度。内容超过最小行数时继续按实际文本测量。

### 文字抗锯齿迁移（本轮授权）

`MaterialTextBlock` 默认使用灰度抗锯齿。此前自行在容器设置文字渲染选项的应用，可在需要继承的文字上设置 `TextOptions.TextRenderingMode="Unspecified"` 或指定具体模式。原生 `TextBlock` 的默认值不变。

### 行距迁移（本轮授权）

原生 `TextBlock` 不变。`MaterialTextBlock` 直接设置 `LineHeight` 时按字体比例分配行距，去掉首行上方和末行下方的额外行距。通过 `MaterialText.Style` 指定行高的排版角色保留两端行距并居中，包括从父项继承的行高。若在子项单独指定不同的原生行高，按独立文本处理。默认行高按实际字型的物理像素度量。使用排版角色时，主字体和回退字体各自需要的上下空间可能使实际行框高于指定行高。自定义非零 `LineSpacing`、内嵌控件或无法核对字体度量时使用原生排版。

例如 Roboto 16、行高 24、4 倍缩放，普通文本预留三行从 72 DIP 改为 67.25 DIP。依赖原有高度、基线和绘制坐标的调用方可设置 `UseNativeLineMetrics="True"`。调整后的显示基线从 `TextLayoutChanged` 读取，回调中的 `Layout` 仍提供原生字形和行坐标。内联链接可用 `TextLinkHost` 自动换算命中范围。

### 末行省略迁移（本轮授权）

`MaterialTextBlock` 的 `TextTrimming="CharacterEllipsis"` 用段落宽度为省略号留位。显式换行本身不会截短已经放得下的末行。软换行或横向越界时，省略号沿用剩余文字末端的样式，点击省略号不会激活链接。依赖旧版行框和截断行为时可用 `UseNativeLineMetrics="True"`。原生 `TextBlock` 和其他省略策略不变。

## 按可用空间选择字号

在约束宽高内，以指定步长选择能够容纳内容的最大基础字号。若最小字号也放不下，保留最小字号并使用现有的换行、最大行数和裁切设置。

```xml
<m3:MaterialTextBlock Width="180" Height="56" MaxLines="2" TextWrapping="Wrap" Text="预约确认与取件说明">
  <m3:MaterialTextBlock.AutoSize>
    <m3:TextAutoSize MinFontSize="10" MaxFontSize="32" StepSize="1" />
  </m3:MaterialTextBlock.AutoSize>
</m3:MaterialTextBlock>
```

默认范围 12–112 DIP，步长 0.25 DIP。父级约束或文案变化时重新试排；显式设定字号的 Run 保留其字号。启用时 FontSize 读取实际选中的基础字号，移除 AutoSize 会恢复调用方的值或绑定。两个字号须为有限正数，绝对步长至少 0.0001 DIP。三个参数均支持相对字号，例如 `<m3:TextAutoSize MinFontSize="0.75em" MaxFontSize="32" StepSize="0.125em" />`。Catalog 首页可拖动宽度、改变原始字号并编辑文案。

**API 迁移**　三个参数的类型已由 `double` 改为 `TextFontSize`。已有数值赋值和 XAML 数字保持 DIP 语义，C# 可用 `TextFontSize.Em(.75)` 表示相对值。原先读取属性做计算的代码改为读取 `.Value` 并检查 `.IsEm`。自定义策略可传入 `scope.PerformLayout(TextFontSize.Em(1.5))` 试排，或返回 `scope.Resolve(TextFontSize.Em(.75))`。同一次搜索的所有试排共用 `scope.ReferenceFontSize`。

### 使用指定的字号列表

将 `TextAutoSize.Custom` 赋给 `AutoSize`。策略收到当前文案及可用宽高，可用不同的候选字号、不同约束试排实际内容，最后返回所选 DIP 字号。

```csharp
caption.AutoSize = TextAutoSize.Custom(scope =>
{
    foreach (var size in new[] { 28, 20 })
    {
        var trial = scope.PerformLayout(size);
        if (!trial.HasVisualOverflow && !trial.IsLastLineEllipsized) return size;
    }
    return 14;
});
```

`scope.PerformLayout(new Size(120, 48), 20)` 可单独尝试更窄的区域。每次返回独立的尺寸、行数、宽高溢出与末行省略读数。被省略号截去的内容计入 `HasVisualOverflow`，末行是否实际折叠可单独读 `IsLastLineEllipsized`。试排使用当前控件的 Run 样式和嵌入控件。策略同步执行，传入和返回的字号都必须是有限正数。Catalog 首页可编辑文案并拖动宽度，对比两种策略。

## 内容槽与定制

使用原生 TextBlock 的 Text、Inlines、Padding、TextWrapping、TextTrimming 及排版属性。原生自动化客户端可以读取文本。

## 使用限制与注意事项

较小的父级高度仍会限制可用空间。最小行数只影响布局，读取 Text 或复制内容时不会得到额外换行。
Catalog 首页可编辑示例文案，比较短文本与自动换行时的占位高度。[维护说明](INTERNALS.md)

## 读取最终排版

在首次测量前订阅 `TextLayoutChanged`。自动字号选定、最小行数生效后，处理器可以读取本次文本排版。

```csharp
caption.TextLayoutChanged += (_, result) =>
{
    var last = result.LineCount - 1;
    if (last < 0) return;
    var end = result.GetLineEnd(last, visibleEnd: true);
    var cursor = result.GetCursorRect(end);
    details.Text = $"{result.LineCount} 行，行尾横坐标 {cursor.X:F1} DIP";
};
```

测量时的布局通知按最终内容宽度对齐。开启布局取整时，内容宽度按物理像素向上取整。依赖原生字宽或坐标的代码可以读 `Layout`，或为段落设置 `UseNativeLineMetrics="True"` 同时采用原生行高、字距和省略处理。自绘插入点和标记请用回调的 `GetCursorRect`、`GetRangeBounds`，紧排文字无需再手动平移。见[字距与迁移](INTERNALS.md#字距与段落宽度本轮授权)。

`Size` 扣除 Padding，坐标以段落左上角为原点，不含外部居中偏移。行号从零开始，字符偏移按 UTF-16 计数，嵌入控件占一个位置。行数、尺寸、基线、溢出和省略标志可以保存。**在回调内查询**，将需要的数值或矩形复制出来。下次布局可能释放原生字形。

本轮授权新增下列查询。已有 `result.Layout` 仍给出 Avalonia 的原生行和字形。原来手动校正行高和居中偏移的调用方可以去掉对应换算，改用这些方法。

- `GetLineBounds(i)` 和 `GetLineBaseline(i)` 返回显示行框和基线。`GetLineStart(i)`、`GetLineEnd(i)` 不把硬换行算入本行内容。传入 `visibleEnd: true` 也去掉行尾空格和折叠处不可见的文字。
- `GetBoundingBox(offset)` 接受小于 `TextLength` 的字符偏移。`GetCursorRect(offset)` 和 `GetWordBoundary(offset)` 也接受文末偏移。`GetBidiRunDirection(offset)` 和 `GetHorizontalPosition(offset, usePrimaryDirection)` 可区分方向切换处的光标位置。
- `GetRangeBounds(start, end)` 返回左闭右开范围内完整字素的矩形，换行和双向文字可能返回多块。`GetOffsetForPosition(point)`、`GetLineForVerticalPosition(y)` 和 `GetLineForOffset(offset)` 用于反查。
- `DidOverflowHeight` 包含受最大行数限制而隐藏的文字。`HasVisualOverflow` 同时考虑宽度和高度。

## 在段落中使用链接

本轮授权修正链接激活。鼠标点击链接不再占用键盘焦点，Tab 仍按原先顺序导航。键盘可以同时按住 Enter 和空格，各自释放时激活一次，失焦或禁用会取消。应用若要在点击后转移输入焦点，请在 Click 回调中聚焦目标控件。[交错按键](../../Foundation/Interaction/README.md#交错按键迁移本轮授权)

显式设置 `TextLink.Theme` 时，首次交互的状态样式在输入帧的下一帧生效，随后跟随当前焦点、悬停和按压。主题可在挂载后更换或清除。此为本轮授权变更，原来从样式推断点击的应用可直接订阅 `Click`。普通隐式样式保留原生更新时机。

本轮授权调整了标准下划线。它会穿过字母的下伸部，和桌面 Compose 一致。使用自定义画笔或虚线时沿用原生文字装饰。需要恢复旧版的断线和行框时可设 `UseNativeLineMetrics="True"`。

用 `TextLinkHost` 包住一个原生 `TextBlock` 或 `MaterialTextBlock`，再将 `TextLink` 和普通 Run 放在同一段落中。一个链接可以换行、嵌套 Bold 或添加 LineBreak，Tab 只停靠一次。Enter、空格、鼠标或辅助技术都能激活链接。指针在续行旁边的空白处不会触发回调。

```xml
<m3:TextLinkHost Width="220">
    <TextBlock TextWrapping="Wrap"><Run Text="阅读 "/><m3:TextLink Click="ReadGuide">配送与自提指南</m3:TextLink><Run Text="，或访问 "/><m3:TextLink NavigateUri="https://m3.material.io/">Material Design</m3:TextLink></TextBlock>
</m3:TextLinkHost>
```

在 `ReadGuide(object? sender, EventArgs e)` 中执行应用内操作。只设置绝对 `NavigateUri` 时使用系统打开地址；同时订阅 Click 时由处理器接管。默认颜色取主题 Primary 并带下划线。可用显式 ControlTheme 替换默认样式，下例逐层定义同时存在的状态，后声明的颜色优先。

```xml
<ControlTheme x:Key="GuideLink" TargetType="m3:TextLink">
    <Setter Property="TextDecorations" Value="Underline" />
    <Setter Property="Foreground" Value="#4255A5" />
    <Style Selector="^:focus"><Setter Property="Foreground" Value="#263D94" /></Style>
    <Style Selector="^:pointerover"><Setter Property="Foreground" Value="#245DB4" /></Style>
    <Style Selector="^:pressed"><Setter Property="Foreground" Value="#40276D" /></Style>
</ControlTheme>
```

在链接上设置 `Theme="{StaticResource GuideLink}"`。Catalog 首页可以用宽度滑块观察跨行和焦点，点击指南会显示取件时间。
