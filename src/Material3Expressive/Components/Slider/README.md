# Slider / RangeSlider

单值水平/垂直滑块使用 Avalonia 原生 `Slider` 配合 Material 主题；双端区间使用库的 `m3:RangeSlider`。
两者的状态和事件规则不同，接入前先完成[公共接入](../../../../docs/GETTING_STARTED.md)。
维护依据与迁移决定见 [INTERNALS](INTERNALS.md)。

## 基础用法

在已加载 Material 主题的应用中：

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <StackPanel Spacing="16">
    <Slider Width="280" Minimum="0" Maximum="100" Value="35" />
    <Slider Height="160" Orientation="Vertical" Minimum="0" Maximum="1"
            SmallChange="0.01" LargeChange="0.1" Value="0.5" />
    <m3:RangeSlider Width="280" Minimum="0" Maximum="100"
                    RangeStart="20" RangeEnd="80" Steps="9" />
  </StackPanel>
</UserControl>
```

后续片段使用相同命名空间。单值命名主题为 `MaterialSliderTheme`；主题保留原生默认
`Minimum=0`、`Maximum=100`、`SmallChange=1`、`LargeChange=10`，使用 double。
`RangeSlider` 默认范围 0..1，值为 float；当前区间控件为水平方向。

## 变体与属性

**单值绑定、刻度与事件**

```xml
<Slider Minimum="0" Maximum="100" TickFrequency="10"
        IsSnapToTickEnabled="True" SmallChange="10" LargeChange="10"
        Value="{Binding Volume, Mode=TwoWay}" />
```

假设 `DataContext` 提供可写 `Volume`；编译绑定需对应 `x:DataType`。
`Ticks` 优先于 `TickFrequency`，可表达不规则刻度；`IsSnapToTickEnabled` 控制输入吸附，
键盘步长由 `SmallChange`/`LargeChange` 显式设定，不由 Material 自动推算。
程序和自动化赋值按原生范围约束，不做刻度吸附。
垂直默认向上增大，向下增大用 `IsDirectionReversed="True"`；水平支持反向和原生 RTL 镜像。

原生 `ValueChanged` 只在实际值改变时发生，也包含程序/绑定更新；它不是统一的交互完成通知。
事件片段 `<Slider ValueChanged="OnValueChanged" />` 需要视图 code-behind 实现处理器。
单值没有 Material 的 `OnValueChange` 写回协议，也不提供 `ValueChangeFinished`。
禁用使用 `IsEnabled="False"`；原生指针、键盘、焦点和自动化继续有效。

**区间状态与完成通知**

```xml
<m3:RangeSlider Minimum="0" Maximum="100" Steps="9"
                RangeStart="{Binding Lower, Mode=TwoWay}"
                RangeEnd="{Binding Upper, Mode=TwoWay}" />
```

这里假设 `DataContext` 提供 `Lower`/`Upper`；`Steps` 是端点之间的离散值数量，0 为连续。
便捷属性由内部 `State` 管理。若设置 `State`，范围、steps 和两端值由 `State` 拥有，
控件 `Minimum`/`Maximum`/`RangeStart`/`RangeEnd` 等便捷属性不参与更新。
默认输入直接写 `State`；设置 `OnValueChange` 后由调用方写回：

```csharp
using Material3Expressive.Components;

var state = new RangeSliderState(0.2f, 0.8f, steps: 3);
var range = new RangeSlider { State = state, Width = 280 };
state.OnValueChange = value =>
{
    state.ActiveRangeStart = value.Start;
    state.ActiveRangeEnd = value.EndInclusive;
};
```

`State` 构造值先约束和排序但不吸附，setter 按顺序约束、吸附。
程序移动整个区间时向上先设置 `ActiveRangeEnd`，向下先设置 `ActiveRangeStart`，避免旧的另一端限制新值。
范围和 steps 构造后固定，需要更改时创建新 `State`，并由 ViewModel 保存状态。

`ValueChangeFinished` / `State.OnValueChangeFinished` 在点击释放、拖动结束/取消、受支持键 KeyUp 或
产生改变的自动化赋值后触发。`StartThumb`、`EndThumb`、`Track` 和各自 `Template` 提供内容定制，
模板未给显式内容时以 `ActualState` 为数据；`StartInteraction`/`EndInteraction` 是只读反馈。
两端独立聚焦并提供 RangeValue 自动化。默认端点名称跟随当前界面语言，例如简体中文为“范围起点”和“范围终点”。在自定义 Thumb 上设置 `AutomationProperties.Name` 可提供“最低价格”等具体名称。

**保存与恢复范围**

`range.ActualState.Save()` 返回可序列化的 `SliderRange`。恢复时显式指定当前的范围和步数，
然后将新状态交给控件。可直接保存未落在刻度上的初始端点；恢复会按新范围约束和排序，
下一次用户输入才按当前步数吸附。

```csharp
SliderRange saved = range.ActualState.Save();
range.State = RangeSliderState.Restore(saved, state.Steps, state.Minimum, state.Maximum,
    onValueChangeFinished: state.OnValueChangeFinished);
```

保存值只包含两个端点。程序使用受控写回时，在新状态上重新设置 `OnValueChange`。
Catalog 的 “Save range” 和 “Restore range” 可在继续拖动后恢复先前范围。

## 内容槽与定制

**单值外观与模板定制**

`SliderAppearance` 附加属性只改变绘制，例如中心轨道：

```xml
<Slider Minimum="-1" Maximum="1" Value="0.25"
        m3:SliderAppearance.IsCentered="True"
        m3:SliderAppearance.EnableCornerShrinking="True"
        m3:SliderAppearance.TrackCornerSize="4" />
```

常用入口包括 `TrackHeight`（默认 16）、`ThumbTrackGapSize`（6）、`TrackInsideCornerSize`（2），
`TickSize` / `StopIndicatorSize`（默认直径 4）和 `ShowStopIndicator`。
`TrackCornerSize` 默认 NaN 表示半轨道高。普通水平默认不缩小端点圆角，垂直默认启用；
Centered 或自定义圆角需要这种行为时显式启用 `EnableCornerShrinking`。

Compact 下，水平 Slider 和 RangeSlider 默认使用 28 DIP 高的交互槽、3×24 DIP 滑柄和 8 DIP 高的轨道。
滑柄与轨道间距为 4 DIP，刻度和终点直径为 3 DIP。垂直 Slider 交换宽高。
可用 `MaterialInteractiveSize.Minimum` 增加留白，显式指定的滑柄和轨道尺寸仍优先。

`SliderAppearance.Colors` 接收 `SliderColors` 的十个最终颜色；默认禁用 Thumb 合成 Surface，
显式 DisabledThumbColor 直接使用。通过组件 Token 覆盖个别颜色可继续跟随主题，见
[公共 Token 接入](../../../../docs/GETTING_STARTED.md)。

更换单值 Thumb 或 `Track` 应派生原生主题，保留 `PART_Track`（`Track`）、`PART_Thumb`（Thumb）和
Increase/Decrease Button 的原生模板契约。以下资源片段放在视图 Resources 中，再将 `Slider.Theme`
设为 `{StaticResource WideThumbSlider}`：

```xml
<ControlTheme x:Key="WideThumbSlider" TargetType="Slider"
              BasedOn="{StaticResource MaterialSliderTheme}">
  <Style Selector="^ /template/ Thumb#PART_Thumb">
    <Setter Property="Template">
      <ControlTemplate>
        <m3:SliderThumb Width="12" Height="32" />
      </ControlTemplate>
    </Setter>
  </Style>
</ControlTheme>
```

垂直 Thumb 需交换尺寸轴，`SliderThumb` 会读取 owner 方向和反馈。
默认画笔部件 `SliderTrack` 的 `DrawTick` / `DrawStopIndicator` 回调接收轨道局部 DIP 坐标及实际状态颜色。
替换完整模板需要自行保留这些视觉与交互连接。

连续圆头轨道使用 `MaterialLegacySliderTheme`。它保留整条非活动轨道，再叠加活动范围和刻度，
不留拇指间隙、不画终点标记；半透明活动颜色会与下层轨道叠加。原生绑定、键盘和自动化规则保持不变：

```xml
<Slider Theme="{StaticResource MaterialLegacySliderTheme}" Minimum="0" Maximum="1"
        Value="0.25" TickFrequency="0.25" SmallChange="0.25" />
```

单值的方向、反向及 `SliderAppearance.Colors` / `TrackHeight` / `TickSize` 仍可使用。
圆头会沿轨道两端外扩半个轨道高度，父级裁剪时需为这部分保留空间。
区间滑块可直接替换绘制槽；默认读取该区间的状态与颜色，也可显式设置 `State` / `Colors`：

```xml
<m3:RangeSlider RangeStart="0.25" RangeEnd="0.75" Steps="3">
  <m3:RangeSlider.Track>
    <m3:LegacySliderTrack />
  </m3:RangeSlider.Track>
</m3:RangeSlider>
```

独立使用 `LegacySliderTrack` 时设置 `State` 为已有 `RangeSliderState`；控件只绘制、不处理输入。
Catalog 的 Sliders 区域同时提供单值和区间示例。

**区间端点反馈**

`StartThumbInteractionSource` / `EndThumbInteractionSource` 分别暴露端点的按压、拖动、焦点和 hover 事件。
不设置时控件各自持有内部源。自定义 `SliderThumb` 和 `TooltipLabel` 应连接同一个端点源：

```csharp
using Avalonia.Controls;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

var start = new MaterialInteractionSource();
var slider = new RangeSlider
{
    RangeStart = .25f, RangeEnd = .75f,
    StartThumbInteractionSource = start,
    StartThumb = new TooltipLabel
    {
        InteractionSource = start,
        Content = new SliderThumb { Width = 4, Height = 44, InteractionSource = start },
        Label = new PlainTooltip { Content = new TextBlock { Text = "Lower bound" } }
    }
};
```

`SliderThumb.InteractionSource` 消费活动事件并在自身布局盒内产生 hover；按压、拖动和焦点使绘制宽度减半。
紧约束下内缩焦点环还会影响测量，见下文。Catalog 的 “Tooltips” 页面展示两个随区间值更新的 Label。
固定上游在拖动中换源会保留 Thumb 已收集的活动状态，因此应保持每个端点源的身份稳定；
换源不是清除反馈的入口。松开时才移动到新位置，布局后的悬停在帧末提交，标签在下一帧显示。
本轮授权调整了这一时序。读取交互时，按真实的 HoverEnter 和 HoverExit 配对，避免从当前区间值推断标签已经显示。
禁用或替换焦点源仍同步取消旧交互。拇指与标签的绘制可晚一帧收尾，卸载则立即清空。父级的
`StartInteraction` 和 `EndInteraction` 跟随端点，重新挂载的默认拇指只接收此后发出的事件。

若两端重合，或按下点到两端的距离都小于拖动阈值（鼠标 0.125 DIP，触摸 18 DIP），
首次有效水平拖动按方向选择端点。LTR 左拉起点、右拉终点，RTL 相反。
手势确定后不再换端。直接点击仍按位置选择，键盘和自动化只操作指定端点。

**内缩焦点环**

原生单值 Slider 也可与 `TooltipLabel` 共用一个交互源：

```csharp
var source = new MaterialInteractionSource();
var slider = new Slider { Minimum = 0, Maximum = 100, Value = 40, Width = 280 };
SliderAppearance.SetInteractionSource(slider, source);
var label = new TooltipLabel
{
    InteractionSource = source,
    Content = slider,
    Label = new PlainTooltip { Content = "Volume" }
};
```

`SliderAppearance.InteractionSource` 也可通过 XAML 绑定。它连接默认 Thumb、焦点环和原生输入反馈；
横向与纵向均适用。外部 Press/Drag/Focus 可以驱动反馈，不改变 Slider.Value 或原生焦点。
保持源身份稳定；换源会结束本适配器在旧源产生的事件，外部事件仍由调用者负责配对。
Label 响应 hover、press、drag，Focus 本身不显示 Label。Catalog 的 Tooltips 页面有单值组合示例。
自定义整个 Slider/Track 模板需要自行接入；共享源不改变原生键盘、捕获、数值更新或完成回调约定。
同一帧内先悬停再按下时，标签在该帧提交后显示。

通过可继承的焦点配置启用；默认仍使用透明度反馈：

```xml
<StackPanel m3:MaterialInteraction.FocusFeedback="InsetRing">
  <Slider Minimum="0" Maximum="1" Value="0.4" />
  <Slider Orientation="Vertical" IsDirectionReversed="True" Height="200" Value="40" />
  <m3:RangeSlider RangeStart="0.25" RangeEnd="0.75" />
</StackPanel>
```

焦点环向外各占 4 DIP。宽松布局可容纳默认 44 DIP 的拇指，固定 48 DIP 横截面下聚焦端会缩至 40 DIP。
本轮授权调整了这项紧约束行为，轨道间隙也随实际测量更新。需要保留 44 DIP 核心时请至少预留 52 DIP，
横向设置高度，纵向设置宽度。已有绑定、值、模板和自动化 API 可继续使用。
范围滑块两端独立聚焦，支持外部交互源和自定义拇指。单值环属于原生 Track 的拇指槽，替换 Thumb 内容模板仍可保留反馈；替换整个 Slider/Track 模板需自行接入。
焦点环支持共享的颜色、描边参数和弹簧配置。单值滑块仍会在指针按下时获得原生焦点并发送焦点事件。
本轮授权将指针聚焦的过滤同时应用到间距和缩窄效果，移出松开后不再另留半宽拇指。需要自行显示原生焦点时可绑定
`Slider.IsFocused`。Tab 导航继续显示焦点环。

## 使用限制与注意事项

本轮授权修正 `RangeSlider` 两端的自动化边界。依赖确切数值的工具，请用自动化节点返回的矩形。125% 缩放时各侧水平扩展 13 个物理像素。点击区域和单值 Slider 不变。

- 旧 `m3:Slider` / `m3:VerticalSlider` 改为原生 Slider / `Orientation`；单值 SliderState、`State`、`ActualState` 已移除，状态交给 ViewModel
- 旧单值 `Steps` 可换为 `TickFrequency=(Maximum-Minimum)/(Steps+1)`，按需打开吸附；TopToBottom 改为 `IsDirectionReversed`
- 单值 ShouldAutoSnap、只读 Interaction 和统一完成回调已移除；Thumb/`Track` 内容槽改为原生主题定制。`RangeSlider` 已有的 `State`、完成回调、双端反馈和内容槽不随此迁移删除
- 真实桌面、触屏/笔、系统屏幕阅读器及平台 numpad 映射未完整验证

水平、垂直、离散、中心与区间示例见 [Catalog MainWindow](../../../Material3Expressive.Catalog/MainWindow.axaml)。
