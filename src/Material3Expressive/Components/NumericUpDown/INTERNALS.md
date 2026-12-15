# NumericUpDown 与 ButtonSpinner 内部机制与维护说明

## 1. 上游基线与职责映射

Compose Material3 没有数字步进器。Avalonia 12.1.5（`5825bf8c`）的 `src/Avalonia.Controls/NumericUpDown/NumericUpDown.cs` 负责编辑提交、格式、最值和读写状态。`ButtonSpinner.cs` 处理设备导航与方向键，`Spinner.cs` 的 `OnSpin` 验证可用方向。

## 2. 关键机制与架构契约

`PART_TextBox` 独自绘制 [TextField](../TextField/INTERNALS.md) 容器。与 Fluent 相反，`PART_Spinner` 是它的图标子项。换侧先释放旧槽，再以模板优先级挂入新槽。隐藏会彻底移除图标，故步进策略绑定命名编辑器及其模板父级，不能通过图标的视觉祖先取值。

`NumericUpDownSpinner` 沿用 `ButtonSpinner` 的样式键，直接调用原生按键处理和 `OnSpin`。滚轮以编辑器本身的焦点为准。单行模板的 `PART_ScrollViewer` 可能先消费垂直滚轮，只有来自这个视口的已处理滚轮可以继续转发。

## 3. 已确认决定与已知差异

本轮授权修正了手写按键分支遗漏的 XY 导航、离树后失效的策略和槽位滚轮重复处理。模板使用 `ButtonSpinner` 的内部子类，扩展按基类匹配。独立步进器仍使用原生类型。需保留旧键盘行为时按设备关闭方向导航，回退本批可恢复原模板和转发实现。

本轮授权将两套模板的增减名称合并到 [SpinnerAutomation.json](SpinnerAutomation.json)。两个按钮都按原生部件名定位，应用仍可显式指定自动化名称，英文回退沿用旧值。

## 4. 验证入口

[NumericUpDownThemeTests](../../../../tests/Material3Expressive.Tests/NumericUpDownThemeTests.cs) 覆盖隐藏前后切换、原生与自定义滚轮、方向边界、RTL 换侧、主题和独立步进器。手柄和遥控器通过带设备类型的路由按键验证，实体硬件映射未实测。
