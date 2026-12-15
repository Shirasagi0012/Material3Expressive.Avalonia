# Typography

普通 Avalonia `TextBlock` 通过附加属性消费聚合 `TextStyle`，无需更换控件。
`MaterialTheme.axaml` 默认使用 BodyLarge 派生样式，并将行高设为自动；完整角色按需选择。所有示例中的 `m3` 命名空间是
`https://github.com/Shirasagi0012/Material3Expressive.Avalonia`。

[Compact](../../../../docs/COMPACT_DENSITY.md) 同时缩小普通及强调角色的字号和行高，保留 `FontScale`。
如果在局部资源中切换密度，希望普通文字也使用局部字号，可在该层容器显式选择角色。未选择角色的子元素会继续继承祖先已解析的排版。

## XAML

```xml
<TextBlock Text="标题" m3:MaterialText.Style="{m3:Typography TitleLarge}" />

<!-- BasedOn 和字段均可使用绑定；角色更新后，派生样式会重新合并。 -->
<TextBlock Text="强调标题"
           m3:MaterialText.Style="{m3:TextStyle BasedOn={m3:Typography TitleLarge}, FontWeight=Bold}" />

<!-- 原生属性是最终局部覆盖，不会被聚合样式的更新改写。 -->
<TextBlock Text="自定义字号" FontSize="26" LineHeight="NaN"
           m3:MaterialText.Style="{m3:Typography TitleLarge}" />

<StackPanel m3:MaterialText.Style="{m3:Typography BodyMedium}">
  <TextBlock Text="继承 BodyMedium" />
  <StackPanel m3:MaterialText.Style="{m3:TextStyle FontWeight=Bold}">
    <TextBlock Text="保留 BodyMedium 度量，只改变字重" />
  </StackPanel>
</StackPanel>
```

`TextStyle` 也可以直接声明为资源：

```xml
<UserControl.Resources>
  <m3:TextStyle x:Key="WarningText" FontSize="14" LineHeight="20"
                FontWeight="Bold" Foreground="DarkRed" />
</UserControl.Resources>

<TextBlock Text="提示" m3:MaterialText.Style="{StaticResource WarningText}" />
```

支持普通 Style Setter 中的角色/派生绑定。`{m3:TextStyle}` 中的字号等字段可写成
`FontSize={Binding PreferredFontSize}`，基础资源可写成 `BasedOn={DynamicResource WarningText}`。
共享资源对象使用不可变 record；更新时替换对象，使用 DynamicResource 的消费者随之更新。

## C#

```csharp
using Material3Expressive.Foundation.Typography;

// 消费位置必须已经能查找到 Material Token 资源。
var title = Typography.GetStyle(textBlock, TypographyRole.TitleLarge); // 当前快照
MaterialText.SetStyle(textBlock, title with { FontWeight = FontWeight.Bold });

// 持续跟随消费位置的资源、主题变化。
textBlock.Bind(MaterialText.StyleProperty,
    Typography.CreateBinding(TypographyRole.TitleLarge));

MaterialText.SetStyle(panel, new TextStyle { FontWeight = FontWeight.Bold });
```

`TypographyRole` 包含 15 个标准角色和对应的 15 个 Emphasized 角色。

## 选择、合并和优先级

`MaterialText.Style` 可设置在任何 `StyledElement` 上（TextBlock、面板、控件、ContentPresenter）。
它把已指定字段写入该元素的 Avalonia 原生属性
（FontFamily/Size/Weight/Style/Stretch、LetterSpacing、FontFeatures、Foreground、LineHeight、TextAlignment、TextDecorations），
其后由 Avalonia 原生继承传给子孙，与 Compose `ProvideTextStyle` 对应。

- **合并语义：** 部分 Style 只设置其非 null 字段，未指定字段继续从父级继承，
  所以嵌套的 `{FontWeight=Bold}` 保留外层 BodyMedium 的度量。需要替换整个角色时传入完整的角色样式
  （例如 `{m3:Typography LabelLarge}`）。`TextStyle.Empty` 使全部字段沿用原生继承值。
- 应用根（`:is(TopLevel)`，Popup 除外）由 MaterialTheme 设置 BodyLarge 派生基线，显式覆盖
  `LineHeight = double.NaN`，其余字段继续跟随角色资源更新。
- 字段的 null 表示未指定；`Merge` 仅替换非 null 字段。`FontWeight.Normal`、0 字距、
  `LineHeight = double.NaN` 都是显式值。
- 已指定字段以 Style 优先级绑定到原生属性，因而本地值/绑定、模板值、类或伪类触发样式按 Avalonia 优先级
  覆盖它；在该绑定之后应用于同一元素的普通样式也会覆盖它，Style 值更新不改变其位置。
  已附着时某字段由未指定变为指定，会建立新绑定，此时它排在已有普通样式之后（已知顺序限制）。
- 文字样式沿 Avalonia 的继承父级传递：ContentPresenter 是其子元素的继承父级，因此 presenter 上的 Style
  能到达逻辑父级为所有者的标题内容（GroupBox、Expander、TabHeader、AppBar 标题）。
- 原生属性（如 `Button.FontSize`）天然生效，无需转发。
- Popup 等独立树沿 Avalonia 自己的继承规则；需要不同样式时在弹出内容上设置。

## 默认行高与自定义字号

默认环境中的行高由实际字体度量决定，直接设置或绑定 `FontSize`、通过普通 Style 或父容器
改变字号时，文字高度随之重新计算。只指定字号的部分 `TextStyle` 也保留继承的自动行高。
这些行为仍受控件及父容器的高度约束影响。

```xml
<!-- 默认环境：只改字号即可，行高自动计算。 -->
<TextBlock Text="页面标题" FontSize="36" />

<!-- 显式角色：保留 BodyLarge 的 Token 行高，默认 24 DIP。 -->
<TextBlock Text="规范正文" m3:MaterialText.Style="{m3:Typography BodyLarge}" />

<!-- 已有固定角色行高时，放大字号需同时调整行高或恢复自动值。 -->
<TextBlock Text="自定义标题" FontSize="36" LineHeight="NaN"
           m3:MaterialText.Style="{m3:Typography BodyLarge}" />
```

显式角色、组件自身提供的排版样式及祖先设置的固定行高继续生效；在这些环境中只增大字号
仍可能裁切。清除本地 `LineHeight` 会恢复继承值，需要自动行高时应显式指定 `NaN`。

这是已接受的应用默认值适配：默认正文不再保证 24 DIP 行高，段落高度可能随字体改变。
需要规范行高时显式选择完整角色；BodyLarge Token 本身未改变。
与 Compose 默认环境的差异及确认依据见 [DECISIONS §40](../../../../docs/DECISIONS.md#40-应用默认排版使用自动行高)。

## Token 层换算

每个 `MaterialTokens.Sys.TypeScale.<Role>` 都提供 `Style` 键；基线通过 `TextStyleRef` 在消费位置
组合 Font、Size、Weight、LetterSpacing、LineHeight 五个键。原有 System 标量覆盖继续生效。
直接覆盖 `.Style` 则替换整个角色，该对象不再自动读取原有标量键。

`TextStyle` 和标量 Token **解析结果**的长度统一为 DIP。Token 来源可返回：

```csharp
// 原始 double 表示已经换算好的 DIP，不再应用 FontScale。
host.Resources[MaterialTokens.Sys.TypeScale.TitleLarge.Size] = 24d;

// TextUnit 是 Token 表达式，在资源解析阶段换算。
host.Resources[MaterialTokens.Sys.TypeScale.TitleLarge.Size] = TextUnit.Sp(22);
host.Resources[MaterialTokens.Sys.TypeScale.TitleLarge.LetterSpacing] =
    TextUnit.Em(0.1, MaterialTokens.Sys.TypeScale.TitleLarge.Size);
host.Resources[MaterialTokens.Sys.TypeScale.FontScale] = 1.25d;
// 上例得到字号 27.5 DIP、字距 2.75 DIP。
```

`TextUnit` 位于 `Foundation.Tokens`。sp 乘字体缩放；em 乘指定字号键已经解析出的 DIP 值，
不再次缩放。Avalonia 自身处理显示 DPI，不在这里乘 RenderScaling。
FontScale 是本项目的转换输入键，默认 1，要求有限且大于零。固定 Core 桌面端的
`LayoutConfiguration.desktop.kt` 也取 1。本轮授权保留应用接入用户字体偏好的方式和桌面线性换算，
不自动读取操作系统设置或套用 Android 非线性缩放。

应用可通过自己的资源键同时控制多个组件。字体缩放别名和字号、字距的计算分别计数。
下例中默认小按钮的字号为 21 DIP，字距为 2.1 DIP。需要恢复时移除这两项角色覆盖。

```csharp
var preference = new MaterialTokenKey<double>("app.font-scale");
host.Resources[preference] = 1.5d;
host.Resources[MaterialTokens.Sys.TypeScale.FontScale] = new TokenRef(preference);
host.Resources[MaterialTokens.Sys.TypeScale.LabelLarge.LetterSpacing] =
    TextUnit.Em(0.1, MaterialTokens.Sys.TypeScale.LabelLarge.Size);
```

em 的参考是明确的字号 Token，不是稍后 TextBlock.FontSize 的局部覆盖。
如果字号直接来自 VM 或局部属性，需同步提供所需的 DIP 字距及固定行高；自动行高由字体度量决定。
循环引用、非法缩放与非有限计算结果沿用 TokenResolver 的解析失败行为。

## 组件接入及迁移

Button 的五种尺寸改为消费 `MaterialTokens.Comp.Button<Size>.LabelTextStyle`，分别引用
LabelLarge、LabelLarge、TitleMedium、HeadlineSmall、HeadlineLarge。Button 在自身上设置 Style，
标签通过原生继承获得；`Button.FontSize` 等原生属性按 Avalonia 优先级生效。
NavigationRail 的标签 Presenter 提供 LabelMedium，图标分支不设置标签的排版默认值。

旧模板中的 `MaterialText.DefaultStyle` 或 `TextStyleHost` 应改用所在元素的 `MaterialText.Style`。

**行为迁移：** stock Button 主题不再消费旧 Component `LabelTextFont/Size/Weight/Tracking/LineHeight`
槽。旧键和来源保留供现有自定义主题直接消费；曾通过这些键定制 stock Button 的调用方需改为
覆盖该尺寸的 LabelTextStyle，或设置 Button 的原生字体属性。System 标量键的定制无需迁移。
直接调用 TypographyTokenSource.TryGetToken 得到的是来源表达式；需要数值或聚合对象时通过消费位置解析。

## 实现与验证边界

### 自定义内容的文字基线

Snackbar、RichTooltip、列表行、堆叠页签和 AppBar 的展开标题、基线对齐动作支持自定义内容根控件上的 `MaterialTextBaseline.First/Last`。
它们是可绑定、不继承的 `double?` 附加属性，单位为 DIP，从该控件顶边开始、排除 Margin。
有限负值和超过内容高度的值按上游布局计算，不夹紧为内容边界；null 表示没有显式覆盖。

```xml
<Border m3:MaterialTextBaseline.First="14" m3:MaterialTextBaseline.Last="34">
  <!-- 调用方保证这里的真实内容基线与发布值一致 -->
</Border>
```

First 单独指定时以同一个值作为末基线，表示单行内容；同时指定 Last 可表示多行内容。
仅指定 Last 时保留自动读取的首基线。First 优先于兼容入口 `TextBlock.BaselineOffset`；
清除覆盖恢复原生文字或兼容入口。原生 TextBlock 自动读取 TextLayout 的首末行，ContentPresenter
转发其内容的基线并加入自身 Margin/Padding。转换到布局像素时使用已有 Compose 舍入方式。
属性变化使控件和视觉祖先重新测量，即使内容 DesiredSize 不变。

**本轮授权的组合内容迁移。** Panel、Decorator、UserControl 及其派生类按可见子项实际排布的位置合并，
取最靠上的首基线与最靠下的末基线。支持嵌套、相同尺寸下换位、隐藏和重挂，不计入绘制变换。
以前自写 LayoutUpdated 回调的普通内容可以删掉回调和固定偏移。Catalog 的
[SnackbarDemo](../../../Material3Expressive.Catalog/SnackbarDemo.axaml) 使用 Grid 放置图标和多行文字。

有已注册内容呈现器的 ContentControl 只转发该呈现器中可见内容的位置，忽略模板中额外的文字和图标。
因此替换按钮模板时可以把 `PART_ContentPresenter` 放入任意容器，无需估计外层交互留白。

需要布局位置的内容在首次排列后才有读数，变化时重新测量上层。需要首测即确定、只取特定子项、
排除装饰文字或跨越不透明控件模板时，仍可在内容根设置 `First/Last`。
恢复原来的手动选择方式时重新设置这两个值即可。

BadgedBox 通过内部可选基线提供接口转发测量后的锚点基线（包含固定高度的居中偏移），排除徽标槽；
支持嵌套和显式覆盖，见 [Badge](../../Components/Badge/README.md#文字基线与使用边界)。
合并仅作用于使用该读取器的布局，不改变 Badge 的尺寸判断。
已有原生文字与原生 BaselineOffset 调用无需迁移。共享契约见 [DECISIONS §24](../../../../docs/DECISIONS.md#24-自定义内容的显式文字基线)。

### 行距策略（本轮授权）

`MaterialTextBlock`、状态输入框和安全输入框可用 `LineHeightStyle` 指定行距。
`TopRatio` 表示额外行距分配到上方的比例，范围 0 到 1，默认 -1 表示按字体比例分配。
`Trim` 可以是 `None`、`FirstLineTop`、`LastLineBottom` 或 `Both`。
`LineHeightStyle.Default` 采用比例分配并裁剪两端，`LineHeightStyle.Material` 居中且保留两端。

```xml
<UserControl.Resources>
  <m3:LineHeightStyle x:Key="Lead" TopRatio="0.25" Trim="FirstLineTop" />
</UserControl.Resources>

<m3:MaterialTextBlock Text="Title"
    m3:MaterialText.Style="{m3:TextStyle LineHeight=30, LineHeightStyle={StaticResource Lead}}" />
```

也可调用 `MaterialText.SetLineHeightStyle(scope, policy)`，按原生属性优先级继承。
清除本地值用 `scope.ClearValue(MaterialText.LineHeightStyleProperty)`。
草稿中的单个段落还可以单独指定[自己的策略](../../Components/TextField/README.md#段落样式本轮授权)。
未指定时继续按角色或独立行高选默认值。原生 TextBlock 和 TextBox 的排版仍由 Avalonia 负责。
移除上述新字段和调用即可回退，保存含自定义段落的草稿时请保留原始快照。

### 文字装饰（本轮授权）

在容器上用 `m3:MaterialText.Style="{m3:TextStyle TextDecorations=Underline}"` 可为
TextBlock、MaterialTextBlock 和普通 Run 指定下划线。删除线用 `Strikethrough`。
自定义线宽、偏移、颜色或虚线可传入原生 `TextDecorationCollection` 资源。
集合按一个值合并。替换集合以刷新内容，空集合明确清除装饰，null 恢复继承。
输入框标签过渡在进度 0.5 时改用浮起端的装饰。已有原生局部设置继续优先。
回退可移除聚合字段，在文字或 Run 上设置原生 TextDecorations。

### 栅格化选项（本轮授权）

```xml
<StackPanel m3:MaterialText.Style="{m3:TextStyle TextOptions={m3:TextOptions TextRenderingMode=Antialias, TextHintingMode=Light}}">
    <m3:MaterialTextBlock Text="配送进度" />
    <TextBlock Text="已到站" />
</StackPanel>
```

编译 XAML 不能把原生结构体直接写成资源元素。`{m3:TextOptions}` 构造 Avalonia 的
`TextOptions`，支持 TextRenderingMode、TextHintingMode 及 BaselinePixelAlignment。
C# 可直接传入结构体，也可在子项用 `MaterialText.SetTextOptions` 覆盖，
调用 `ClearValue(MaterialText.TextOptionsProperty)` 恢复继承。整个结构是一个样式字段。

TextBlock、TextBox 及 TextPresenter 采用这些设置。无样式时保留各自原生行为。
指定后，未指定的子选项沿用该控件原来的值。撤销时恢复仍由样式控制的子选项。
外部直接写入不同值会立即生效，下一次聚合更新时仍以显式聚合字段为准。
需要稳定局部覆盖时请使用 MaterialText 的附加属性。原生外层若已强制指定绘制选项，
内层无法越过 Avalonia 的绘制上下文。回退可移除聚合字段，继续使用原生 TextOptions。
Skiko 的 subpixelPositioning 与 Avalonia 的基线对齐分属不同维度，本库不在两者之间换算。
固定桌面 `TextStyle.nonAndroid.kt` 的段落平台样式插值保留起点，输入框标签沿用此规则。

### 字形阴影（本轮授权）

```xml
<UserControl.Resources>
    <m3:TextShadow x:Key="CaptionShadow" Color="#80000000" Offset="1,2" BlurRadius="1.5" />
</UserControl.Resources>
<m3:MaterialTextBlock Text="湖畔步道" Padding="6"
    m3:MaterialText.Style="{m3:TextStyle BasedOn={m3:Typography TitleMedium}, Shadow={StaticResource CaptionShadow}}" />
```

`TextStyle.Shadow` 与 `MaterialText.SetShadow` 作用于 MaterialTextBlock 和采用本库编辑呈现器的输入框。
颜色、偏移和模糊作为整体继承。Offset 的两个分量为物理方向的 DIP，BlurRadius 是非负的高斯标准差，以 DIP 指定。
两个偏移量须可表示为有限 Float，模糊值须为有限数并为滤镜外扩保留 Float 表示范围。
改阴影不改变测量尺寸或点击位置。相邻内容很紧时可给控件留 Padding。
TextBlock 的默认边界裁剪仍有效，允许溢出时可显式指定 `ClipToBounds="False"`。

```csharp
MaterialText.SetShadow(scope, new TextShadow { Color = Colors.Black, Offset = new(0, 1), BlurRadius = 2 });
MaterialText.SetShadow(label, TextShadow.None);    // 子项关闭阴影
label.ClearValue(MaterialText.ShadowProperty);     // 跟随父级
```

默认没有阴影。透明或偏移、模糊同时为零时不产生图像。颜色渐变时按 Oklab 混合，
输入标签从未指定阴影转到有阴影时保持偏移和模糊不变，逐渐显现。
原生 TextBlock 没有开放相应的逐字形绘制入口，需要时改用 MaterialTextBlock。
自定义控件原有 Effect 仍作用于整个控件。若之前用它模拟文字阴影，迁移时请移除该 Effect 以免重复。
去掉 Shadow 字段并恢复原属性即可回退。[实现和后端范围](../../Components/Text/INTERNALS.md#字形阴影本轮授权)

### 文字样式边界

本层提供 TextStyle 的选择、合并、角色查找和 Avalonia 属性投影，不替换 Avalonia 文本排版器。
固定 Skiko 的行高计算读取比例与裁剪，不区分 LineHeightStyle.Mode。平台字形渲染和装饰样式使用上面的原生选项及集合。
固定桌面 `FontSynthesis.desktop.kt` 直接返回传入字型，
`SkikoParagraphBuilder.nonAndroid.kt` 的 `toSkTextStyle` 不传递 textGeometricTransform。
本轮授权保留 Avalonia 的实际字体解析，不增设在该桌面基线中无绘制效果的选项。
需要改变整个控件的外观时仍可用 RenderTransform，它不属于字形塑形。
TextWrapping、TextTrimming、MaxLines 继续使用控件自身 API。Rich text 的段内样式仍使用 Avalonia Inline。
现有 MaterialLabelPresenter 保留自动标签的受约束段落宽度与裁剪布局职责。

测试覆盖聚合 API、XAML、资源/主题变化、原生覆盖/恢复、作用域生命周期及 Button/Rail 标签集成。
使用非文字标记的回归检查布局与动画。允许真实文字的用例还需区分字符串、度量与实际字形像素。
