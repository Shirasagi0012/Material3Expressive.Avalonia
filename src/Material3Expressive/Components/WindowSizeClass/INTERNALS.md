# WindowSizeClass 维护说明

## 上游与职责

固定两仓 `compose/material3/material3-window-size-class/src/commonMain/kotlin/androidx/compose/material3/windowsizeclass/WindowSizeClass.kt` 相同。Skiko 的 `WindowSizeClass.skiko.kt` 将 LocalWindowInfo.containerSize 从物理像素换成 DP 后调用共同的分类函数。Avalonia 对应 TopLevel.ClientSize，已经是 DIP。

## 接口与边界

按本轮新增 API 授权使用两个独立的有序枚举和只读值类型。宽、高以 Float 精度比较，从最大断点降序扫描支持集合；全部超过尺寸时取最小支持类。默认集固定为 Compact / Medium / Expanded。没有订阅全局窗口事件，窗口拥有者按自身生命周期重新求值。

## 验证

`WindowSizeClassTests` 覆盖临界值、独立轴、缺省断点与空集合。`window-size-class` 双端读取固定桌面库的公开分类结果。参考端新增同版 material3-window-size-class-desktop，发布源码中的 common / Skiko 分类文件已逐字节核对固定 Core。实际设备的窗口管理器与 DPI 切换尚未经验证。
