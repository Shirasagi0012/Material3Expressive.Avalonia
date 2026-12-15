# Text 内部机制与维护说明

## 1. 上游基线与职责映射

固定 AndroidX `919e948eaa35` 与 Core `81dc27113bb0`。Material3 的 `Text.kt` 将行数参数传给 Foundation BasicText。
`compose/foundation/foundation/src/commonMain/kotlin/androidx/compose/foundation/text/modifiers/MinLinesConstrainer.kt`
在两个提交中的内容相同。MaterialTextBlock 复用 Avalonia TextBlock 的文字、继承属性、呈现与自动化。

## 2. 关键机制与架构契约

以当前段落样式分别测量十个 H 和相同的两行。第一行高度加上两次测量的差乘余下行数，在物理像素取整，再受父约束限制。
计算像素时沿用上游 Float 精度，换回 DIP 和对齐内边距使用原始布局缩放值。这样在 130% 缩放下，16 DIP 行高的两行下限取整为 42 px，后续布局不会再进一像素。
Padding 位于段落外。整个文本的自然高度仍可超过所得下限；带样式内容的最小高度使用段落默认字体。

## 3. 已确认决定与已知差异

`MaterialTextBlock` 派生自原生 `TextBlock` 并参与最终测量，TimeInput 的提示通过 `MinLines=2` 保留两行。原生控件仍可直接使用 `MaterialText.Style`。文字与换行依赖实际字体及 Avalonia 文本引擎，完整 `AnnotatedString` 和 Compose 的逐字符 `TextLayoutResult` 读数仍有缺口。

## 4. 验证入口

`MaterialTextBlockTests` 覆盖布局和参数变化，`TimeInputPresentationTests` 覆盖实际时间输入提示。
`./tests/VisualParity/parity.ps1 self-test --family material-text-lines` 对照真实文本的外框、行数、限制高度与图像。

`material-text-lines` 的行数相同时，原生首尾行度量仍可与 Core 不同。Linux 上 `explicit` 使用 24 DIP 行高，三行下限在 Core 为 66.75 DIP，本地为 72 DIP。两端首尾行的 LineHeightStyle 裁剪尚未对齐。这与 `MinLines` 在分数缩放下换回 DIP 的取整是两个独立问题。

## 自动字号

固定 Foundation `TextAutoSize.kt` 以物理 Float 二分试排，向下对齐从最小字号起算的步长，再试上一步。Clip 以真实排版尺寸与剩余源字符判断溢出，末行省略读取 `HasCollapsed`。原生 `TextBlock.MeasureOverride` 处理继承字号、显式字号的 Run 和嵌入控件。关闭 AutoSize 后恢复底层字号或绑定，原生 `FontSize` 要求候选值大于零。

### 自定义选择策略

`TextAutoSize.Custom` 对应固定 `TextAutoSizeLayoutScope` 与 `MultiParagraphLayoutCache`。同步 `ref struct` 在当前控件的实际富文本上试排，可传入另一个最大宽高，返回可跨试排保留的独立度量。策略抛出或返回无效字号时，恢复之前的字体贡献并传播异常。

试排将 `TextFontSize` 的 DIP 或 em 按固定源码顺序转为物理像素；只有同单位的倒序边界才预先收拢。em 以本次搜索开始时的段落字号为基数。`FontSize` 使用属性元数据 coercion 保留局部值、样式、绑定和 ClearValue；仅继承或默认值时，使用可释放的动画优先级值并弱订阅继承父级。

`text-auto-size` 的省略场景会使两端策略选出不同字号。固定 Core 有时显示省略号却返回末行未省略，Avalonia 报告的 `HasCollapsed` 来自实际原生行。`text-layout-callback` 可分别核对换行、基线和最终布局。

## 最终布局通知

`Text.kt` 和 `TextAnnotatedStringNode.kt` 在最终测量完成时通知布局。`MaterialTextBlock` 以布局对象与最终尺寸去重，候选试排不会触发 `TextLayoutChanged`。同一约束与策略可复用最终字号；文本、约束或策略变化时重新选择。同步回调提供控件拥有的原生布局及可在后续测量后读取的独立度量。字符索引、字形和命中测试遵循 Avalonia 的布局语义。

## 内联链接

固定 AndroidX 与 Core 的 Material3 `Text.kt`、Foundation `TextLinkScope.kt` 在两端分别相同。
前者只为未提供样式的链接填入 primary 与下划线；后者使用最终可见文本范围的路径裁剪每个独立焦点目标，同一链接可跨多行。按压无涟漪。默认 URL 走平台服务，自定义点击回调接管激活。

`TextLink` 是原生 Span。TextBlock 安排嵌入控件时会清空自身可视子项，因此 `TextLinkHost` 将链接目标放在段落同级。宿主按 UTF-16 索引读 `TextLayout.HitTestTextRange`，裁剪并转换每段坐标。每个可见链接对应独立的键盘与自动化目标；换宽、换行和同尺寸文本替换时更新。省略、显式换行、空范围、RTL 与内边距均以最终排版为准。

默认下划线和颜色通过 MaterialTheme 作用于 Span。显式 ControlTheme 可按 focus、pointerover、pressed 顺序覆盖各自的属性。自动化以 Hyperlink 类型提供 Invoke，名称来自完整链接文字。URL 启动委托给 TopLevel.Launcher；实际操作系统应用启动与真实读屏器未做端到端验证。

`text-link` 用固定 Core 的 `Text(AnnotatedString)` 检查跨行命中、空隙、URL 回调及 press 样式。基线、行高和默认链接色的图像仍有差异。
