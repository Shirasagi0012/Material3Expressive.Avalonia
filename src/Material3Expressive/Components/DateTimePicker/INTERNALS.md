# 原生日期时间选择器内部机制与维护说明

## 1. 上游基线与职责映射

Avalonia 12.1.5（`5825bf8c`）的 `src/Avalonia.Controls/DateTimePickers/` 中，日期和时间控件在 Presenter 确认后提交。列顺序、隐藏项和秒步长均由原生控件管理。`CalendarDatePicker/CalendarDatePicker.cs` 将单选日历的选择写回编辑框。`Calendar/CalendarItem.cs` 按索引填充月份。与 [Material 日期](../DatePicker/INTERNALS.md)和[时间](../TimePicker/INTERNALS.md)选择器各自独立。

## 2. 关键机制与架构契约

- `NativeDateTimePicker.axaml` 保留 `PART_PickerContainer`、各列宿主及确认取消按钮。原生 Presenter 会重排列，模板只控制外层布局。滚轮行使用命名主题，避免混入 普通 `ListBox` 的选中颜色和行高。
- `NativeCalendarDatePicker.axaml` 的 `PART_MonthView` 是七列网格。首行为星期标题，之后固定六周。不要根据当月天数增删行。
- `NativePickerTokenSource` 定义默认尺寸。`RowDefinition` 和 `ColumnDefinition` 没有独立的主题资源作用域。由网格接收动态令牌，再更新对应定义，保留 Grid 的布局失效机制。

## 3. 已确认决定与已知差异

本轮授权将网格离树、首次绑定和清除值后的尺寸统一到同一默认来源。原生模板结构固定，主题可更改行高和列宽。默认数值、公开键和提交时机均保持兼容。

## 4. 验证入口

[NativePickerDensityTokenTests](../../../../tests/Material3Expressive.Tests/NativePickerDensityTokenTests.cs) 验证默认值恢复、运行中改密度及滚轮行主题。[NativeDateTimePickerTests](../../../../tests/Material3Expressive.Tests/NativeDateTimePickerTests.cs) 验证日期选择、隐藏列、秒步长和确认写回。
