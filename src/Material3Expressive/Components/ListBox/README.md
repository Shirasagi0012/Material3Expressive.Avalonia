# ListBox / ListBoxItem

加载 `MaterialTheme` 后，Avalonia 的 `ListBox` 和 `ListBoxItem` 使用 Material 列表外观。选择、键盘导航、容器生成和回收由 Avalonia 管理。

## 基础用法

```xml
<ListBox xmlns="https://github.com/avaloniaui" Height="180" SelectedIndex="0">
  <ListBoxItem>收件箱</ListBoxItem>
  <ListBoxItem>已发送</ListBoxItem>
  <ListBoxItem IsEnabled="False">归档</ListBoxItem>
</ListBox>
```

## 变体与属性

通过 `ItemsSource` 绑定集合。单选时读取 `SelectedItem` 或 `SelectedIndex`，多选时设置 `SelectionMode="Multiple"` 并读取 `SelectedItems`。禁用项使用禁用外观。

## 内容槽与定制

`ItemTemplate` 控制数据呈现，`Theme` 和 `ItemContainerTheme` 分别控制列表与行。列表内边距作用于整个项目区域，行内边距可在容器上覆盖。组合多行标题、说明或首尾槽时可参考 [ListItem](../ListItem/README.md)。行内的展示型选择图标可参考 [ControlCatalog 示例](../../../../examples/ControlCatalog/Pages/Native/RadioButtonPage.axaml)。

## 使用限制与注意事项

为列表提供有限高度或有限的 Grid 行高，保留默认面板以使用虚拟化。原生日期和时间选择器的滚轮行使用[独立主题和尺寸](../DateTimePicker/README.md)。模板契约见 [INTERNALS.md](INTERNALS.md)。
