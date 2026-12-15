# SecureTextField 内部机制与维护说明

## 1. 上游基线与职责映射

固定 AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c` 与 Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。

| 上游文件 / 职责 | 本地入口 |
| --- | --- |
| Material3 `SecureTextField.kt`：Filled/Outlined 安全字段、默认 System | `SecureTextField.TextObfuscationModeProperty`、两个既有安全主题 |
| Foundation `text/BasicSecureTextField.kt`：`PasswordInputTransformation` / `SecureTextFieldController` | `SecureTextField.ApplyUserChange`、1500ms scope delay、失焦清理 |
| Foundation `text/input/TextObfuscationMode.kt` | `TextObfuscationMode`；[遮挡与揭示状态](SecureTextField.Obfuscation.cs)决定可见文字和 UTF-16 映射，[共享呈现器](../TextField/SecureTextPresenter.cs)负责排版 |
| Core `skikoMain/.../BasicSecureTextField.skiko.kt` 的 `SplitVisibilitySettings(false,false)` | System 新输入不揭示，RevealLastTyped 仍允许 |
| DisableCutCopy、password semantics、secure IME | 既有附加限制 + 专用 automation peer + `SecureTextInputMethodClient` |
| TextField 装饰、布局与动画 | 继续复用 [TextField](../TextField/INTERNALS.md)，仅共享模板的 TextPresenter 改为兼容派生类型 |

## 2. 关键机制与架构契约

TextBox 始终拥有 Text、选区、Caret、撤销与原生输入；内部 presenter 不改写 Text。
本轮授权调整了选区与光标的绘制时机，复用状态框的[桌面坐标规则](../TextField/INTERNALS.md#选区与光标绘制本轮授权)，按遮蔽后显示单元决定末字符光标高度。命中与编辑仍使用原生偏移。
普通 TextBox 直接使用 base.CreateTextLayout，不改变原模板契约、布局和选择行为。
新控件保留 native layout 的约束、选择颜色和预编辑下划线。先按代码点构造显示字符串并真实 shaping，
模板只通过 `IPasswordProjection` 接收预编辑通知、下划线选择和显示文字映射，揭示策略仍由安全编辑器持有。状态编辑器只对允许周边文字的原生客户端处理选区。单行提交先经过控件类处理器，已处理的按键不会再次送到模板。

补充字符压缩为一个 mask 后，[SecureTextSource](../TextField/SecureTextSource.cs) 将实际 glyph clusters 投影回原 UTF-16 索引，保留 glyph、
fallback 字体、bidi、advance 和 offset。最终 TextRun 只持有安全占位文字，不含隐藏原文；输入状态不复制。
原生 Backspace 还会检查占位串的 Unicode 边界，故新字段在此前把真实 surrogate pair 设为原生删除选区，
避免其把同一 mask cluster 再细分。原生编辑、命中和撤销仍执行真实修改；普通 TextBox 不采用此接入。

用户输入判定保留固定 `changes.getRange(0).length == 1` 和无选区条件；同一插入位置不重置 1500ms，
不同位置通过取消前次等待再启动共享 scope.DelayAsync。该 delay 不受 DurationScale 影响，不请求动画帧。

本轮授权修正计时的所有权。原先附树时持有子作用域，父作用域原位结束后，取消计时却没有撤销显示。
现在仅为新截止时间取得当前作用域。Lifetime 结束时同步遮蔽，计时完成或失败时也只收回对应的显示。
普通输入和单字符预编辑都在失效当下撤销，后续编辑会使用新作用域，详见
`EndingTheScopeWhileFocused_HidesImmediatelyAndAllowsTheNextEdit`。旧版本应在主动重建作用域前切到 Hidden。
失焦、Hidden/Visible、卸载取消并隐藏；System 与 RevealLastTyped 互换保持已揭示位置，下一次 System 用户编辑隐藏。
程序替换和撤销重做不走 input transformation。直接更新 Text 或从状态拉取新文字时立即隐藏。原生快捷键撤销重做在原截止时间内只允许显示同位置的原输入单元。键盘删除隐藏。
本轮授权修订“导航与选区变化不隐藏”。固定两仓的 `TransformedTextFieldState.selectCharsIn` 经 `editAsUser` 应用过滤器。
`BasicSecureTextField.kt` 的 `PasswordInputTransformation` 在没有单次插入时结束揭示。`secure-mask.bidi` 用方向键验证了这一点，`paired-ligature` 则验证直接写选区保留揭示。
旧实现仅在应用提供过滤器时处理用户选区变更。现在没有应用过滤器也会隐藏，点击、拖选和键盘移动都复用 `FilterSelection`。应用直接设置选区或调用 `SelectAll()` 仍保留原截止时间。
粘贴拦截后重新进入同一原生 OnTextInput，保留首行、最大长度和选区替换，并让单字符粘贴采用相同显示规则。
拦截位于公开 PastingFromClipboardEvent.RouteFinished，先允许控件及祖先处理器取消，再接管原生 Paste 后续动作；
进程级订阅仅根据事件 Source 分派，不持有控件实例。
原生 Paste 的独立 undo 快照通过固定 Avalonia 12.1.5 SnapshotUndoRedo(bool) 的单一 UnsafeAccessor 保留；
不能删为计数式输入快照。剪贴板仅捕获原生同样四类预期错误，其他错误仍暴露。该内部签名需随 Avalonia 升级核验。

新控件保持 IsSecure，不能以换主题撤去输入限制。原附加属性兼容入口仍可释放自己的限制并恢复绑定。
新 automation peer 返回空 Value、不发布密码值变化。可用且非只读时沿当前模式的用户输入规则接收替换，默认 System 在桌面始终遮蔽新输入。
IME 包装真实客户端，转发光标、预编辑、重置和激活通知；明确 SupportsSurroundingText=false，并返回空周边文本/选区。
不隐藏 accessibility 树，不在视觉失焦时把限制解除。包装随卸载解除订阅。
原生预编辑以单独的显示插入呈现；遮蔽路径把已提交的 reveal 索引映射过预编辑插入区，
避免移动光标后启动组合输入意外揭示其他已提交字符。

## 3. 已确认决定与已知差异

`SecureTextField` 保留单一原生编辑器，通过 presenter、automation peer 和包装的 IME 客户端隔离密码的显示与导出。基于原生 `TextBox` 的附加样式仍兼容，迁移约束见[用法](README.md#内容槽与定制)。
安全控件的自动化不向客户端导出原文，统一以空 Value 表示；这是 UIA 适配，不声明与 Compose 语义树字段逐项相同。

IME 组合输入的事务边界采用下文确认的原生清除规则。
**本轮授权的显示差异。** 固定 AndroidX 和 Core 的 `BasicSecureTextField.kt` 从 UTF-16 变更范围取得 revealCodepointIndex，显示时却以代码点索引匹配。旧实现跟随此规则，并允许程序换文后沿用揭示位置。双端合成样本 `after-surrogate` 在 😀ab 的第 2 个 UTF-16 偏移插入 x，原先两端均显示 ••a•。`program` 将用户输入的 a 替换为 z 后两端都显示了 z。两者都可能展示用户未输入的旧值或新值。
现在按 UTF-16 偏移匹配通过过滤器的实际单元，每个隐藏代码点仍显示一个遮蔽符。仅保留用于比对的一个字符，截止时同步清除。预编辑只能揭示当前组合片段。原样保留这两类双端差异和时间点，显示与底层 TextRuns 另有本地断言。回退影响和迁移见[用法](README.md)。
原生 `TextBox.HandleTextInput` 在 `TextChanging` 返回后还会通过双向模板再写入原文字及光标。回调中切换账号时，最外层编辑结束后才同步新状态，旧提案不能回写新历史、选区或发起揭示。
旧 TextBox 和新控件均由安全样式的附加行为包装原生 IME 客户端。焦点内切换样式时请求输入法重新查询客户端，卸载样式时恢复原生行为。旧 TextBox 路径仍无末字符揭示，原生显示和自动化的边界见下节。
**未经验证**：真实系统 IME、屏幕阅读器、触摸、平台剪贴板失败和跨平台；原生 UTF-16 编辑、Visible 失焦行为与目标不声明一致。
**本轮授权修正遮蔽连字。** 旧实现为防止检查原文，遇到遮蔽投影就按整个字形处理。Roboto 的 `ffi` 可以同时包含两个遮蔽符和一个输入字母。按 Delete 会把还应保留的字母也删掉。字形为 `fi` 且第二个位置对应补充字符时也会多删。
现在用实际显示串查找字素边界，必要时通过已有的显示到原文偏移表转换。字形、宽度和原生编辑器的 UTF-16 索引都保留。字形段内不放隐藏文字。
`secure-mask` 直接读取两端实际显示串、原文长度与选区、行宽和光标，六种合成输入的 39 个样本这些读数均相同。覆盖默认遮蔽、拉丁连字、希伯来文与最后输入的拉丁字母、阿拉伯文回退。**本轮授权修正单行视口。** 固定 `BasicSecureTextField.kt` 指定 `TextFieldLineLimits.SingleLine`。本地过去在安全策略内重写了一份属性清单，漏掉两个滚动方向。现在直接复用 [TextFieldLineLimits](../TextField/TextFieldLineLimits.cs) 并在卸载时恢复绑定。[实际裁剪区和首行下缘](../TextField/INTERNALS.md#单行编辑视口本轮授权) 分别观测，阿拉伯文的 7 张图不再多出最下方一排，39 张图均在原容差内。其他字体、任意组合和系统输入法仍需分别验证。
TextField 标签尺寸插值、空编辑行高度和禁用状态回落的既有差异继续按其文档报告。

### 显示与自动化隔离（本轮授权）

固定两仓 `BasicSecureTextField.kt` 在 Visible 也设置 ContentType.Password，同时标注是否遮蔽。
本轮决定在本地分离可见内容和导出。固定 Avalonia 12.1.5 的 `TextBoxAutomationPeer.GetDisplayedText` 在遮蔽符为零或 RevealPassword 开启时返回明文，通知的旧值和新值也走该路径。旧用例直接断言过该行为。
使用新建和已有的 peer 输入合成文本，修复前附加限制仍允许原生和状态框返回原文。保护条件仅由 PasswordChar、Pin、Password 或敏感标志提供时，状态框的原生 Copy 和 Cut 也会导出。

原生 TextBox 的 peer 由控件创建并缓存。替换模板无法收回已创建的对象。对旧的原生安全主题用可释放的属性值固定初始非零遮蔽符和隐藏状态，应用的绑定仍保留。
状态框与专用安全框有自己的自动化对象，允许显示。状态框的剪贴板、输入法周边文字、拖入与值通知共用保护条件。进入保护时同时撤销旧客户端和可对外通知的上一份值。
[导出回归](../../../../tests/Material3Expressive.Tests/PasswordExportTests.cs) 验证已创建的对象、双向切换、应用绑定恢复和重新挂载。原生可见和自定义遮蔽符的交互迁移到受保护的编辑器，原生安全模板继续核对遮蔽、选区、撤销和输入限制。
[调用方与回退](README.md#旧安全主题迁移本轮授权) 适用于两种外观。

本轮授权让 [MaterialSecureTextField](MaterialSecureTextField.cs) 在设置临时值之前登记每个编辑器的保护状态。旧实现写完属性才登记，遮蔽符的变更回调若关闭策略就无法释放键盘和单行限制，立即重开还会重复登记。回调同步改变保护开关时，当前安装或解除完成后再按最终值收敛。重开会重新读取刚恢复的遮蔽符。撤销客户端先清理登记再结束预编辑，避免清掉回调取得的新客户端。不同编辑器仍独立处理。验证见 [SecureTextFieldTests](../../../../tests/Material3Expressive.Tests/SecureTextFieldTests.cs) 的激活、解除和跨框回调。

## 4. 验证入口

`SecureTextFieldTests` 保留旧路径的模板、输入限制、绑定、原生 automation/IME 和 UTF-16 边界回归。
`SecureTextObfuscationTests` 验证两种主题的默认遮蔽、显式揭示的精确截止时间、重置/同位置替换、程序修改、模式、失焦/卸载、粘贴、导出与预编辑保护。
回归包括 LTR/RTL 字形数、光标、命中、删除及选区，以及取消粘贴、撤销重做和卸载时的计时器清理。

`SecureTextFieldObfuscationCases.cs` / `.kt` 的 `secure-obfuscation` 实际操作两端安全字段，覆盖 Filled/Outlined、
四模式、连续输入、替换、多字符输入、程序修改、失焦、模式切换、禁用与补充字符，使用相同计时及真实显示字符串。
公开 cursor color 在两端均透明，隔离未虚拟化的原生光标时钟，其他文字和装饰保留。
显示读数来自实际 shaping 后的显示 TextRuns（投影前）；不把用于原生 UTF-16 索引的安全占位串误报为显示文本。
必要文字例外及原理由见 [VisualParity 决定](../../../../tests/VisualParity/DECISIONS.md#securetextfield-遮蔽呈现的必要文字覆盖)。
命令：`./tests/VisualParity/parity.ps1 self-test -NoRestore --family secure-obfuscation`。
`secure-ime` 对照 Core `DesktopTextInputService2` 收到的 AWT `InputMethodEvent` 与 Avalonia `TextInputMethodClient.SetPreeditText`。两种外观均覆盖省略模式的默认输入与显式 `RevealLastTyped` 下的组合、取消和提交。两者都经平台适配器，实际系统候选窗须在设备上验证。

两组场景中，`RevealLastTyped` 与 `Visible` 显示的字母或数字可能出现字形边缘栅格差异。`secure-obfuscation` 的 Filled 禁用场景在切换当帧还保留聚焦指示线，下一帧才更新，见 [TextField 的禁用路径](../TextField/INTERNALS.md)。

## 外部编辑状态（本轮授权）

固定 `BasicSecureTextField.kt` 接收 `TextFieldState`。旧版仅靠原生 TextBox 存储，能保留现有绑定和撤销，但应用不能持有选区和历史。新增可选 `EditingState` 后仍使用同一原生输入通道。两类编辑器共用 `TextFieldState.NativeEditBuffer`，由实际终点定位重复字符的删除。用户变换结束后才一次发布文本和两端，预编辑不作为已提交内容发布。禁用撤销时，新的密码修改清除所绑定状态中的历史。

Avalonia 12.1.5 的 `TextBox.Undo/Redo` 不是虚方法。`UndoRedoHelper` 只有存在前一节点时才可撤销。绑定期间临时将原生 `UndoLimit` 设为 1，并通过控件及快捷键调用应用状态的历史。即使切换到相同文字，旧原生撤销也不能恢复另一账号的值。切换取消揭示及旧 IME 客户端，丢弃尚未返回的粘贴和换源前的过滤结果。回退到原生模式时先解除 `EditingState`，再由调用方恢复需要的 `Text` 绑定。验证见 `SecureTextObfuscationTests.ExternalPassword*`。

## 键盘与排版（本轮授权）

原样式把键盘类型固定为 Password，导致数字 PIN 也请求全键盘。固定 Foundation `KeyboardOptions.SecureTextField` 提供密码默认值并允许覆盖。Avalonia 仅区分 Pin 与 Password，无法表达 PasswordVisible 的独立敏感类型。本轮允许这两种类型，其他值强制为 Password，并保留单行、禁止建议和敏感标志，避免解除保密措施。原生附加样式仍固定 Password。移除 Pin 配置即可回到默认值。

固定 Avalonia `InputMethodManager` 在安装客户端和 reset 时读取键盘选项。聚焦期间更新选项请求 reset。Android 后端在安装客户端时主动显示键盘，故延迟唤起也会延迟该焦点会话的预编辑，直到点按或显式请求。设回 `ShowKeyboardOnFocus=true` 即恢复默认。宿主直接提交和 Enter 共用同一动作派发，Android 后端可能先移动焦点再合成 Enter，具体设备顺序未验证。调用方不应重复派发。

`TextLayoutChanged` 复用 `MaterialTextLayoutEventArgs`，只在有订阅且实际布局或呈现器尺寸更换时发布。读者看到遮挡和 UTF-16 映射之后的原生排版。真实系统 IME、候选窗、语言和平台软键盘布局不能由 Headless 的选项及客户端检查推定。验证见 `SecureKeyboard*`、`SecureLayoutReports*` 和 `secure-keyboard-action`。

## 桌面 Enter 提交

固定 `SecureTextField.kt` 的 `onKeyboardAction` 和 Core `KeyMapping.skiko.kt` 定义单行 NEW_LINE 与修饰键的处理。可编辑时按 `TextInputOptions.ReturnKeyType` 选择动作，Return 对应 None，None / Default 跳过自定义处理器。Done 在桌面只消费按键。`secure-keyboard-action` 观察输入框、父级按键及焦点导航。

### 密码输入转换

`SecureTextField.InputTransformation` 复用 `TextFieldInputTransformation` 与 `TextFieldBuffer`，按固定 Foundation 在 `PasswordInputTransformation` 前执行。最终变更范围决定是否揭示一个 UTF-16 单元；外部应用赋值绕过转换。

预编辑先经过应用规则。规则接受组合内容时转交原生客户端；改写文本或选区时按照固定 Foundation 的同步路径结束这段组合并通知输入法重新同步。原生清除后提交仍遵循下方决定。

`secure-obfuscation.dynamic.*.pin` 对照键入与语义插入，行为测试另覆盖剪贴板、IME 客户端、自动化写入、双向绑定和原生撤销重做。

### 单字符预编辑的揭示与清除

默认 `System` 在桌面遮蔽预编辑。Foundation 的 `TransformedTextFieldState.calculateTransformedText` 在代码点转换改变文字时重新构造序列，只映射选区和组合范围，未转发 `composingAnnotations`。此时呈现器不叠加原生预编辑下划线。

`RevealLastTyped` 揭示一个 UTF-16 单元的预编辑。固定 `BasicSecureTextField` 在同位置替换时保留原 1500ms 截止时间。呈现器只揭示当前组合片段，多个 UTF-16 单元会清除旧揭示。此模式不叠加原生下划线。

Avalonia 的清除通知未区分取消和提交前清除。两者均立即遮蔽，随后提交的文字按新输入计时。`secure-ime` 与 `SecureTextObfuscationTests` 分别验证取消、提交、同位置替换和前置代理对。
