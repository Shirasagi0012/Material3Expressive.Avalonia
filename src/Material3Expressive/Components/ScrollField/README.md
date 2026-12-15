# ScrollField

循环滚动选择字段，适用于数量、编号或自定义选项。`ScrollFieldState` 保存当前选项、滚动目标和运行状态。

## 基础用法

加载公共主题后，给字段有限高度，并在代码或 ViewModel 中创建状态：

```xml
<m3:ScrollField xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
                x:Name="Amount" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                Width="120" Height="120" AutomationProperties.Name="数量，零到五十九" />
```

```csharp
Amount.State = new ScrollFieldState(itemCount: 60, index: 12);
```

## 变体与属性

默认以本地化的两位数字显示索引。选中状态变化时字重、字号和颜色随动画过渡。上下方向键按当前目标连续翻页；点击相邻项目选择相应选项，触摸拖动、滚轮平滑滚动后吸附。

`State.SelectedOption` 可双向绑定；赋值立即取消已有滚动并定位。`TargetOption` 表示当前动画目标，`IsScrollInProgress` 表示拖动或动画正在执行。

```csharp
Amount.State.SelectedOption = 20;
if (!await Amount.State.AnimateScrollToOptionAsync(45, cancellationToken)) return;
await Amount.State.ScrollToOptionAsync(0);
```

选项定位在当前循环内。需要等待定位或动画完成时使用异步方法，并检查返回值；需要立即打断滚动并定位时设置 `SelectedOption`。手指仍按住时，后续拖动可继续移动。

希望在重建视图时自动恢复，可在视图模型保留一个 `Material3Expressive.Foundation.Input.PagerSaveState`，把它赋给字段的 `SavedState`。再次创建字段并给它新的 `State` 时，已保存的虚拟页优先于初始索引。新选项数决定实际选中项。可序列化这个保存对象，或更换为空对象来保存另一个字段。每个活动字段使用独立实例。

离开页面前可保存当前虚拟页与页内偏移。重建字段时传入当前选项数，即使保存时仍在滑动，也会从该位置静止显示。位置值可用 System.Text.Json 序列化。

```csharp
var saved = Amount.State!.CapturePosition();
Amount.State = ScrollFieldState.Restore(itemCount: 60, saved);
```

Catalog 的 Save position 和 Restore position 可在动画途中使用。

## 内容槽与定制

`ItemTemplate` 接收 `ScrollFieldItem`，其中 `Index` 为选项索引，`IsSelected` 为当前选中状态，`IsEnabled` 反映字段及其父级是否可用。模板不必使用数字，可显示单位或业务内容。

```xml
<m3:ScrollField State="{Binding UnitState}" Height="200" Width="160"
                AutomationProperties.Name="单位">
  <m3:ScrollField.ItemTemplate>
    <DataTemplate DataType="m3:ScrollFieldItem" x:DataType="m3:ScrollFieldItem">
      <TextBlock Text="{Binding Index}" FontSize="28" />
    </DataTemplate>
  </m3:ScrollField.ItemTemplate>
</m3:ScrollField>
```

自定义内容应同步设置 `OptionDescription = index => ...`，使辅助技术读出的选项与画面一致。
`Background`、`CornerRadius`、`SelectedContentColor` 和 `UnselectedContentColor` 可覆盖默认外观。
`IsEnabled="False"` 时，字段不接收点击、滚轮、拖动或按键，仍可通过状态更新选项。禁用外观可用
`DisabledBackground`、`DisabledSelectedContentColor` 和 `DisabledUnselectedContentColor` 覆盖。
`InteractionSource` 提供字段的成对焦点事件，键盘焦点沿字段轮廓显示反馈。项目点击反馈由各项目独立处理。

`ScrollFieldNumber` 是可独立复用的默认数字项目。`IsSelected` 驱动排版与颜色过渡。

本轮授权恢复过渡期间的整数字重。不要再通过字重判断选中状态，请读 `IsSelected`。需要旧的立即切换效果时可把原生 `FontWeight` 绑定到该状态，分别返回 `Normal` 或 `Medium`。内置字体按 [Roboto 规则](../../../../modules/MaterialTypography.Roboto/README.md) 选择物理字形，自定义字体由各自的字体集合解析。数字默认使用固定 Core 的灰度抗锯齿，应用可用 `TextOptions.SetTextRenderingMode` 覆盖。
`Index` 是显示数值，可以与选项索引不同，例如模板可以把索引转换为年份。默认使用当前 Culture 的数字符号，不分组，至少两位。

```xml
<m3:ScrollFieldNumber Index="2026" IsSelected="True"
                      SelectedContentColor="Black" UnselectedContentColor="Gray" />
```

## 使用限制与注意事项

高度必须有限。推荐 120 DIP，此时选中项上下各露出一部分相邻项。相邻项中心默认相距 52 DIP，
可通过 `Comp.ScrollField.ItemHeight` 调整。高于一格的内容居中显示，可覆盖相邻项，点击区域仍是一格。
启用 [Compact](../../../../docs/COMPACT_DENSITY.md) 后相邻项中心相距 38 DIP，建议给字段 88 DIP 高度。
应用显式给出的字段高度会保留。
同一状态每次只能挂载一个字段。可以在窗口显示前请求导航并传入取消令牌；等待和完成规则见 [ScrollFieldState](ScrollFieldState.cs)。

```csharp
var state = new ScrollFieldState(60);
var navigation = state.ScrollToOptionAsync(12, cancellationToken);
Amount.State = state;
await navigation;
```

字段的辅助技术范围使用虚拟页面，选项名称通过 `OptionDescription` 提供；模板子节点不重复导出。

桌面鼠标拖拽不是翻页手势。触控板和嵌套滚动的范围见 [INTERNALS](INTERNALS.md)。
Catalog 入口为 **Scroll fields**，也可用 `--scroll-fields` 启动。

原生 Windows 窗口现在跟随系统滚轮设置。调整每格单位、整页和平滑行为见[桌面输入](../../Foundation/Input/README.md#滚轮)。
