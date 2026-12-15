# TextField 维护说明

使用方法见 [README.md](README.md)。本文记录上游对应、实现约束、已确认适配与验证边界；
通用移植要求见 [PORTING.md](../../../../docs/PORTING.md)，共享能力见
[ARCHITECTURE.md](../../../../docs/ARCHITECTURE.md)及[共享决定](../../../../docs/DECISIONS.md)。

内部 motion 输入以 null 表示尚未绑定；挂载、重挂或资源临时失效时不构造无效弹簧，恢复后提交当前目标。已有动画保留其已捕获规格，不以 Expressive 常量补齐配置。

## 上游与源码入口

固定版本以 [upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`；Core
`81dc27113bb08670ce8db88a70bdb2bff2328c06`。更新基线后需要重新核对，不能用浮动 HEAD 代替。
下列 Material3 文件位于 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`：

| 上游文件 / 关键符号 | 本地入口与职责 |
| --- | --- |
| [TextField.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/TextField.kt) / `TextField` | [TextField.axaml](TextField.axaml) 的 Filled 主题与原生编辑器模板 |
| [OutlinedTextField.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/OutlinedTextField.kt) / `OutlinedTextField` | 同一模板的 Outlined 主题与缺口布局 |
| [TextFieldDefaults.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/TextFieldDefaults.kt) / `TextFieldDefaults`、`OutlinedTextFieldDefaults` | [MaterialTextField.cs](MaterialTextField.cs) 的装饰配置，以及 [TextFieldTokenSource.cs](TextFieldTokenSource.cs) 的颜色来源 |
| [internal/TextFieldImpl.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/internal/TextFieldImpl.kt) / `CommonDecorationBox` | [TextFieldLayout.cs](TextFieldLayout.cs) 的三态、槽位动画、测量排列与绘制；[TextFieldLabelPresenter.cs](TextFieldLabelPresenter.cs) 的标签呈现 |
| `tokens/FilledTextFieldTokens.kt`、`tokens/OutlinedTextFieldTokens.kt` | [TextFieldTokenSource.cs](TextFieldTokenSource.cs)；排版/运动继续消费系统 Token |

与禁用行为有关的 Core 文件是
[foundation/text/ContextMenu.desktop.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/foundation/foundation/src/desktopMain/kotlin/androidx/compose/foundation/text/ContextMenu.desktop.kt)。
原生模板保留 Avalonia `TextBox.cs` 和 Fluent `TextBox.xaml` 的编辑器部件合约。

## 实现职责与约束

- 普通字段由原生 `TextBox`、主题和 `MaterialTextField` 附加属性组成。`StateTextField` 复用装饰模板，另由 `TextFieldState` 保存编辑状态。
- `TextFieldLayout` 统一计算单行编辑视口。装饰层接收焦点环的控件和交互源，输入控件决定何时连接与移除。
- `TextField.axaml` 保留 `PART_TextPresenter` / `PART_ScrollViewer`，原生控件继续管理选区、IME、撤销重做、剪贴板和滚动；修改模板时必须保留这一合约
- `TextFieldLayout` 在 attach 时连接 owner、presenter 与内容槽，并创建动画作用域；detach 时释放作用域、订阅和无障碍绑定
- `LeadingIcon` / `TrailingIcon` 及模板接入 Compose 的前后图标槽；任一新值非 null 时使用新槽，
  两者均 null 时回退到原生 `InnerLeftContent` / `InnerRightContent`，SecureTextField 共享同一规则
- **本轮授权的卸载顺序。** 原先监听所有槽的内容变化，释放图标时又同步触发
  `UpdateSlots`，导致旧模板继续占用控件。在动画退出时，交互图标甚至可能在父控件
  已脱离窗口后重新挂载。现在由 owner 单向提供两侧图标，在解除订阅、清空 owner 后
  再释放图标。普通模板切换、原生左右内容及图标回退无需迁移。自定义模板应在 owner
  上设置图标，避免覆写内部 presenter。回归见 `DetachingReleasesIconPresentersBeforeTheNextTemplate`。
- 图标 presenter 以 `IconSlotSize` 为下限，按子控件测得的 DesiredSize 居中排列。图标继承 `IconSize`，自定义按钮和图标可按显式尺寸撑大槽位。
- [TextFieldTransition](TextFieldTransition.cs) 根据聚焦、未聚焦空值、未聚焦非空值三态决定目标与占位符的过渡规格。字段和 ComboBox 分别判定焦点与内容。label / placeholder / affix 独立动画，目标在下一共享帧合并；不要用一个 opacity 或仅一张静态截图替代状态转换
- `TextFieldLayout.Interaction.cs` 对照固定 `FocusInteraction.collectIsFocusedAsState`、`FocusableNode` 和
  `TextFieldPressGestureFilter.kt`。共享 `MaterialInteractionSource` 的焦点列表以事件身份增删，
  内部 `TextFieldThemeDefaults.IsFocused` 同时驱动主题颜色和装饰动画；外部焦点不调用原生 Focus。
  换源取消旧 collector，结束本控件的旧 starts，保留 remembered boolean 到新源下一事件，不重放原生焦点。
  普通交互控制器的 hover/激活键及 ripple 不适用于编辑器，故模板内部只桥接原生焦点与按压，
  不拦截编辑、不接管捕获、不创建新公共交互框架；SecureTextField 共用此实现。
- 独立 `TextFieldContainer` 与原生字段共用 TextFieldContainerMotion、TextFieldDecoration 和 SurfaceOutline。
  两种命名主题提供各自的状态 Token；独立容器直接收集调用方的 focus 对，只有编辑器发布原生交互。
  自定义容器尺寸由父级提供，不引入编辑框的 280×56 最小尺寸、自动化编辑节点或标签缺口。
- 固定 `TextFieldDefaults.Container` 与 `OutlinedTextFieldDefaults.Container` 的两个宽度端点由
  MaterialTextField 附加属性提供，主题从 TextField Token 指定默认值。属性更新按重组阶段提交，
  Outlined 的零宽度保留 Foundation Border 的物理 hairline，负值及弹簧负向越界期间跳过描边。
- Filled 指示线单独保留 `IndicatorLineNode.trackFocusState` 的状态和即时动画注册；属性变化在下一共享帧
  合并后更新，对应重组中的 `IndicatorLineNode.update`，不把错误/主题变更提前为交互事件。宽度使用
  固定 FastSpatial 规格未指定 visibilityThreshold，保留 VectorizedSpringSpec 的 0.01 默认值，
  不套用 animateDpAsState 默认规格的 Dp 阈值。换源将 collector 的 focused 清零但不使绘制失效；新源非焦点事件不改变旧指示线。
  下一焦点状态变化或 enabled/error/颜色/规格变化才重新求目标；不能将它合并成标签的 remembered boolean。
  禁用使用 `animateTo(snap())` 的下一动画帧提交，不用立即 `SnapToAsync` 代替。
- Outlined 的 `animateBorderStrokeAsState` 禁用分支使用 `rememberUpdatedState`；重新启用时，
  颜色与宽度动画以当前目标初始化。这只作用于描边，不重建编辑器、不改变已确认的标签连续回落。
- 隐藏槽位不参与布局及辅助技术遍历。placeholder 同时检查原生 Text 与 PreeditText，不能遮住 IME 预编辑文本
- Inside / Cutout / Above 的测量与排列保留在内部布局，图标槽、图标旁 Padding 减量、affix 内距与辅助区都从模板读取。
- 缺口通过真实几何裁剪形成，额外水平留白为 4 DIP，透明容器也适用；`TextFieldDecoration` 只是内部绘制部件，不是公开替代控件
- Outlined 的描边复用现有内部 `SurfaceOutline`，按固定 `Border.kt` 对物理像素线宽取 ceil、
  处理小圆角及非对称内轮廓。
  描边节点排列在实际 ContainerBounds 内，不贡献 Padding；装饰层的真实缺口同时裁剪背景和描边。
- `MaterialTextField.Shape` 分别作用于背景和指示线。固定 `TextFieldDefaults.kt`
  的 `textFieldBackground` 保留原 outline FillRule；`IndicatorLineNode` 则先 `Path.addOutline`
  到默认 NonZero 路径，再与底部线宽矩形求交。这里分别缓存背景和指示线路径，不把偶奇孔洞
  误用于指示线。Rounded/Rectangle 描边仍走共享的专门分支，Generic 使用 `ShapePath`。
  工厂按实际 ContainerBounds、方向、密度求轮廓；物理路径抵消原生 RTL 镜像，visual-only 描边
  在显式 Shape 下同步装饰层方向，legacy CornerRadius 保留物理角语义。装饰裁剪包含路径的实际
  范围，避免截掉超出容器的路径边框/搜索焦点环，标签缺口仍然生效。原生编辑内容不裁剪，
  形状替换/修改只使绘制失效；detach 解除形状订阅。
  `SecureTextField` 复用同一容器。
- 无障碍名称/帮助文字以 Style 优先级投影到原生 Automation 属性，应用的显式值优先；owner 保留原生 Edit / IValueProvider peer，不声称构建了 Compose 的完整 semantics 树
- 共用排版通过 BodyLarge / BodySmall 聚合 Token；运动使用 FastSpatial / FastEffects / SlowEffects。共享能力的原因和限制引用相应文档，不在此复制决定

## 默认配置的数据流

TextFieldTokenSource 保存 Filled / Outlined 的颜色与形状基线，以及共享 TextField 的软最小尺寸、
两种 Padding、装饰槽位尺寸与间距和运动引用。主题将它们绑定到原生 TextBox 或内部 TextFieldLayout 的配置属性；
布局与动画只消费这些有效属性，不重新查询 motion Token 或使用 Expressive 备用规格。
运行中的动画值仍由模板局部 Animatable 持有，不写回公开颜色、Padding 或运动配置。

聚焦、错误与禁用样式只选择内部 TextFieldThemeDefaults 的颜色默认值，基础主题再以普通主题
优先级绑定 Background、Foreground、BorderBrush、PlaceholderForeground 和 CaretBrush。
这样普通应用 Style、Binding 与 LocalValue 均可覆盖，清除后恢复当前状态的默认值。
内部标签和其余槽位的颜色仍由主题直接提供给模板部件。

Padding 的主题 MultiBinding 按 Label 非 null 且位置为 Inside 选择 WithLabelContentPadding，
其他情况使用 ContentPadding；布局不再用 IsSet 自建默认值。软最小宽高仍是模板部件配置，
不是原生 MinWidth / MinHeight 的强约束；显式原生约束与受限父空间的原有处理不变。
图标槽、图标默认尺寸、内容和辅助区最小高度、辅助区/Above 标签 Padding、标签最小高度端点及图标旁/affix 间距均由共享 TextField Token 传入模板或内部布局属性；测量、排列继续使用原有补偿和插值公式。
ComboBox 的独立字段模板消费同一组适用的尺寸与间距，NumericUpDown 和 SecureTextField 继续继承 TextField 主题。
Compact 的内容与标签最小高度分别取 18、14 DIP，Inside 的上下留白各 3 DIP，其他字段各 6 DIP。布局仍按实际文字和图标高度取最大值。`FieldDensityTokenTests` 覆盖运行时切换、恢复、RTL 下放大字号及局部覆盖。

## 已确认的稀疏标签排版端点适配

标签先独立求出展开和浮起两个端点的有效排版，再插值。稀疏字段通过 [Typography](../../Foundation/Typography/README.md) 的 DefaultStyle 合并规则取得，属于 Avalonia 的稀疏输入适配。

模板为每个 TextBox 保留两个无内容的 ContentPresenter，与可见 Label 同级，分别通过
MaterialText.Style 消费 LargeTextStyle / SmallTextStyle。它们复用同一资源、主题、
字体缩放和父级内容环境；缺字段经共享投影与 Avalonia 原生属性优先级得到最终值。
每个部件只创建一次，挂载时订阅有效文字属性变化，分离时解除订阅；不逐帧创建端点。
两者固定 IsVisible=false，不测量、排列、命中或加入辅助技术遍历，不复制标签内容。

动画只读取这些独立端点，绝不从正在变化的 Label 属性反读缺字段，避免把上一帧当作下一帧起点。
插值结果仍作为可见 Label 的 DefaultStyle；其原生局部值、绑定和控件自身后续普通 Style
保持共享投影优先级，清除覆盖后立即恢复当前进度对应值。完整 BodyLarge/BodySmall 的默认
16→12 字号、24→16 行高等插值不变，坐标过冲与尺寸进度限制也不变。

FontFamily、FontStyle（包括 Italic）、FontFeatures、LineHeightStyle 和 TextAlignment 按固定上游的离散插值规则，
在进度小于 0.5 时使用展开端，否则使用浮起端，确保动画到达两个完整的有效端点；依据分别为
[SpanStyle.lerp](https://github.com/androidx/androidx/blob/ac6d2ce3d991b07d9b981d616bddc6d3ab461eab/compose/ui/ui-text/src/commonMain/kotlin/androidx/compose/ui/text/SpanStyle.kt#L732-L757)和
[ParagraphStyle.lerp](https://github.com/androidx/androidx/blob/ac6d2ce3d991b07d9b981d616bddc6d3ab461eab/compose/ui/ui-text/src/commonMain/kotlin/androidx/compose/ui/text/ParagraphStyle.kt#L435-L439)。
本地 TextStyle 的 FontStretch 是 Avalonia 扩展，固定 Compose 没有同名字段；按已确认的
完整端点适配采用同一离散边界，不将它映射为 Compose 的其他字体或变换字段。
原生属性覆盖及清除恢复对这些离散字段同样有效。

例如仅把 BodySmall.Style 设为 FontWeight=Bold 时，未指定字号来自该模板位置的有效环境，
浮起状态未必缩小。stock 主题中 TextBox 的有效原生字体会经其 DefaultStyle 内容环境传递，
因此其 FontSize=20 可填补这一稀疏端点；完整 BodyLarge 显式提供字号时仍保留自身 16。
这不是所有稀疏 Style 都直接继承任意祖先 FontSize 的保证；显式 Style、局部资源与原生覆盖
仍按共享协议和 Avalonia 的实际属性路径决定。

LineHeight=NaN 保留 Avalonia 的显式自动行高，不能参与数值线性插值。一端或两端为自动时，
按固定上游 ParagraphStyle.lerp → SpanStyle.lerpTextUnitInheritable 的离散边界，在进度小于
0.5 时选择展开端，否则选择浮起端；两端有限时仍线性插值。无穷行高属于无效配置，
不视为自动：保留最近一次合法的字体与行高度量，输入恢复后按当前进度重新投影。
前景色仍更新到 DefaultStyle 内容环境，使字符串及显式 TextBlock 继续跟随焦点、错误等状态颜色；
仅更新 presenter 的原生 Foreground 无法替代这一步，内容自身的排版投影可能覆盖原生颜色继承。

几何保留上游 TextFieldImpl.minimizedLabelHalfHeight 的独立职责：Inside 高度预留、
多行标签起点和 Cutout 顶部留白消费同一浮起端点的有效有限行高，避免稀疏端点与几何各用一套缺省值。
自动行高没有可直接用于该几何的数值，因此由模板单独绑定 BodySmall.LineHeight 标量，
对应上游 TypeScaleTokens.BodySmallLineHeight 回退；此值跟随资源/字体缩放，不写回动画端点。
该标量未就绪、非有限或为负数时，几何暂不预留这项额外空间（0），恢复后自动更新；
无穷端点本身也不套用自动行高的回退。不估算平台字体度量。
固定 24→16 的标签 MinHeight 则对应上游 MinTextLineHeight / MinFocusedLabelLineHeight，
是独立的最小布局空间，继续保留；不能据此推断文字的实际行高。

## 已确认的原生编辑边界

普通 `TextBox` 的附加属性和模板部件采用以下编辑边界。[维护者确认记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/df8656750b2ac03d29ecfd3d81949bfadedcffdf/src/Material3Expressive/Components/TextField/README.md)

1. 辅助文字留在 TextBox 模板内，点击可能聚焦编辑器并移动光标，不另建输入边界
2. 替换 Theme 重新套用原生模板，保留文本和选区但丢失撤销历史；Fluent 对照也复现。普通明暗资源更新保持编辑器/模板身份
3. 普通字段将编辑状态、选区、IME、剪贴板和撤销重做交给原生 `TextBox`。`StateTextField` 的事务及跨视图历史由 `EditingState` 持有。
4. 禁用时保留 AndroidX 公共装饰的连续回落动画。固定 Core 桌面旧 context-menu 分支在 `enabled=false` 时直接调用 content，重建装饰并使标签、placeholder、affix 复位；维护者在双端比较后明确选择连续动画。原生编辑器不因此重新应用模板

相应可重复检查见 [TextFieldTests.cs](../../../../tests/Material3Expressive.Tests/TextFieldTests.cs)：
`SupportingTextInsideTemplateParticipatesInNativeEditorHitTesting`、
`DecorationAnimatesAndThemeReplacementPreservesTextButLosesNativeUndoHistory`、
`PlainNativeTextBoxAlsoLosesUndoHistoryWhenReplacingTheme`、
`DisableKeepsContinuousDecorationAndDynamicSlotsTrackNativeContent`。

## 已确认的标签过冲与自动高度适配

保留标签坐标的弹簧过冲，将排版、测量与 outline 缺口尺寸的
插值进度限制在 `[0, 1]`。原始动画值及速度不变；坐标继续消费原始进度，字号、行高、字距等不外推。
此项改变上游过冲时的尺寸行为，属于有意适配，不是与未修改 Compose 完全一致的声明。

这样可以避免空字段在失焦回落途中仅因字号外推而增高。两个后端的空编辑行本身存在度量差异。

本轮授权下将坐标取整与测量分开。标签容器和内部内容各自居中、取整，编辑器、前后缀和占位符使用同一过冲坐标。
`dynamic.focus.*` 的 160000 µs 样本已对齐。内容真正变化时仍重新测量，不冻结布局，不保证任意自定义内容恒高。
回归入口为 `EmptyBlurKeepsAutoHeightWhileLabelPositionOvershoots` 和
`BlurRefocusPreservesContentDrivenSizeAndTypographyBounds`。

### 编辑行的物理宽度（本轮授权）

此前委托原生编辑器换行，以保证 IME、指针和选区共用一份 TextLayout。Avalonia 12.1.5 的
TextPresenter.ArrangeOverride 在约束宽度变化时向上取整到 DIP。4 倍缩放下，
119.75 DIP 的 RTL 编辑区因此把文字和光标排到了 120 DIP。
SecureTextPresenter 仅在最终宽度为非整 DIP 且不同于当前段落约束时，先用原生 MeasureOverride
为最终宽度创建同一份段落。原生 ArrangeOverride 复用其布局，额外的 Arrange 通知不再重建段落。
版本升级如已按物理宽度排版，可删除该重写并复跑 FractionalEditorWidth 和 date-input-layout.dynamic.rtl。
该处理也适用于使用 Material 主题的普通 TextBox 和密码输入框。

### 字符串槽与回退字体（本轮授权）

原先依赖原生 ContentPresenter 自动创建 TextBlock，便于复用应用模板，却让同一个 BodySmall
在日期标签和错误提示中比固定 Core 高绘一个物理像素。通过现有 MaterialLabelPresenter
为五个文本槽选择回退模板。显式模板、祖先数据模板、控件及编辑器本身沿用原有路径。
需要回退时可在单槽内传原生 TextBlock，无须移除整个主题。

TextFieldImpl.kt 的 calculateHeight 在 Inside 聚焦端取最小化行高与实际标签高度的较大者。
锁定的 Skiko 使用 Roboto 12、行高 16、居中且不裁剪时，本机 1 倍下 `姓名` 高 17，`Name` 高 16。
在 `text-field.dynamic.auto-blur.cjk.false` 的 4 倍实测中，聚焦高度 78、稳定失焦高度 77.75 DIP，
两端一致。Cutout 两端均为 85.75。两例的 928–1008 ms 各有四帧仅在参考端因过冲增高。
旧断言假定所有字体在聚焦端都恰好为 16，现分别检查字体增量和每一帧的后续控件坐标。
固定字号拉丁文字、全部过冲帧及 Cutout 仍要求高度恒定。

## 尚未实现与未经验证

可保存的字符和段落样式见下文。固定 Foundation 的任意标注入口 `addAnnotation` 是内部接口，当前没有公开对应物。软键盘和辅助技术按 Avalonia 可用的平台接口接入，桌面单行键盘动作见下文。

**已观察到但未消除的差异**

- `OutputTransformation` 的样式只覆盖代理对的一半时，固定 Core 在指定坐标点击再删除会留下孤立的高代理单元。本地有意保留完整标量。多个标记共享来源索引时，已修复能匹配字形与位置的情况。具体差异见[簇内着色和标量边界](#簇内着色和标量边界本轮授权)。
- `text-field-source` 真实指针时间线中，原生 TextBox 在 Press 时聚焦，固定 Core 新版字段在 Release 后聚焦；
  保留已确认的原生编辑职责，不延迟或伪造 Focus 事件。外部 Focus 在新版 Core 还会显示 caret，本地仅驱动装饰；
  caret 由原生真实焦点控制。这些截图如实保留，不隐藏光标或将原生编辑边界说成逐像素等价。
- 活动按压换源时，本地按 `TextFieldPressGestureFilter` 的旧值重载规则取消旧 Press；新版 Core
  `TextFieldDecoratorModifierNode` 重启 pointerInput 后没有发布该 Cancel。
- 原生空编辑行的度量会改变自然高度。`dynamic.reverse.*` 中，即使槽位几何相同，标签进度仍可有浮点尾差。

**未经验证：** 真实 Windows IME 候选窗、系统剪贴板、触控与屏幕阅读器桌面验收。Headless IME 测试覆盖客户端合约。

普通字段的 `PasswordChar` / `RevealPassword` 使用原生密码显示逻辑。密码专用输入和导出保护见 [SecureTextField](../SecureTextField/README.md)。

## 验证入口

从仓库根目录执行；双端环境与报告阅读方式见 [VisualParity](../../../../tests/VisualParity/README.md)。

```powershell
dotnet run --project src/Material3Expressive.Catalog -- --text-fields
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~TextFieldTests
./tests/VisualParity/parity.ps1 prepare-reference --family text-field
./tests/VisualParity/parity.ps1 run --family text-field
./tests/VisualParity/parity.ps1 self-test --family text-field
```

- [原生编辑与生命周期测试](../../../../tests/Material3Expressive.Tests/TextFieldTests.cs)：主题、错误/禁用优先级、内容槽、IME 客户端、选区/撤销、主题替换、自动高度、反向与 detach
- `TextFieldInteractionTests` 检查四种普通/安全主题、身份配对、重叠焦点、源替换及同步重入、
  按压取消、编辑按键、卸载重挂与 Filled 指示线的独立换源语义。
- `TextFieldSourceCases.cs` / `.kt` 的 `text-field-source` 族有 38 个时间线：20 个新状态重载、18 个旧值重载。
  读取实际事件配对和槽几何；新状态重载另读标签进度，旧重载不伪造未提供的内部进度。
- `TextFieldContainerCases.cs` / `.kt` 独立比较实际 Container 的全图，不含标签或编辑光标；
  覆盖聚焦、反向、错误、禁用、换源、明暗和慢弹簧，以及 Outlined 直角、极小/非对称圆角。
  Filled 的慢弹簧反向行为另有测试确认保留速度；Outlined 的 animateAsState 按固定上游
  `restartAnimation` 先取消旧 job，不擅自套用 Filled 的中断语义。
- [稀疏排版属性与模板测试](../../../../tests/Material3Expressive.Tests/TextFieldTypographyTests.cs)：未测量的真实模板覆盖完整/稀疏端点、资源/主题/字体缩放、原生覆盖及移除、重挂与动画输出隔离；不验证字形或文字像素
- [Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/TextFieldCases.cs)与 [Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/TextFieldCases.kt)：Filled / Outlined、三种标签位置、最小化、RTL、错误/禁用/明暗/约束和动态中断
- 自动尺寸用例保留真实空编辑行；几何内容通过正式槽位传入，窄宽度采用与 Compose `Modifier.size` 同义的受约束首选尺寸
- 聚焦动态主采样读取槽位几何与标签进度，不对未虚拟化的原生 caret blink 做常规截图；其他适用场景保留原图

`StateTextFieldTests`、`OutputTransformationRenderingTests`、`OutputClusterForegroundTests` 和 `OutputSelectionForegroundTests` 覆盖事务、选区、回退字体与字形簇着色。双端 `state-text-field`（含 `styled-output` 场景）、`text-field-history` 和 `text-field-lines` 分别对照源与显示文本、状态历史和行模式。

ExposedDropdownMenuBox 在其可聚焦弹层存活期间保留 primary 字段的既有 FocusInteraction，
以对应 Core 独立 popup focus owner。普通文本框不启用该标记；范围和清理见 [DECISIONS §28](../../../../docs/DECISIONS.md#28-exposeddropdownmenu-的字段焦点与同窗口弹层)。

`TextFieldShapeTests` 与双端 `text-field-shape` 覆盖编辑器身份、逻辑角、动态轮廓、缺口及订阅生命周期。

### 独立 indicatorLine

固定 TextFieldDefaults.indicatorLine 委托 IndicatorLineNode，在 drawContent 后叠加与容器形状相交的底线。TextFieldIndicatorLine 用内容 presenter 和不参与命中、透明背景的 Filled TextFieldContainer 实现相同顺序，直接复用收集器、宽度与颜色动画和绘制。IsIndicatorEnabled 传给装饰图层，保留内容自身的输入与可用状态。双端 text-field-indicator-line 以不透明子内容验证绘制顺序、非对称圆角、焦点反向、零宽、错误、禁用、主题切换与替换交互源。

固定 CommonDecorationBox 暴露的 TextFieldLabelScope 从现有 labelProgress 状态读取原始 Float。模板仅向标签 presenter 写入继承属性 LabelMinimizedProgress，数据上下文仍是调用方传入的标签对象。没有标签时和作用域外的默认值为 1；解除模板连接时清除旧值。双端 text-field-label-scope 将公开值用于标签图形宽度，覆盖三种位置、重叠焦点、反向和源替换。普通字段用例也从标签内容读取该属性。

本轮授权下按 `TextFieldImpl.kt` 的 `updateTransition(inputState)` 让标签、占位符和前后缀共享相位。
原先三个独立的 Animatable 在到达端点时没有保留中断过渡中延迟子动画的终点速度，下一次失焦的曲线随之偏离。
`text-field-label-scope.{inside,cutout}.reverse` 的 30 个样本中，进度、槽位与事件已对齐。
外部焦点事件只改变装饰，真实键盘焦点才在 Avalonia 编辑器中画光标。保留该输入边界，因此部分图像仍有差异。
原生聚焦和反向四例的 42 个样本完整相同。无调用方迁移，若需恢复旧中断曲线可单独回退本次布局改动。

## 单行编辑视口（本轮授权）

固定 AndroidX 与 Core 的 `TextFieldTextLayoutModifier.kt` 用实际首行 `getLineBottom(0)` 防止单行字形裁切。Core 的 `SkikoParagraph.nonAndroid.kt` 取基线与下降部之和并向下取整。
原先仅搜索框按这个值保留高度，普通、状态和安全字段都按原生行高。相同字体、字号和行限制下的空编辑器因此少了一段下降部。

[首行测量](SecureTextPresenter.Measure.cs) 直接读取排版后的转换结果或包含预编辑的原生输入。空行按 `SkikoParagraphBuilder.emptyLineMetrics` 使用字体下降部，加上行高与字号差的一半。非空、无空白、同一字型的单个字形段按 SkParagraph 单段路径合并已取整的段落度量与未取整的字形段度量。此处只处理角色行高下的单段快速路径。混排、带空白、多段、多行、无法读取字体数据或含 MVAR 的字体在这条路径中保留原生度量。独立行高的编辑器见下节。
**本轮授权修正裁剪。** 先前由外层装饰在原生测量后修正槽高，未改变实际裁剪框。4 倍缩放下阿拉伯文遮蔽的自然段高 85 px，首行下缘只有 84 px。24 DIP 最小槽高又把裁剪推到了 96 px。现在呈现器保留排版段落，只用首行下缘作为测量高度。[单行视口](TextFieldViewport.cs) 在槽内按物理像素对齐，默认居中，显式上下对齐和拉伸仍生效。
Avalonia 12.1.5 的 TextBox.MeasureOverride 每次测量都按虚拟行设置 PART_ScrollViewer 的最小和最大高度。单行且不换行时忽略这两个内部约束，外层最小槽和父级紧约束照常生效。改变换行、行数或回车策略会重新求值。多行保留原生上下限。安全限制与状态式输入共用 [TextFieldLineLimits](TextFieldLineLimits.cs)，安全模式使用临时值并在退出时恢复绑定。回退可撤销此批，恢复装饰层高度修正和安全模式独立的属性列表，会重现短行过度绘制。

固定 Core 另以 `LocalDensity provides Density(1f)` 测量 Roboto BodyLarge、默认留白和水平约束。单行填充框与无标签描边框的空值为 280×57，显示数字 5 为 280×56。带 Cutout 标签的描边框另加 8 DIP。旧测试把 56 DIP 最小值当作空行自然高度，或把有值数字框与空文本框比较。本轮按上述实测分别断言，仍比较相同输入的边缘及内部像素。
双端 `text-field.static.roboto-{empty,value}.*` 在统一的 4× 宿主中复查两种内容。原始 `static.empty.*` 继续使用各端默认字体，行高差保留。

### 独立行高与编辑行（本轮授权）

固定 Core 的 `SkikoParagraph` 区分带角色的 `TextStyle.copy` 与独立 `TextStyle`。后者采用 Proportional 和 Trim.Both。此前 `TextPresenter` 无论角色如何都保留完整行高。普通文本和编辑器现在共用 [ParagraphLine](../../Foundation/Typography/ParagraphLine.cs)，从实际塑形段计算首末行、绘制基线和查询基线。

使用 Material 模板的状态式和安全字段在没有投影行高、具有有效显式行高时采用独立度量。复制已有角色并改字号或行高时仍有投影，保留角色的行距策略。单行槽采用实际首行下边缘。显式 LineHeightStyle 优先于角色选择，草稿段落可覆盖。固定 `TextFieldImpl.kt` 的 `heightIn(min = MinTextLineHeight).wrapContentHeight()` 以物理像素向正方向取半，作用于实际的布局位置。合成滚动的绘制和命中随之移动。普通原生 TextBox 的行布局仍归 Avalonia。本轮授权将使用 Material 编辑行的选择收回到编辑器初始化方法 `MaterialTextField.SetEditorTextOptions`。状态式、安全字段与 [TimeInput 的内置编辑器](../TimePicker/INTERNALS.md) 显式启用。仅有原生主题不会改变输入、选区或光标的绘制路径。

Avalonia 12.1.5 的 `TextPresenter` 同时读取 `TextLayout._metrics` 和各行。仅改绘制会使光标、IME、拖选和求交错位。[EditorTextLine](EditorTextLine.cs) 在布局发布前同步段落 Height、Baseline、TextLine 和 TextBounds。私有嵌套类型无法用 by-ref UnsafeAccessorType 返回，缓存字段信息只用来取得该引用。升级 Avalonia 时重验 `StandaloneStyleTrimsTheLayoutSelectionAndCaretTogether`、`TextFieldEditingPaintTests` 与双端 `state-text-field.dynamic.styled-draft.*`。验证覆盖 Windows 的 .NET 10 JIT，裁剪及 NativeAOT 需另验。

## 单行键盘动作

固定 AndroidX/Core 的 TextField.kt 与 OutlinedTextField.kt 逐文件相同，两个状态式入口均向 BasicTextField 转发 onKeyboardAction。沿用桌面单行 NEW_LINE、默认动作和替代处理器规则，见 [安全输入框](../SecureTextField/INTERNALS.md#桌面-enter-提交)。Material 主题的真实模板在其原生 TextBox 上订阅/解除冒泡 KeyDown；只接收来源为编辑器且尚未消费的事件。SecureTextField 复用同一处理函数，在自身原生按键覆写中调用一次。模板替换与卸载清理订阅。

使用过独立安全字段事件的调用方，以 `MaterialTextField.SetKeyboardActionHandler(field, handler)` 替代 `SecureTextField.KeyboardActionRequested`。传 null 可清除处理器。

`text-field-keyboard-action` 检查单行处理器、默认导航和父级按键。普通多行 TextBox 的原生 Windows 换行占两个 UTF-16 单元，Core 占一个。

## 状态式字段与缓冲区

固定两仓的 `TextField.kt`、`OutlinedTextField.kt` 将同一 Foundation `TextFieldState` 传给 `BasicTextField`。`StateTextField` 继承 `TextBox`，键盘、指针、粘贴与 IME 仍由原生编辑器处理。状态持有已提交的文本和定向 UTF-16 选区，允许多个编辑器共享草稿。

`Edit` 在临时缓冲区用固定 `adjustTextRange` 处理重叠替换、反向选区和越界端点。整组成功后才发布文本与选区。回调异常或嵌套编辑保留原值。原生输入处理完成后提交最终端点，替换状态时解除旧的弱订阅。

### 输入转换与原生编辑路径

固定两仓 Foundation `text/input/InputTransformation.kt`、`TextFieldBuffer.kt` 与 `TextFieldState.kt` 在相关路径一致。ByValue 保留返回原对象与返回提案对象的区别，其他值按最长公共前后缀更新受影响范围。多个规则按序修改同一缓冲区，已有值和程序化 Edit 跳过转换。原生 TextBox.MaxLength 继续保留它自身的截断语义。

`TextFieldInputTransformation.MaxLengthReject` 按 UTF-16 单元检查提案，超长时用 `RevertAllChanges` 恢复文本与定向选区。`MaxLength` 保留同样的拒绝行为。`MaxLengthTrim` 按 `MaxLengthFilterTrim` 倒序访问当前变更区间，从每段末尾删除超出的新增内容，跳过纯删除。仍超限时才裁剪整个缓冲区的尾部。所有删除都经过 `TextFieldBuffer.Delete`，后续转换、选区和撤销读取同一组更新后的范围。

文本输入、原生剪切和粘贴、指针和按键选区、自动化 SetValue 接入此路径。原生键盘删除先由 TextBox 求出字符边界；同步纠正提案时保留撤销历史。采用项目固定 Avalonia 12.1.5 的 SanitizeInputText、SetTextFromEdit、SetTextFromInternalSynchronization 和 SnapshotUndoRedo，由测试约束这些内部方法入口。在 UTF-16 编辑状态中不暴露平台预编辑样式。

### 最大长度语义（本轮授权）

固定两仓 `InputTransformation.kt` 的 `MaxLengthFilter.applySemantics` 写入整数长度。组合时先执行第一条，再执行第二条，保留最后声明的值。语义不会反过来修改过滤行为。
固定 Avalonia 12.1.5 的 TextBoxAutomationPeer 提供可编辑值和帮助内容，没有对应的整数长度通道。
由共用的 InputTransformation 属性向主题发布数值。默认帮助在字符串辅助内容或错误之后加上长度提示，保留应用设置的优先级。原生 MaxLength 同时启用时，帮助提示使用较小值。
[本地措辞](TextFieldAutomation.json) 属于 Avalonia 接入，缺少该语言时按 MaterialTranslations 回退到英语，不参加 Core 材料字符串同步。
普通状态、搜索和安全框共用默认帮助及属性变更通知。旧版宿主可自行设置 AutomationProperties.HelpText。
`state-text-field.dynamic.{filled,outlined}.filter.roboto` 的 28 个双端样本含上限 4、移除后未设置（探针用 -1 表示）。
[本地检查](../../../../tests/Material3Expressive.Tests/TextFieldLimitSemanticsTests.cs) 覆盖叠加顺序、0、校验、覆盖、移除和 Value 隔离。真实屏幕阅读器的播报仍待设备验证。

### 纯文本拖入（本轮授权）

固定 AndroidX 的 `TextFieldDecoratorModifier.kt` 配合 Android 平台节点接收文本，移动时选择光标，放下时先结束拖入交互再提交用户输入。
固定 Core 的 `TextFieldDragAndDropNode.skiko.kt` 中 `shouldStartDragAndDrop` 和 `onDrop` 都返回 false。
[接收端](StateTextField.Drop.cs) 默认保留桌面行为。启用后仅接收声明支持 Copy 和 DataFormat.Text 的输入，沿用 Avalonia 命中、输出偏移、用户过滤、撤销与会话版本。
没有移动事件时也按最终坐标定位，定位被拒绝时保留原有选区。未接入附件、文件、富文本及向外拖出。
`DragAndDropEnter` 与 `DragAndDropExit` 独立于按下拖动和鼠标悬停，退出引用原令牌。回退可关闭入口并保留宿主的原生接收器。
[原始事件回归](../../../../tests/Material3Expressive.Tests/TextFieldDropTests.cs) 经无头窗口的命中树和 DragDropDevice。
第三方程序的系统拖入仍需在对应桌面环境用非敏感样例复验。

本轮授权统一普通框与密码框的状态同步。原先普通框在过滤后重新取得 `EditingState`，`TextChanging` 中的嵌套应用也会过早恢复写回。换源或原状态被应用更新时，针对旧值的提案可能写进最新草稿，甚至覆盖反向选区。[TextFieldEditSession](TextFieldEditSession.cs) 跟踪嵌套和修订号。应用更新优先，直到最外层原生编辑退出才同步最终值，过期的过滤结果、输入和剪贴板读取都不写回。两种编辑器仍分别管理输入策略及其与原生撤销的关系。回归见 `TextFieldStateSwitchTests`。回退时避免在同步编辑回调里换源，先结束编辑或换用新编辑器。

本轮授权修订了普通状态框的输入法生命周期。固定两仓 `BasicTextField.kt` 按 state 记住转换状态。Avalonia 12.1.5 的 `TextBoxTextInputMethodClient.SurroundingText` 直接读取此刻的父控件。原适配器按编辑器复用，启用保护后之前的客户端仍能读取新草稿。现在换源、切换保护和卸载都解除适配器并清掉预编辑。已发放的旧客户端返回空文字、空选区，停止转发写入和菜单动作。输入会话的实机约束见上文，适配器回归见 `TextFieldClientTests`。

文本输入、原生剪切和粘贴、指针和按键选区、自动化 SetValue 接入此路径。原生键盘删除先由 TextBox 求出字符边界；同步纠正提案时保留撤销历史。采用项目固定 Avalonia 12.1.5 的 SanitizeInputText、SetTextFromEdit、SetTextFromInternalSynchronization 和 SnapshotUndoRedo，由测试约束这些内部方法入口。在 UTF-16 编辑状态中不暴露平台预编辑样式。拖放文本尚未完成对照。两种长度规则的 `maxTextLength` 语义尚未接入，原生 `IValueProvider` 没有同义字段。直接设置 `TextBox.MaxLength` 会在输入转换前截断内容，改变整次拒绝和规则组合的结果。

`EditingState` 与 `SearchBarInputField.State` 可独立替换，分别控制查询草稿与搜索展开。`state-text-field` 的 filter 场景覆盖整次拒绝、程序化编辑绕过和动态移除规则。filter-trim 以单笔文本提交覆盖反向选区替换、中部插入和原文超限。`StateTextFieldTests` 另测多段变更、粘贴和撤销。

### 多段编辑的范围

固定两仓的 Foundation 内部 ChangeTracker.kt 完全相同。TextFieldChanges 在每次 Replace 前将相邻或重叠的片段合并，并将后续片段的当前位置平移，原文范围保留在事务开始时的坐标系。正向遍历每一步重新读取项数，倒序按固定实现从末项向前。RevertAllChanges 清空记录。原生退格对重复字符优先使用删除后真实的插入符定位，避免仅按文本公共前缀把删除记到末尾。

### 跨视图的撤销与重做

固定 Foundation `TextUndoManager`、`TextUndoOperation` 和 `UndoManager` 由状态持有共享历史。状态式控件、`EditingState` 和快捷键操作同一历史。基类非虚方法的调用限制见[用法](README.md#撤销和重做)。

记录保留一个待合并操作，已入栈容量 100；第一次撤销前先提交待合并操作并清理旧重做栈。单个有效范围记录增量，多段不连续编辑记录完整文本。插入、向前/向后删除分别按相邻索引和起始操作时间合并；换行、程序化事务及剪贴板边界分别保留。新的提交立即使重做不可用，即使它仍在暂存中。状态撤销不经过输入转换。

### 草稿快照

TextFieldState.Saver 保存已提交文本、两个选区端点和 TextUndoManager.Saver 的暂存、撤销及重做操作。本轮接入字符样式缓冲区，保存区间、扩展策略、字重和 ARGB 前景。单个操作序列化时间戳、索引、前后文本及选区；固定 TextUndoOperation.Saver 不写入 canMerge，恢复后取默认 true。Avalonia 在快照边界保留这一行为，也保留尚未 flush 的新分支与原有 redo 栈。Restore 先核验两个栈均可从暂存前的文本回放，随后才公开新状态。快照不保留平台输入法会话。

### 草稿字符样式（本轮授权）

原入口只允许显示回调调用 `AddStyle`，以免把临时格式写入草稿。锁定两仓
`ComposeFoundationFlags.isBasicTextFieldStyledTextEnabled` 均为 true。
实际桌面制品允许 `TextFieldState.edit`、过滤器和输出转换添加样式。
[缓冲区](TextFieldBuffer.Styles.cs)按 `TextStyleBuffer.replaceText` 先删除后插入，
删除后坍缩的区间立即失效。使用编辑回调内的对象标识区分同一位置的重复样式。
区间查询夹到文本内，反向选区按小端到大端求交，折叠查询包含左端。按添加顺序逐属性覆盖。
输出转换复制已提交样式，缓存同时依赖原文、选区、样式快照与转换本身。原文不变的样式增删也刷新预览与自动化值。

固定桌面 `abc` 给前两个字符加粗后有一个撤销项，撤销后再重做都只剩无样式的原文。
`ABC` 给首字母加粗，在末端插入 `!` 后样式扩到 2，保存恢复后撤销和重做分别回到 1、2。
整段替换为 `Q` 后再撤销只恢复 `A!BC`。固定 `TextUndoOperation` 只重放文字与选区，
加样式按等长替换记录，移动、修改和移除句柄只更新样式，不额外制造文字记录。
[事务与快照测试](../../../../tests/Material3Expressive.Tests/TextFieldDraftStyleTests.cs)
和 `state-text-field.dynamic.styled-draft.{filled,outlined}` 分开核对草稿区间、呈现属性及真实图像。
回退可移除草稿样式入口并保留原始快照供后续读取，旧输出转换仍独立生效。

### 段落边界与布局（本轮授权）

过去只向 Avalonia 的单个 `TextLayout` 传字符区间。固定 Foundation 的
`TextFieldLayoutStateCache` 还将段落传给 `AnnotatedString`。对同一份
`ABCDEF` 标记 [2,4) 时，两款桌面输入框均排出三行，首尾没有插入换行符。
草稿、输入过滤器和输出格式化复用 [同一组句柄](TrackedTextFieldRange.cs) 与快照。
使用独立方法名，保留原来 `AddStyle(new() { … }, start, end)` 的类型推断。

[段落布局](TextFieldParagraphLayout.cs)按起点、外层到内层、相同范围的添加顺序叠加属性。
应用于显示的边界避开代理对内部。固定 Core 不允许部分交叉，实测给 [2,4) 和 [0,6)
套样式，在 4 插入 X 使内段延至 5，再给输出 [4,7) 设 RTL，固定桌面会在
`TextFieldLayoutStateCache.kt:311` 以 `Paragraph overlap not allowed` 终止布局。
这是普通输入可触发的状态。本轮保留所有区间，按所有端点分片，重叠属性由起点更晚的区间覆盖。
删除该插入或撤销时使用原始区间。回退时先去掉输出样式和调用方，再撤销段落适配。

Avalonia 12.1.5 的 `TextLayout` 是 sealed，只有一组段落属性。
第一段由原生布局构造，后续用 `TextFormatter` 按显示文本的绝对偏移塑形。
空行、两端对齐、缓存指标和行数组接入固定版本内部入口，升级时复验
[段落测试](../../../../tests/Material3Expressive.Tests/TextFieldParagraphTests.cs)。
[行度量](../../Foundation/Typography/ParagraphLine.cs)区分绘制的取整上升部和查询的基线。
SkParagraph 在尾随 LF 后复制前一行，只有两行时末行也沿用首行裁剪过的上升部计算高度。
`LeadTail\n` 的后段设为 28 DIP，4 倍 Roboto 的末行基线为 55.5 DIP。
固定桌面把最后一个 LF 同时计入倒数两行。原生编辑器必须区分换行前后的文字位置，
保留 [4,8) 和 [9,9)，相应双端读数差异仍见 `state-text-field.dynamic.paragraphs.*`。
两端对齐只拉伸自动折行。任意字体后端与 NativeAOT 未经验证。

### 连写与显示坐标（本轮授权）

原生字距会拆开阿拉伯文。固定 Core 的 `SkikoParagraphBuilder` 将字距交给 SkParagraph，由后者在塑形后决定各段是否计入。复用 [文字控件的字距规则](../Text/INTERNALS.md#字距与段落宽度本轮授权)，每个硬换行和段落样式区间以自己的绝对 UTF-16 起点与布局属性准备字形。分行、绘制、选区和点击都从同一个缓存取运行段，缓存仅归当前布局调用所有。预编辑和输出变换之后再决定显示内容，遮蔽分支只处理投影。

旧显示读数按视觉顺序拼接字形会把 `سلام 12` 的数字移到开头。按逻辑顺序保留完成变换后的显示文本，布局失效即清空。切回原生遮蔽时不允许内部诊断读数持有上一次带前缀的明文。此读数仅供控件内部及测试使用，未发现通过 UIA 或剪贴板泄露的证据。需要回退字距接入时也应保留该清空行为和保密回归。

`state-text-field.dynamic.paragraphs.spacing` 覆盖正负字距、连写中的空格、数字、输出变换、第二段居中以及跨行。在前缀 `A ` 内点击时，Core 的 `GetTextLayoutResult` 返回显示偏移 1，原文偏移应为 0。保留两套读数并逐项比较。真实选择与切换遮蔽另见 `TextFieldEditingPaintTests.CursiveSpacingKeepsTheEditorAndProjectedSelectionTogether`。

### 状态字段的行数与换行显示

固定 Foundation 的 TextFieldLineLimits 区分单行与多行上下限。多行默认 1 到 Int.MAX_VALUE。Avalonia 的 MaxLines 以 0 表示无限，多行滚动轴为纵向，单行为横向。编辑区边界由现有布局和 ScrollViewer 执行。桌面 Enter 在多行插入 LF。单行显示转换仅修改送入 TextLayout 的字符，将 LF 替换为空格、CR 替换为 U+FEFF，保留 UTF-16 索引、原始选区和文本。普通 TextBox 和 SecureTextField 继续走各自的原生布局或掩码显示。

两份固定 BasicTextField.kt 在创建 TransformedTextFieldState 时记忆编辑状态、码点转换和输出转换，未将 lineLimits 作为键。因而单独修改行数时，换行显示转换仍沿用首次挂载的值。模板内的文本呈现器按相同生命周期选择转换，更换 EditingState 即使文本值相同也重新布局。

固定 `TextFieldLayoutStateCache` 按当前行模式设置 `TextMeasurer.maxLines`。从多行切到单行时，即使显示转换仍保留多行原文，布局也只保留第一行。

### 选区与光标绘制（本轮授权）

原生 `TextPresenter.Render` 负责闪烁与编辑坐标，但同时强制将选区向外取整到整 DIP，光标吸附到末字内侧。固定 Core 的 `TextFieldCoreModifier.desktop.kt` 转到默认选区与光标绘制。Windows 的 `SkikoText.nonAndroid.kt` 默认灰度抗锯齿，桌面 `TextFieldCursor.desktop.kt` 的绘制厚度是 1 DIP。Android 为 2 DIP。计算滚动范围的 2 DIP 常量独立于绘制厚度。

状态式字段和安全字段的共享模板将原生选区及光标画刷转交 [SecureTextPresenter.Editing.cs](SecureTextPresenter.Editing.cs)。原生 Render 封闭，所以 [EditorTextLine](EditorTextLine.cs) 只在真实首行前画完整选区、末行后画光标。输出转化的行直接复用这两个时机。使用原生 HitTestTextRange 和 CursorRectangle，不另做排版。固定 Avalonia 12.1.5 暂无公开闪烁相位，单处读取 `_caretBlink`，保留 ShowCaret、HideCaret 和系统定时器。与 OutputTextLine 的 TextLines 数组一起在升级时核验。

选区保留小数边界。光标按 `TextFieldSelectionState.calculateCursorRect` 计算物理笔宽、中心及布局边界。Core 的 `SkikoParagraph.getCursorRect` 把末行末尾且该行只有一个 UTF-16 单元也当作特殊行，用实际字体限制上下距离。没有可靠度量时保留原生行高。预编辑时仍按原生 IME 位置绘制。

`TextFieldEditingPaintTests` 检查 1.5 与 4 倍缩放、跨行反向选区、画刷变化、闪烁和普通 TextBox。四个 `state-text-field.dynamic.*.{filter,ime}.roboto` 的 48 个样本全部满足原容差，含可见光标。Core 系统字体与本地默认字体不同的旧样本仍保留。多语言回退、非 Windows 后端和真实的系统闪烁时序仍需对应环境验证。回退时连同模板画刷还原整批，应用可继续使用原生 TextBox。

### 平台输入法选区

固定 Core 的 TextInputSession.skiko.kt 通过 editUntransformedTextAsUser 接收平台的选区事务。StateTextField 将输入法客户端的 Selection 和 SelectAll 作为一次提案传给 InputTransformation。转换可拒绝或改写选区。共享状态观察者及客户端只收到最终选区；纯选区变化不产生撤销操作。预编辑、周边文本、光标位置和输入面板通知仍经原生客户端传递。

`state-text-field.filled.ime` 和 `state-text-field.outlined.ime` 经固定 Core 的 `PlatformTextInputMethodRequest.editText` 和 Avalonia 输入客户端检查定向选区及拒绝全选。

### 输出转换与选择

`OutputTransformation` 在原文副本上运行。固定 Foundation `OffsetMappingCalculator` 按调用顺序记录每次插入、删除和替换，反向映射倒序读取同一记录。聚合 `Changes` 不足以重建这些边界。两个选区端点各自记住位于插入内容的哪一侧，删除隐藏区间时多个原文位置可映射到同一显示位置。固定 Core 的平台输入会话读写原文，复制命令读取显示选区。

Avalonia 原生 TextBox 保留原文、原文选区和平台输入客户端。模板先排版显示文本，使用映射的 TextLine 供原生光标、选区背景、滚动及指针命中查询。行的可见宽度、换行和实际绘制来自同一份排版。固定 Avalonia 12.1.5 的 TextLayout 在行外缓存文本长度，跨行选区依赖 TextRunBounds 的源长度，这两个内部入口受回归用例约束。普通字符串和安全密码字段保留各自原有的渲染路径。

Home、End 及带 Shift 或文档修饰键的移动使用实际显示行或文档边界，再经偏移映射保留插入内容两侧的光标位置。多行 Shift+Home 保留原选择锚点。

### 输出转换的字符样式

[共享呈现器](SecureTextPresenter.cs)在同一次布局中使用输出文字、位置映射与样式。[样式区间处理](SecureTextPresenter.Output.cs)负责叠加区间、输入法下划线、选区前景和字体回退。密码字段的揭示状态与遮挡规则见 [SecureTextField](../SecureTextField/INTERNALS.md)。

固定两仓 `TextFieldBuffer.kt` 在当前输出字符串上表示样式区间，默认使用 `ExpandPolicy.AtEnd`。区间起点插入字符时整个区间后移，内部及终点插入时扩展；覆盖整个区间的替换先移除旧样式。纯样式变更可以进入 `Changes`，字符位置映射只记录实际编辑。只在输出回调内增加的样式不进入草稿或历史，呈现器根据当前草稿和输出回调重建。缓存的字符串、区间及映射属于同一次回调的结果。

`TextFieldBuffer.AddStyle` 在显示文本的 UTF-16 区间叠加字重与纯色前景。关于导出原文的选择见[共享决定](../../../../docs/DECISIONS.md)。Filled、Outlined 与搜索输入使用同一份塑形后的布局绘图、定位光标与指针，密码遮蔽使用独立路径。

Avalonia 的字体回退可能沿用上一区段的字重。带字重的输出先使用原生布局完成回退和双向塑形，再按实际解析到的字族与逻辑区间查找要求的字重并重排，到区段末端恢复相邻文字的字重。

在代理对的两个 UTF-16 单元之间切换样式时，固定 Core 与 Avalonia 的字形和点击位置可能不同。例如只给 `A😀B` 中一个代理单元加样式，Avalonia 仍将 emoji 作为一个簇。两个后端的普通方向键都跨过完整字素。

合法 Unicode 标量之间的字重变化可触发单独塑形。例如 `Ae\u0301B` 中仅加粗重音，点击 e 与重音之间再按 Delete 可以删除重音。普通右方向键仍跨过整个字素。若重音来自输出转换，编辑按原文与显示位置映射执行。

Avalonia 的 `FormattedTextSource` 会把区段长度向上取整到整个字素。若在合法标量之间确有字重变化，内部文本源在选中的边界提供独立的原生 `TextCharacters`。两个内容相同的底层字符串在这些边界交替使用，避免字体回退时格式化器把相邻的连续内存再次合并。区段以原索引指向同一文本内容，重新选择字形、换行、字体度量和指针几何仍由原生排版处理。

对 `Ae\u0301B` 中单独的组合锐音设置纯色前景时，固定桌面 Core 仍可把 e 和锐音塑形为同一个 é。它重复使用已塑形字形的编号、偏移和 advance，将字形交给覆盖该区间的笔刷。簇内的分界取决于已覆盖的 UTF-8 字节数占整簇的比例，因此锐音会同时给底字的一部分着色。RTL 从簇的右端计算。字形边缘保留字体抗锯齿，前景区段之间使用硬矩形裁剪。参见 [Skiko 0.156.1 对应的 Skia 版本](https://github.com/JetBrains/skiko/blob/16bca5bed16bb926b6ae62c0a3fd937a7a159690/skiko/gradle.properties)及 SkParagraph 的 [Run.cpp](https://github.com/JetBrains/skia/blob/6416302ae5e66d164eb51100efb06c9eee332b99/modules/skparagraph/src/Run.cpp#L297-L315) 和 [TextLine.cpp](https://github.com/JetBrains/skia/blob/6416302ae5e66d164eb51100efb06c9eee332b99/modules/skparagraph/src/TextLine.cpp#L349-L399)。

三个输入入口在既有的 `OutputTextLine.Draw` 内绘制颜色片段。指针、光标和编辑操作继续读取原生文本行。半透明或全透明的片段直接取代相应区域的前景，每个像素只混合一次。应用显式提供选区前景时，覆盖范围沿用呈现器的原生字形。应用只选中组成 é 的 e 时，整个 é 仍使用该选区前景。只选重音时仍可见输出转换指定的前景。

Avalonia 12.1.5 的窗口合成器会把普通矩形裁剪记录为开启抗锯齿的圆角矩形。这里在局部绘制命令中回放原生字形及装饰，由即时绘图上下文施加矩形裁剪。单一塑形段的竖向裁剪保留指定行高规则，较小行高会裁去盒外墨迹。

使用回退字体、混合方向或含词间空格的完整单行，按实际塑形字体的 Skia 度量检查上下边界。若 `GlyphRun.InkBounds` 加上字形偏移后仍超出范围，例如 Segoe UI Emoji 的彩色图层高于字体升部，整段沿用原生绘制，保留墨迹但不再拆分该段的簇内前景。其他可安全裁剪的段仍可分色。多行中无法确定参考裁剪范围的片段和使用相对渐变等应用笔刷的字形段也沿用原生绘制。

### 选区背景与输入方式（本轮授权）

固定两仓 `TextFieldCoreModifier.kt` 都用 `getPathForRange(min, max)` 绘制背景。原生 `HitTestTextRange` 把 `office` 中单个 f 扩大到整个 ffi，并且只选择重音时也覆盖整个字素。现在先用当前 `OutputTextLine` 的映射和亲和方向投影，再在底层显示行读取 [GraphemeBounds](../../Foundation/Typography/GraphemeBounds.cs)。普通和格式化输入共用连字边缘和完整字素规则。安全输入只读显示投影，按[遮蔽字符与原文偏移表](../SecureTextField/INTERNALS.md)恢复原生边界。选区范围由 `SecureTextPresenter.SelectionBounds` 算出，由当前布局首行保存。选区端点变化使原生布局失效，画刷变化复用矩形。回退可恢复在绘制时读取原生范围。显式选区前景沿用上段原生规则，测试在独立背景和光标画刷下比较每个前景像素。

固定 Core 的 `BasicTextField.kt` 按 `outputTransformation` 重建 `transformedState` 和 `TextFieldSelectionState`。新的 `isDirectTouchInteraction` 默认开启，已聚焦的编辑器没有再次经过 `applyCurrentInputMode`，鼠标移动前可能绘制 Skiko 手柄。本轮选择保留 [Avalonia 原生触摸手柄](../Primitives/INTERNALS.md#触摸文本选区手柄)。更换格式化器不伪造触摸，不抢占鼠标命中和已有捕获。`state-text-field.dynamic.cluster-selection` 同时保留换绑和收到鼠标移动后的对照。

### 连字内的编辑边界（本轮授权）

旧实现把原生塑形字簇直接当作编辑停靠点，避免重塑文字并保留原生双向、删除和换行处理。但固定 Foundation 的 `TextPreparedSelection.kt` 按字素移动。Roboto 16、字距 0 的 `office`，光标在 1 按右键后 Core 为 2，原生为 4。点第二个 f 的左半部再 Delete 会误删整个 ffi，得到 `oce`。普通编辑和带前缀输出同样复现。

[EditorTextLine](EditorTextLine.cs) 只在同一字簇跨越多个完整字素时补充停靠点，字形与宽度不变。指针、方向、前删和定位读取同一组显示坐标。[OutputTextLine](OutputTextLine.cs) 在该结果上转换前缀、插入和替换的偏移。原生退格仍细化到已有删除边界。遮挡投影永远不拿原文分析连字。回退需同时恢复两层的停靠点处理，注意会重新引入误删。`state-text-field.dynamic.cluster-navigation` 及 `-prefix` 逐帧对照光标与删除，`TextFieldLigatureTests` 另验撤销、重做、可见密码与中间行。

Avalonia 12.1.5 的窗口合成器会把普通矩形裁剪记录为开启抗锯齿的圆角矩形。这里在局部绘制命令中回放原生字形及装饰，由即时绘图上下文施加矩形裁剪。竖向裁剪考虑了字体的升部、降部与指定行高，例如设置较小行高时，只有位于裁剪盒内的墨迹会参与局部着色。使用字体回退的完整单行读取实际塑形字体的 Skia 度量。这样，即使字体的彩色图层高于 Avalonia 文本行报告的升部，切换前景仍保留图层边缘及其原有透明度。多行或混合排版中，无法确定参考裁剪范围的片段沿用原生绘制。同一字形段使用相对渐变等应用笔刷时也沿用原生绘制，保留笔刷的坐标。

### 簇内着色和标量边界（本轮授权）

原实现遇到多个字形共享同一来源索引时跳过整个 run 的着色，避免误染底字。固定桌面 Core 在 Roboto 的 `Ae\u0301\u0308B` 上会分别给 é 的右侧和独立的分音符着色。现在仅在遇到此类前景边界时，[OutputGlyphPaint](OutputGlyphPaint.cs) 用同一字体表、上下文、方向、语言与特性请求 HarfBuzz 的 `MonotoneCharacters` 映射。字形数量和每个编号均相同才采用其来源索引，保留原生 glyph、偏移和 advance。无法核对时回到原生绘制。Avalonia 12.1.5 Skia 的 `RestoreCanvas` 在退出裁剪后清空变换缓存，每个着色片段要单独恢复逻辑坐标，避免直接绘入带 DPI 的位图时后续标记重复缩放。回退可以移除字符映射并恢复跳过歧义片段，代价是多个标记的颜色再次丢失。

`state-text-field.cluster-edit.{filled,search}.{high,low,marks}` 比较同一场景坐标的点击、Delete 及原始 UTF-16 单元。对 `A😀B` 的高或低代理单元单独设样式，在 (71, 72) 两边都选中位置 1，删除得到 AB。在 (79, 72) Core 选中 2，删除后为 `0041 d83d 0042`，留下未配对的高代理。Avalonia 选中 3，得到 `0041 d83d de00`。为保护编辑与剪贴板数据，保留本地完整标量，拒绝复现截断。样式、字宽和光标差异继续出现在报告中。应用以整个标量为范围即可避开此分歧。

两个组合标记的选区和删除结果相同。报告的 `stylePerUtf16` 分别来自 Core 的输入样式与原生 TextRun，后者不包含二次绘制的前景，需同时检查实际墨迹。原生行基线与跨后端抗锯齿不宣称逐像素一致。[透明度与分色回归](../../../../tests/Material3Expressive.Tests/OutputClusterForegroundTests.cs) 逐像素对照同一原文的三份原生纯色图，避免把前景色对字体边缘透明度的影响当成位移。

## 自动化名称和帮助的优先级

本轮授权把默认 Name 和 HelpText 收回 MaterialTextFieldBaseTheme。原先布局对象每次校验都
Dispose 再 SetValue(Style)。固定 Avalonia 12.1.5 的 ValueStore.SetValue 进入
EffectiveValue.SetAndRaise 时先 UpdateValueEntry，再比较值的优先级。新的普通条目会取消订阅
旧条目，即使最后显示的仍是模板值。普通框触发错误后更换模板名称可复现卡在旧名称。
现在主题长期绑定字符串标签、辅助和错误内容，布局不再拥有自动化订阅。
`EditorTemplateNameRemainsLiveAcrossValidation` 覆盖带标签、无标签、重新赋值和移除覆盖。

### 渐变光标（本轮授权）

固定 Core 的 TextFieldCursor.kt 与 TextFieldCoreModifier.desktop.kt 最终都把整块 DrawScope.size 传给 CanvasDrawScope.drawLine 的画刷。Avalonia 12.1.5 的 DrawingContextImpl.DrawLine 只给出端点构成的矩形，竖线宽度为零，跨行也会重启渐变。现在仅对渐变用光标矩形裁剪编辑区填充，单行与 TextFieldLayout 共用 ParagraphLine.LineEdges。Roboto 45sp、4 倍下标准时间输入的段落高 208 像素，视口高 207，90% 截止线落在 186.3。跨行和截止线分别由 TextFieldEditingPaintTests 及 TimeInputEditingTests 验证。回退为原 DrawLine 会恢复单行多出的 4 个像素和逐行重复。

### 桌面编辑菜单（本轮授权）

原先照用原生菜单的三项操作，在三个模板写入英文，安全主题还重复声明两套菜单。
固定 Core 的 `ContextMenu.desktop.kt` 中 `BasicTextContextMenu` 按剪切、复制、粘贴、全选排列。
`PlatformLocalization.desktop.kt` 从 UI 的 `platform/l10n` 取词。
[同步脚本](../../../../scripts/SyncDesktopStrings.ps1) 以此生成 [ContextMenuStrings.json](../Text/ContextMenuStrings.json)。
只读的可选择文本按 SelectionManager 仅提供复制。安全框只创建粘贴和全选，继续在控件层禁止导出。

全选按 `TextFieldSelectionState.canShowSelectAllMenuItem` 比较长度和选区，两端顺序不影响可用性。
菜单只读取长度和端点，编译绑定从当前弹出目标解析原生命令。
粘贴是否可用沿用 Avalonia 的 CanPaste，实际剪贴板数据由命令执行时检查。
[定向验证](../../../../tests/Material3Expressive.Tests/TextMenuThemeTests.cs) 包含模板换绑、语言、只读和安全输入。
