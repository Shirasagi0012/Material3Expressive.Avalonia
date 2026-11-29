# NavigationSuite 移植说明

## 1. 上游基线与职责映射

AndroidX 和 Core 的 `compose/material3/material3-adaptive-navigation-suite/src/commonMain/kotlin/androidx/compose/material3/adaptive/navigationsuite/NavigationSuiteScaffold.kt` 在固定提交上只差 Kotlin/JVM 的 JvmInline 导入。实际运行的 1.13.0-alpha01 桌面 artifact 的该文件与固定 Core 字节相同。高层 Scaffold、导航容器、目的地和低层布局分别使用公开的 navigationItems、content、NavigationSuiteItem 与 navigationSuite 槽入口。

## 2. 关键机制与架构契约

状态和布局各自使用阻尼比 0.9、刚度 700 的 Float spring。State 的 CurrentValue 仅在值精确为 1 时为 Visible，TargetValue 读取动画目标，Saver 保存目标。布局的 animateFloatAsState 单独观察 **CurrentValue**。显示时状态动画先完成，布局才开始展开；切换途中可收到新的目标，保留当前值与速度。每个布局保存自己的呈现轨道；默认状态的多个宿主共享同一窗口时钟，最后一个卸载时释放作用域。公开接口允许应用自有状态，通知在 UI 线程发布。

按物理像素测量导航与主操作后，用截断后的可见尺寸约束正文。侧轨位移与正文位置分别截断，不把两式改为对齐舍入。水平导航使用逻辑放置；侧面主操作不放置，隐藏其呈现器并单独测量内容。导航类型由宿主指定；两种默认选择策略接受尺寸分类与明确桌面姿态。宿主未提供折叠姿态时默认为 false。

项目的类型依次取显式值、最近容器类型、外层布局类型或窗口分类。底栏按固定源码使用 80dp 高度下限的 ShortNavigationBar，并为项目增加 8dp 顶部留白；宽轨根据类型初始化状态。传统轨和抽屉的居中、靠底排列来自内容前后实际剩余高度的加权分配，保留物理像素舍入与轨的项目间距。短栏父级在内在测量和分配时穿过目的地包装层。

## 3. 已确认决定与已知差异

本轮授权采用一个目的地集合和可选的每类型配色。单个实际 Control 在 Avalonia 中只能有一个父级；切换模板前释放原呈现器，再交给新宿主。同一目的地对象保留选中状态、命令和应用交互源。数据模板的内容状态应位于数据模型中。导航类型 None 释放可见按钮，抽屉遵循上游省略 enabled 参数的行为。高层 Scaffold 用 MaterialSurface 设置 Background 和 OnBackground，复用布局与容器。它通过一个实际可见的主操作实例适配 Avalonia 的单父级约束。上游同一 composable 可以实例化两次，依赖未放置副本的组合副作用不在此映射内。依据本轮组件与 API 授权，传统 NavigationSuiteScope.item 重载通过 Classic 变体复用同一集合。它直接构造 NavigationBar/Item、无 header 的窄轨或抽屉；显式短栏及宽轨则转用上游的表现型分支，忽略传统配色与 alwaysShowLabel。底栏和窄轨复用现有按钮的选中动画与共享交互源。传统 Scaffold 仅消费传统底栏底部或侧面导航起侧的 Insets；短栏和宽轨的传统重载对正文消费零。

正文 Insets 使用共享 ConsumeInsets 并集；短栏取底边加 64dp，传统栏取底边加 80dp，侧栏取逻辑起侧。None 或 Hidden 且动画停下时取消本层消费。正文实例可能由外层 ContentControl 逻辑持有，因此将它的消费父级显式接到正文呈现器；导航和主操作保留各自作用域。

## 4. 验证入口

NavigationSuiteLayoutTests 检查断点、姿态优先级、状态保存、替换、主操作和显隐顺序。双端 navigation-suite-layout 覆盖实际固定参考库的 6 个场景与 78 个采样，均稳定、无执行错误。空导航、LTR 侧轨、短栏末侧和传统栏 RTL 起侧全等。两种中途反转场景的状态和端点相同，624ms 请求 snap 后，两端在 656 和 704ms 的布局进度相差一个帧步，保留几何和截图差异。

NavigationSuiteTests 与 NavigationSuiteItemTests 检查真实容器与按钮类型、颜色恢复、离树更新、内容所有权、数据模板和受控选择。VisualParity 的 `navigation-suite-item`（7 个场景，77 个采样）中，图标、标签和徽标的几何及点击、选中状态均一致，交互阶段仍有截图差异。`navigation-suite`（7 个场景，49 个采样）验证两种方向下的类型、头部、项目与容器几何，覆盖居中、靠底、None、恢复及配色。抽屉和三种轨的结果在原有容差内，三个底栏的默认容器色分别为 Compose #F3EDF7、Avalonia #F2ECF5；显式传入相同容器色后这三个底栏逐像素一致。

NavigationSuiteScaffoldTests 覆盖单个主操作换边、显式类型与自动选择、非零 Insets、RTL 和隐藏状态。双端 `navigation-suite-scaffold` 的 4 个场景、40 个采样从短栏或轨开始，隐藏导航、变更类型、重新展开、最后切换 None。两端状态、正文、图标、主操作几何和整幅截图严格相等，两次捕获稳定。

ClassicNavigationSuiteTests 验证同类型下切换变体、动态配色、标签、交互源和正文 Insets。双端 `classic-navigation-suite` 的 7 例、70 个采样均重复稳定，正文和图标几何、受控选中与点击次数相等。紧凑短栏在既有容差内，另 6 例有截图差异。例如底栏点击后 80ms 的差异局限于第一个项目的指示器区域；切换 None 和从 None 恢复窄轨后的截图相等。
