# Switch

用 Avalonia 原生 `ToggleSwitch` 表达开关设置；Material 主题提供轨道、拇指、动画与反馈，
不增加 Switch 子类。先完成[公共接入](../../../../docs/GETTING_STARTED.md)。
原生适配、拖动交接和验证边界见 [INTERNALS](INTERNALS.md)。

## 最小示例

在已加载 Material 主题的应用中：

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <StackPanel>
    <ToggleSwitch Content="接收通知" IsChecked="True" />
    <ToggleSwitch Content="显示状态" OnContent="开启" OffContent="关闭" />
    <ToggleSwitch Content="暂不可用" IsEnabled="False" />
  </StackPanel>
</UserControl>
```

隐式主题是 `MaterialToggleSwitchTheme`，也可显式引用或派生；后续片段使用同样的命名空间。

## 绑定、点击与拖动

```xml
<ToggleSwitch Content="接收通知"
              IsChecked="{Binding NotificationsEnabled, Mode=TwoWay}"
              Command="{Binding SaveNotificationCommand}" />
```

假设 `DataContext` 提供可写的状态属性和 `ICommand`；编译绑定需相应 `x:DataType`。
`IsChecked` 原生默认双向绑定，点击时先切换再触发 `Click` / `Command`。
事件方式可用 `Click="OnNotificationClick"`，处理器需在该视图 code-behind 中实现。
Enter 按下激活，`Space` 默认松开激活。

原生拇指拖动跨过 3 DIP 阈值后按半程选择状态；拖动改变状态不会触发 `Click`/`Command`，
需要保存每种输入造成的更改时，应观察或绑定 `IsChecked`，不能只依赖点击命令。
`IsChecked=null` 按未选中绘制，原生 `IsThreeState` 和三态自动化仍存在，但没有 Material 第三种外观。
`IsEnabled="False"` 禁止输入并显示禁用状态。

### 父级管理选择

`SwitchDisplay` 只显示开关状态，大小随轨道变化，不占最小交互槽，不处理输入、不获取焦点，
也不提供 Toggle 自动化操作。由父级行管理选择并绑定 `IsChecked`。

```xml
<m3:SwitchDisplay IsChecked="{Binding EnabledOption}" />
```

`Colors`、`ThumbIcon`、`ThumbIconTemplate` 和 `InteractionSource` 直接设在控件上。
与 CheckBoxDisplay / RadioButtonDisplay 不同，SwitchDisplay 仍显示外部交互反馈；
共享源的按压、悬停和焦点事件驱动拇指与反馈，事件不会改变 IsChecked。

## 标签与拇指内容

`Content` / `ContentTemplate` 是轨道外的标签，默认 BodyLarge；
`OnContent` / `OffContent` 默认 null，显式设置后显示当前状态标签，也有对应 `Template`。
默认内容间距 8 DIP，`Padding` 控制外部内容留白，支持 RTL 和 access key。

`SwitchAppearance.ThumbIcon` / `ThumbIconTemplate` 是拇指内部槽，模板数据来自 `ThumbIcon`：

```xml
<ToggleSwitch Content="已连接" IsChecked="True"
              m3:SwitchAppearance.ThumbIcon="{m3:Symbol Check}" />
```

`MaterialSymbol` 和文字继承当前 iconColor。拇指槽的 `MaterialSymbol.DefaultSize` 提示值为 16 DIP；
它只决定支持该上下文的图标默认尺寸，不固定拇指背景尺寸。测量仍按内容的实际 `DesiredSize`
判断是否有内容：有非零宽高时拇指目标为 24 DIP；空模板保持零尺寸时仍按无内容处理。
自定义 Path 可绑定同一内容环境：

```xml
<ToggleSwitch>
  <m3:SwitchAppearance.ThumbIcon>
    <Path Width="16" Height="16" Data="M 3,8 L 7,12 L 13,4"
          Stroke="{Binding (TextElement.Foreground), RelativeSource={RelativeSource Self}}"
          StrokeThickness="2" />
  </m3:SwitchAppearance.ThumbIcon>
</ToggleSwitch>
```

旧 `ThumbContent` / `ThumbContentTemplate` 字段及其 C# getter/setter 保留为同一 Avalonia 属性的别名，
普通 XAML 赋值仍可走原 setter。注册属性的规范名称现在是 `ThumbIcon` / `ThumbIconTemplate`；
按属性名解析的反射绑定旧路径（如 `(m3:SwitchAppearance.ThumbContent)`）需要迁移到新名称。

默认轨道为 52×32 DIP，外部布局槽 52×48 DIP；拇指未选中且无有效 intrinsic 内容时为 16 DIP，
选中或有内容时为 24 DIP，按压为 28 DIP。自动尺寸的内容接受布局约束，显式 `Width`/`Height` 可溢出；
拇指背景不裁剪内容。原生 `KnobTransitions` 不控制 Material 拇指尺寸/位置动画。

Compact 采用 36×22 DIP 轨道和 36×28 DIP 布局槽，外部内容间距为 4 DIP。
滑钮空置且未选中时直径为 12 DIP，选中或带内容时为 18 DIP，按压时为 20 DIP，图标默认 12 DIP。
较大的触控留白可用 `MaterialInteractiveSize.Minimum` 单独设置。

## 颜色与使用边界

`Foreground` 控制轨道外内容和交互反馈；拇指内容使用独立 iconColor。
不指定 `SwitchAppearance.Colors` 时动态读取组件 Token，例如：

```xml
<ToggleSwitch IsChecked="True">
  <ToggleSwitch.Resources>
    <Color x:Key="{x:Static m3:MaterialTokens+Comp+Switch.CheckedTrackColor}">#008080</Color>
  </ToggleSwitch.Resources>
</ToggleSwitch>
```

完整配色用 C# 的 `SwitchAppearance.SetColors(toggle, colors)`，`SwitchColors` 在
`Material3Expressive.Components` 中提供 checked/unchecked、enabled/disabled 的 thumb/track/border/icon
十六个最终绘制色；传 null 恢复 Token。默认禁用色合成至 Surface，显式颜色不重复合成。
状态颜色即时切换，不做颜色渐变。

不提供完全等价的 Compose `onCheckedChange=null` 模式；关闭普通输入仍保留原生 `ToggleProvider`。
默认原生自动化 peer 的 ControlType 为 Button 并提供 TogglePattern，不另外映射为 Compose Role.Switch。
可通过 `m3:MaterialInteraction.FocusFeedback="InsetRing"` 启用轨道上的内缩焦点环，配置见
[交互反馈](../../Foundation/Interaction/README.md)。文字、实际屏幕阅读器和真实桌面
双端体验未经完整验收。示例见 [Catalog MainWindow](../../../Material3Expressive.Catalog/MainWindow.axaml)。

## 外部交互源

`SwitchAppearance.InteractionSource` 接受共享 `MaterialInteractionSource`（命名空间
`Material3Expressive.Foundation.Interaction`）。原生开关保持原有切换与拖动职责：

```csharp
var source = new MaterialInteractionSource();
SwitchAppearance.SetInteractionSource(toggle, source);
tooltipLabel.InteractionSource = source;
```

外部 Press/Release/CancelPress 控制拇指按压反馈，不改变 IsChecked 或执行 Click；hover/focus/drag
只参与各自指示反馈。拇指按上游使用有符号事件计数，所有结束事件都会减一，应配对发送。
禁用仅取消开关自己的输入事件，不取消其他发送者的事件。

固定上游存在特殊换源行为：波纹改用新源，拇指仍监听挂载时的原源，直到控件卸载并重挂载。
本地保留这一行为；建议同一控件生命周期保持源实例稳定。卸载会结束两侧订阅，不重放旧事件。
实际组合示例见 [TooltipDemo](../../../Material3Expressive.Catalog/TooltipDemo.axaml)。
