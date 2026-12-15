# GroupBox 实现说明

## 标题排版的提供位置

`PART_HeaderPresenter` 是 HeaderedContentControl 注册的宿主 presenter。
标题内容的逻辑父级是所有者，但 Avalonia 的继承父级是承载它的 ContentPresenter。因此直接在标题 presenter 上设置
`m3:MaterialText.Style="{m3:Typography TitleSmall}"`，经原生属性继承到达字符串生成的 TextBlock、HeaderTemplate 根元素或作为标题的控件，
且不影响内容区。标题元素上的局部 Style 或原生属性仍然优先（见 [DECISIONS](../../../../docs/DECISIONS.md#文字样式基于原生继承)）。
保留 `PART_HeaderPresenter` 这一名称，标题控件仍是 GroupBox 的逻辑子项（与 Fluent 一致）。

## 标题有无

本地转换器 `GroupBoxConverters.HasHeader` 把 null 与空字符串视为无标题，隐藏标题 presenter，其下边距随之不占空间。
内置 `StringConverters.IsNotNullOrEmpty` 只处理字符串，控件标题会落到 UnsetValue 回退，因此不用它。

## 被动分组的容器选择（本轮授权）

固定的 AndroidX 和 Core 都没有 GroupBox。两版 `Card.kt` 用三套容器令牌。
旧方案仅映射 Outlined，已有共用模板和独立的 Filled、Elevated 令牌后，增加两个键控主题
即可覆盖其他外观。三个主题基于同一个模板，标题逻辑父级、子项焦点、禁用传播保持不变。
`MaterialGroupBoxBaseTheme` 只作模板复用，公开选择见[用法](README.md#选择容器本轮授权)。

GroupBox 维持原生控件的生命周期。阴影直接随令牌变化，不复刻非点击 Card 记住首次高度的组合时序，
也不持有点击与按压状态。Avalonia 12.1.5 的 `GroupBox.cs` 只继承 HeaderedContentControl，
仍使用原生 NoneAutomationPeer。见 `GroupBoxThemeTests` 的三种容器、暗色、覆盖和换回默认主题测试。
