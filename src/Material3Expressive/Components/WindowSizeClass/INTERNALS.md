# WindowSizeClass 维护说明

## 1. 上游基线与职责映射

AndroidX Material3 `919e948eaa35` 和 Core `81dc27113bb0` 的 `compose/material3/material3-window-size-class/src/commonMain/kotlin/androidx/compose/material3/windowsizeclass/WindowSizeClass.kt` 相同。`material3-window-size-class-desktop:1.13.0` 发布源码与固定 Core 逐字节一致。

V2 分类对应 AndroidX Adaptive `988ac9734e82` 和同一 Core 的 `compose/material3/adaptive/adaptive` 中的 WindowAdaptiveInfo.kt、WindowSizeClassHelper.kt 和 Posture.kt。断点值来自 window-core 1.5.0 的 WindowSizeClass.kt。

## 2. 关键机制与架构契约

Skiko 的 `WindowSizeClass.skiko.kt` 将 LocalWindowInfo.containerSize 从物理像素换成 DP 后调用分类函数。Avalonia 的 TopLevel.ClientSize 已经是 DIP。窗口拥有者按自身生命周期重新求值。

宽、高分别使用有序枚举，以 Float 精度从最大断点降序扫描支持集合。全部超过尺寸时取最小支持类。传统分类默认支持 Compact / Medium / Expanded，V2 增加 Large 和 ExtraLarge 宽度。Hinges 按声明顺序复制，等价姿态按序列比较。

## 3. 已确认决定与已知差异

Core 的 `nonAndroidMain/WindowAdaptiveInfo.nonAndroid.kt` 返回空姿态。桌面宿主可以显式传入其他姿态。实际设备的窗口管理器与 DPI 切换尚未经验证。

## 4. 验证入口

`WindowSizeClassTests` 覆盖临界值、独立轴、缺省断点与空集合。双端 `window-size-class` 读取固定桌面库的公开分类结果。V2 分类及铰链核验入口见[分区说明](../PaneScaffold/INTERNALS.md)。
