# ListBox 内部机制与维护说明

## 1. 上游基线与职责映射

Avalonia 12.1.5（`5825bf8c`）中 `src/Avalonia.Controls/ListBox.cs` 和 `ListBoxItem.cs` 负责选择模型、焦点、键盘、指针、容器复用及默认 `VirtualizingStackPanel`。`ListBox.axaml` 是原生隐式主题，行外观复用 [ListItem](../ListItem/INTERNALS.md) 的令牌和内边距转换。

## 2. 关键机制与架构契约

`PART_ScrollViewer` 供原生 `Scroll` 读取，保留两轴滚动条、吸附、聚焦滚入、自动隐藏、滚动链、惯性和延迟滚动的模板绑定。`PART_ItemsPresenter` 消费控件的 `ItemsPanel` 和 `Padding`，不能将面板固定为非虚拟堆栈。行由 `MaterialSurface` 提供状态层，`PART_ContentPresenter` 保留内容模板、对齐及前景。

## 3. 已确认决定与已知差异

选择状态只由原生容器提供。`:disabled` 的外观优先于 `:selected`。原生 [日期时间滚轮](../DateTimePicker/INTERNALS.md) 使用命名主题，表格等专用宿主另有[布局契约](../Primitives/INTERNALS.md)。自定义容器主题和面板仍可替换默认值。

## 4. 验证入口

[NativeListBoxThemeTests](../../../../tests/Material3Expressive.Tests/NativeListBoxThemeTests.cs) 检查键盘与指针选择、焦点、范围选择、视口回收、显式主题和紧凑密度。
