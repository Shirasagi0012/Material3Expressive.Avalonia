# AutoCompleteBox 维护说明

## 1. 上游基线与职责映射

Avalonia 12.1.5 的 `AutoCompleteBox.OnApplyTemplate` 从名称作用域查找 `PART_TextBox`、
`PART_Popup` 和 `PART_SelectingItemsControl`。本主题沿用 Fluent
`Controls/AutoCompleteBox.xaml` 的原生部件契约。编辑器、建议选择器和弹层分别使用
`TextBox`、`ListBox` 和 `Popup`。

固定 AndroidX 的 `ExposedDropdownMenu.kt` 接收展开状态，配套的可编辑示例在调用方过滤候选。
`SearchBar.kt` 接收调用方提供的结果内容。Avalonia 将查询、填充和选择协议封装在原生控件里。
Material 用于文字字段、建议表面和建议行的外观。

## 2. 关键机制与架构契约

- 原生控件通过模板部件同步编辑器文本、筛选后的 `ItemsSource` 和弹层开关。模板转发候选
  `ItemTemplate`、编辑器占位文本、插入位置、焦点丢失后的选区规则以及原生内侧内容槽。
- 外层 `DataValidationErrors` 读取 AutoCompleteBox 的绑定错误并呈现文字。同一组错误传给
  `TextBox`，由原生 `:error` 应用字段错误态。未指定的外层画刷让 TextBox 解析自己的状态 Token。
- 原生 Popup 在窗口内覆盖层定位，可从逻辑起边向下展开或因空间不足向上翻转。
  建议视口在测量前读取锚点两侧较大的可用高度，滚动列表沿用原生 `MaxDropDownHeight` 上限。
  表面承担列表外侧纵向留白，行主题复用 ListBoxItem 的反馈与选择容器。
- `Comp.AutoCompleteBox.SuggestionMinimumHeight` 控制建议容器的 `MinHeight`，同时决定短行的绘制、布局和命中高度。
  两种密度都通过 `TokenRef` 从建议行作用域解析 `Comp.Menu.MinimumInteractiveSize`，保留组件键与菜单键的局部覆盖。

## 3. 已确认决定与已知差异

Material 外观复用填充式文字字段和菜单 Token。建议保持原生 Popup 的即时开关，定位限制在当前窗口客户区。
候选生命周期、取消时序、焦点和文本选择由固定版本 Avalonia 的原生实现决定。
桌面作用域显式启用 Compact 时，默认建议行使用 28 DIP 的最小高度。见 [Compact 布局密度预设](../../../../docs/DECISIONS.md#42-compact-布局密度预设)。

## 4. 验证入口

`NativeAutoCompleteBoxThemeTests` 使用 Headless Skia 驱动原生文字、键盘和鼠标输入。
固定 240 DIP 内层视口时，Standard 和 Compact 分别可显示 5 行和 8 行完整的短建议。
ControlCatalog 的 **Native → Inputs & Selection → AutoCompleteBox** 提供原生入口。
