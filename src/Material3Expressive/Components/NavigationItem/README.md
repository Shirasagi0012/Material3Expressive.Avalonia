# 导航项的位置

`NavigationItemIconPosition.Top` 将图标放在标签上方，`Start` 放在逻辑起侧。
命名空间保留 `Material3Expressive.Components`。短栏项目显式选择位置，宽轨也可用 null 跟随展开状态。
例如在已引入 Material3 主题的窗口内使用下面的项目。

```xml
<m3:ShortNavigationBarItem Label="搜索" IconPosition="Start"
                           Icon="{m3:Symbol Search}" />
```

控件和交互入口见[短栏](../ShortNavigationBar/README.md)、[宽轨](../WideNavigationRail/README.md)、
[普通栏](../NavigationBar/README.md)和[普通轨](../NavigationRail/README.md)。
内部的共享范围见 [INTERNALS.md](INTERNALS.md)。
