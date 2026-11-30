# TextField 维护说明

使用方法见 [README.md](README.md)。本文记录上游对应、实现约束、已确认适配与验证边界；
通用移植要求见 [PORTING.md](../../../../docs/PORTING.md)，共享能力见
[ARCHITECTURE.md](../../../../docs/ARCHITECTURE.md)及[共享决定](../../../../docs/DECISIONS.md)。

内部 motion 输入以 null 表示尚未绑定；挂载、重挂或资源临时失效时不构造无效弹簧，恢复后提交当前目标。已有动画保留其已捕获规格，不以 Expressive 常量补齐配置。

## 上游与源码入口

固定版本以 [upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准：
AndroidX `f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea`；Core
`a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`。更新基线后需要重新核对，不能用浮动 HEAD 代替。
下列 Material3 文件位于 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`：

| 上游文件 / 关键符号 | 本地入口与职责 |
| --- | --- |
| [TextField.kt](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/TextField.kt) / `TextField` | [TextField.axaml](TextField.axaml) 的 Filled 主题与原生编辑器模板 |
| [OutlinedTextField.kt](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/OutlinedTextField.kt) / `OutlinedTextField` | 同一模板的 Outlined 主题与缺口布局 |
| [TextFieldDefaults.kt](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/TextFieldDefaults.kt) / `TextFieldDefaults`、`OutlinedTextFieldDefaults` | [MaterialTextField.cs](MaterialTextField.cs) 的装饰配置，以及 [TextFieldTokenSource.cs](TextFieldTokenSource.cs) 的颜色来源 |
| [internal/TextFieldImpl.kt](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/internal/TextFieldImpl.kt) / `CommonDecorationBox` | [TextFieldLayout.cs](TextFieldLayout.cs) 的三态、槽位动画、测量排列与绘制；[TextFieldLabelPresenter.cs](TextFieldLabelPresenter.cs) 的标签呈现 |
| `tokens/FilledTextFieldTokens.kt`、`tokens/OutlinedTextFieldTokens.kt` | [TextFieldTokenSource.cs](TextFieldTokenSource.cs)；排版/运动继续消费系统 Token |

上述入口及公共装饰在两个固定仓库的对应关系由原移植核对记录保留；平台差异需另查 Core。
与禁用行为有关的 Core 文件是
[foundation/text/ContextMenu.desktop.kt](https://github.com/JetBrains/compose-multiplatform-core/blob/a9e47e8aa04c95cfe572ab4297c770f3cbfb234e/compose/foundation/foundation/src/desktopMain/kotlin/androidx/compose/foundation/text/ContextMenu.desktop.kt)。
原生模板合约按仓库固定的 Avalonia 12.1.2 `TextBox.cs` / Fluent `TextBox.xaml` 核对。

## 实现职责与约束

- 公开入口是原生 `TextBox`、主题和 `MaterialTextField` 附加属性；没有公开的基础编辑控件、TextBox 子类、编辑状态副本或输入事务层
- `TextField.axaml` 保留 `PART_TextPresenter` / `PART_ScrollViewer`，原生控件继续管理选区、IME、撤销重做、剪贴板和滚动；修改模板时必须保留这一合约
- `TextFieldLayout` 在 attach 时连接 owner、presenter 与内容槽，并创建动画作用域；detach 时释放作用域、订阅和无障碍绑定
- `LeadingIcon` / `TrailingIcon` 及模板接入 Compose 的前后图标槽；任一新值非 null 时使用新槽，
  两者均 null 时回退到原生 `InnerLeftContent` / `InnerRightContent`，SecureTextField 共享同一规则
- 图标 presenter 外部保留 48 DIP 槽，内部按子控件测得的 DesiredSize 居中排列，避免 ContentPresenter
  将默认 24 DIP MaterialSymbol 拉伸到整槽；按钮等本身首选尺寸为 48 DIP 的内容继续占满交互空间
- `Phase` 区分聚焦、未聚焦空值、未聚焦非空值。label / placeholder / affix 独立动画，目标在下一共享帧合并；不要用一个 opacity 或仅一张静态截图替代状态转换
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
- Inside / Cutout / Above 的测量与排列保留在内部布局；leading/trailing 的 48 DIP 槽、12 DIP Padding 补偿、affix 的 2 DIP 内距与支持区由这里消费
- 缺口通过真实几何裁剪形成，额外水平留白为 4 DIP，透明容器也适用；`TextFieldDecoration` 只是内部绘制部件，不是公开替代控件
- Outlined 的描边复用现有内部 `SurfaceOutline`，按固定 `Border.kt` 对物理像素线宽取 ceil、
  处理小圆角及非对称内轮廓；原浮点 Pen 绘制在动画中产生了双端可见差异。
  描边节点排列在实际 ContainerBounds 内，不贡献 Padding；装饰层的真实缺口同时裁剪背景和描边。
- 2026-11-08 依据本轮 API 自主实施授权补齐 `MaterialTextField.Shape`。固定 `TextFieldDefaults.kt`
  的 `textFieldBackground` 保留原 outline FillRule；`IndicatorLineNode` 则先 `Path.addOutline`
  到默认 NonZero 路径，再与底部线宽矩形求交。这里分别缓存背景和指示线路径，不把偶奇孔洞
  误用于指示线。Rounded/Rectangle 描边仍走共享的专门分支，Generic 使用 `ShapePath`。
  工厂按实际 ContainerBounds、方向、密度求轮廓；物理路径抵消原生 RTL 镜像，visual-only 描边
  在显式 Shape 下同步装饰层方向，legacy CornerRadius 保留物理角语义。装饰裁剪包含路径的实际
  范围，避免截掉超出容器的路径边框/搜索焦点环，标签缺口仍然生效。原生编辑内容不裁剪，
  形状替换/修改只使绘制失效；detach 解除形状订阅。
  无公开 API 迁移；SecureTextField 共用此容器，不扩大其原生编辑和安全能力声明。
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

SecureTextField 通过 BasedOn 继承同一数据流，其编辑安全策略不参与外观配置迁移。

## 已确认的稀疏标签排版端点适配

2026-10-05 维护者确认：标签动画的稀疏 TextStyle 不再在插值处补固定字号、行高、字距和
Normal 字重，而是先独立得到展开、浮起两个状态的有效排版，再插值。共享 TextStyle 的 null、
Style 选择及 DefaultStyle 逐字段合并协议不变，见 [Typography](../../Foundation/Typography/README.md)。
这改变了缺字段的取值来源，是 Avalonia 稀疏输入适配，并非声称与 Compose 的稀疏 TextStyle lerp 完全等价。

模板为每个 TextBox 保留两个无内容的 ContentPresenter，与可见 Label 同级，分别通过
MaterialText.DefaultStyle 消费 LargeTextStyle / SmallTextStyle。它们复用同一资源、主题、
字体缩放和父级内容环境；缺字段经共享投影与 Avalonia 原生属性优先级得到最终值。
每个部件只创建一次，挂载时订阅有效文字属性变化，分离时解除订阅；不逐帧创建端点。
两者固定 IsVisible=false，不测量、排列、命中或加入辅助技术遍历，不复制标签内容。

动画只读取这些独立端点，绝不从正在变化的 Label 属性反读缺字段，避免把上一帧当作下一帧起点。
插值结果仍作为可见 Label 的 DefaultStyle；其原生局部值、绑定和控件自身后续普通 Style
保持共享投影优先级，清除覆盖后立即恢复当前进度对应值。完整 BodyLarge/BodySmall 的默认
16→12 字号、24→16 行高等插值不变，坐标过冲与尺寸进度限制也不变。

FontFamily、FontStyle（包括 Italic）和 TextAlignment 按固定上游的离散插值规则，
在进度小于 0.5 时使用展开端，否则使用浮起端，确保动画到达两个完整的有效端点；依据分别为
[SpanStyle.lerp](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/ui/ui-text/src/commonMain/kotlin/androidx/compose/ui/text/SpanStyle.kt#L732-L757)和
[ParagraphStyle.lerp](https://github.com/androidx/androidx/blob/f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea/compose/ui/ui-text/src/commonMain/kotlin/androidx/compose/ui/text/ParagraphStyle.kt#L435-L439)。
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

以下依据来自[拆分前组件移植记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/df8656750b2ac03d29ecfd3d81949bfadedcffdf/src/Material3Expressive/Components/TextField/README.md)，确认范围限于该方案；并非仅因当前代码如此实现而追认为决定。
维护者在首次移植前选择附加属性及内部模板部件，并接受：

1. 辅助文字留在 TextBox 模板内，点击可能聚焦编辑器并移动光标，不另建输入边界
2. 替换 Theme 重新套用原生模板，保留文本和选区但丢失撤销历史；Fluent 对照也复现。普通明暗资源更新保持编辑器/模板身份
3. 初版决定将编辑状态、选区、IME、剪贴板和撤销重做交给原生 TextBox，以复用平台编辑能力。该阶段不引入 TextFieldState、输入事务、InputTransformation / OutputTransformation 或显示文本到编辑文本的位置映射
4. 禁用时保留 AndroidX 公共装饰的连续回落动画。固定 Core 桌面旧 context-menu 分支在 `enabled=false` 时直接调用 content，重建装饰并使标签、placeholder、affix 复位；维护者在双端比较后明确选择连续动画。原生编辑器不因此重新应用模板

相应可重复检查见 [TextFieldTests.cs](../../../../tests/Material3Expressive.Tests/TextFieldTests.cs)：
`SupportingTextInsideTemplateParticipatesInNativeEditorHitTesting`、
`DecorationAnimatesAndThemeReplacementPreservesTextButLosesNativeUndoHistory`、
`PlainNativeTextBoxAlsoLosesUndoHistoryWhenReplacingTheme`、
`DisableKeepsContinuousDecorationAndDynamicSlotsTrackNativeContent`。

## 已确认的标签过冲与自动高度适配

2026-10-04 维护者确认：保留标签坐标的弹簧过冲，将排版、测量与 outline 缺口尺寸的
插值进度限制在 `[0, 1]`。原始动画值及速度不变；坐标继续消费原始进度，字号、行高、字距等不外推。
此项改变上游过冲时的尺寸行为，属于有意适配，不是与未修改 Compose 完全一致的声明。

原因来自真实自动高度失焦用例：原动态用例把外部高度固定为 96 DIP，未覆盖自动测量。
固定 Core 在 4×、几何标签、无额外槽位时从 66.5 增至 67 DIP 后回落；修复前 Avalonia 从
64 增至 67 DIP，修复后同一用例保持 64 DIP。端点 2.5 DIP 差异来自原生空编辑行度量，未补偿。
这些是旧验证环境的观测值，不是所有字体/平台的固定保证。

同一限制也影响正向过冲：`dynamic.focus.*` 在 160000 µs 的标签/内容几何会与未限制尺寸的
Compose 不同。内容真正变化时仍重新测量，不冻结布局，不保证任意自定义内容恒高。
回归入口为 `EmptyBlurKeepsAutoHeightWhileLabelPositionOvershoots` 和
`BlurRefocusPreservesContentDrivenSizeAndTypographyBounds`。

## 尚未实现与未经验证

**尚未实现：**

- 新状态编辑模型对应的 SearchBar API 不在此模板内；已有字符串输入、展开、建议列表和 Enter 提交
  由 [SearchBar](../SearchBar/README.md) 维护，不能将其概括为尚未实现
- Compose keyboard options/action、任意非圆角 Shape、完整 Compose semantics
- 状态式入口、原子缓冲区、输出转换及 UTF-16 偏移映射见下文。富文本标注缓冲区仍未接入
- SecureTextField 的 RevealLastTyped、密码 automation / IME 缺口由[该组件](../SecureTextField/README.md)维护；PasswordChar / RevealPassword 透传不启用安全策略

**已观察到但未消除的差异：**

- `text-field-source` 真实指针时间线中，原生 TextBox 在 Press 时聚焦，固定 Core 新版字段在 Release 后聚焦；
  保留已确认的原生编辑职责，不延迟或伪造 Focus 事件。外部 Focus 在新版 Core 还会显示 caret，本地仅驱动装饰；
  caret 由原生真实焦点控制。这些截图如实保留，不隐藏光标或将原生编辑边界说成逐像素等价。
- 活动按压换源时，本地按 `TextFieldPressGestureFilter` 的旧值重载规则取消旧 Press；新版 Core
  `TextFieldDecoratorModifierNode` 重启 pointerInput 后没有发布该 Cancel。当时的新状态编辑模型尚未移植，
  此处不混用新版节点的行为，也不把两种上游重载的源生命周期宣称一致。

- 原生编辑行度量、换行、字体排版及鼠标光标定位沿用平台语义。原 4× 固定字体环境中，Core 空输入行为 26.5 DIP、Avalonia 最小编辑行为 24 DIP；自动尺寸不同不能用强制高度或测试偏移掩盖
- `dynamic.reverse.*` 旧验证在 160000 / 240000 µs 观察到约 `7.45e-9` 的标签进度差异，即使所测槽位几何一致，精确数值比较仍可失败；没有为此取整、改容差或改共享运行时
- 禁用连续回落与尺寸插值限制按上文已确认适配解释，其余差异不能因测试执行完成而一并视为接受

**未经验证：**

- 真实 Windows IME 候选窗、系统剪贴板、触控与屏幕阅读器桌面验收；headless IME 测试仅覆盖客户端合约
- 几何内容的双端比较不证明真实文字排版一致；headless 与编译检查也不替代人工桌面验收
- 如需替换 TextBox automation peer 或 override protected 编辑策略，需重新决定派生/组合方案，当前实现不依赖这些能力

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
  最终 `20261105-071528-8d045c3d` 双端捕获无执行错误且全部重复稳定，38 例均保留 different；
  差异分类见上文，不能将捕获成功或终态相等当作完整视觉验收。
- `TextFieldContainerCases.cs` / `.kt` 独立比较实际 Container 的全图，不含标签或编辑光标；
  覆盖聚焦、反向、错误、禁用、换源、明暗和慢弹簧，以及 Outlined 直角、极小/非对称圆角。
  Filled 的慢弹簧反向行为另有测试确认保留速度；Outlined 的 animateAsState 按固定上游
  `restartAnimation` 先取消旧 job，不擅自套用 Filled 的中断语义。
  最终 `20261105-071433-c6be015f` 的 17 例全部无执行错误且重复稳定，5 例像素完全相等、
  12 例在既定容差内、超差 0。未修改比较容差或参考算法；这个结果不替代完整字段的布局/编辑一致性。
- 本轮 Windows Catalog 实际操作检查了外部焦点预览、原生输入、明暗/RTL 切换，及 SearchBar
  聚焦展开、文字筛选、Enter 提交、收起后 Unfocus；这不覆盖下述 IME、触控或辅助技术验收。
- [稀疏排版属性与模板测试](../../../../tests/Material3Expressive.Tests/TextFieldTypographyTests.cs)：未测量的真实模板覆盖完整/稀疏端点、资源/主题/字体缩放、原生覆盖及移除、重挂与动画输出隔离；不验证字形或文字像素
- [Avalonia 双端用例](../../../../tests/VisualParity/Material3Expressive.Parity/Cases/TextFieldCases.cs)与 [Compose 用例](../../../../tests/VisualParity/reference/src/main/kotlin/cases/TextFieldCases.kt)：Filled / Outlined、三种标签位置、最小化、RTL、错误/禁用/明暗/约束和动态中断
- 原有 72 例最终回归 `20261105-071508-0a87db03`：27 例完全相等、27 例容差内、18 例不同，
  执行错误 0，全部重复稳定；自动高度、标签过冲尺寸限制等既有差异仍按上文区分，未放宽门禁。
- 自动尺寸用例保留真实空编辑行；几何内容通过正式槽位传入，窄宽度采用与 Compose `Modifier.size` 同义的受约束首选尺寸
- 聚焦动态主采样读取槽位几何与标签进度，不对未虚拟化的原生 caret blink 做常规截图；其他适用场景保留原图

旧 README 中测试数量与本机临时报告路径不作为当前验证结果。历史结果可查 Git 历史，复核应以
上述已跟踪测试和新生成报告为准。`run` 成功只说明执行完成，`self-test` 稳定不等于两端一致；
报告应分别记录执行错误、比较差异、稳定性和未覆盖项。

ExposedDropdownMenuBox 在其可聚焦弹层存活期间保留 primary 字段的既有 FocusInteraction，
以对应 Core 独立 popup focus owner。普通文本框不启用该标记；范围和清理见 [DECISIONS §28](../../../../docs/DECISIONS.md#28-exposeddropdownmenu-的字段焦点与同窗口弹层)。

本轮随后扩展 Generic 装饰裁剪范围并保留 legacy 物理圆角方向后，`text-field-shape-20261108-regression`
重跑 74 例仍为 39 equal、35 withinTolerance，全部重复稳定、无执行错误。

2026-11-08 Shape 增量：`TextFieldShapeTests` 覆盖原生编辑器保留、逻辑角、动态轮廓、缺口与订阅生命周期；TextField/SecureTextField/Carousel 相关行为测试合计 200 项通过。双端 `text-field-shape-final` 的 74 例全部重复稳定、无执行错误，39 equal、35 withinTolerance。覆盖 Filled/Outlined、三种标签位置、RTL、两种 Secure 外观、切角/圆角百分比、偏移/曲线/孔洞/空路径，及错误、明暗、形状替换和焦点反向。焦点反向场景沿用现有套件只比结构化读数（原生光标时钟未虚拟化），其余请求的图像均通过原门禁。未作真实 IME/桌面辅助技术验收。

### 独立 indicatorLine

固定 TextFieldDefaults.indicatorLine 委托 IndicatorLineNode，在 drawContent 后叠加与容器形状相交的底线。TextFieldIndicatorLine 用内容 presenter 和不参与命中、透明背景的 Filled TextFieldContainer 实现相同顺序，直接复用收集器、宽度与颜色动画和绘制。IsIndicatorEnabled 传给装饰图层，保留内容自身的输入与可用状态。双端 text-field-indicator-line 以不透明子内容验证绘制顺序、非对称圆角、焦点反向、零宽、错误、禁用、主题切换与替换交互源。

固定 CommonDecorationBox 暴露的 TextFieldLabelScope 从现有 labelProgress 状态读取原始 Float。模板仅向标签 presenter 写入继承属性 LabelMinimizedProgress，数据上下文仍是调用方传入的标签对象。没有标签时和作用域外的默认值为 1；解除模板连接时清除旧值。双端 text-field-label-scope 将公开值用于标签图形宽度，覆盖三种位置、重叠焦点、反向和源替换。普通字段用例也从标签内容读取该属性。

text-field-label-scope-final 的 9 例均重复稳定，仍有不同样本。Above 的焦点图中可见 1 DIP 宽的插入光标差异；Inside/Cutout 还包含装饰和文字槽像素差异。连续反向后的 Inside 864 ms 进度为 Core 0.4959704、Avalonia 0.5001869，960 ms 为 −0.0937201、−0.0938289，最终端点相同。这些差异仍保留在原门槛下。

## 单行键盘动作

固定 AndroidX/Core 的 TextField.kt 与 OutlinedTextField.kt 逐文件相同，两个状态式入口均向 BasicTextField 转发 onKeyboardAction。沿用桌面单行 NEW_LINE、默认动作和替代处理器规则，见 [安全输入框](../SecureTextField/INTERNALS.md#桌面-enter-提交)。Material 主题的真实模板在其原生 TextBox 上订阅/解除冒泡 KeyDown；只接收来源为编辑器且尚未消费的事件。SecureTextField 复用同一处理函数，在自身原生按键覆写中调用一次。模板替换与卸载清理订阅。

本轮明确授权将刚加入的 SecureTextField.KeyboardActionRequested 和 SecureKeyboardActionEventArgs 统一为 MaterialTextField.KeyboardActionHandler 与 TextFieldKeyboardActionEventArgs。迁移时用 SetKeyboardActionHandler(field, handler) 代替事件订阅；清除用 null，继续默认行为仍调用 PerformDefaultAction。仓内 Catalog、行为测试和双端场景均已迁移。

`text-field-keyboard-action` 28 例、112 样本，单行处理器次数、默认导航和父级按键均相等；只读和多行不会调用处理器。两种多行外观实际插入的换行长度在 Windows 是 2 个 UTF-16 单元，Core 是 1 个；各有 3 个提交后的样本保留这一原生编辑差异。全部场景保留原生输入字段像素超差。共享后的安全输入框 24 例、96 样本的结构化读数仍相等。

## 状态式字段与缓冲区

本轮按新增 API 和职责调整授权修订初版的编辑边界。固定两仓的 TextField.kt、OutlinedTextField.kt 将同一 Foundation TextFieldState 传给 BasicTextField；TextFieldState.kt、TextFieldBuffer.kt 在两仓逐字节相同。原先保留原生编辑器的原因仍适用。StateTextField 派生自 TextBox，键盘、指针、粘贴和 IME 仍由原生编辑器执行；新增状态负责已提交文本和定向 UTF-16 选区，允许多个字段或视图模型观察。现有原生 TextBox 调用方无需迁移。

Edit 在临时缓冲区按固定 adjustTextRange 算法更新选区；重叠替换、反向选区归一化及越界端点钳制按源码处理。整组成功后才发布文本与选区；回调异常或嵌套编辑保留原值。Avalonia 输入事件先执行原生处理，再提交最终两个端点。编辑器弱订阅状态，替换状态会解除旧连接。首版暂缓了预编辑范围、跨编辑器历史和完整富文本标注。共享历史的后续实现见下文。

`StateTextFieldTests` 和双端 `state-text-field` 覆盖替换、输入、反向选择、UTF-16 代理对及回滚。Filled 和 Outlined 的 20 次双端采样中，文本、焦点和选区两端全部相同，20 张整图仍超差。96ms 填充字段的差分位于文字和插入符区域，Outlined 同帧边缘也有差异。真实系统输入法未在本批验证。

### 输入转换与原生编辑路径

固定两仓 InputTransformation.kt、TextFieldBuffer.kt 与 TextFieldState.kt 在本批相关路径一致。ByValue 保留返回原对象与返回提案对象的区别，其他值按最长公共前后缀更新受影响范围；MaxLength 以 UTF-16 单元检查整次提案。多个规则按序修改同一缓冲区，已有值和程序化 Edit 跳过转换。原生 TextBox.MaxLength 继续保留它自身的截断语义。

文本输入、原生剪切和粘贴、指针和按键选区、自动化 SetValue 接入此路径。原生键盘删除先由 TextBox 求出字符边界；同步纠正提案时保留撤销历史。采用项目固定 Avalonia 12.1.5 的 SanitizeInputText、SetTextFromEdit、SetTextFromInternalSynchronization 和 SnapshotUndoRedo，由测试约束这些内部方法入口。在 UTF-16 编辑状态中不暴露平台预编辑样式。拖放文本、辅助技术朗读最大长度尚未完成对照。

state-text-field 新增两个 filter 场景、28 次采样。定向替换、超长和含禁用字符时整次拒绝、程序化绕过及动态移除规则的文本、选区和焦点读数相同。28 张整图仍有原生文字及光标等差异。行为测试另覆盖真实 headless 剪贴板、撤销和重做、原生自动化及拒绝退格。

为让 SearchBarInputField 同时持有查询与原有 SearchBarState，本轮依据破坏性迁移授权将刚引入的 StateTextField.State 更名为 EditingState。两种控件共享原生编辑与自动化实现，原有搜索框展开 API 无需迁移。

### 多段编辑的范围

固定两仓的 Foundation 内部 ChangeTracker.kt 完全相同。TextFieldChanges 在每次 Replace 前将相邻或重叠的片段合并，并将后续片段的当前位置平移，原文范围保留在事务开始时的坐标系。正向遍历每一步重新读取项数，倒序按固定实现从末项向前。RevertAllChanges 清空记录。原生退格对重复字符优先使用删除后真实的插入符定位，避免仅按文本公共前缀把删除记到末尾。
双端 state-text-field 的两个 changes 场景共 20 次采样，分段范围、输入内容与选区均一致，包括重复字符的原位替换和退格。两种字段的实际图像仍保留文字、选择和装饰差异。

### 跨视图的撤销与重做

此前把撤销记录保存在原生编辑器，是为了让普通 TextBox 使用平台撤销。根据本轮职责调整授权与固定 Foundation TextUndoManager、TextUndoOperation、UndoState、internal/undo/UndoManager，状态式控件现由 TextFieldState 持有共享历史。普通 TextBox 的既有行为保留。具体状态式控件、编辑状态以及键盘快捷键提供共同入口；基类非虚方法的静态派发限制见用法。

记录保留一个待合并操作，已入栈容量 100；第一次撤销前先提交待合并操作并清理旧重做栈。单个有效范围记录增量，多段不连续编辑记录完整文本。插入、向前/向后删除分别按相邻索引和起始操作时间合并；换行、程序化事务及剪贴板边界分别保留。新的提交立即使重做不可用，即使它仍在暂存中。状态撤销不经过输入转换。

双端 text-field-history 在两种字段上共 36 次采样，连续输入与删除、复合程序化修改、恢复选区、撤销后的新分支和清空历史的全部结构化读数一致。36 张整图仍超差。StateTextFieldTests 另覆盖正好 5000ms、跨编辑器恢复、容量及回滚。

### 草稿快照

TextFieldState.Saver 保存已提交文本、两个选区端点和 TextUndoManager.Saver 的暂存、撤销及重做操作。上游另存的可选富文本样式依赖尚未移植的样式缓冲区。单个操作序列化时间戳、索引、前后文本及选区；固定 TextUndoOperation.Saver 不写入 canMerge，恢复后取默认 true。Avalonia 在快照边界保留这一行为，也保留尚未 flush 的新分支与原有 redo 栈。Restore 先核验两个栈均可从暂存前的文本回放，随后才公开新状态。快照不保留平台输入法会话。

text-field-history 的两个 restore 场景共 36 次采样，参考端执行真实 Saver，Avalonia 端执行 JSON 往返。恢复后的再次合并、撤销、重做、分支以及所有选区和可用性读数相同。36 张整图仍超差。行为测试另验证损坏快照、独立副本和撤销/重做同时非空。

### 状态字段的行数与换行显示

固定 Foundation 的 TextFieldLineLimits 区分单行与多行上下限。多行默认 1 到 Int.MAX_VALUE。Avalonia 的 MaxLines 以 0 表示无限，多行滚动轴为纵向，单行为横向。编辑区边界由现有布局和 ScrollViewer 执行。桌面 Enter 在多行插入 LF。单行显示转换仅修改送入 TextLayout 的字符，将 LF 替换为空格、CR 替换为 U+FEFF，保留 UTF-16 索引、原始选区和文本。普通 TextBox 和 SecureTextField 继续走各自的原生布局或掩码显示。

两份固定 BasicTextField.kt 在创建 TransformedTextFieldState 时记忆编辑状态、码点转换和输出转换，未将 lineLimits 作为键。因而单独修改行数时，换行显示转换仍沿用首次挂载的值。模板内的文本呈现器按相同生命周期选择转换，更换 EditingState 即使文本值相同也重新布局。

固定 TextFieldLayoutStateCache 按当前行模式即时设置 TextMeasurer.maxLines，单行上限为 1，即使旧的显示转换仍保留多行原文。因此从多行切到单行时，布局保留第一行。双端 text-field-lines 的 Filled 与 Search 共 20 次采样，字段边界、原文、选区结束位置及搜索提交次数都相同。20 张整图仍有文字或插入符差异。Filled 在输入换行及编辑区滚动两帧的图像重复采集有波动，Search 重采稳定。平台输入法组合输入的实机显示尚未经验证。

### 平台输入法选区

固定 Core 的 TextInputSession.skiko.kt 通过 editUntransformedTextAsUser 接收平台的选区事务。StateTextField 将输入法客户端的 Selection 和 SelectAll 作为一次提案传给 InputTransformation。转换可拒绝或改写选区。共享状态观察者及客户端只收到最终选区；纯选区变化不产生撤销操作。预编辑、周边文本、光标位置和输入面板通知仍经原生客户端传递。

2026-11-30 的 `state-text-field.filled.ime` 和 `outlined.ime` 分别经固定 Core 的 PlatformTextInputMethodRequest.editText 及 Avalonia 的真实客户端请求，覆盖定向选区与拒绝全选。运行 `20261130-023351-c80d6151` 中，20 个样本的文本、焦点、选区两端、提案次数全部相同，20 张整图仍有原文本框视觉差异。这里未操作实体 Windows 输入法或候选窗。

### 输出转换与选择

2026-11-30 维护者确认 StateTextField 及其搜索入口公开 `OutputTransformation`，以原文副本调用 `Action<TextFieldBuffer>`。固定 Foundation 的 OffsetMappingCalculator 按调用顺序记录每次插入、删除和替换；反向映射倒序读取同一记录。缓冲区的聚合 Changes 不足以重建这些边界。两个选区端点分别记住位于插入内容的哪一侧，删除隐藏区间时原文的多个位置也可落在同一显示位置。固定 Core 桌面平台的 TextInputSession.skiko.kt 读写原文，语义节点的 EditableText 和复制命令读取显示文本。

Avalonia 原生 TextBox 保留原文、原文选区和平台输入客户端。模板先排版显示文本，使用映射的 TextLine 供原生光标、选区背景、滚动及指针命中查询。行的可见宽度、换行和实际绘制来自同一份排版。固定 Avalonia 12.1.5 的 TextLayout 在行外缓存文本长度，跨行选区依赖 TextRunBounds 的源长度，这两个内部入口受回归用例约束。普通字符串和安全密码字段保留各自原有的渲染路径。

Filled 与 Outlined 各有两组双端用例，包含真鼠标点击、方向键穿过插入文本、反向选择、跨词移动、退格、整段替换、隐藏内容及希伯来文。运行 `20261130-032559-ba945392`、`032608-61fa7097`、`032618-33590a85`、`032627-853c14c3` 共 54 个采样，378 项原文、显示文本、两套选区和焦点读数相等；54 张整图仍有文字或光标栅格差异。控件测试另经搜索输入检查剪贴板、两侧指针命中、无障碍值、空草稿和替换回调，验证插入换行前后的光标坐标分别落在两行。真实平台输入法和屏幕阅读器仍待实机验证。

格式化金额的首尾也可能只存在于显示文本。在 `20261130-040538-d0c1813f` 中，原文为 `7`、显示为 `$7 USD` 时，Ctrl+End 后 Core 光标在 6，原生原文定位在显示位置 2。Home、End 和带 Shift 或文档修饰键的移动现使用实际显示行或文档边界，通过同一偏移映射保留光标在插入内容的哪一侧。多行 Shift+Home 保留原选择锚点。Filled、Outlined 两条金额时间线共 26 次采样，182 项原文、显示、选区和焦点比较相等，两组整图仍有栅格差异（`20261130-040713-fe8a1685`、`20261130-040721-6422657f`）。

### 输出转换的字符样式

固定两仓 `TextFieldBuffer.kt` 在当前输出字符串上表示样式区间，默认使用 `ExpandPolicy.AtEnd`。区间起点插入字符时整个区间后移，内部及终点插入时扩展；覆盖整个区间的替换先移除旧样式。纯样式变更可以进入 `Changes`，字符位置映射只记录实际编辑。保存的草稿、撤销和重做不携带样式，呈现器根据当前输出回调重建。缓存的字符串、区间及映射属于同一次回调的结果。

维护者批准了仅在 `OutputTransformation` 生效的 `TextFieldBuffer.AddStyle(style, start, end)`，首批属性为可空字重及纯色前景。以显示串中的 UTF-16 下标为界，按加入顺序逐属性覆盖。Filled、Outlined 与搜索输入沿用同一份塑形后的布局来绘制文字、定位光标与指针。选区前景和原生预编辑下划线继续参与呈现，密码遮蔽分支独立。

已确认的应用行为是带有效样式的输出仍按源字符区间复制和剪切，自动化 Value 暴露原文。单独插入的格式符不会进入源文本。固定 Core 的 `TextFieldSelectionState.kt` 复制当前显示串的子串；既有不含有效样式的输出继续采用该行为，自动化也继续读已有显示值。应用所见的原文以及显示用的区段都没有引入新的序列化格式。

Avalonia 12.1.5 会在字族回退时复用上一个文字区段的字形。真实 Catalog 的 Roboto 输入框显示希伯来文 `אבגד` 时，只把中间两字加粗，旧布局的总宽仍为 35.8671875 DIP。固定桌面 Core 绘制两侧的 Segoe UI Regular 和中间的 Segoe UI Bold，总宽为 37.703125 DIP。带字重的输出先由原生布局完成字体回退和双向塑形。若回退区段使用了错误的字重且同一字族提供另一字形，呈现器使用解析出的字族和实际逻辑区间重新排版，并在区段结束后恢复相邻文字的字重。字族取自布局，适用于应用指定的字体集合。三种输入入口的字重单独设置、与前景色一起设置都量得 37.703125 DIP。

`AddStyle` 按 UTF-16 记录区间。若在一个代理对的两个 UTF-16 单元之间切换样式，两个文本引擎的塑形和点击位置不同。例如只给 `A😀B` 中一个代理单元加样式时，固定桌面 Core 的整行宽为 55.234375 DIP，Avalonia 仍把 emoji 作为一个字形簇绘制，宽 43.875 DIP。两端的键盘方向键都跨过完整字素。样式覆盖整个字素时，组合重音的总宽与按键边界一致，完整 emoji 的加粗总宽仍有约 0.32 DIP 的平台差异。

同一字素中的不同 Unicode 标量可以有不同的有效字重。固定 Core 的段落布局会为这类变化单独塑形，鼠标有时能点到原字素内部。例如在 `Ae\u0301B` 中仅加粗重音符号，点击 e 与重音之间后按 Delete 删除重音，编辑状态得到 `AeB`。从 e 前按一次普通右方向键则跨过完整字素。三个输入入口均以实际文字布局定位指针，并以原显示串的字素边界处理方向键与向前删除，源文本和显示文本继续通过原有映射转换。如果重音由格式化回调插入，点击该显示位置后键入只改变原文中的相应位置。只删除显示重音的操作保留原文和光标所在边缘。

Avalonia 的 `FormattedTextSource` 会把区段长度向上取整到整个字素。若在合法标量之间确有字重变化，内部文本源在选中的边界提供独立的原生 `TextCharacters`。两个内容相同的底层字符串在这些边界交替使用，避免字体回退时格式化器把相邻的连续内存再次合并。区段以原索引指向同一文本内容，重新选择字形、换行、字体度量和指针几何仍由原生排版处理。

对 `Ae\u0301B` 中单独的组合锐音设置纯色前景时，固定桌面 Core 仍可把 e 和锐音塑形为同一个 é。它重复使用已塑形字形的编号、偏移和 advance，将字形交给覆盖该区间的笔刷。簇内的分界取决于已覆盖的 UTF-8 字节数占整簇的比例，因此锐音会同时给底字的一部分着色。RTL 从簇的右端计算。字形边缘保留字体抗锯齿，前景区段之间使用硬矩形裁剪。参见固定 SkParagraph 的 [Run.cpp](https://github.com/JetBrains/skia/blob/2ca5fe6a8170e2f55f519d9de083be4dccc06e70/modules/skparagraph/src/Run.cpp#L297-L315) 和 [TextLine.cpp](https://github.com/JetBrains/skia/blob/2ca5fe6a8170e2f55f519d9de083be4dccc06e70/modules/skparagraph/src/TextLine.cpp#L349-L399)。

三个输入入口在既有的 `OutputTextLine.Draw` 内绘制颜色片段。指针、光标和编辑操作继续读取原生文本行。半透明或全透明的片段直接取代相应区域的前景，每个像素只混合一次。应用显式提供选区前景时，覆盖范围沿用呈现器的原生字形。应用只选中组成 é 的 e 时，整个 é 仍使用该选区前景。只选重音时仍可见输出转换指定的前景。

Avalonia 12.1.5 的窗口合成器会把普通矩形裁剪记录为开启抗锯齿的圆角矩形。这里在局部绘制命令中回放原生字形及装饰，由即时绘图上下文施加矩形裁剪。竖向裁剪考虑了字体的升部、降部与指定行高，例如设置较小行高时，只有位于裁剪盒内的墨迹会参与局部着色。使用字体回退的完整单行读取实际塑形字体的 Skia 度量。这样，即使字体的彩色图层高于 Avalonia 文本行报告的升部，切换前景仍保留图层边缘及其原有透明度。多行或混合排版中，无法确定参考裁剪范围的片段沿用原生绘制。同一字形段使用相对渐变等应用笔刷时也沿用原生绘制，保留笔刷的坐标。

若字体将两个组合标记绘成多个字形，而 Avalonia 对这些字形只提供同一个来源索引，就无法从该索引判断某个标记对应的具体字形。固定桌面 Core 有时保留这项信息，例如 Segoe UI 中的组合锐音加分音符。此类边界沿用原生绘制，避免把底字误染。只给一个代理单元设置样式时，固定 Core 还可能产生未配对的 UTF-16 单元。Avalonia 在点击、键入、删除或复制时均保持完整标量。
