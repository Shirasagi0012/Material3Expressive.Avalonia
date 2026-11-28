# Text 内部机制与维护说明

## 1. 上游基线与职责映射

固定 AndroidX `f3ed195f0c9e` 与 Core `a9e47e8aa04c`。Material3 的 `Text.kt` 将行数参数传给 Foundation BasicText。
`compose/foundation/foundation/src/commonMain/kotlin/androidx/compose/foundation/text/modifiers/MinLinesConstrainer.kt`
在两个提交中的内容相同。MaterialTextBlock 复用 Avalonia TextBlock 的文字、继承属性、呈现与自动化。

## 2. 关键机制与架构契约

以当前段落样式分别测量十个 H 和相同的两行。第一行高度加上两次测量的差乘余下行数，在物理像素取整，再受父约束限制。
Padding 位于段落外。整个文本的自然高度仍可超过所得下限；带样式内容的最小高度使用段落默认字体。

## 3. 已确认决定与已知差异

依据本轮新增组件与职责调整授权，显式派生 TextBlock 提供布局入口，TimeInput 的提示直接设置 MinLines=2。
在原生控件上使用 MaterialText.Style 的已有调用仍可继续使用。字符测量与换行依赖实际字体和 Avalonia 文本引擎。
Compose AnnotatedString 的内联链接样式、TextAutoSize 和完整 TextLayoutResult 回调目前未移植。

## 4. 验证入口

`MaterialTextBlockTests` 覆盖布局和参数变化，`TimeInputPresentationTests` 覆盖实际时间输入提示。
`./tests/VisualParity/parity.ps1 self-test --family material-text-lines` 对照真实文本的外框、行数、限制高度与图像。

六个最小行数场景重复采集稳定，行数一致，外框与文字栅格仍有差异。显式 24 DIP 行高的三行下限为 Core 67.25 DIP、Avalonia 72 DIP；退回一行时分别为 19.25 与 24 DIP。首尾行的 LineHeightStyle 裁剪和后端字体度量尚未对齐。

## 自动字号

两个固定仓库的 Foundation TextAutoSize.kt 源文件相同。以物理 Float 值二分试排，向下对齐最小字号起算的步长，再试上一步。Clip 用真实排版宽高与未排入的源字符判断溢出，尾部省略使用末行 HasCollapsed。原生 TextBlock.MeasureOverride 处理继承字号、显式字号的 Run 和嵌入控件。字号通过可释放的动画优先级值参与继承；原有本地值或绑定可在关闭 AutoSize 后继续生效。当前提供 DIP 步长策略；原生 FontSize 明确拒绝零，构造参数采用相同约束。没有公开任意 Compose TextAutoSizeLayoutScope 回调。

`text-auto-size` 五例覆盖单行、两行、富文本、末行省略及最小字号溢出，每例含动态窄化和加宽。15 次采样均取得两端结果。31 项结构观测相同，14 项不同，15 张整图均不同。160 × 50 DIP 的省略用例中，Core 显示 33.75 DIP 的一行 “Material …”，其 isLineEllipsized 返回 false；Avalonia 为 18.75 DIP 的完整两行。保留两端真实的省略标志，未改写判断以获得相同字号。富文本另以手工枚举每个候选字号的完整原生布局验证选中字号；文本后端的换行和高度差异仍存在。
