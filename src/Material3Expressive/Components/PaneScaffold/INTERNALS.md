# 自适应窗格维护说明

## 1. 上游基线与职责映射

固定 AndroidX `f3ed195f0c9e` 的 `compose/material3/adaptive/adaptive-layout/src/commonMain/kotlin/androidx/compose/material3/adaptive/layout/PaneScaffoldDirective.kt` 决定分区、默认首选尺寸和避让策略。桌面使用固定 Core `a9e47e8aa04c`。参考端锁定 adaptive-desktop、adaptive-layout-desktop 1.3.0-beta02 与其 window-core-jvm 1.5.0 依赖。发布源码的姿态、窗口分类、分区和三窗格布局文件与该 Core 提交逐字节一致。两端 directive 计算分支相同。

## 2. 关键机制与架构契约

先按宽度决定列数，再按姿态及单列时的高度决定行数。Medium 双栏模式在常规结果上改写列数及间距，只有非桌面折叠姿态才重置行数。铰链筛选保留物理窗口顺序和零宽度分隔线。分区值的相等比较遵循上游，只比较布局输入。

## 3. 已确认决定与已知差异

依本轮新增 API 授权，应用使用不可变姿态与分区值。宿主以 Avalonia 客户区 DIP 提供铰链边界；固定 Compose 以物理像素表示 Rect，在实际布局时换算。真实折叠设备的姿态上报尚未经验证。

## 4. 验证入口

`PaneScaffoldDirectiveTests` 检查包括 1200/1600 在内的断点、两类 Medium 策略、铰链筛选及同一页面运行时姿态切换。双端运行 `./tests/VisualParity/parity.ps1 self-test --family pane-scaffold-directive`，参考端通过 LocalWindowInfo 传入客户区尺寸并读取实际分类与布局建议。

5 个场景共 30 次采样，分类、分区、避让、首选尺寸和导航选择的读数均严格相等，重复稳定。
