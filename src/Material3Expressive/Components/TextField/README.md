# TextField

在原生 Avalonia `TextBox` 上提供 Material Filled / Outlined 外观、浮动标签和内容槽。
文本、选区、撤销重做和输入法仍由 `TextBox` 管理，无需改用新的编辑控件。

先完成[公共接入](../../../../docs/GETTING_STARTED.md)，包括主题和字体。
实现与移植依据见 [INTERNALS.md](INTERNALS.md)。

## 最小示例

以下内容放在已初始化的窗口或视图中；后续片段沿用同一命名空间。

```xml
<StackPanel xmlns="https://github.com/avaloniaui"
            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
            xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
            Spacing="16">
    <TextBox m3:MaterialTextField.Label="姓名"
             PlaceholderText="请输入姓名" />
    <TextBox Theme="{StaticResource MaterialOutlinedTextFieldTheme}"
             m3:MaterialTextField.Label="金额"
             m3:MaterialTextField.Prefix="¥"
             m3:MaterialTextField.Suffix="CNY"
             Text="128.00" />
</StackPanel>
```

默认上下文菜单提供剪切、复制、粘贴和全选，安全主题只提供粘贴和全选。空文本或已全部选中时禁用全选。
本轮授权补全“全选”并让默认菜单使用界面语言。依赖英文标题或菜单项数的代码请改用命令或显式设置
`ContextFlyout`。需要保留原三项布局时可继续使用应用自己的菜单。请在创建主题前指定 `CurrentUICulture`。

未指定 `Theme` 的 `TextBox` 使用 Filled。显式选择主题时：

| 外观 | Theme 资源 | 默认标签位置 |
| --- | --- | --- |
| Filled | `MaterialFilledTextFieldTheme` | `Inside`，容器内 |
| Outlined | `MaterialOutlinedTextFieldTheme` | `Cutout`，描边缺口 |

## 文本、状态与事件

沿用原生 `Text`、`TextChanged`、`IsReadOnly` 和 `IsEnabled`。绑定示例假设视图已有
包含 `Name`、`HasError`、`NameHint` 的 DataContext；启用编译绑定的项目还需声明对应 `x:DataType`。

```xml
<TextBox Text="{Binding Name, Mode=TwoWay}"
         m3:MaterialTextField.Label="姓名"
         m3:MaterialTextField.IsError="{Binding HasError}"
         m3:MaterialTextField.SupportingText="{Binding NameHint}"
         m3:MaterialTextField.ErrorMessage="姓名不能为空" />

<TextBox Text="可选择并复制" IsReadOnly="True"
         m3:MaterialTextField.Label="只读" />
<TextBox Text="暂时不可编辑" IsEnabled="False"
         m3:MaterialTextField.Label="禁用" />
```

- `IsError` 或 Avalonia 绑定验证的 `:error` 都会触发错误外观；状态颜色优先级为禁用、错误、聚焦、普通
- `ErrorMessage` 提供错误状态的无障碍 HelpText，不会自动变成可见的错误文字；需要显示时同时设置 `SupportingText`
- `IsReadOnly` 仍允许原生选择与复制；`IsEnabled="False"` 禁用整个输入框及其内容
- 字符串 `Label` 自动提供无障碍名称，字符串 `SupportingText` 提供普通 HelpText；应用显式设置的 `AutomationProperties.Name` / `HelpText` 优先

`MaterialTextField.InteractionSource` 连接可共享的交互流，普通与安全输入主题都支持。
例如视图中的 `input` 与提示标签 `label` 可以共用同一源：

```csharp
var source = new Material3Expressive.Foundation.Interaction.MaterialInteractionSource();
MaterialTextField.SetInteractionSource(input, source);
label.InteractionSource = source;
```

原生焦点与指针按压会发布配对事件；文本输入按键不生成按钮按压，悬停不生成状态层。
外部 Focus / Unfocus 可驱动装饰而不移动编辑焦点或改变文本；多个 Focus 必须分别结束。
null 恢复私有源。更换源结束旧源上的原生交互，不向新源补发当前焦点；装饰保留此前的焦点值，
直到新源收到下一事件。Catalog 的 Shared interactions 示例可预览这一路径。

## 标签、内容槽与多行

两种外观均支持 `LabelPosition="Inside|Cutout|Above"`。`AlwaysMinimizeLabel="True"`
让标签始终保持最小化；`ExpandedLabelAlignment` / `MinimizedLabelAlignment` 分别控制两种状态的
`Start` / `Center` / `End` 对齐，Start / End 跟随 `FlowDirection`。

```xml
<TextBox Theme="{StaticResource MaterialOutlinedTextFieldTheme}"
         m3:MaterialTextField.Label="说明"
         m3:MaterialTextField.LabelPosition="Above"
         m3:MaterialTextField.MinimizedLabelAlignment="Start"
         m3:MaterialTextField.SupportingText="最多显示五行，更多内容在编辑区滚动"
         AcceptsReturn="True" TextWrapping="Wrap"
         MinLines="3" MaxLines="5" />
```

`Label`、`Placeholder`、`SupportingText`、`Prefix`、`Suffix` 接受任意内容及对应的
`*Template`。附加 `Placeholder` 非 null 时优先于原生 `PlaceholderText`。
复杂标签内容请显式设置 `AutomationProperties.Name`。

本轮授权将默认的字符串标签、辅助文字、占位符和前后缀交给 `MaterialTextBlock`。
中文等回退字体可能需要更高的行，按内容测量的字段会随之增高。已有控件和数据模板继续优先。
需要沿用原生度量时，传入 `TextBlock` 或用对应槽位的 `*Template` 创建它。
使用原生 `TextBox` 时，这项调整只涉及装饰槽。

本轮授权也修正了缩放环境中编辑区的右边界。原来右对齐的文字、选区和光标可能超出编辑区不足一 DIP。
若已为非整 DIP 的输入宽度手工补了边距，可移除补偿。要恢复整 DIP 约束，可给编辑区分配整 DIP 的宽度。

前后图标使用 `MaterialTextField.LeadingIcon` / `TrailingIcon`，在 Material 布局中分别是逻辑
leading / trailing，会跟随 RTL。Standard 使用 24 DIP 图标与 48 DIP 槽，Compact 使用 18 DIP 图标与 28 DIP 槽。
交互内容可使用 `IconButton`，命令与可聚焦性由应用决定：

```xml
<TextBox m3:MaterialTextField.Label="搜索" PlaceholderText="输入关键词"
         m3:MaterialTextField.LeadingIcon="{m3:Symbol Search}">
  <m3:MaterialTextField.TrailingIcon>
    <m3:IconButton Symbol="Close" Command="{Binding ClearSearchCommand}"
                   AutomationProperties.Name="清空搜索" />
  </m3:MaterialTextField.TrailingIcon>
</TextBox>
```

`LeadingIconTemplate` / `TrailingIconTemplate` 可按图标数据创建内容。显式模板即使图标值为 null
也会显示模板生成的图形；例如，模板本身可绘制固定的矢量图标：

```xml
<StackPanel xmlns="https://github.com/avaloniaui"
            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
            xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <StackPanel.Resources>
    <DataTemplate x:Key="CustomGlyphTemplate">
      <Path Width="24" Height="24" Data="M 3,3 L 21,21"
            Stroke="{Binding (TextElement.Foreground), RelativeSource={RelativeSource Self}}"
            StrokeThickness="2" />
    </DataTemplate>
  </StackPanel.Resources>
  <TextBox m3:MaterialTextField.LeadingIcon="{x:Null}"
           m3:MaterialTextField.LeadingIconTemplate="{StaticResource CustomGlyphTemplate}" />
</StackPanel>
```

`DataTemplate` 可使用 `Path` 等绘制自定义图形，
并从内容环境继承前景色。`MaterialSymbol` 图标可省略宽高并使用 `{m3:Symbol Search}`。
为兼容原生入口，当对应槽的 `Icon` 和 `IconTemplate` 都为 null 时，会继续使用 `TextBox.InnerLeftContent` /
`InnerRightContent`；任一非 null 时使用 Material 图标槽。此例假设 DataContext 提供 `ClearSearchCommand`，
且命令清空相应 `Text` 绑定。

`Label`、`SupportingText`、`LeadingIcon`、`Prefix`、`Suffix`（及各自 `*Template`）与 `IsError` 的附加属性宿主为
`TemplatedControl`，便于 [NumericUpDown](../NumericUpDown/README.md) 等组合控件转发给内部 TextBox；只有 TextBox 模板直接使用它们。

完整事件处理示例见 [Catalog](../../../Material3Expressive.Catalog/TextFieldDemo.axaml)。
单独放入图标不会增加 SearchBar 的展开、建议列表或 IME 搜索动作流程。

## 尺寸与定制

`MaterialTextField.Shape` 接受 `RoundedCornerShape`、`CutCornerShape` 或自定义 `MaterialShape`，
适用于 Filled、Outlined 和两种 SecureTextField。逻辑四角跟随 RTL，百分比按容器较短边计算。
非 null 时优先于 `CornerRadius`；清除后恢复现有圆角与主题默认值。

```xml
<TextBox Theme="{StaticResource MaterialOutlinedTextFieldTheme}" m3:MaterialTextField.Label="名称">
  <m3:MaterialTextField.Shape>
    <m3:CutCornerShape TopStart="16" TopEnd="4" BottomEnd="16" BottomStart="4" />
  </m3:MaterialTextField.Shape>
</TextBox>
```

可用 `m3:MaterialTextField.FocusedIndicatorThickness="4"` 和 `m3:MaterialTextField.UnfocusedIndicatorThickness="0.5"`
调整同一文本框的聚焦、失焦厚度（DIP）。Filled 绘制底线，Outlined 绘制四周边框。禁用取失焦值。
零厚度在 Filled 中隐藏底线，在 Outlined 中绘制一个物理像素的边框。运行时修改端点会驱动现有过渡。

自定义编辑器可以将独立的 `TextFieldContainer` 放在同一 Grid 的底层。默认使用 Filled，
也可以指定 `MaterialOutlinedTextFieldContainerTheme`。容器随父布局拉伸，支持 Shape、CornerRadius、
Background、BorderBrush 和聚焦/失焦厚度。把它的 InteractionSource 与编辑器的交互源设为同一实例：

```xml
<Grid Height="56">
  <m3:TextFieldContainer InteractionSource="{Binding FieldInteractions}"
                         Theme="{StaticResource MaterialOutlinedTextFieldContainerTheme}" />
  <TextBox m3:MaterialTextField.InteractionSource="{Binding FieldInteractions}"
           Background="Transparent" BorderBrush="Transparent" />
</Grid>
```

示例中 FieldInteractions 是视图模型上的 MaterialInteractionSource。容器只负责视觉反馈；
实际输入、焦点和无障碍编辑操作由上层编辑器提供。

Shape 只定义容器背景、Filled 底部指示线和 Outlined 描边；不会裁剪编辑文字或图标，
不会改变 Padding。Outlined 标签仍从背景与描边中切出缺口。替换或修改形状会立即更新轮廓，
不重建编辑器，也不增加形状插值；已有焦点、颜色、线宽与标签动画继续运行。

- Standard 的首选最小尺寸为 280×56 DIP，默认四周留白 16 DIP，Inside 标签的上下留白为 8 DIP。
- [Compact](../../../../docs/GETTING_STARTED.md#compact-布局密度) 的首选最小尺寸为 160×32 DIP，水平留白 10 DIP。默认字号下，单行无标签字段高 32 DIP，Inside 浮动标签约 38 DIP，Outlined 的 Cutout 标签约 39 DIP。`StateTextField` 和 `SecureTextField` 使用相同的尺寸规则。
- 原生 `Width` / `Height` / `MinWidth` / `MinHeight` 可约束布局，显式 `Padding` 优先。放大字号、Above 标签、辅助文字、多行或较高的图标都可能撑高字段。
- `CornerRadius`、`Background`、`Foreground`、`BorderBrush`、`CaretBrush` 与 `SelectionBrush` 可通过普通样式、绑定或局部值覆盖；此处 `BorderBrush` 是指示线/描边颜色，线宽由组件的焦点状态控制
- 共享软最小尺寸、Padding 与运动默认值位于 `MaterialTokens.Comp.TextField`；清除覆盖后恢复当前内容/状态下的主题默认值
- 系统颜色和排版定制从 [Token 与排版入口](../../../../docs/GETTING_STARTED.md#主题与定制)开始；组件颜色槽为 `MaterialTokens.Comp.FilledTextField` / `OutlinedTextField`
- 标签动画分别求 BodyLarge / BodySmall 的有效文字属性后插值；稀疏样式的空字段遵循现有排版环境和原生属性优先级，不再补固定标签字号。例如 BodySmall 仅设 FontWeight 时，浮起标签未必缩小；需要固定尺寸时显式提供 FontSize / LineHeight
- 内容默认继承槽位前景色，内容自身的显式局部值仍优先；显式设置固定颜色时，也需考虑禁用、错误与明暗外观

## 使用边界

- 替换整个 `Theme` 会重新应用原生模板，保留文本和选区，但丢失撤销历史；普通明暗资源更新不会替换编辑器
- 辅助文字属于 `TextBox` 模板，点击它可能聚焦编辑器并移动光标
- 标签位置保留弹簧过冲，字号、测量和缺口尺寸的插值限制在端点范围内；内容变化仍可改变高度，并不保证任意自定义内容动画时恒高
- 原生编辑行度量、换行与光标定位遵循 Avalonia/平台语义，自动高度可能与 Compose 不同
- 标签 LineHeight 为 NaN 时使用原生自动行高，与固定行高的切换在动画中点离散发生；布局预留单独采用 BodySmall.LineHeight 标量，不将它当作自动文字的实际度量
- 密码输入请阅读 [SecureTextField](../SecureTextField/README.md) 的安全边界；普通原生 `TextBox` 单独设置 `PasswordChar` / `RevealPassword` 不会启用其安全策略
- 原生 `TextBox` 入口使用 Avalonia 的编辑状态，支持共享草稿及输入、输出转换的入口是 `StateTextField`。完整 semantics 树、真实 Windows IME、系统剪贴板、触控及屏幕阅读器的验收范围见[维护说明](INTERNALS.md#尚未实现与未经验证)

查看运行示例：`dotnet run --project src/Material3Expressive.Catalog -- --text-fields`。

### 单独给内容添加指示线

`TextFieldIndicatorLine` 在任意内容绘制完成后叠加 filled 指示线。大小由内容决定，线本身不占空间。把编辑器的 InteractionSource 同时传给它，即可跟随同一组焦点事件；也可独立设置 IsError、Shape、FocusedIndicatorThickness 和 UnfocusedIndicatorThickness。IsIndicatorEnabled 可以只改变线的可用状态。

```xml
<m3:TextFieldIndicatorLine InteractionSource="{Binding FieldInteractions}" FocusedIndicatorThickness="4">
    <TextBlock Text="{Binding Preview}" Padding="12,8"/>
</m3:TextFieldIndicatorLine>
```

指示线的焦点、错误、普通和禁用颜色取自 FilledTextField 对应的 IndicatorColor Token。自定义 Shape 只约束线的轮廓，内容可绘制到各角。

可用 `line.Colors = new(Colors.Blue, Colors.Gray, Colors.Red, Colors.DarkGray)` 替换焦点、普通、错误、禁用四态颜色。使用默认色时，主题切换后的下一次焦点或参数变化会读取新色，时序与固定 IndicatorLineNode 相同。

### 在自定义标签中跟随浮动动画

标签模板中的控件可以绑定继承的 `MaterialTextField.LabelMinimizedProgress`，或用 `MaterialTextField.GetLabelMinimizedProgress(labelChild)` 读取当前帧。展开、收起的端点分别是 0 和 1。使用 spatial 弹簧时，进度可短暂越过端点；用于透明度等有界值时应自行夹紧。

```xml
<TextBox m3:MaterialTextField.Label="名称">
  <m3:MaterialTextField.LabelTemplate>
    <DataTemplate>
      <TextBlock Text="{ReflectionBinding (m3:MaterialTextField.LabelMinimizedProgress), RelativeSource={RelativeSource Self}, StringFormat={}{0:P0}}"/>
    </DataTemplate>
  </m3:MaterialTextField.LabelTemplate>
</TextBox>
```

## 单行输入提交

宿主直接收到 IME 动作时可用 `MaterialTextField.PerformKeyboardAction(field, action)` 触发一次提交并取得处理结果。若平台已合成为 Enter，不需要重复调用。

为 Filled 或 Outlined 原生 TextBox 配置 Avalonia 的 `TextInputOptions.ReturnKeyType`。Next 和 Previous 默认移动焦点，Done 在桌面消费 Enter 并保留焦点。订阅 Go、Send 或 Search 可以直接执行应用动作。未配置处理器且没有默认动作时，按键继续冒泡。

```csharp
TextInputOptions.SetReturnKeyType(query, TextInputReturnKeyType.Search);
MaterialTextField.SetKeyboardActionHandler(query, (_, action) => Search(query.Text));
```

处理器取代默认动作，可调用 `action.PerformDefaultAction()` 继续导航。清除时传 null，也可以在 XAML 中将附加属性绑定到 `EventHandler<TextFieldKeyboardActionEventArgs>`。Default 和 Return 跳过处理器。只读字段、槽内按钮和多行文本不触发该字段的提交动作。

## 使用状态式输入框

本轮授权调整了状态框、搜索框和安全框的默认绘制。选区不再向外取整到整 DIP，光标按物理像素对齐。仍通过编辑器的 `SelectionBrush`、`CaretBrush` 和 `CaretBlinkInterval` 定制。Windows 默认灰度抗锯齿，需要继承上级设置时可用 `TextOptions.SetTextRenderingMode(editor, TextRenderingMode.Unspecified)`。只使用主题的原生 `TextBox` 保留原绘制路径。

本轮授权修正选区背景。程序按 UTF-16 指定范围时，连字内可以只高亮一个字母，组合字符仅选中一部分时不绘制该字素的背景。输出格式化后按显示范围着色，原文、选区方向及剪贴板语义不变。仍可显式设置 `SelectionForegroundBrush`，原生前景依塑形段着色，不会把连字拆开重排。

本轮授权同时修复连字中的点击、方向键和删除。例如使用 Roboto 且字距为零时，点击 `office` 的第二个 f 左半部后按 Delete 只删除一个 f。编辑器保留原字形外观。依赖一次跳过整个连字的应用可按 UTF-16 显式设置目标选区。

`StateTextField` 默认持有独立的 `TextFieldState`，可以用 Filled 或 Outlined 主题。需要跨页面保留输入、和只读预览共用选区，或在一次操作中修改多段文字时，可显式传入状态。

```csharp
var draft = new TextFieldState("Train itinerary");
editor.EditingState = preview.EditingState = draft;
draft.Edit(buffer =>
{
    buffer.Insert(0, "New ");
    buffer.Selection = new(4, 9);
});
```

`Text` 和 `Selection` 始终提供最近提交的文本与 UTF-16 选区。起止位置可以反向。编辑回调抛出异常会丢弃本次修改，`RevertAllChanges()` 恢复本次编辑前的文本和选区。整段替换可直接用 `SetTextAndSelectAll` 或 `SetTextAndPlaceCursorAtEnd`。Catalog 的 **TextField demo** 用一个可编辑字段和一个只读字段展示同一份草稿。

### 转换输入

为 `StateTextField.InputTransformation` 设置用户输入规则。例如下面的规则先拒绝超过六个 UTF-16 单元的提交，再拒绝空格。拒绝会恢复原来的文本和选区；整段粘贴同样适用。

```csharp
editor.InputTransformation = TextFieldInputTransformation.MaxLengthReject(6)
    .Then(TextFieldInputTransformation.ByValue((old, next) =>
        next.Contains(' ') ? old : next));
```

`MaxLength(6)` 与 `MaxLengthReject(6)` 均拒绝整次超限编辑。需要保留能放下的部分时使用 `MaxLengthTrim(6)`。例如在 `ab|cd` 的竖线处粘贴 `12345`，截取后得到 `ab12cd`，插入符停在 `2` 后面。两种规则都按 UTF-16 单元计数，允许上限为零。

自定义规则可用 `new TextFieldInputTransformation(buffer => ...)` 修改同一个缓冲区或调用 `RevertAllChanges()`。`Then` 按声明顺序执行后续规则。应用调用 `EditingState.Edit` 可以设置超出输入限制的初始值。更换规则后，已有文本保留到下一次用户编辑。若去掉本次新增内容后仍超限，`MaxLengthTrim` 会截去原文末尾超出的部分。Catalog 的 **Booking reference** 字段演示整次拒绝与转换。

本轮授权调整了 `StateTextField` 和 `SecureTextField` 的键入、粘贴与自动化整段替换。当原生 `MaxLength` 正好切开代理对时，只接受此前完整的前缀。连第一个字符都放不下时，保留原文、选区和重做记录。需要整次拒绝超长提案时，请让原生 `MaxLength` 保持 0，使用上面的输入转换。回退到旧版也可用这种配置避免拆开代理对。此前用自动化绕过普通状态框长度限制的导入逻辑，请改用应用持有的 `EditingState.Edit`。

本轮授权让 `TextFieldInputTransformation.MaxLength(n)` 同时提供无障碍长度提示。0 表示只接受空文本，原生 `TextBox.MaxLength=0` 则不截断输入。
自定义转换可用 `new TextFieldInputTransformation(CheckCode) { MaxTextLength = 6 }` 单独声明提示，检查仍由 `CheckCode` 完成。
多个声明按最后一个指定的值报告。原生长度也生效时，默认帮助提示两者中较小的值。
可设置 `AutomationProperties.HelpText` 完整替换默认提示，旧版可直接用同一属性提供说明。

本轮授权为普通状态式编辑器增加了可选的纯文本拖入。Catalog 的 **Multiline draft** 已设置 `AcceptTextDrops="True"`。
移动时光标按原始文本定位，放下时走同一条长度检查和过滤路径，成功的复制单独撤销。
只读、禁用、密码、敏感输入和正在预编辑的字段拒收。仅支持复制，不请求来源删除原文。
默认关闭，使用宿主自己的拖放逻辑时保持默认或移除此设置。应用显式设置的 `DragDrop.AllowDrop="False"` 优先。

`OutputTransformation` 可以格式化字段的显示文本。例如，下面的纯文本转换把六位预订编号按两组显示。

```csharp
editor.OutputTransformation = buffer =>
{
    if (buffer.Length > 3) buffer.Insert(3, "-");
};
```

输入 `ABC123` 后会显示 `ABC-123`。保存、搜索提交、绑定的 `Text` 和共享草稿使用原文。应用设置选区时使用原文的 UTF-16 下标。点击或移动光标时，整段插入的分隔符只有两个可停留的边缘。这个只插入分隔符的示例会复制选区中的显示分隔符。输出回调的选区修改会被丢弃，修改实际选区可使用 `EditingState.Edit`。多个字段可以共享草稿并分别设置输出格式。

#### 给部分显示文本设置样式

建议按完整 Unicode 标量选择样式范围。只给 emoji 的半个代理对设置样式时，编辑器仍保留完整字符，点击和删除结果可能与桌面 Compose 不同。

在同一个输出回调中调用 `AddStyle`，可以给当前显示文本的 UTF-16 半开区间设置字重和纯色前景。例如，Catalog 的订位码保留原文 `ABC123`，显示为 `ABC-`**`123`**。

```csharp
var digits = new TextFieldSpanStyle { FontWeight = Avalonia.Media.FontWeight.Bold };
editor.OutputTransformation = buffer =>
{
    if (buffer.Length <= 3) return;
    buffer.Insert(3, "-");
    buffer.AddStyle(digits, 4, buffer.Length);
};
```

示例中的连字符只用于显示。因为数字有样式，复制整段或读取自动化 Value 会得到 `ABC123`。同一格式适用于 Filled、Outlined 和 `SearchBarInputField`。

若需要把一个可见字符作为整体编辑，样式区间可以按完整字素设置。若给基字符和组合重音指定不同字重，鼠标可以分别定位它们，普通方向键仍按整个字素移动。

**API 迁移**　使用早期状态式字段的代码，将 `StateTextField.State` 和 `StateProperty` 分别改为 `EditingState` 和 `EditingStateProperty`。这样搜索输入也能同时公开编辑状态与已有的展开状态。

### 检查一次编辑改了哪些字符

输入规则可通过 `buffer.Changes` 读取本次编辑中的每一段替换。`OriginalRange` 对应 `OriginalText`，`Range` 对应当前缓冲区；两者均是左闭右开的 UTF-16 范围。连续输入或邻接替换会合并。删除后当前范围为空，插入前原文范围为空。

```csharp
var changes = new TextFieldInputTransformation(buffer =>
{
    buffer.Changes.ForEachChangeReversed(change =>
    {
        var range = change.Range;
        var inserted = buffer.ToString()[range.Start..range.End];
        buffer.Replace(range.Start, range.End, inserted.Replace("-", "–"));
    });
});
```

遍历中要修改缓冲区时，倒序可避免后面的下标随前面的替换移动。Catalog 的 **Booking reference** 用此方式只转换新输入的部分。

### 敏感输入与客户端迁移（本轮授权）

本轮授权收紧状态框的敏感输入。非零 `PasswordChar`、密码或 PIN 键盘类型、`IsSensitive` 任一生效时，阻止复制、剪切和拖入，输入法不能读取周边文字。
仅设置遮蔽符时自动化返回遮蔽串。敏感和密码键盘模式返回空值。解除保护后恢复普通读写。仅需提示数字键盘时，用普通数字类型。
派生的自动化实现请重新编译，并通过 `IValueProvider` 读取和提交。`StateFieldPeer` 现在继承 `ControlAutomationPeer`，原生 `TextBoxAutomationPeer` 的非虚成员会绕过保护和过滤。回退时敏感数据改用专用 `SecureTextField`。

本轮授权收紧了输入法会话的生命周期。替换 `EditingState`、切换 `MaterialSecureTextField.IsSecure` 或卸载都会结束旧预编辑。宿主应在重新查询时取得当前客户端。过滤器或 `TextChanging` 回调更新草稿时，新文字和选区优先，旧输入及等待读取的粘贴值失效。需要合并内容时，请在编辑结束后用一次 `EditingState.Edit` 明确修改当前草稿。旧版在切换账号或保护模式时可销毁并重建编辑器，避免复用先前的客户端。

### 撤销和重做

同一份 `EditingState` 也共享历史。在一个输入框输入，可以在另一个输入框或页面按钮上撤销。恢复的内容包含操作前后的定向选区。

```csharp
var history = draft.UndoState;
if (history.CanUndo) history.Undo();
if (history.CanRedo) history.Redo();
history.ClearHistory();
```

连续输入和方向相同的连续删除可以合并。从一组首个操作起达到 5 秒、插入单独换行、剪切或粘贴会划分操作。程序化 `Edit` 的多处修改整体撤销。键盘的系统撤销与重做快捷键、具体 `StateTextField` 的 `Undo()/Redo()` 和 Catalog 的草稿按钮都使用该历史。通过静态类型为原生 `TextBox` 的引用直接调用它的非虚方法时会走 Avalonia 历史；应用共享状态时可直接调用 `EditingState.UndoState`。

### 让多个字段共用字符样式（本轮授权）

只希望当前字段着色时，继续用 `OutputTransformation`。需要把字重或前景保存到草稿时，在
`Edit` 或普通字段的 `InputTransformation` 中使用相同的 `AddStyle`。

```csharp
var draft = new TextFieldState("Train itinerary");
var bold = new TextFieldSpanStyle { FontWeight = FontWeight.Bold };
draft.Edit(b => b.AddStyle(bold, 0, 5));
editor.EditingState = preview.EditingState = draft;

draft.Edit(b =>
{
    var title = b.GetSpanStyles(new(0, 5)).Single();
    title.Expansion = TextFieldStyleExpansion.AtBoth;
    b.Insert(0, "My ");
});
```

`draft.TextStyles` 是按添加顺序排列的不可变快照。位置以 UTF-16 计，不包含结束位置。
默认向末端扩展，也可以选择两端、起点或仅内部。可在回调内修改句柄的 `Range`、
`Style` 和 `Expansion`，或用 `RemoveStyle` 删除一个区间。离开回调后需重新查询。
过滤器调用 `RevertAllChanges()` 会一并撤回样式。带有效样式的格式化结果仍按原文复制和导出。

撤销和重做按固定参考重放文字编辑。若替换已完全覆盖一段样式，撤销可还原文字，
已移除的样式不会复原。需要完整返回之前的样式时使用草稿快照。
Catalog 的 **Bold selection**、**Save draft** 和 **Restore saved draft** 可连用。

旧版快照缺少 `TextStyles` 时仍可读取。降级前保留原快照副本，旧版重新写出会丢失该字段。
原来的 `AddStyle(style, start, end)` 签名、快照构造和解构用法均保留。

### 段落样式（本轮授权）

`AddParagraphStyle` 在区间两端各开始一个段落，原文不增加换行。支持
`Alignment`、`Direction`、以 DIP 表示的 `LineHeight` 和[行距策略](../../Foundation/Typography/README.md#行距策略本轮授权) `LineHeightStyle`。例如将标题居中，
让正文继续采用输入框的默认对齐方式。

```csharp
var draft = new TextFieldState("PlanTake a train");
draft.Edit(b =>
{
    b.AddParagraphStyle(new() { Alignment = TextAlignment.Center, LineHeight = 30 }, 0, 4);
    b.AddStyle(new() { FontWeight = FontWeight.Bold }, 0, 4);
});
editor.EditingState = draft;
```

范围、扩展和撤销规则与字符样式相同。通过 `draft.ParagraphStyles` 或
`draft.GetParagraphStyles(selection)` 读取。要修改区间，在回调中使用
`buffer.GetParagraphStyles(selection)` 取得句柄。单行模式只展示第一段。
输出回调中的段落只影响显示，带段落的转换与带字符样式的转换一样导出原文。
密码过滤器不接受样式。

Catalog 的 **Center selection** 会把选区单独排成一段。使用 **Save draft**
和 **Restore saved draft** 可同时恢复段落、字重和选区。旧快照无 `ParagraphStyles`
时按空集读取。需回退时保留原始快照，停止调用新入口，旧版重写会忽略段落数据。

### 保存和重建草稿

`draft.Save()` 返回可由 System.Text.Json 序列化的不可变快照。它保存文本、字符和段落样式、定向选区、当前待合并操作以及撤销和重做栈。重建后，把新实例交给所有需要显示这份草稿的输入框。

```csharp
var json = JsonSerializer.Serialize(draft.Save());
var saved = JsonSerializer.Deserialize<TextFieldStateSnapshot>(json)!;
editor.EditingState = preview.EditingState = TextFieldState.Restore(saved);
```

Catalog 的 **Save draft** 和 **Restore saved draft** 支持在继续输入或撤销后恢复之前的编辑位置与历史。

### 单行与多行草稿

普通状态式字段默认多行，随内容增长。给字段设置行数上下限后，超过上限的内容可以在编辑区内滚动。Filled 与 Outlined 使用同一套配置。

```csharp
draftEditor.LineLimits = TextFieldLineLimits.MultiLine(minLines: 2, maxLines: 4);
bookingCode.LineLimits = TextFieldLineLimits.SingleLine;
```

单行编辑器水平滚动。粘贴多行文本时，模型保留原文与 UTF-16 选区，显示时 LF 变为空格，CR 变为零宽字符。多行编辑器使用 Enter 插入换行。运行时切换行数会立即改变键盘与布局行为。与固定 Compose 一样，同一个编辑状态已建立的换行显示转换保留到更换编辑状态或重新挂载。Catalog 的草稿和预订编号分别演示两种配置。

### 字距迁移（本轮授权）

连写文字不再逐字加上 `LetterSpacing`。相邻数字仍可有字距，换行、光标与选区会随显示宽度调整。原文及保存的样式范围不变。若应用曾为阿拉伯文整段手动清零字距，可撤去覆盖后检查混排的数字和标点。需保留旧视觉时仍可单独设零。

### 独立行高迁移（本轮授权）

状态式和安全字段默认沿用主题的排版角色。要像独立的 Compose `TextStyle` 一样裁掉第一行上方、末行下方的额外行距，可以调用 `MaterialText.SetStyle(field, null)` 并设置 `field.LineHeight = 24`。以 Roboto 16、4 倍缩放的单行 `ABC123` 为例，编辑行、光标和选区高度均从 24 变为 19.25 DIP，内容槽仍至少 24 DIP。此前自行补了偏移的应用可移除补偿。要恢复完整行距，使用 `MaterialText.SetStyle(field, new TextStyle { LineHeight = 24 })` 或恢复主题角色。类型位于 `Material3Expressive.Foundation.Typography`。

### 单行高度迁移（本轮授权）

自动高度会给实际首行保留空间。使用 Roboto、16 DIP 字号、24 DIP 行高和 4 倍缩放时，默认无标签空字段从 56 DIP 增至 57.5 DIP，输入普通拉丁字母后仍为 56 DIP。依赖固定行高的表单可设置 `Height="56"` 或 `MaxHeight="56"`，较大的字形可能受限。多行输入不受此调整影响。

单行的文字和选区裁剪到首行下缘，外层仍保留最小内容高度。自定义主题或自动化若读取模板部件，请按名称 `PART_ScrollViewer` 和基类 `ScrollViewer` 查找。依赖具体运行时类型相等的检查需要改成 `is ScrollViewer`。

### 读屏名称迁移

本轮授权修复校验后模板名称绑定停止更新的问题。继承默认主题的模板无需修改。
设置 `AutomationProperties.Name` 和 `HelpText` 可覆盖默认字符串，清除覆盖会恢复当前标签或提示。
自定义主题如未继承 MaterialTextFieldBaseTheme，可直接绑定这两项。回退可撤销自动化绑定提交。

### 渐变光标（本轮授权）

状态式与安全输入框的 `CaretBrush` 若为渐变，色标现在按整个编辑区定位。单行按第一行的可视底部计算，多行移动时沿同一渐变取色。纯色光标保持原样。如果应用为每一行单独修正过渐变长度，可移除这项补偿。
