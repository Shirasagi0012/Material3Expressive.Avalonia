# NavigationSuite 移植说明

## 固定来源

AndroidX 和 Core 的 `compose/material3/material3-adaptive-navigation-suite/src/commonMain/kotlin/androidx/compose/material3/adaptive/navigationsuite/NavigationSuiteScaffold.kt` 在固定提交上只差 Kotlin/JVM 的 JvmInline 导入。实际运行的 1.13.0-alpha01 桌面 artifact 的该文件与固定 Core 字节相同。此组件使用其中有 navigationSuite、state、primaryActionContent 的公开布局入口。

## 状态与布局

状态和布局各自使用阻尼比 0.9、刚度 700 的 Float spring。State 的 CurrentValue 仅在值精确为 1 时为 Visible，TargetValue 读取动画目标，Saver 保存目标。布局的 animateFloatAsState 单独观察 **CurrentValue**。显示时状态动画先完成，布局才开始展开；切换途中可收到新的目标，保留当前值与速度。每个布局保存自己的呈现轨道；默认状态的多个宿主共享同一窗口时钟，最后一个卸载时释放作用域。公开接口允许应用自有状态，通知在 UI 线程发布。

按物理像素测量导航与主操作后，用截断后的可见尺寸约束正文。侧轨位移与正文位置分别截断，不把两式改为对齐舍入。水平导航使用逻辑放置；侧面主操作不放置，隐藏其呈现器并单独测量内容。导航类型由宿主指定；两种默认选择策略接受尺寸分类与明确桌面姿态。宿主未提供折叠姿态时默认为 false。

## 验证与边界

NavigationSuiteLayoutTests 检查断点、姿态优先级、状态保存、替换、主操作和显隐顺序。双端 navigation-suite-layout 覆盖实际固定参考库的 6 个场景与 78 个采样，均稳定、无执行错误。空导航、LTR 侧轨、短栏末侧和传统栏 RTL 起侧全等。两种中途反转场景的状态和端点相同，624ms 请求 snap 后，两端在 656 和 704ms 的布局进度相差一个帧步，保留几何和截图差异。自动生成导航、目的地项目、Surface 与正文 Insets 属于更高层的 NavigationSuiteScaffold。
