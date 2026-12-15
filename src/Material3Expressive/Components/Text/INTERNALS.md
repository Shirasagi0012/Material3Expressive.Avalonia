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

`MaterialTextBlock` 派生自原生 `TextBlock` 并参与最终测量，TimeInput 的提示通过 `MinLines=2` 保留两行。原生控件仍可直接使用 `MaterialText.Style`。文字与换行依赖实际字体及 Avalonia 文本引擎。`AnnotatedString` 的样式、对象和链接由原生内联表示。字符、选区和光标的查询见下文。

### 文字渲染（本轮授权）

固定 Core 的 `SkikoText.nonAndroid.kt` 在桌面分支都选择 `FontSmoothing.AntiAlias`，`SkikoParagraphBuilder.nonAndroid.kt` 转换为灰度抗锯齿。原生默认值在 Windows raster 上会改变字形边缘。之前按钮自动标签、日期标题、月份与星期、时间分隔符和滚动数字分别设置，直接使用文字控件时还会遗漏。现在 `MaterialTextBlock` 构造时一次设置，调用方之后的设置可覆盖它。原生 TextBox 仍由编辑器决定。回退时应恢复原来调用方上的设置。旧入口的日期标题、表盘拖动和滚动数字 16 张对照图逐字节一致。

### 行距比例与裁剪（本轮授权）

[ParagraphLine](../../Foundation/Typography/ParagraphLine.cs) 统一普通文字、草稿段落与编辑器单行视口的计算。
固定 Core 的 `SkikoParagraphBuilder` 给未塑形的默认字体、实际塑形段和空行的公开度量分别用
取整自然高度、未取整高度和字号分配行距。布局合并前两者，行边界查询仍按塑形段求值。
当行高不大于字号时 `HeightMode.DISABLE_ALL` 保护两端的文字，但 `SkikoParagraph`
报告的行边缘仍只应用指定的裁剪。例见 `material-text-lines.style.small`。
固定桌面实现不读 `LineHeightStyle.mode`，保留实际使用的 `topRatio` 与 `trim`。
最小行数按两仓的 `MinLinesConstrainer` 以一行加多份两行与一行的差值计算。
1 倍 Roboto、16/24、居中且裁两边时一行 19、两行 44，三行下限为 69，三行文字本身为 68。
[定向测试](../../../../tests/Material3Expressive.Tests/LineHeightStyleTests.cs)同时覆盖内容高度、行框和同值行高下的策略切换。

### Windows 灰度边缘（本轮授权）

为区分排版和后端差异，先绕过 Compose 与 Avalonia，分别在固定 Skiko 0.152.0-alpha02
和 SkiaSharp 4.154.0 的 CPU 画布上直接绘制仓内 Roboto-Regular.ttf 的黑色 A。
字号 64 px，原点 (16,64)，96×96 的带透明通道的位图，背景 #E6E0E9，灰度抗锯齿，允许亚像素定位。
统计红色通道小于 230 的像素数及这些像素的 `230 - R` 之和。

| Hinting | Skiko | SkiaSharp |
| --- | --- | --- |
| Slight、Normal、Full | 678 个，134467 | 678 个，132508 |
| None | 670 个，131625 | 670 个，129325 |

两种 LinearMetrics 取值均复现。再检查 `state-text-field.dynamic.paragraphs.filled`
的 initial 样本，物理像素 [224,265) × [440,520) 中的 A 分别等于第一行两组读数。
因此保留后端的原生灰度。在控件中额外加粗或二次混色会改变其他底色、字号及不同平台的字形。
保留所有比较门限和长行的差异结果。只在升级后端或能独立配置灰度覆盖率时重跑此对照。
本结论不适用于换行、字形位置、字体不同、彩色字形或命中偏差。

### 字符串内容的默认标签（本轮授权）

[MaterialLabelPresenter](MaterialLabelPresenter.cs) 原位于 Button。Chip、Snackbar、浮动工具栏等已直接使用这一字符串回退，标签本身只需要 MaterialTextBlock 与 Avalonia 的模板查找。现在文字组件维护唯一实现。调用方继续决定文本角色、宽高约束、图标和槽位排列。

只有没有匹配模板且不识别访问键的字符串才获得自动标签。保留宿主提供的模板和 Control，数据回收时跟随 DataContext。软换行后段落占用给定宽度，硬换行仍取固有宽度。内部类型改名，主题键仍为 ContentPresenter，所有 PART 名称保持原样。
本轮授权修订启用布局取整、两轴居中的自动字符串标签。沿用原生的软换行宽度、内边距和边框，按 MaterialCenter 的物理像素规则安排文字。原生中点取偶在 384px 宽容器、255px 宽标签中把原点排在 64px，固定 Core 为 65px。自定义内容、模板和其他对齐保留 ContentPresenter 布局。依赖旧中点的应用可指定自定义 ContentTemplate。回退可按本提交反向迁移内部类型与模板引用，外部公开 API 不变。

## 4. 验证入口

`MaterialTextBlockTests` 覆盖布局和参数变化，`TimeInputPresentationTests` 覆盖实际时间输入提示。
`./tests/VisualParity/parity.ps1 self-test --family material-text-lines` 对照真实文本的外框、行数、限制高度与图像。

`material-text-lines` 的行数相同时，原生首尾行度量仍可与 Core 不同。Linux 上 `explicit` 使用 24 DIP 行高，三行下限在 Core 为 66.75 DIP，本地为 72 DIP。两端首尾行的 LineHeightStyle 裁剪尚未对齐。这与 `MinLines` 在分数缩放下换回 DIP 的取整是两个独立问题。

### 行高与命中（本轮授权）

原实现用 Avalonia 每行的整段行高估计下限，首尾行也各含完整行距。固定 Core 的 `SkikoParagraphBuilder.nonAndroid.kt` 与 `SkikoParagraph.nonAndroid.kt` 按行高样式分配上升部、下降部。默认 `Proportional / Trim.Both`，Material3 `tokens/TypographyTokens.kt` 的 `DefaultLineHeightStyle` 为 `Center / Trim.None`。行高不超过字号时，Core 强制使用外侧字体度量。按 `MaterialText.Style` 是否投影了当前行高区分角色样式和单独行高。`MaterialText.Style` 本身不继承。随行高一起投影的 `ProjectedLineHeight` 使用同一属性继承路径，因此父项提供排版、子项只改字重时也保留两端行距。撤销投影或重新挂载后即使行高值相同也会重新求取排版策略。独立样式如需精确保留桌面行为可用 [兼容开关](README.md#行距迁移本轮授权)。

[段落度量](MaterialTextBlock.Metrics.cs) 在原生分行和字体回退之后取同一字体的 Skia 度量。在居中且两端保留行距时，先从段落默认字体的自然行高（物理像素取整）分配上下间距，再与未取整的各字形段上升部、下降部分别取大。仅累计实际字形会漏掉整行都使用回退字体时的主字体下降部。每行在物理像素中独立取整，基线以 Float 交给布局回调。
固定 Skiko 的绘制原点以实际 ascent 取整，向布局报告的基线用取整行高减 descent。197.366px 的 Roboto Medium 返回 181.414px 而墨迹使用 182px。203.991px 的阿拉伯语数字返回 200.507px 而墨迹使用 200px。两处都保留实际差别。
普通文本和编辑器采用同一个 [回退字重解析器](../../Foundation/Typography/FallbackWeights.cs)。先让 Avalonia 决定脚本、分段、字体家族和文字方向。只有实际字形不合适时才依原始 UTF-16 区间重排。编辑器只传显示投影和已决定的样式范围，链接与复杂内联仍走原生富文本排版。

本轮授权用固定 Skiko 校验，Roboto 180px、行高 208px 的 `07` 为 208 / 167px（高度 / 基线），本机回退的 `٠٧` 为 220 / 179px。`scroll-field-number` 记录三种语言的实际布局，便于检查回退和反向动画。
首尾修整影响绘制、最终基线、试排、最小高度和多行链接区域。无省略时先按最大行数排版，再由控件裁剪，避免按原生高度丢失末行。有省略时用能容纳的行数换算回原生边界，末行策略见下节。固定高度与 `MinLines > 1` 同时存在时，按 `Placeable.apparentToRealOffset` 的整除偏移放置实际段落。显式非零 LineSpacing、内嵌控件、MVAR 和取不到原字体时沿用原生度量。未修改原生行对象或阈值。

固定 Skiko 直接排版 Roboto 16 / 24，在 1 倍缩放下一至四行分别为 19、43、67、91 像素，第四行基线 87。4 倍时对应 77、173、269、365 像素。两条旧的 72、78、102 断言继续校验原生模式，增加固定字体下的裁剪断言。`material-text-lines` 空、自然、显式、溢出、限高、RTL 的十二个样本在原容差内。布局回调的首末基线、行数和尺寸已对齐。不同平台字形回退、字形横向子像素覆盖与省略号形态不保证逐像素相同。

## 末行省略（本轮授权）

Avalonia 12.1.5 的 `TextLayout.CollapseForTruncation` 按原行宽强制给省略号腾位，在 MaxLines 上也会截短硬换行。固定桌面制品 `text-link.ellipsis` 在宽度 150 DIP 显示完整的 `Start read`，宽度 50 DIP 显示 `Start …`，三行的 `text-link.pointer` 末行为链接色的 `more…`。旧本地对应 `Start re…`、`Sta…` 和正文色的 `mor…`。

[ParagraphEllipsis](ParagraphEllipsis.cs) 只接管 Material 段落的 CharacterEllipsis。使用实际可用宽度，按源索引从末段向前，以最后可见段的属性塑形符号，按整簇截短。由原生 `CreateCollapsedRuns` 保留逻辑顺序并重新执行双向布局。字号试排、布局通知和链接命中读取同一结果，硬换行隐藏的后续文字仍计入高度溢出。保留原生行度量时走完整原生布局，回退可移除该策略与可见末行宽度的补计。字距、复杂混排及其他字体下的字形边缘不保证完全相同。

## 自动字号

固定 Foundation `TextAutoSize.kt` 以物理 Float 二分试排，向下对齐从最小字号起算的步长，再试上一步。Clip 以真实排版尺寸与剩余源字符判断溢出，末行省略读取 `HasCollapsed`。原生 `TextBlock.MeasureOverride` 处理继承字号、显式字号的 Run 和嵌入控件。关闭 AutoSize 后恢复底层字号或绑定，原生 `FontSize` 要求候选值大于零。

### 自定义选择策略

`TextAutoSize.Custom` 对应固定 `TextAutoSizeLayoutScope` 与 `MultiParagraphLayoutCache`。同步 `ref struct` 在当前控件的实际富文本上试排，可传入另一个最大宽高，返回可跨试排保留的独立度量。策略抛出或返回无效字号时，恢复之前的字体贡献并传播异常。

试排将 `TextFontSize` 的 DIP 或 em 按固定源码顺序转为物理像素；只有同单位的倒序边界才预先收拢。em 以本次搜索开始时的段落字号为基数。`FontSize` 使用属性元数据 coercion 保留局部值、样式、绑定和 ClearValue；仅继承或默认值时，使用可释放的动画优先级值并弱订阅继承父级。

本轮授权保留可见省略信息。固定 Core 的 `SkikoParagraph.nonAndroid.kt` 中 `isLineEllipsized(lineIndex) = false`，桌面试排即使已丢失文字也可能选最大字号。保留 Avalonia 原生行的 `HasCollapsed` 判断，既有自定义策略仍能为窄区域选择小字号。修正原生折叠行保留源长度时的漏报，按 `TextLayoutResult.didOverflowHeight` 将超过可显示行的内容计入溢出。旧策略若只关心横向越界可直接读 `DidOverflowWidth`。`text-auto-size.custom.ellipsis` 的三档溢出相同，窄处字号和末行省略标志仍有意不同。`text-layout-callback.ellipsis` 保留真实省略行。

## 最终布局通知

`Text.kt` 和 `TextAnnotatedStringNode.kt` 在最终测量完成时通知布局。`MaterialTextBlock` 以布局对象与最终尺寸去重，候选试排不会触发 `TextLayoutChanged`。同一约束与策略可复用最终字号；文本、约束或策略变化时重新选择。同步回调提供控件拥有的原生布局及可在后续测量后读取的独立度量。原生 `Layout` 保留 Avalonia 的布局语义。

### 字距与段落宽度（本轮授权）

原实现直接使用原生排版宽度和字形位置。日期输入的中文错误提示两端位置、尺寸、字体和文本均相同，中文和斜线却整体相差一像素。锁定的 [Skiko 构建配置](https://github.com/JetBrains/skiko/blob/v0.152.0-alpha02/skiko/gradle.properties#L13) 指向 Skia `m152-2ca5fe6a81`。[TextLine 构造](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/TextLine.cpp#L167-L173)为首个非连写片段保留半字距，[对齐处理](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/TextLine.cpp#L278-L301)在有剩余宽度时重算。固定参考制品中，Roboto 48 px、字距 1.6 px 的 `YYYY/MM/DD` 在宽 319 px 时行首为 0.8 px，再加一像素变为 0。

- [GlyphSpacing](../../Foundation/Typography/GlyphSpacing.cs) 同时供显示、测量、光标、选区及链接使用。保留 [Skia 的七种连写文字](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/Run.cpp#L189-L201)及[字距适用范围](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/ParagraphImpl.cpp#L459-L469)。原生接口只给出字符和双向层级，独立的空格字体段以同层相邻文字判断。混合标点、上下文连写及未安装字体的回退仍需按场景核对。
- Avalonia 12.1.5 的 `HarfBuzzTextShaper` 将间距加给每个字形，包含硬换行。需要修正时在独占的 `TextRunCache` 上先排不软换行的段落，在断行前更新 advance 及字形度量。最后一次排版保有自身的引用。缓存不跨控件、重排或文本版本共享。LF 不占宽度，CRLF 按参考给 CR 预留一个空格，两个源字符仍共同构成一次原生换行。单独 CR 沿用 Avalonia 的硬换行，避免改变桌面文本的分行与偏移。
- 固定 Core 的 `LayoutUtils.finalMaxWidth` 对浮点物理宽度向上取整。原生累计的 319.000000238 px 会进位或错误换行。仅在布局取整和分数字距下，把断行上界扩至仍落在同一个 Float 内的范围，318 px 的约束仍触发折行。测量通知直接使用最终段落尺寸，原生 `IsMeasureValid` 在进入测量前已置位，不能用它区分测量与排列。
- 验证见 `MaterialTextLayoutTests`、`material-text-lines.natural.*`、`material-text-lines.mixed.*` 和两组日期键入回放。需要回退时启用原生行度量或撤回本批的排版、回调和命中改动。嵌入控件与非零额外行距继续使用原生布局。

### 字符、选区和链接的范围（本轮授权）

固定两仓 `TextLayoutResult.kt` 的查询契约一致。桌面细节按 Core 的 `SkikoParagraph.nonAndroid.kt` 核对。[MaterialTextLayoutEventArgs](MaterialTextLayoutEventArgs.cs) 在最终测量中读取同一组段落度量，补上原生 TextBlock 在 Arrange 才设置的居中、起止和右对齐。原有接口只能取原生行，使用者还要手动把纵坐标转换到裁剪过行距的段落。现在实际行框按物理像素向下取整，文字框按字体段取升降部，选区和光标按行读取。链接沿用整行热区和外部居中偏移，统一截掉合成省略号与不可见行。

`GlyphCluster` 按逻辑顺序记录双向塑形后的坐标。`GraphemeBounds` 只在实际查询的行上展开字素。连字内按 UTF-8 字节数分别计算两侧缩进，如 16 DIP Roboto 的 `office`，首个 f 右界为 13.677083015，第 2 个 f 左界为 13.677083969。组合字符和代理对内部的选区只取完整字素，查询字符框则前探到下一个完整字素，找不到时退回最后一个。空格右边界按固定 Core 的处理取前词或空区间。Avalonia 的 Unicode 词边界与 ICU 词典分词仍可能不同。内联控件占用 U+FFFC 的一个位置。密码投影仅可用实际显示的字形和投影索引。

`text-layout-callback.dynamic.geometry*` 的换行、居中、显式行高、RTL、双向混排、组合字符及连字共 28 个样本。重复捕获稳定，布局读数全部相同。彩色 emoji 的编辑和空闲两帧有原生后端的像素差异，仍保留原门槛。回退可恢复 `TextLinkHost` 中的原生范围换算，应用改回在回调中直接读 `Layout`。

## 内联链接

固定 AndroidX 与 Core 的 Material3 `Text.kt`、Foundation `TextLinkScope.kt` 在两端分别相同。
前者只为未提供样式的链接填入 primary 与下划线；后者使用最终可见文本范围的路径裁剪每个独立焦点目标，同一链接可跨多行。按压无涟漪。默认 URL 走平台服务，自定义点击回调接管激活。

`TextLink` 是原生 Span。TextBlock 安排嵌入控件时会清空自身可视子项，因此 `TextLinkHost` 将链接目标放在段落同级。宿主按 UTF-16 索引读 `GetLinkBounds`，裁剪并转换每段坐标。每个可见链接对应独立的键盘与自动化目标；换宽、换行和同尺寸文本替换时更新。省略、显式换行、空范围、RTL 与内边距均以最终排版为准。

默认下划线和颜色通过 MaterialTheme 作用于 Span。显式 ControlTheme 可按 focus、pointerover、pressed 顺序覆盖各自的属性。自动化以 Hyperlink 类型提供 Invoke，名称来自完整链接文字。URL 启动委托给 TopLevel.Launcher；实际操作系统应用启动与真实读屏器未做端到端验证。

`text-link` 用固定 Core 的 `Text(AnnotatedString)` 检查跨行命中、空隙、URL 回调及 press 样式。使用相同的主色、字体和段落策略后，八组用例 76 个样本重复稳定，均在原容差内。

### 激活和原生焦点（本轮授权）

固定 Core 的 `ClickableNode` 在桌面按下时会请求焦点，AndroidX 共用代码没有这项桌面接入。`TextLinkScope.kt` 使用另一个节点 `combinedClickable`，实测指针点击后再 Tab 仍从首链接开始。原生 Button 会在按下时取焦。链接的私有目标仅拒绝 `IInputElement.Focus(NavigationMethod.Pointer)`，保留键盘和自动化焦点。已有键盘焦点不会因指针点击空白而丢失。回退可删除该接口重实现并恢复旧键处理。多键释放与取消见[共享规则](../../Foundation/Interaction/README.md#交错按键迁移本轮授权)。

### 显式主题与首次交互（本轮授权）

固定 Core 的 `BasicText.kt` 从 `TextLinkScope.applyAnnotators` 读取样式，`StyleAnnotation` 通过 DisposableEffect 注册。用 `text-link.dynamic.custom-{hover,keys,warm,first-press}` 区分输入和挂载。即使多送两次空帧，首次状态变化的当帧仍是基础色，下一帧采用当前状态，再次悬停则立即变色。

显式 `TextLink.Theme` 对应调用方提供的状态样式。首个状态通过所在动画作用域先完成注册，再在后续帧读取目标的最新状态，期间释放、隐藏或移除不会重放过时的交互。输入、焦点和点击仍走原生事件，隐式样式保持原有伪类更新时机。Avalonia 12.1.5 的 `StyledElement.OnControlThemeChanged` 会移除旧主题。Span 没有自己的 Measure，已挂载时显式应用新主题，清除后也重新解析隐式主题。回退可恢复同步更新及只在挂载前设置显式主题的用法。

### 连续下划线（本轮授权）

固定 Core `SkikoParagraphBuilder.toSkDecorationStyle` 明确关闭断线，Avalonia 12.1.5 的 `TextDecoration.Draw` 会对下划线按字形求交并绕开下伸部。标准实线在基线对齐的 Material 段落中使用原生塑形结果、背景、前景、笔宽及基线，连续画一次，避免叠加产生更深的半透明色。带自定义画笔、偏移、虚线或其他装饰的文字仍交给原生绘制。回退可恢复直接调用 `TextLine.Draw`。像素用例为 `MaterialUnderlineCrossesDescendersAndPaintsTheTranslucentLineOnce`。

### 字形阴影（本轮授权）

之前没有样式字段。整个控件的 Effect 会把内联图标和背景一并投影，不能表达 [SkParagraph 的逐行绘制顺序](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/TextLine.cpp#L175-L220)。
[GlyphDrawing](../../Foundation/Typography/GlyphDrawing.cs) 与正文共享位置和字形。先画行内背景，再画有偏移或模糊的阴影，最后绘制前景与装饰。原生行高也能单独使用阴影。编辑器只允许传入显示投影，选区先画，光标最后画。属性修改只更新绘制，已有布局保留。输入标签按固定 SpanStyle、Shadow 的插值过渡。

硬阴影走原生字形。模糊阴影在 Skia 窗口和即时画布按[参考遮罩参数](https://github.com/JetBrains/skia/blob/m152-2ca5fe6a81/modules/skparagraph/src/ParagraphPainterImpl.cpp#L41-L50)使用物理像素的 sigma，避免再乘一次变换。Avalonia 12.1.5 没有公开按行取得对齐偏移、单画装饰及用遮罩重绘字形的入口。升级时复核 TextLineImpl.GetBaselineOffset、TextDecoration.Draw 与 GlyphRunImpl 的构造和 GetTextBlob。合成命令独占字形编号和位置的快照，交接成功后由合成器释放，避免跨线程借用原生行和可编辑文本。普通 DrawingGroup 和非 Skia 后端仅能使用图层模糊，尤其在很小的标准差时会有区别，未作跨后端像素验证。

用锁定 Skiko 的 Windows 字体参数、仓内 Roboto Regular 24、白底黑色 Hi、红色阴影偏移 (48,3) 对照。布局原点 (10,12)，取横坐标 [45,120)、纵坐标 [0,70) 的蓝通道反值，按实际倍率逐行取样。
1 和 2 倍下，标准差 0.25、1、2、4 的八个遮罩 SHA-256 一致。2 倍 0.25 时，改用图层会把 870 个覆盖像素误画成 595 个。硬阴影两端分别为 165 和 595 个像素，外框相同，反值总和为 31611 对 30875、126588 对 124531，沿用上面的 Windows 灰度边缘决定。
`TextPaintTests` 还检查裁剪、内联背景、即时重绘与密码投影。移除 Shadow 及其行绘制接入可回退，调用方见[样式迁移](../../Foundation/Typography/README.md#字形阴影本轮授权)。
