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
早期实现只支持原生静态 Inlines，未提供可点击的范围；本轮内联链接接入见下文。完整 Compose TextLayoutResult 的平台特定读数仍未移植。

## 4. 验证入口

`MaterialTextBlockTests` 覆盖布局和参数变化，`TimeInputPresentationTests` 覆盖实际时间输入提示。
`./tests/VisualParity/parity.ps1 self-test --family material-text-lines` 对照真实文本的外框、行数、限制高度与图像。

六个最小行数场景重复采集稳定，行数一致，外框与文字栅格仍有差异。显式 24 DIP 行高的三行下限为 Core 67.25 DIP、Avalonia 72 DIP；退回一行时分别为 19.25 与 24 DIP。首尾行的 LineHeightStyle 裁剪和后端字体度量尚未对齐。

## 自动字号

两个固定仓库的 Foundation TextAutoSize.kt 源文件相同。以物理 Float 值二分试排，向下对齐最小字号起算的步长，再试上一步。Clip 用真实排版宽高与未排入的源字符判断溢出，尾部省略使用末行 HasCollapsed。原生 TextBlock.MeasureOverride 处理继承字号、显式字号的 Run 和嵌入控件。字号通过可释放的动画优先级值参与继承；原有本地值或绑定可在关闭 AutoSize 后继续生效。当前提供 DIP 步长策略；原生 FontSize 明确拒绝零，构造参数采用相同约束。最初仅提供步长策略，因为试排入口还没有可供调用方使用的结果和生命周期约束。

`text-auto-size` 五例覆盖单行、两行、富文本、末行省略及最小字号溢出，每例含动态窄化和加宽。15 次采样均取得两端结果。31 项结构观测相同，14 项不同，15 张整图均不同。160 × 50 DIP 的省略用例中，Core 显示 33.75 DIP 的一行 “Material …”，其 isLineEllipsized 返回 false；Avalonia 为 18.75 DIP 的完整两行。保留两端真实的省略标志，未改写判断以获得相同字号。富文本另以手工枚举每个候选字号的完整原生布局验证选中字号；文本后端的换行和高度差异仍存在。

### 自定义选择策略

依据本轮新增 API 授权，在同一 AutoSize 属性上新增 TextAutoSize.Custom。固定两仓 TextAutoSize.kt、TextAutoSizeLayoutScope 和 MultiParagraphLayoutCache 是依据；固定版本的 performLayout 使用缓存所持有的当前文本。此处试排直接使用同一控件的实际富文本，允许传入单独的最大宽高。同步 ref struct 限制 scope 的生命周期，返回值仅保存独立度量，可以跨试排保留。原生 TextLayout 会在下一次测量时释放；不把它交给策略长期持有。策略抛出或返回无效字号时，恢复之前的有效字体贡献并传播异常。现有步长调用方式无需迁移。

本地以 DIP 提供尺寸和字号，试排返回外框、行数、布局宽高超限和末行 HasCollapsed。省略时原生行结果可已缩短至可用宽度，宽度和省略标志分别读取。早期两个字号边界及步长都以 DIP 表达，以便直接消费 Avalonia FontSize；因此此前缺少 Compose 的 em 尺寸。按本轮 API 迁移授权，三个参数改用可混合的 TextFontSize。固定 AndroidX 和 Core 的 TextAutoSize.kt、MultiParagraphLayoutCache.kt 对应文件逐字节相同。按固定源顺序将各项转为物理像素，同单位的倒序边界才预先收拢；混合单位原样进入搜索。试排中的 em 以本次搜索开始时的段落字号为基数，临时候选不会改变同一次搜索的基数。完整 AnnotatedString 和逐字符 TextLayoutResult 查询仍属缺口。

相对试排必须能观察到拟合字号下面的原始值。局部值、样式和绑定用 FontSize 的类型元数据做 coercion，外部写入与 ClearValue 仍经过原生属性系统。只有继承或默认字号时用可释放的动画优先级试排值，并弱订阅继承父级。相对字号的 4 个双端用例共 16 次采样，字号、行数、省略标志和试排读数相同。12 个新旧用例均重复稳定，整图仍超差；例如 em.step 的样式变更帧两端同为 30 DIP，差分集中于文字笔画。见 `20261129-161600-296aea32`。

text-auto-size 运行 20261128-204235-bda1c728 的 8 例共 24 个采样重复稳定，执行错误为零。三个新增策略场景的 9 张整图均超差。初始 160 DIP 单行省略场景中，Core 的末行省略标志为 false，策略选取 28 DIP，图中实际显示省略号；Avalonia 报告末行省略，策略选取 18 DIP，图中显示完整文案。两端按真实读数选择，原有基准和失败用例均保留。10 项文字布局与定字号测试通过。

## 最终布局通知

此前保留完整 TextLayoutResult 回调，是因为试排和原生布局对象的生命周期不同。依据本轮 API 授权和固定两仓 Text.kt、TextAnnotatedStringNode.kt，在最终测量完成后提供 TextLayoutChanged。相同原生布局与尺寸的重复测量跳过通知，自动字号的候选试排不会通知。同步事件提供由控件拥有的 TextLayout，另保存可跨测量访问的读数。该适配保留 Avalonia 自身的字符索引、字形和命中测试语义。

`text-layout-callback` 的换行、省略、最小行数、自动字号四例共 16 次采样。160→73 DIP 窄化后的自动字号回调均为第 2 次，报告 3 行，Core / Avalonia 的末行基线分别为 74 / 70.265625 DIP。原生字号试排会使父级重新测量，因此用当前受约束布局与策略复用最终字号，文本、约束或策略变化时重新选择。固定高度中的 MinLines 复用固定上游替换段落最小高度的规则。四组图像仍超差；73 DIP 的单行省略图分别显示“Material …”和“Materi…”。保留原始结果。

## 内联链接

固定 AndroidX 与 Core 的 Material3 `Text.kt`、Foundation `TextLinkScope.kt` 在两端分别相同。
前者只为未提供样式的链接填入 primary 与下划线；后者使用最终可见文本范围的路径裁剪每个独立焦点目标，同一链接可跨多行。按压无涟漪。默认 URL 走平台服务，自定义点击回调接管激活。

本轮依据新增 API 的授权引入 TextLink（原生 Span）和 TextLinkHost。原生 TextBlock 安排嵌入控件时会清空自身的可视子项，链接目标因此放在段落的同级。宿主以原生 UTF-16 索引读取 TextLayout.HitTestTextRange，逐段裁剪并换算坐标。链接内容与普通文字由同一个 TextBlock 排版。每个可见链接对应一个原生键盘和自动化目标，保留段落换宽和换行时的焦点；同尺寸内联文本变更也会更新目标。尾部字符/单词省略、显式换行、空范围、RTL 和段落内边距均使用最终布局。

默认下划线和颜色通过 MaterialTheme 作用于 Span。显式 ControlTheme 可按 focus、pointerover、pressed 顺序覆盖各自的属性。自动化以 Hyperlink 类型提供 Invoke，名称来自完整链接文字。URL 启动委托给 TopLevel.Launcher；实际操作系统应用启动与真实读屏器未做端到端验证。

`text-link` 使用固定 Core 的实际 Text(AnnotatedString)，记录行数与两个独立的操作计数。最终复跑 `text-link-verified` 的 4 例、42 次采样均稳定，126 项读数相等，42 张图像仍超差。多行用例中，点击首行及续行各激活一次，点击首行左侧空隙保持计数，URL 回调只触发一次。自定义按压样式两端均显示紫色；图片中行基线、行高和默认主题链接颜色仍有差异。未调整容差。
