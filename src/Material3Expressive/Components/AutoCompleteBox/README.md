# AutoCompleteBox

`MaterialTheme` 为 Avalonia 原生 `AutoCompleteBox` 提供填充式文字输入和建议列表。

## 基础用法

```xml
<AutoCompleteBox PlaceholderText="Destination"
                 ItemsSource="{Binding Destinations}"
                 FilterMode="StartsWith"
                 MinimumPrefixLength="2"
                 Text="{Binding Query}"
                 SelectedItem="{Binding Destination}" />
```

## 变体与属性

本地数据使用 `ItemsSource`。异步数据使用原生 `AsyncPopulator`，回调接收查询文本和取消令牌。
`IsTextCompletionEnabled` 控制行内文字补全，`MaxDropDownHeight` 可限制建议弹层的高度。
启用 Compact 时，输入框最小高度为 32 DIP，短建议行最小高度为 28 DIP。放大字号或使用较高的候选内容时，建议行会按内容增高。

## 内容槽与定制

对象候选可用 `ItemTemplate` 控制建议行内容，用 `ValueMemberBinding` 提供供筛选及填入编辑器的文本。
`InnerLeftContent` 和 `InnerRightContent` 沿用原生输入内容槽。实例可通过 `Theme` 使用自己的控件主题。

## 使用限制与注意事项

Catalog 示例位于 **Native → Inputs & Selection → AutoCompleteBox**。
内部机制见 [INTERNALS.md](INTERNALS.md)。

### 窗口安全区（本轮授权）

建议列表在打开期间跟随系统栏和窗口变化，编辑器宽于安全区时列表会收窄。
宿主可用 `MaterialWindowInsets.SetSystemBarsOverride(window, bars)` 指定物理四边留白。
传 `null` 恢复系统配置。原生筛选、键盘、选择、关闭协议和 `MaxDropDownHeight` 仍然有效。
