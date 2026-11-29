# WindowSizeClass 维护说明

## 上游与职责

固定两仓 `compose/material3/material3-window-size-class/src/commonMain/kotlin/androidx/compose/material3/windowsizeclass/WindowSizeClass.kt` 相同。Skiko 的 `WindowSizeClass.skiko.kt` 将 LocalWindowInfo.containerSize 从物理像素换成 DP 后调用共同的分类函数。Avalonia 对应 TopLevel.ClientSize，已经是 DIP。

## 接口与边界

按本轮新增 API 授权使用两个独立的有序枚举和只读值类型。宽、高以 Float 精度比较，从最大断点降序扫描支持集合；全部超过尺寸时取最小支持类。默认集固定为 Compact / Medium / Expanded。没有订阅全局窗口事件，窗口拥有者按自身生命周期重新求值。

## 验证

`WindowSizeClassTests` 覆盖临界值、独立轴、缺省断点与空集合。`window-size-class` 双端读取固定桌面库的公开分类结果。参考端新增同版 material3-window-size-class-desktop，发布源码中的 common / Skiko 分类文件已逐字节核对固定 Core。实际设备的窗口管理器与 DPI 切换尚未经验证。

V2 分类对应固定 `compose/material3/adaptive/adaptive` 的 WindowAdaptiveInfo.kt、WindowSizeClassHelper.kt 和 Posture.kt。断点值来自 window-core 的 WindowSizeClass.kt。Core 的 nonAndroidMain/WindowAdaptiveInfo.nonAndroid.kt 返回空姿态，桌面宿主可以显式传入其他姿态。传统分类保留三个默认宽度，V2 复用相同的 Float 比较并增加两个支持值。Hinges 以声明顺序复制，等价姿态按序列比较。核验入口见 [分区说明](../PaneScaffold/INTERNALS.md)。
