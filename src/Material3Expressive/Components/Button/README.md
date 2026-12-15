# Button

这里使用 Avalonia 原生 `Button`，由 Material 主题提供五种外观、五档尺寸和交互反馈；
不需要改成另一个按钮控件。命令、事件和内容仍使用 Avalonia 的公开 API。
首次使用请先完成[项目接入](../../../../docs/GETTING_STARTED.md)。

实现映射、设计依据和一致性边界见 [INTERNALS.md](INTERNALS.md)。

## 最小示例

在已加载 Material 主题的应用中，下面就是默认 Filled / Small 按钮：

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <Button Content="保存" />
</UserControl>
```

后续 XAML 片段使用相同的命名空间。

需要复现 Compose 单形状重载的内边距时，用 `Padding="{x:Static m3:ButtonDefaults.ContentPadding}"`。
带前导图标时可选 `ButtonWithIconContentPadding`。文本按钮用 `TextButtonContentPadding`
或 `TextButtonWithIconContentPadding`。显式设置后切换尺寸不会重算内边距。保留现有
Expressive 尺寸默认值时无需修改。

**尺寸迁移（本轮授权）** 同时设置 `Width` 和较小的 `MaxWidth` 时，背景和交互区域跟随最终宽度，
高度同理。显式尺寸需要完整显示时，检查父级空间及最大值。无需改用新的属性。
奇数物理像素的内容和交互留白从屏幕左侧计算居中，RTL 布局也如此。曾手工补偿 1 像素的模板可移除该偏移。

## 选择外观与尺寸

通过 `Theme` 选择外观；五种主题共享尺寸 class 和内容布局：

| 外观 | `Theme` 资源名 | 默认表现 |
| --- | --- | --- |
| Filled | `MaterialFilledButtonTheme` | 主色填充；也是未指定 Theme 时的默认值 |
| Elevated | `MaterialElevatedButtonTheme` | 低层级表面色与阴影 |
| Tonal | `MaterialTonalButtonTheme` | 次要容器色填充 |
| Outlined | `MaterialOutlinedButtonTheme` | 透明背景与描边 |
| Text | `MaterialTextButtonTheme` | 透明背景、无描边 |

```xml
<StackPanel Spacing="12">
  <Button Content="保存" />
  <Button Content="新建" Theme="{StaticResource MaterialElevatedButtonTheme}" />
  <Button Content="完成" Theme="{StaticResource MaterialTonalButtonTheme}" />
  <Button Content="取消" Theme="{StaticResource MaterialOutlinedButtonTheme}" />
  <Button Content="了解更多" Theme="{StaticResource MaterialTextButtonTheme}" />
</StackPanel>
```

每个按钮只选一档尺寸 class。Small 不需要 class；没有额外的 `small` 或 `square` 尺寸/形状开关。

五种主题也支持显式路径形状。`MaterialButton.Shape` 覆盖容器轮廓；未设置时继续使用
`CornerRadius` 和 `MaterialButton.PressedCornerRadius`。`PressedShape` 要与 `Shape` 配合使用：
两个 `CutCornerShape` 使用同一弹簧连续变形，快速释放保留反向动量，百分比随当前容器尺寸计算；
其他自定义 `MaterialShape` 路径直接切换。未设置 PressedShape 时轮廓保持固定，波纹照常播放。

```xml
<Button Content="保存" Theme="{StaticResource MaterialOutlinedButtonTheme}">
  <m3:MaterialButton.Shape>
    <m3:CutCornerShape TopStart="24" TopEnd="8" BottomEnd="24" BottomStart="8" />
  </m3:MaterialButton.Shape>
  <m3:MaterialButton.PressedShape>
    <m3:CutCornerShape TopStart="12%" TopEnd="12%" BottomEnd="12%" BottomStart="12%" />
  </m3:MaterialButton.PressedShape>
</Button>
```

显式路径的边框要求均匀厚度；自定义路径契约见 [Surface](../Surface/README.md)。
Catalog 的 Interactive surfaces 窗口提供固定切角、按压变形和快速反向示例。
本入口适用于普通 Button 的五种主题、[IconButton](../IconButton/README.md) 和 [ToggleButton](../ToggleButton/README.md)。[SplitButton](../SplitButton/README.md) 的主区和副区可分别指定形状。

| 尺寸 | `Classes` | Standard 容器最小高（DIP） | Compact 容器最小高（DIP） |
| --- | --- | --- | --- |
| Extra small | `xsmall` | 32 | 26 |
| Small | 不设置 | 40 | 30 |
| Medium | `medium` | 56 | 36 |
| Large | `large` | 96 | 48 |
| Extra large | `xlarge` | 136 | 64 |

```xml
<Button Content="继续" Classes="medium"
        Theme="{StaticResource MaterialTonalButtonTheme}" />
```

尺寸 class 一起选择默认圆角、Padding 和标签排版。表中的高度不是固定 `Height`：内容可以把按钮撑高，
父布局约束也会影响结果。默认容器最小宽度为 58 DIP；未显式约束时外层预留至少 48 DIP 的布局空间，
所以空的 Small 按钮通常占高 48 DIP，背景高 40 DIP；Extra small 的背景为 32 DIP，外层仍为 48 DIP。
[Compact](../../../../docs/COMPACT_DENSITY.md) 下最小宽度为 44 DIP，交互布局下限为 28 DIP。
Small 通常占高 30 DIP，Extra small 占高 28 DIP。五档图标依次为 16、18、20、24、32 DIP。
这层留白不会扩大鼠标可点击区域。显式 `Width` / `Height`、`MinWidth` / `MinHeight` 可覆盖相应默认约束。
要调整一处作用域的共享布局默认，可覆盖 `Comp.Button.MinWidth` / `MinimumInteractiveSize` Token；
它们也影响同一作用域中消费这些默认值的其他按钮布局。

默认水平靠左、垂直居中；需要铺满父布局时设置 `HorizontalAlignment="Stretch"`。

## 命令、事件与状态

绑定现有 ViewModel 的 `ICommand`，参数用原生 `CommandParameter`：

```xml
<Button Content="保存"
        Command="{Binding SaveCommand}"
        CommandParameter="{Binding SelectedItem}" />
```

这里假设 `DataContext` 提供这些成员；启用编译绑定的视图还需声明对应的 `x:DataType`。
也可使用原生 `Click` 事件，例如 `<Button Content="保存" Click="OnSaveClick" />`，
并在该视图的 code-behind 中实现处理器。两种方式都不需要 Material 专用事件。

- `IsEnabled="False"` 显示禁用外观并禁止激活；`Command.CanExecute` 继续由原生 Button 处理
- 悬停、键盘焦点和按压自动显示状态层或 ripple，无需手动设置伪类
- 按下后将指针移出交互范围会取消这次手势，移回再释放也不会点击；下一次按下可正常激活
- Enter 按下时激活，重复 KeyDown 沿用原生处理；Space 遵循原生 `ClickMode`。已执行的命令不会因随后失焦或禁用而撤回，按压反馈则会清理
- 本轮授权将桌面触摸的焦点请求提前到按下时。需要在抬起并命中后执行的逻辑应监听 `Click`。首次触摸按键盘模式显示焦点层，先用鼠标点击再触摸则沿用鼠标模式。
- 程序化 `Focus()` 的视觉焦点反馈取决于当前输入模式；需要表达键盘导航焦点时，可在 C# 中调用 `button.Focus(NavigationMethod.Tab)`（`Avalonia.Input`）

`MaterialButton.InteractionSource` 可附加到使用本库主题的原生 Button、ToggleButton 及 SplitButton 两个动作按钮。
null 使用内部源；同一源可交给 TooltipLabel 或订阅者观察真实输入。外部发出的交互只驱动反馈，不执行 Click、Command 或切换选中状态。

```csharp
var source = new Material3Expressive.Foundation.Interaction.MaterialInteractionSource();
MaterialButton.SetInteractionSource(saveButton, source);
label.InteractionSource = source;
```

`saveButton` 和 `label` 是现有视图控件。Press / Release、HoverEnter / HoverExit、Focus / Unfocus
必须用同一个开始对象配对。禁用只取消控件自己的输入；外部发出的按压仍由发送者结束。
本轮授权调整运行中换源的时机。初次挂载立即连接，替换源在帧末接入。提前发给新来源的事件不会重放。
形状、高度和波纹的保留规则见维护说明。已有同步发送代码请参考[运行中更换交互源](../../Foundation/Interaction/README.md#运行中更换交互源本轮授权)。
Catalog 的 Tooltip 示例展示普通、Toggle 和 Split 按钮共用提示标签。

## RepeatButton

原生 `RepeatButton` 派生自 `Button`，未指定 `Theme` 时同样是 Filled 按钮；上面的五个 `Theme` 资源、
尺寸 class、`MaterialButton.Icon` 与交互反馈都可直接用于它：

```xml
<RepeatButton Content="增加" Click="OnIncrease" Delay="400" Interval="80"
              Theme="{StaticResource MaterialTonalButtonTheme}" Classes="medium" />
```

- 重复行为沿用原生：按住鼠标左键或 Space 时先等待 `Delay`，再每隔 `Interval` 触发一次 `Click`；Enter 每次 KeyDown 点击一次（系统按键自动重复时随之重复）
- 按住期间状态层与 ripple 保持按压，释放、失去捕获、失焦或禁用时清理
- 与普通 Button 相同，按住时把指针移出交互范围会取消这次手势：按压反馈结束，重复也随 `IsPressed` 清除而停止，移回不会恢复；原生 Fluent 下指针移出后仍会继续重复，这是共享交互带来的行为差异
- ScrollBar、NumericUpDown / ButtonSpinner 以及 Fluent 日期/时间选择器中显式指定主题的 RepeatButton 不受影响

## HyperlinkButton

M3 没有链接按钮。原生 `HyperlinkButton` 未指定 `Theme` 时是 Text 按钮加下划线标签：主色标签、Text 按钮的
状态层、形状、高度与 Padding，因此保留 48 DIP 布局空间和焦点反馈；尺寸 class 与 `MaterialButton.Icon` 同样可用。

```xml
<HyperlinkButton Content="查看文档" NavigateUri="https://github.com/Shirasagi0012/Material3Expressive.Avalonia" />
<HyperlinkButton Content="在新窗口打开" m3:MaterialButton.Icon="{m3:Symbol OpenInNew}" Click="OnOpen" />
```

- 下划线通过标签槽继承的 `TextBlock.TextDecorations` 施加：字符串标签和放入标签槽的自定义文字都会带下划线，图标槽不会。需要去掉时在自己的样式中把标签槽的 `TextBlock.TextDecorations` 设为 `{x:Null}`
- `NavigateUri` 的启动、成功后设置 `IsVisited`、Click / Command 与自动化 peer 均沿用原生
- `:visited` 伪类照常切换，但外观不变：M3 没有“已访问”颜色 Token，主题不自造颜色；需要区分时用自己的 `:visited` 样式
- 禁用使用 Text 按钮的禁用颜色，下划线保留并随标签变为禁用色；RTL 与明暗主题同 Text 按钮

## DropDownButton

M3 没有下拉按钮。原生 `DropDownButton` 未指定 `Theme` 时是 Filled 按钮加尾部 `keyboard_arrow_down` 箭头，
点击、Enter 或 Space 打开其 `Flyout`（原生行为）。五个 `Theme` 资源、尺寸 class 与 `MaterialButton.Icon` 都可直接使用：

```xml
<DropDownButton Content="排序" Theme="{StaticResource MaterialTonalButtonTheme}">
  <DropDownButton.Flyout>
    <MenuFlyout>
      <MenuItem Header="名称" />
      <MenuItem Header="修改日期" />
    </MenuFlyout>
  </DropDownButton.Flyout>
</DropDownButton>
```

- 箭头尺寸、颜色与标签间距同当前尺寸档的前导图标（XS/S/M/L/XL 20/20/24/32/40 DIP），外侧 Padding 不变；RTL 下位于左侧
- Flyout 打开期间（`:flyout-open`）箭头以弹簧旋转 180°，关闭后转回；按压、悬停与焦点反馈与普通 Button 相同
- 箭头由库的全局 `DropDownButton` 样式提供，任何 Button 主题下都会出现；不能通过属性替换或隐藏，也没有公开的尾部图标属性。
  自定义模板若不含 `PART_TrailingIconPresenter` 则没有箭头
- `MenuFlyout` 使用 Material 菜单外观，普通 `Flyout` 使用 [Material 弹层表面](../Primitives/README.md)
- 自动化 peer、`Flyout` 的打开与关闭均沿用原生
- Avalonia 自带的 ColorPicker（`Avalonia.Controls.ColorPicker` 包，Fluent 与 Simple 模板）内部使用未指定主题的 DropDownButton，
  加载本主题后它也会变成 Filled 按钮加箭头；本库未引用该包，不做局部恢复

## 内容与排版

`Content` 可以是字符串或任意控件，也支持原生 `ContentTemplate` 和匹配的 `DataTemplate`。
普通字符串自动应用当前尺寸的标签排版、换行和有限边界内裁剪；自定义内容控件与模板优先。
换行通过原生附加属性 `TextBlock.TextWrapping` 控制，默认为 `Wrap`；主题、绑定和运行时修改均会传给标签。

```xml
<Button Content="保持单行的操作" TextBlock.TextWrapping="NoWrap" />
```

通过 `MaterialButton.Icon` / `IconTemplate` 设置可选的前导图标槽，模板-only 也会占用图标槽：

```xml
<Button Content="新建">
  <m3:MaterialButton.Icon>
    <m3:MaterialSymbol Symbol="Add" />
  </m3:MaterialButton.Icon>
</Button>
```

Standard 的图标默认尺寸随按钮档位为 20/20/24/32/40 DIP，Compact 为 16/18/20/24/32 DIP。
XS 的标签间距为 4 DIP，其余档位沿用对应 Button 的 `IconLabelSpace`。
`MaterialSymbol.DefaultSize` 是可由图标实现消费的尺寸提示；显式 `Width` / `Height` 优先，任意控件内容不会被强制缩放。
只设置图标时不会额外加入标签间距。图标槽不改变默认 `Padding`，也不从任意 `Content` 推断图标。
需要完全自定义省略号或排列时，仍可把图标和文字组合为普通 `Content`。文字默认值通过
`MaterialText.Style` 传给内容，显式文字设置仍可覆盖；
更多排版用法见 [Typography](../../Foundation/Typography/README.md)。

本轮授权将自动字符串标签改为 `MaterialTextBlock`，按实际字体保留排版角色的行距。依赖原生文字行高或抗锯齿的调用方可直接传入 `TextBlock`，或提供 `ContentTemplate`。显式内容和应用自定义模板仍按原方式显示。

## 默认值与接入

默认按压保持 `CornerRadius`，但仍有 ripple。需要形状变化时显式设置可空附加属性
`MaterialButton.PressedCornerRadius`：

```xml
<!-- 固定圆角：按压时仍为 20 DIP -->
<Button Content="保存" CornerRadius="20" />

<!-- 显式启用变形：按压至 8 DIP，释放后恢复 -->
<Button Content="保存" CornerRadius="20"
        m3:MaterialButton.PressedCornerRadius="8" />

<!-- 选择 Small 的按压形状 Token -->
<Button Content="保存"
        m3:MaterialButton.PressedCornerRadius="{m3:Token {x:Static m3:MaterialTokens+Comp+ButtonSmall.PressedContainerShape}}" />
```

C# 使用 `MaterialButton.SetPressedCornerRadius(button, new CornerRadius(8))`
（`Material3Expressive.Components`、`Avalonia`）；传 `null` 恢复固定形状。
属性支持绑定、样式和非对称圆角。普通用户 Style、局部值或绑定设置的 `CornerRadius` 和按压目标不会被尺寸 class 覆盖，
切换尺寸时如需不同的按压目标，应通过自己的样式或绑定更新。
从旧的自动按压变形行为迁移时，需要显式设置 `PressedCornerRadius`；主题不再自动消费按压形状 Token。

常用自定义入口：

- `Background` / `Foreground`：容器色和内容色
- `Padding`、内容对齐、`ContentTemplate`：内容布局
- `CornerRadius`：静止圆角；圆角方形也通过此属性或对应形状 Token 表达
- `BorderBrush` / `BorderThickness`：描边；Outlined 默认在所有尺寸均为 1 DIP
- `m3:MaterialButton.Elevation`：各交互状态的阴影高度；Filled / Tonal 默认悬停升到 1 DIP，Outlined / Text 默认无 elevation 配置

例如自定义一组阴影高度：

```xml
<Button Content="新建">
  <m3:MaterialButton.Elevation>
    <m3:ButtonElevation Default="1" Pressed="1" Focused="1"
                        Hovered="3" Disabled="0" />
  </m3:MaterialButton.Elevation>
</Button>
```

设 `m3:MaterialButton.Elevation="{x:Null}"` 会移除按钮的交互高度策略，恢复模板本身的高度值。
运行期间可替换整组高度配置；禁用切到 Disabled 高度，恢复启用后使用当前活动交互。
高度更新按显示帧合并；相同帧内连续设置以最后一组为准。
普通用户 Style、局部值和绑定都会覆盖相应的主题默认配置，包括尺寸 class 与禁用状态选择的默认值。
因此固定设置颜色或描边后，禁用时也保留该设置；需要禁用差异时再用自己的状态样式或 Token 表达。
清除局部值（例如 `button.ClearValue(Button.PaddingProperty)`，`button` 为按钮实例）后，
恢复剩余用户样式或当前尺寸的主题默认值，而非创建时的旧值。
默认配置中的 Token 会随资源、主题和所在作用域更新；显式覆盖保持生效，移除后重新使用实时默认值。
状态层和 ripple 默认使用当前 `Foreground`；修改内容色会同步改变反馈墨色，禁用时也遵循当前有效值。
默认模板不再消费独立的 `Comp.*Button.*StateLayerColor` Token。原先只覆盖这些 Token 的应用，
若要同时改变内容与反馈，可改用 `Foreground` 或对应 `ContentColor` Token；需要保留独立墨色时，
可在视图 Styles 中显式配置已有 Surface 入口（`custom-ink` 为按钮 Classes）：

```xml
<Style Selector="Button.custom-ink /template/ m3|MaterialSurface#PART_Container">
  <Setter Property="StateLayerBrush" Value="#805020" />
</Style>
```

旧 Token 定义和解析保留，可在这个 Setter 中继续使用 Token 扩展。独立按压/悬停颜色可加
`:pressed` / `:pointerover` 选择器；外部交互源不改变原生伪类，统一墨色默认不依赖它们。

## 使用边界

焦点环可以与显式按压形变组合，环的轮廓随按钮当前形状变化：

```xml
<Button Content="保存" CornerRadius="12"
        m3:MaterialButton.PressedCornerRadius="8"
        m3:MaterialInteraction.FocusFeedback="InsetRing" />
```

- 默认键盘焦点反馈为状态层；可通过 `m3:MaterialInteraction.FocusFeedback="InsetRing"` 启用内缩焦点环，支持四角不等圆角。继承配置、颜色和尺寸见 [交互反馈](../../Foundation/Interaction/README.md)；主题关闭了原生 `FocusAdorner`
- 普通 Button 不提供选中/切换状态，需要此行为时见 [ToggleButton](../ToggleButton/README.md)
- 替换整个 `Template` 后，不保证保留 Material 的布局、形状动画或交互反馈接入
- 当前实现不是完整视觉一致性承诺；未决差异、验证入口及已接受适配见 [INTERNALS.md](INTERNALS.md#一致性边界与验证)

形状配置也接受 `RoundedCornerShape`：逻辑四角可独立设置 DIP 或百分比（如 `TopStart="50%"`）。
它可与 `CutCornerShape` 组合为不同状态；同族连续插值，圆/切角混合时按上游在动画中点切换。
清除相应 Shape 属性后恢复原圆角配置。完整形状用法见 [Surface](../Surface/README.md)。
