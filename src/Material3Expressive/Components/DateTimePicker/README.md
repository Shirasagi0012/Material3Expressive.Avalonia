# 原生 Calendar、DatePicker、TimePicker 和 CalendarDatePicker 主题

加载 Material 主题后，这些 Avalonia 控件使用 Material 颜色、字体、形状和状态反馈。
日期文化、选择、视图切换、键盘、弹出和确认均由 Avalonia 12.1.5 的原生控件处理。

Compose 移植控件的用法见
[DatePicker](../DatePicker/README.md) 和 [TimePicker](../TimePicker/README.md)。

## 基础用法

```xml
<StackPanel xmlns="https://github.com/avaloniaui" Spacing="16">
  <Calendar SelectionMode="SingleRange" />
  <CalendarDatePicker PlaceholderText="输入日期" />
  <DatePicker DayVisible="False" />
  <TimePicker UseSeconds="True" MinuteIncrement="5" SecondIncrement="5" />
</StackPanel>
```

## 变体与属性

- `Calendar` 支持月、年、十年视图，以及 `SingleDate`、`SingleRange`、`MultipleRange` 和 `None` 选择模式。通过 `SelectedDates` 读取范围，通过 `BlackoutDates` 设置不可选日期。
- `DatePicker` 仍是年、月、日滚轮。`DayVisible`、`MonthVisible`、`YearVisible`、`MinYear`、`MaxYear` 继续有效。
  弹出层里的修改先留在 Presenter，点接受才写回 `SelectedDate`，取消则恢复原值。
- `TimePicker` 仍支持 `ClockIdentifier`、`UseSeconds`、`MinuteIncrement` 和 `SecondIncrement`。接受后才写回 `SelectedTime`。
- `CalendarDatePicker` 仍是文本框加下拉 `Calendar`。选择一天后写回原生的 `SelectedDate`。

## 内容槽与定制

启用 [Compact](../../../../docs/COMPACT_DENSITY.md) 时，原生日期、时间选择器的闭合按钮最小高度为 32 DIP，
最小宽度分别为 224、180 DIP。弹出滚轮每行 32 DIP，默认展示五行。日历日期行高 32 DIP，
星期栏高 28 DIP。下拉日历输入框使用 TextField 的紧凑主题。

`Calendar`、`CalendarItem`、`CalendarDayButton` 和 `CalendarButton` 都按控件类型查找默认主题。
可在应用或局部资源中按类型覆盖主题，独立日历和 `CalendarDatePicker` 的弹出日历都遵循该查找规则。

## 使用限制与注意事项

可用 `MaterialTokens.Comp.NativePicker` 自定义滚轮、按钮与确认区尺寸，用 `Comp.NativeCalendar` 调整月视图、星期行和导航列。修改单元格尺寸时要为固定的七列和六周留足空间。

本轮授权让默认占位提示、按钮和自动化名称采用 `CurrentUICulture`。设值后显示的日期和时间仍由原生控件格式化。
请通过模板部件名定位控件，例如 `PART_Button`，避免依赖英文“Choose date”。要使用旧文案可在英文界面语言下创建模板，或显式覆盖对应主题。

示例只需要加载 `MaterialTheme`。新版 Catalog 的 Native Pickers 页面包含独立日期范围选择和下拉日期选择示例。模板与令牌映射见 [INTERNALS.md](INTERNALS.md)。
