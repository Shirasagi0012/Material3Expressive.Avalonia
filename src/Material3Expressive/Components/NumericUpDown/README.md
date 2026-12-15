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

- 结构：`PART_TextBox` 就是 Material TextField，`NumericUpDown` 自身不画边框或背景，因此与 Fluent 主题同时加载时也只有一层容器
- `PART_Spinner` 默认放在 TextField 的尾部图标槽，`ButtonSpinnerLocation="Left"` 时放在前导槽。两个 Small 图标按钮横向排列。Standard 的单行无标签字段高 56 DIP，按钮布局为 48×48 DIP，图标为 24 DIP。Compact 下字段高 32 DIP，按钮布局为 28×28 DIP，图标为 18 DIP。
- `Minimum`、`Maximum`、`Increment` 和 `IsReadOnly` 决定可用方向。`AllowSpin="False"` 同时禁用按钮、键盘和滚轮。`ShowButtonSpinner="False"` 仅隐藏按钮。
- 步进按钮保持焦点在编辑框里。未被编辑器消费的上下键按当前设备的 `XYFocus.NavigationModes` 决定导航或步进。聚焦时可用滚轮步进，插槽里已处理的滚轮不会重复改值。
- 独立 `ButtonSpinner` 默认使用 `MaterialButtonSpinnerTheme`，将 `Content` 和同一对按钮放在轮廓容器里。它的按钮可聚焦，`IsTabStop` 跟随 spinner。

## 内容槽与定制

- 转发：`MaterialTextField.Label`、`SupportingText`、`Prefix`、`Suffix`、`LeadingIcon`（及各自 `*Template`）和 `IsError` 可直接设在 `NumericUpDown` 上；原生 `PlaceholderText`、`IsReadOnly`、`TextAlignment`、`HorizontalContentAlignment`、`InnerLeftContent` / `InnerRightContent` 按 Fluent 的方式转给内部 TextBox。`Padding`、颜色与 `VerticalContentAlignment` 不转发，保持 TextField 默认值
- 槽位：`LeadingIcon` 与 `InnerLeftContent` / `InnerRightContent` 沿用 TextField 规则（图标优先，图标为空时显示 Inner 内容）。spinner 占据的槽不再显示这些内容：默认右侧时 `InnerRightContent` 不显示，左侧时 `LeadingIcon` 与 `InnerLeftContent` 不显示
- 错误：`MaterialTextField.IsError` 或 `NumericUpDown` 的数据验证错误（`DataValidationErrors.HasErrors`）都会让内部字段显示错误颜色；不会显示错误文字，需要时自行设置 `SupportingText`
- RTL、禁用与明暗主题沿用 TextField；步进器图标颜色继承所在图标槽的颜色

## 使用限制与注意事项

未指定 `Theme` 的 `ButtonSpinner`（`MaterialButtonSpinnerTheme`）在 Outlined TextField 同款形状、描边和颜色的
Material 表面上显示 `Content` 与同一对步进器，支持 `:left`、`:focus-within`、`:error` 与禁用。Compact 下最小高度为 32 DIP，文字一端保留 10 DIP，按钮一端保留 2 DIP。
与原生一致，独立使用时步进器可聚焦（`IsTabStop` 跟随 spinner）。Fluent 的 DatePicker / TimePicker 等不使用
`ButtonSpinner`，普通 `RepeatButton` 的隐式主题也保持不变。

本轮授权调整后，若希望方向键继续步进，可在控件上将 `XYFocus.NavigationModes` 设为 `Disabled` 或仅保留其他设备。自定义图标需要让滚轮步进时，保留事件未处理状态。

运行 `dotnet run --project src/Material3Expressive.Catalog -- --numeric-up-down` 查看示例。模板契约见 [INTERNALS.md](INTERNALS.md)。
