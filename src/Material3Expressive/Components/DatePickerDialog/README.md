# DatePickerDialog

`DatePickerDialog` 是库提供的日期编辑器对话框容器，继承 BasicAlertDialog。
编辑器由调用方放入 Content。对话框不持有日期选择状态，也不校验输入。
先完成[公共接入](../../../../docs/GETTING_STARTED.md)，包括 Window 的动画初始化和
[Dialog 宿主模板](../../Foundation/Overlays/README.md#接入)。维护说明见 [INTERNALS](INTERNALS.md)。

## 使用

以下片段放入 Window 的 Grid；Window 声明
`xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"`。
示例把 `DatePicker` 放进 Content，另放一个 `Click="OnOpen"` 的打开按钮。日期范围同样放入 `DateRangePicker`。

```xml
<m3:DatePickerDialog x:Name="PickerDialog" DismissRequested="OnDismissRequested">
  <m3:DatePicker x:Name="DraftDate" Background="{Binding #PickerDialog.Background}" />
  <m3:DatePickerDialog.ConfirmButton>
    <Button Content="确定" Click="OnConfirm" Theme="{StaticResource MaterialTextButtonTheme}" />
  </m3:DatePickerDialog.ConfirmButton>
  <m3:DatePickerDialog.DismissButton>
    <Button Content="取消" Click="OnCancel" Theme="{StaticResource MaterialTextButtonTheme}" />
  </m3:DatePickerDialog.DismissButton>
</m3:DatePickerDialog>
```

对应 code-behind（窗口初始化沿用公共接入）：

```csharp
using Avalonia.Interactivity;
using Material3Expressive.Foundation.Overlays;

private void OnOpen(object? sender, RoutedEventArgs e) => PickerDialog.IsOpen = true;
private void OnConfirm(object? sender, RoutedEventArgs e)
{
    // 在这里读取 DraftDate.SelectedDate 并写回应用。
    PickerDialog.IsOpen = false;
}
private void OnCancel(object? sender, RoutedEventArgs e) => PickerDialog.IsOpen = false;
private void OnDismissRequested(object? sender, DismissRequestedEventArgs e)
    => PickerDialog.IsOpen = false;
```

`IsOpen` 可绑定 ViewModel，动作可使用 Button 的 Command/CommandParameter。
Dialog 不连接按钮事件、不自动关闭；外部点击和 Escape/Back 只发出 DismissRequested。
IsPresented 包括退出动画期间；卸载立即清理。
完整例子见 [PickerDialogDemo](../../../Material3Expressive.Catalog/PickerDialogDemo.axaml)。

## 内容和尺寸

Content/ContentTemplate 承载编辑器；ConfirmButton 由调用方提供，DismissButton 可省略，
两者都有对应的 Template。可传控件或模板数据；非 null 模板表示槽存在，即使数据或模板输出为空。
一个槽内可以组合多个控件，组合布局由调用方负责。

内部 Surface 默认宽 360 DIP、最大高 568 DIP；先给动作留出高度，再测编辑器。
内容不主动撑满，换成较矮的编辑器时对话框会收缩；需要滚动时由内容自行使用 ScrollViewer。
按钮水平间距 8 DIP，空间不足时确认在上、取消在下，行间距 12 DIP；end 留白 6、底部 8 DIP。
RTL 下动作靠左，内容按 start 对齐。

[Compact](../../../../docs/COMPACT_DENSITY.md) 下内部表面宽 268 DIP、最大高 384 DIP，
与日期选择器使用同一组尺寸。动作水平间距 4 DIP，换行间距 6 DIP，尾部和底部各留 4 DIP。

Width/Height 等原生属性约束外层 BasicAlertDialog 分配；内部固定宽度是上游 requiredWidth，
外层较窄时仍居中溢出，不缩小日期表面，最终仍受窗口裁剪。
显式较大 Height 不会拉高内部表面，而是将包裹内容的表面放在分配区域中央。
UsePlatformDefaultWidth 默认 false；显式启用则应用 Foundation 平台宽度上限。

## 外观和边界

Background、Foreground、CornerRadius 定制 Surface；动作提供 Primary / LabelLarge 环境。
TonalElevation 默认 Level0，仅背景等于 Surface 色时参与色调叠加，没有默认投影。
内容中的 DatePicker/DateRangePicker 背景绑定到对话框 Background，保持两者容器色一致并跟随更新。
DatePicker 年份视图覆盖在保留的月视图上；将它的 Background 设为 Transparent 会让下层月视图透出。
颜色、圆角和尺寸来自 DatePickerModal Token。对话框没有单独的 DatePickerColors 类型。
内容的局部字体、Width/Height 等继续按 Avalonia 属性语义执行。

### 显式容器形状

`DatePickerDialog.Shape` 支持 `RoundedCornerShape`、`CutCornerShape` 和自定义 `MaterialShape`；
非 null 时覆盖 CornerRadius，清除后恢复圆角 Token/显式 CornerRadius。逻辑四角随 RTL 映射，
百分比相对容器短边，打开时修改形状对象会更新背景、内容裁剪和轮廓。

```xml
<m3:DatePickerDialog IsOpen="{Binding IsDialogOpen}">
  <m3:DatePickerDialog.Shape>
    <m3:CutCornerShape TopStart="40" TopEnd="8" BottomEnd="24" BottomStart="8" />
  </m3:DatePickerDialog.Shape>
  <!-- 内容、确认与取消槽沿用上面的示例 -->
</m3:DatePickerDialog>
```

对话框显示在当前窗口内。系统/IME 边距与安全窗口选项的支持范围见 [Dialog 宿主](../../Foundation/Overlays/README.md#当前边界)，本组件的验证入口见 [维护说明](INTERNALS.md#验证与范围)。
