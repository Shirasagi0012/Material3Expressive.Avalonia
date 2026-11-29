# NavigationSuiteScaffoldLayout

同一页可以在底部导航栏与起侧导航轨之间切换。将导航放在 `NavigationSuite` 槽，正文作为默认内容，需要有限的父级宽高。

```xml
<m3:NavigationSuiteScaffoldLayout x:Name="Suite" NavigationSuiteType="ShortNavigationBarCompact">
  <m3:NavigationSuiteScaffoldLayout.NavigationSuite>
    <m3:ShortNavigationBar>
      <m3:ShortNavigationBarItem Label="收件箱" IsSelected="True" />
    </m3:ShortNavigationBar>
  </m3:NavigationSuiteScaffoldLayout.NavigationSuite>
  <m3:NavigationSuiteScaffoldLayout.PrimaryActionContent>
    <Button Content="写信" />
  </m3:NavigationSuiteScaffoldLayout.PrimaryActionContent>
  <TextBlock Text="收件箱" Margin="16" />
</m3:NavigationSuiteScaffoldLayout>
```

`ShortNavigationBarCompact`、`ShortNavigationBarMedium` 和 `NavigationBar` 在底部预留导航高度，主操作在其上方，距两侧或底边 16 DIP。可将 `PrimaryActionContentHorizontalAlignment` 设为 Left（逻辑起侧）、Center 或 Right（逻辑末侧）。其他类型在逻辑起侧预留导航宽度，主操作由导航轨或抽屉自身的头部承载。使用 None 时清空导航槽。两个额外槽及正文均支持数据模板。

在窗口大小改变时调用 `NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(WindowSizeClass.Calculate(window), isTabletop)`，根据结果同时更新 `NavigationSuiteType` 和导航控件。传统导航策略使用 `CalculateFromAdaptiveInfo`。Catalog 的 Adaptive navigation 窗口保留目的地选择并切换实际导航控件。

`await Suite.State.HideAsync()`、`ShowAsync()`、`ToggleAsync()` 驱动显隐；`SnapToAsync` 可立即切换状态，布局仍按状态变化播放自己的动画。应用可以共享或实现 `INavigationSuiteScaffoldState`。默认状态以 `Save()` 保存目标，传给 `new NavigationSuiteScaffoldState(savedValue)` 恢复。
