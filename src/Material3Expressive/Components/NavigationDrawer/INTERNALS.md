# NavigationDrawer 实现说明

## Token 配置路径

主题为抽屉开/关运动、Sheet 宽度/Insets/elevation 与样式提供有效配置。过冲补偿与布局共用有效 ContainerWidth。State 发起开合时读取时钟所在窗口首个挂载视图的 motion 属性（本轮授权，决定 74）。

本文面向维护者；使用入口见 [README.md](README.md)。固定基线以
[upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 1.5.0），
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（v1.13.0）。
默认逻辑对照 AndroidX，桌面输入与平台实现对照 Core，不用浮动 HEAD 替代。

## 上游与本地职责

主要入口是固定提交的 [AndroidX NavigationDrawer.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/NavigationDrawer.kt)
及 [Core NavigationDrawer.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/NavigationDrawer.kt)。
下文 Material3 路径均以 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/` 为前缀。

两端的 NavigationDrawer.kt 相同，桌面键盘输入另对照固定 Core UI。

| 上游符号 / 文件 | 本地职责 |
| --- | --- |
| ModalNavigationDrawer、DismissibleNavigationDrawer、PermanentNavigationDrawer | [NavigationDrawer.cs](NavigationDrawer.cs)、[NavigationDrawerLayout.cs](NavigationDrawerLayout.cs)、[NavigationDrawer.axaml](NavigationDrawer.axaml)：两槽容器、遮罩、页面排列与关闭入口 |
| DrawerState、DrawerValue、anchoredDraggable 状态 | [DrawerState.cs](DrawerState.cs)：锚点、动画、取消、确认回调与已完成状态 |
| ModalDrawerSheet / DismissibleDrawerSheet 的有/无状态重载、PermanentDrawerSheet | [DrawerSheet.cs](DrawerSheet.cs)：宽度、Insets、过冲补偿、BackRequested |
| NavigationDrawerItem、NavigationDrawerItemColors | [NavigationDrawerItem.cs](NavigationDrawerItem.cs)：标签/图标/徽标、外部选择、键盘及自动化 |
| tokens/NavigationDrawerTokens.kt | [NavigationDrawerTokenSource.cs](NavigationDrawerTokenSource.cs)、[组件 Token](../../Tokens/MaterialTokens.Comp.NavigationDrawer.cs) |

## 状态与布局不变量

Modal 在本地布局中覆盖页面并绘制 scrim；Dismissible 推动保留原测量宽度的页面；
Permanent 为页面分配抽屉之外的剩余宽度。容器不裁剪推出的页面，未使用 Popup 或窗口级模态宿主。
Sheet 自动宽度在 Standard 下为 240–360 DIP，在 Compact 下为 180–248 DIP。显式 Width 保留上游先行 `Modifier.width` 的约束语义。
填充可用高度，物理 `WindowInsets` 通过共享消费作用域和模板 `MaterialWindowInsetsBorder` 接入。Modal 默认 LargeEnd 圆角与
SurfaceContainerLow，标准 Sheet 默认矩形 Surface，默认 tonal elevation 为 0。
Item 的最小高度在 Standard 下为 56 DIP，在 Compact 下为 36 DIP。标签采用 LabelLarge，外侧 ItemPadding 由调用方决定。
拉伸的 Sheet 可以在测量约束变化后保留原有外框。内容的 DesiredSize 变化时，`DrawerSheetLayout` 重新排列呈现器，让顶部对齐的目的地同步更新命中区。见 `NavigationDensityTests`。

固定两仓 `DrawerSheet` 的内部 Column 使用 `windowInsetsPadding(windowInsets)`。Sheet owner 先把
调用方的逻辑 ConsumePadding 加入祖先消费，再对 ConsumeInsets 取物理并集，最后仅应用 WindowInsets
尚未消费的部分。owner 发布累计消费，使直接内容与 ContentTemplate 生成内容都继承相同环境；
模板边框只负责实际布局，不重复建立消费作用域。测量时按当前 density 刷新舍入；RTL 只在边框处
抵消 Avalonia 的原生镜像，公开 Insets 始终为物理边。卸载、换内容和移入新作用域沿共享生命周期重接。
树内 ModalNavigationDrawer 保留声明祖先消费，不采用独立 Dialog 的清零规则。

`CurrentValue` 是最后已完成的状态，动画途中保持该值；`TargetValue` 是当前目标，
`CurrentOffset` 为逻辑起始轴 DIP，首次布局前为 NaN。内部按实际密度使用 Float 物理像素，
摆放时按 Compose 的整数像素舍入，RTL 由 Avalonia 镜像布局适配。
Open 使用 DefaultSpatial，Close 使用 FastEffects。动画在反向或锚点变更时继续使用当前速度。

confirmStateChange 保留上游的调用顺序。程序化 open/close/snap 可先改变 offset，再因 veto
保留原 settled value。遮罩关闭先确认目标值。`GesturesEnabled` 控制水平滑动及 Modal 遮罩的关闭动作。
关闭的抽屉退出命中和 Tab 导航；打开完成后请求抽屉中的焦点。未增加焦点陷阱或关闭后的焦点恢复。

Container 与 Sheet 不是隐式绑定的整体；Sheet 仅在显式绑定同一 State 时消费过冲和 BackRequested。
状态实例与挂载消费者关联，动画需要有效作用域；状态替换、detach、新任务及外部取消须释放旧订阅/任务。
Sheet 的表面放大与内容逆缩放必须一起保留，不能通过缩放标签内容掩盖过冲。

DrawerItem 的标签为 Content，图标/徽标单独测量，标签获得剩余宽度。
Icon / badge spacer 是无权重内容，受窄约束限制；不能让标签先拿宽度而挤掉整个 badge。
Select / Click / Command 只请求激活，不更改 IsSelected 或关闭 Drawer；Page 导航属于调用方。
Item 的图标可由内容或模板提供；只设置 IconTemplate 也使图标 presenter 可见。无显式尺寸的 MaterialSymbol 继承通用 24 DIP 默认值，自定义图标仍按实际尺寸参与布局。

固定 NavigationDrawerItem 的 interactionSource 传给 selectable Surface。本地公开 `InteractionSource`，
挂载连接共享交互控制器、卸载断开；null 使用私有源，替换源取消自身 starts 并重建 indication。
外部事件只驱动反馈，不修改 IsSelected。组件没有额外颜色或形状交互收集器，不复制普通 Button 的 elevation 状态。

共享交互、键盘反馈与焦点规则见
[激活职责](../../../../docs/DECISIONS.md#12-共享交互反馈与键盘激活职责)和
[Core Desktop 焦点](../../../../docs/DECISIONS.md#16-core-desktop-原生焦点反馈)。
文字默认值见[聚合排版决定](../../../../docs/DECISIONS.md#10-聚合-textstyle-与-token-层文字单位换算)。

## 已确认适配

应用持有 State，通过内容或模板提供各槽。默认按 DrawerDefaults 选择系统栏上下与起始边。Modal 在树内覆盖，不使用窗口级焦点陷阱。Sheet 消费祖先 Insets，过去自行扣减的调用方应改传完整 Insets。见[物理 Insets 并集](../../../../docs/DECISIONS.md#38-物理-insets-并集与自动留白容器)。

本轮授权让背景 Sheet 的 BackRequested 先查询实际弹层顺序。复现了对话框还在前台，先注册的抽屉却抢先收起的问题。见 [OverlayBack](../../Foundation/Overlays/OverlayBack.cs)。
有状态的 Sheet 接受宿主提供的连续返回进度；桌面 BackRequested 和抽屉内 Escape KeyUp 保持离散处理。固定 Core 的 BackHandler.skiko.kt 将 ui-backhandler 的事件流映射为 BackEventCompat。

`DrawerSheet.BackProgress.cs` 对应 DrawerPredictiveBackState 与 DrawerPredictiveBackHandler，曲线为 (0.1,0.1,0,1)。物理起始边与抽屉一致时最多增长 12 DIP，反侧最多收缩 24 DIP，两者均从高度扣除最多 48 DIP。进度计算和释放弹簧在物理像素空间运行。表面围绕逻辑起边和垂直中心缩放，内容列以末边为轴按 Y/X 补偿，位于 inset 留白外，打开过冲仍在预测形变外层。取消先清形变，随后 finally 关闭抽屉；完成时只有同侧拉伸启动默认 Float 弹簧。已关闭、换状态或卸载时释放残留形变。

已接受的精度差异限于打开过冲时 Float 与 Double 变换矩阵产生的微小几何差。原始字段仍按实际结果比较。

<a id="手势仲裁与生命周期"></a>

## 指针输入与生命周期

本轮授权重新审议此前为保护子输入而暂停滑动的决定。两端固定的 `NavigationDrawer.kt` 对
Modal 和 Dismissible 使用水平 `anchoredDraggable`。新版在 Bubble 阶段收取未被消费的按下，
原生 Thumb 即使未标记 Handled 也拥有手势。遮罩与抽屉共享按下，超过平台容差或捕获转移即撤销点击。
移动中仅在 Sheet 的未处理区域跳过起拖阈值。旧项目可通过 IsSwipeEnabled=false 回退。

`HorizontalDrag` 按物理窗口 X 追踪速度，只在提交增量或速度时应用一次 RTL。
DrawerState 保留最近锚点与 settledValue 的区别。位置阈值为半宽，速度阈值为 400 DIP/s。
松手时，仅当同向指数衰减可到达锚点时使用衰减，否则用锚点状态构造时捕获的 256ms tween。
程序开合继续使用主题弹簧。固定 Core 源码的取消分支与 AndroidX 不同，配置改变的可执行对照
和 AndroidX 的 processDragCancel 都要求以零速度结算。捕获丢失同样结算，卸载只结束旧输入，
后发的程序操作独占状态。换绑不会把旧指针交给尚未测量的新状态。

<a id="尚未实现与未经验证"></a>

## 换状态与验证边界

换绑 State 时解除旧订阅并绑定新状态。旧状态失去最后一个容器时由 `Detach` 取消动画并保留最后位置。
固定两仓的 `NavigationDrawer.kt` 用 `LaunchedEffect(drawerState.isOpen)` 在重组后请求焦点。
本轮授权改为在抽屉已有的挂载作用域上使用 `ScheduleFrameCommit`。旧的“等下一帧”能处理帧间 snap，却让动画结束也多等了一帧。
关闭和换绑撤销尚未执行的提交，卸载直接结束作用域。模板替换断开旧布局 Owner。
挂载即打开的抽屉没有前一次重组。原本也等一次提交，首帧前的 Enter 找不到目标。本轮授权按 Core 实测改为 OnLoaded 时移到第一个有效目标，此时模板已布局。保留已在窗格中的焦点，不再安排稍后的重复请求。加载后发生的状态切换仍在帧提交执行。
两种抽屉及双方向的 `dynamic.shape.*.shape-change.*` 在 mounted 和 initial 分别记录首次绘制和第一毫秒的反馈。回退此处时可移除 OnLoaded 路径与 IsLoaded 守卫。
如须回退，恢复旧的等待及请求序号，动画完成后会再次晚一帧。

真实字体、操作系统触控投递和屏幕阅读器尚未经验证。

<a id="本轮双端验证记录"></a>

## 验证入口

`NavigationDrawerInsetsTests` 覆盖三种 Sheet 的祖先扣除、逻辑 add/物理 union 顺序、动态方向与 Insets、
直接/模板/替换内容、卸载重挂和三种容器内嵌 Scaffold。`navigation-drawer-insets` 双端族以实际三种
容器和 Sheet 覆盖有无后代消费、父级/Sheet 自身消费、动态替换及 RTL，同时读取 Sheet、内容和标记几何。
运行 `./tests/VisualParity/parity.ps1 self-test --family navigation-drawer-insets`；实际结果以新生成报告为准。

`NavigationDrawerTests` 覆盖兼容模式正文、Sheet、遮罩拖离取消和按下不接管，
以及默认模式下滑动、遮罩转移捕获、Slider 轨道、文本选区、按钮、多指、程序中断和换绑。
`navigation-drawer.dynamic.*.drag-*` 和 `navigation-drawer-gesture` 保留原始输入与门限。
固定 Compose 制品的四个 `state` 场景仍会在换绑拖动中的状态时读取未初始化 offset，宜单独运行，
避免参考进程中断后续用例。单独运行 `prepare-reference --case navigation-drawer-gesture.dynamic.modal.state.ltr`
在 `AnchoredDraggableNode.fling → settle → requireOffset` 抛出 IllegalStateException。待固定参考可完成捕获后复核。
本地通过两种抽屉与 LTR/RTL 的换绑回归验证旧指针不能操纵新状态。方向改变时，Avalonia 立即镜像继承的
FlowDirection，Core 等待重组。保留原生同步布局和命中，`direction.ltr` 仅 changed 样本几何不同，偏移一致，
committed 及以后达到原门限。

`navigation-drawer-back` 对照两种物理边的连续返回。

`NavigationInteractionSourceTests` 包含 DrawerItem 的外部/原生输入、替换和重挂；
双端 `navigation-source.dynamic.drawer.*` 覆盖重叠、替换、悬停/焦点、原生换源和无附加槽 RTL。
DrawerItem 在换源事件当帧可能保留不同的波纹图像，重叠按压的固定参考重复捕获存在波动。

从仓库根目录执行，环境与结果含义见 [VisualParity](../../../../tests/VisualParity/README.md)：

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~NavigationDrawerTests
./tests/VisualParity/parity.ps1 prepare-reference --family navigation-drawer
./tests/VisualParity/parity.ps1 run --family navigation-drawer
./tests/VisualParity/parity.ps1 self-test --family navigation-drawer
```

固定参考源码与配置不变时，无需每次 prepare-reference。
[NavigationDrawerTests.cs](../../../../tests/Material3Expressive.Tests/NavigationDrawerTests.cs)、
[Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/NavigationDrawerCases.cs)和
[Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/NavigationDrawerCases.kt)是已跟踪的复现入口。
ControlCatalog 的 [Drawer 页面](../../../../examples/ControlCatalog/Pages/Scaffolds/NavigationDrawerPage.axaml)包含模态沙盒和关闭式示例。
旧 Catalog 的 [NavigationDrawerDemo.axaml](../../../Material3Expressive.Catalog/NavigationDrawerDemo.axaml)另提供预测返回进度和自定义动画。

测试覆盖三容器、五种 Sheet 入口/重载、槽/选择、主题、RTL/Insets、宽度边界，及开关/反向/重开、
snap、veto、遮罩、键盘和动态配置。配置变更在下一重组帧读取已提交布局，保留相同事件与送帧历史。

<a id="2026-11-09-显式形状入口"></a>

### 显式形状

三种 DrawerSheet 和 DrawerItem 将 Shape 传给 Surface。Shape 非空优先，null 回退 CornerRadius。方向、可变形状订阅、阴影和裁剪由 Surface 处理。展开时保留内容反缩放和锚点。`SheetShapeTests` 和双端形状用例涵盖运行时替换、清除、RTL 和开关反向。

本轮授权保留桌面原生焦点。固定两仓的可选择 Surface 把 shape 交给 ripple。四种 `dynamic.shape.*.shape-change.*` 组合从切角改为圆角时，Core 的状态层归零。恢复默认形状后到 400 ms 仍没有焦点，按 Enter 也没有点击。
本地控件身份不变，始终可激活一次。旧模板重置了反馈，用户看不到键盘目标。现在仅在该项仍聚焦时保留反馈，内缩环随轮廓更新。失焦或禁用照常退出。
这一处有意的状态与图像差异继续由双端用例报告。回退时去掉项模板中的 `ResetIndicationOnShapeChange` 绑定，会恢复焦点不可见的问题。

## 调用方指定的锚点动画

固定两端的 DrawerState.animateTo 将调用方的规格和当前速度交给 anchoredDrag。活动动画调整锚点时先采样位移，再采用该帧最后的宽度及密度；`NavigationDrawerTests` 覆盖同帧多次改宽。

`drawer-custom-motion` 的改宽用例在 528 ms 转为 Open。修复前本地在 544 ms 移焦，576 ms 的状态层透明度只有 0.03556，固定 Core 已达 0.07111。修复后两个方向各 29 个样本一致，保留原始截图时点。
欠阻尼过冲另读取外层和内容列的实际变换。304 ms 时偏移 98.673 DIP，外层放大约 1.27409，内容反向缩放约 0.78487。两种容器的各帧比例、局部尺寸和偏移一致，26 张图都在原容差内。各有 5 帧的根坐标仍有上文所述的矩阵精度差异。

### 遮罩绘制和关闭操作

固定 AndroidX 和桌面 Core 的 `NavigationDrawer.kt` 仅在 ModalDrawer 的当前值为 Open 时向 `Scrim` 传入关闭回调。`Scrim.kt` 的颜色未指定时省略内容，颜色已指定而回调为空时仍绘制动画遮罩。两种非模态抽屉没有遮罩关闭动作。布局把动画绘制放在不充当辅助功能控件的 Border 上，单独显示可操作子节点。关闭态、非模态以及空 ScrimBrush 都从自动化子树移除该按钮；透明画刷仍代表已指定的颜色。GesturesEnabled 控制遮罩点击和遮罩 Invoke 能否关闭，动作随打开状态和画刷提供。抽屉和遮罩的默认自动化名称来自固定 Core 的本地化字符串，显式 AutomationProperties.Name 优先。

`ModalScrim_ActionFollowsSettledValueWhileBackdropKeepsAnimating` 逐帧核对实际自动化子树、背景透明度和命中状态，含关闭、空画刷、透明画刷及禁用遮罩关闭；`NonModalDrawer_HasNoScrimActionInAutomationTree` 覆盖永久式及可关闭式抽屉。

固定两仓 NavigationDrawer.kt 的 Modal（411–420 行）及 Dismissible（534–543 行）在当前值为 Open 时给窗格提供 dismiss，PermanentDrawerSheet 只设置 paneTitle。Avalonia 将此动作映射为宿主组的 Invoke。它和选择模式独立，关闭、永久式及离开可视树时均不再提供 Invoke。打开时，关闭遮罩操作和移除 ScrimBrush 不妨碍辅助技术通过窗格本身关闭抽屉；已有句柄在关闭或卸载后不执行关闭。DrawerHost_DismissActionFollowsOpenStateIndependentlyOfScrim 覆盖这两种关闭入口的区别。

固定 AndroidX 与 Core 的 NavigationDrawer.kt 以 Strings.NavigationMenu 命名窗格，以 Strings.CloseDrawer 命名遮罩关闭操作。抽屉、DrawerSheet 与可操作的 DrawerScrim 在 UIA 名称查询时从固定 Core 翻译表按当前 UI 语言读取默认值；各控件显式 AutomationProperties.Name 优先，清除后恢复译文。en-US 默认遮罩为 Close navigation menu，fr-FR 为 Fermer le menu de navigation。地区回退及覆盖验证见 [OverlayAccessibleNameTests](../../../../tests/Material3Expressive.Tests/OverlayAccessibleNameTests.cs)。

### 不同宽度共用状态（本轮授权）

见[决定 74](../../../../docs/DECISIONS.md#同一状态对应不同宽度本轮授权)。视图接管按旧宽度投影开合进度，不对另一尺寸的偏移执行 Closest。动画时钟跨窗转交时恢复原稳定位置，不触发 confirm。
