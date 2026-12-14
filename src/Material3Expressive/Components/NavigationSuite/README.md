# NavigationSuite

同一组目的地可以随窗口在底部导航栏、起侧导航轨和永久抽屉之间切换。`NavigationSuiteScaffold` 根据窗口尺寸选择导航类型，为正文、导航和一个可移动的主操作分配空间。应用持有目的地的选中状态。

## 基础用法

在引入 Material3 主题的窗口中声明目的地。应用在 `Click` 事件或 `Command` 中更新选中状态与页面内容。

```xml
<m3:NavigationSuiteScaffold xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <m3:NavigationSuiteScaffold.NavigationItems>
      <m3:NavigationSuiteItem Label="收件箱" IsSelected="True">
        <m3:NavigationSuiteItem.Icon><m3:MaterialSymbol Symbol="Inbox" /></m3:NavigationSuiteItem.Icon>
      </m3:NavigationSuiteItem>
      <m3:NavigationSuiteItem Label="归档">
        <m3:NavigationSuiteItem.Icon><m3:MaterialSymbol Symbol="Archive" /></m3:NavigationSuiteItem.Icon>
      </m3:NavigationSuiteItem>
  </m3:NavigationSuiteScaffold.NavigationItems>
  <m3:NavigationSuiteScaffold.PrimaryActionContent>
    <Button Content="写信" />
  </m3:NavigationSuiteScaffold.PrimaryActionContent>
  <TextBlock Text="收件箱" Margin="16" />
</m3:NavigationSuiteScaffold>
```

## 变体与属性

| 导航类型 | 呈现方式 |
| --- | --- |
| ShortNavigationBarCompact / Medium | 底部短栏，图标分别位于标签上方或起侧 |
| WideNavigationRailCollapsed / Expanded | 起侧宽轨，分别以收起或展开状态呈现 |
| NavigationBar / NavigationRail / NavigationDrawer | 传统底栏、窄轨或永久抽屉 |
| None | 释放可见导航空间 |

可将 Scaffold 的 `NavigationSuiteType` 留空自动切换，或显式指定表中的类型。用 `NavigationItemsSource` 和 `NavigationItemTemplate` 绑定目的地，`NavigationColors` 和 `NavigationItemVerticalArrangement` 分别控制导航配色和垂直排列。正文内嵌的导航栏或滚动内容会继承页面已经消费的窗口边距。

将 Scaffold 或独立容器设为 `Variant="Classic"` 可使用传统目的地布局。自动模式在窄窗或矮窗使用底栏，其余窗口使用窄轨。传统底栏与窄轨支持 `AlwaysShowLabel="False"`，选中时标签随指示器显示。可在项目的 `ClassicColors` 中分别配置底栏、窄轨和抽屉，短栏及宽轨使用自己的主题颜色。Classic 页面只包含目的地与正文，主操作由页面内容承载。

需要自定义导航控件时，使用低层布局 `NavigationSuiteScaffoldLayout` 的 `NavigationSuite` 槽。独立使用的 `NavigationSuite` 根据当前窗口选择类型。独立容器及 Scaffold 可通过 `WindowPosture` 提供折叠姿态，自动类型随姿态更新。置于布局中时，它跟随布局的 `NavigationSuiteType`。可用 `NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(WindowSizeClass.Calculate(window), isTabletop)` 更新布局，传统策略使用 `CalculateFromAdaptiveInfo`。容器和个别项目都可显式指定类型。

`await layout.State.HideAsync()`、`ShowAsync()`、`ToggleAsync()` 驱动显隐。`SnapToAsync` 立即切换状态。本轮授权将布局的显隐目标调整到当前帧末提交，随后布局播放自己的动画。调用方可立即读状态，测量中间位置时需等待后续布局帧。应用可以共享或实现 `INavigationSuiteScaffoldState`。默认状态使用 `Save()` 保存目标，并通过构造器恢复。

## 内容槽与定制

可直接声明项目，或绑定 `ItemsSource` 并以 `ItemTemplate` 生成目的地。图标、标签和徽标各自支持内容与数据模板。徽标随图标显示，抽屉将它放在标签末侧。目的地的 `ItemEnabled` 控制短栏与导航轨，抽屉的目的地始终响应上游选择动作；如需禁用整个 Avalonia 子树，使用 `IsEnabled`。

`NavigationSuite.Colors` 可为五类导航表面分别指定容器色与内容色，清空后恢复主题。对底栏、普通轨、宽轨和抽屉设置主题以外的容器色且省略内容色时，取页面外层的前景。要跟随正文前景，可显式设置对应的 `NavigationBarContentColor` 等内容色。`NavigationSuiteItem.Colors` 的八个角色控制选中、未选中、禁用及指示器颜色。`InteractionSource` 可连接应用已有的交互源。

高层 Scaffold 的同一个 `PrimaryActionContent` 会在底栏上方与导航头部之间移动。单独组装低层布局时，垂直导航的 `PrimaryActionContent` 位于导航头部，`VerticalArrangement` 控制项目排列。在布局上指定 `PrimaryActionContent` 可将主操作放在底部导航上方，距两侧或底边 16 DIP。`PrimaryActionContentHorizontalAlignment` 的 Left、Center、Right 对应逻辑起侧、居中和末侧。两个呈现位置可以分别使用同一份数据及模板。

正文跟随当前导航类型消费系统栏。侧栏只取起始边，底栏取底边，表现型底栏还会计入自身高度。
隐藏动画结束后释放消费。原先使用零主题值禁用系统栏的宿主，可[在窗口上明确覆盖为零](../../../../docs/DECISIONS.md#72-窗口边距的默认来源与选边本轮授权)。

## 使用限制与注意事项

布局需要有限宽高。Catalog 的 **Adaptive navigation** 窗口支持调整窗口、手动切换类型、目的地和颜色以及显示或隐藏导航。移植机制与双端验证见 [INTERNALS.md](INTERNALS.md)。
