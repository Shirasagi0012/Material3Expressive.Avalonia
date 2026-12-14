# NumericUpDown / ButtonSpinner

M3 没有 NumericUpDown。加载 `MaterialTheme` 后，原生 Avalonia `NumericUpDown` 显示为
Material [TextField](../TextField/README.md)，加减步进器是一对标准 IconButton 样式的 `RepeatButton`。
数值解析、格式化、`Minimum` / `Maximum` / `Increment` 与事件仍由原生控件处理。

## 基础用法

```xml
<NumericUpDown xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
               Value="{Binding Quantity}" Minimum="0" Maximum="10"
               m3:MaterialTextField.Label="数量"
               m3:MaterialTextField.SupportingText="0 到 10" />
<NumericUpDown xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
               Theme="{StaticResource MaterialOutlinedNumericUpDownTheme}"
               Value="1.5" Increment="0.5" FormatString="0.0"
               m3:MaterialTextField.Label="重量" m3:MaterialTextField.Suffix="kg" />
```

## 变体与属性

| 外观 | Theme 资源 | 内部 TextBox 主题 |
| --- | --- | --- |
| Filled（默认） | `MaterialFilledNumericUpDownTheme` | `MaterialFilledTextFieldTheme` |
| Outlined | `MaterialOutlinedNumericUpDownTheme` | `MaterialOutlinedTextFieldTheme` |

- `Minimum`、`Maximum`、`Increment` 和 `IsReadOnly` 决定可用方向。`AllowSpin="False"` 同时禁用按钮、键盘和滚轮。`ShowButtonSpinner="False"` 仅隐藏按钮。
- 步进按钮保持焦点在编辑框里。未被编辑器消费的上下键按当前设备的 `XYFocus.NavigationModes` 决定导航或步进。聚焦时可用滚轮步进，插槽里已处理的滚轮不会重复改值。
- 独立 `ButtonSpinner` 默认使用 `MaterialButtonSpinnerTheme`，将 `Content` 和同一对按钮放在轮廓容器里。它的按钮可聚焦，`IsTabStop` 跟随 spinner。

## 内容槽与定制

- 转发：`MaterialTextField.Label`、`SupportingText`、`Prefix`、`Suffix`、`LeadingIcon`（及各自 `*Template`）和 `IsError` 可直接设在 `NumericUpDown` 上；原生 `PlaceholderText`、`IsReadOnly`、`TextAlignment`、`HorizontalContentAlignment`、`InnerLeftContent` / `InnerRightContent` 按 Fluent 的方式转给内部 TextBox。`Padding`、颜色与 `VerticalContentAlignment` 不转发，保持 TextField 默认值
- 槽位：`LeadingIcon` 与 `InnerLeftContent` / `InnerRightContent` 沿用 TextField 规则（图标优先，图标为空时显示 Inner 内容）。spinner 占据的槽不再显示这些内容：默认右侧时 `InnerRightContent` 不显示，左侧时 `LeadingIcon` 与 `InnerLeftContent` 不显示
- 错误：`MaterialTextField.IsError` 或 `NumericUpDown` 的数据验证错误（`DataValidationErrors.HasErrors`）都会让内部字段显示错误颜色；不会显示错误文字，需要时自行设置 `SupportingText`
- RTL、禁用与明暗主题沿用 TextField；步进器图标颜色继承所在图标槽的颜色

## 使用限制与注意事项

左右放置使用逻辑方向，`ButtonSpinnerLocation="Left"` 占用起始图标槽，默认占用结束槽。按钮横排，各占 48 DIP 布局宽度。自然高度遵循[单行编辑视口](../TextField/INTERNALS.md#单行编辑视口本轮授权)，需要固定高度时显式设置 `Height`。

本轮授权调整后，若希望方向键继续步进，可在控件上将 `XYFocus.NavigationModes` 设为 `Disabled` 或仅保留其他设备。自定义图标需要让滚轮步进时，保留事件未处理状态。

运行 `dotnet run --project src/Material3Expressive.Catalog -- --numeric-up-down` 查看示例。模板契约见 [INTERNALS.md](INTERNALS.md)。
