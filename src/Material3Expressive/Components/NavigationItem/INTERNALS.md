# 导航项的共有逻辑

固定两端的 `NavigationItem.kt`、`NavigationBar.kt` 和 `NavigationRail.kt` 是依据。
本轮授权把跨导航类型的源文件移入同级目录，保留命名空间、枚举顺序、模板部件和程序集。
这里没有新的控件主题。添加短栏的属性无须改动宽轨，修改命令栏轨迹也无须改导航栏模板。

| 逻辑 | 使用方与变化边界 |
| --- | --- |
| [NavigationItemPress](NavigationItemPress.cs) | 普通栏、短栏和宽轨的 Top 位置用实测宽度和 12 DIP 纵向偏移。短栏和宽轨的 Start 位置直接转发。普通轨用令牌宽度、纵向偏移 0。物理轴转换由[交互控制器](../../../../docs/ARCHITECTURE.md#物理坐标与镜像)负责。 |
| [NavigationItemIconPosition](NavigationItemIconPosition.cs) | 短栏与宽轨共享的公开枚举。选择位置和动画各自实现。 |
| [NavigationItemLayout](NavigationItemLayout.cs) 与 [NavigationItemPresenters](NavigationItemPresenters.cs) | 只供普通栏和普通轨复用属性、部件和订阅。每种布局自己的约束与坐标仍在所属组件。 |
| [SelectionIndicatorAnimation](SelectionIndicatorAnimation.cs) | 普通栏、普通轨和 CommandBar 使用的四条轨迹。短栏只有一条轨迹，宽轨还需按位置移动内容。 |

原普通轨直接相减两个 DIP 值。固定源先分别 roundToPx 再取差的一半，1.25× 下 81.3 与 55.2 DIP
映射出 13.2 DIP，旧值为 13.05。回退单个组件可恢复其旧映射，保留其他调用。
[定向检查](../../../../tests/Material3Expressive.Tests/NavigationTokenConfigurationTests.cs)
覆盖不同宽度、配置覆盖、RTL、首次键盘激活与指针后的中心点。
