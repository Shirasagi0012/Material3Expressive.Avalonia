# CheckBox 内部机制与维护说明

## 1. 上游基线与职责映射

基线身份见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)：AndroidX
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`（Material3 `1.5.0`）为默认逻辑依据，
Compose Multiplatform Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`（`v1.13.0`）
为桌面平台依据。组件源为 [Checkbox.kt（AndroidX）](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Checkbox.kt) / [Core 固定提交](https://github.com/JetBrains/compose-multiplatform-core/blob/81dc27113bb08670ce8db88a70bdb2bff2328c06/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Checkbox.kt)，
路径前缀为 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。

| 上游职责 / 关键符号 | 本地职责 |
| --- | --- |
| `Checkbox` / `TriStateCheckbox`、`CheckboxImpl` | [CheckBox.axaml](CheckBox.axaml) 隐式原生主题 |
| `CheckboxColors`、`CheckboxDefaults` 与 Checkbox Token | [CheckBoxAppearance.cs](CheckBoxAppearance.cs)、[CheckBoxTokenSource.cs](CheckBoxTokenSource.cs)、[Token 入口](../../Tokens/MaterialTokens.Comp.CheckBox.cs) |
| `minimumInteractiveComponentSize`、padding、requiredSize | [SelectionRowLayout.cs](../../Foundation/Interaction/SelectionRowLayout.cs) 区分指示器与可选内容 |
| `CheckboxImpl` 的 Transition、勾号路径与绘制分支 | [CheckBoxIndicator.cs](CheckBoxIndicator.cs)；Skia 绘制与 VisualAnimationScope 生命周期 |
| Core `CanvasDrawScope` / `SkiaBackedPaint` | 指示器中 Float 物理像素路径、Stroke 的实际 Paint 配置 |

## 2. 关键机制与架构契约

指示器画布尺寸与外留白由组件 `IndicatorSize` / `IndicatorPadding` Token 同步传入内部布局、Surface 和绘制；布局槽取画布加两侧留白，并分别与最小交互宽高比较。默认值仍为 20 DIP 与四边 2 DIP，描边、波纹和焦点配置独立保留。
Compact 通过 `StateLayerSize` 与 `FocusRingCornerRadius` 同步缩小反馈，波纹半径取状态层直径的一半。
指示器留白和交互下限各自生效，外部设置的 `MaterialInteractiveSize.Minimum` 优先于密度默认值。

内部 motion 输入以 null 表示尚未绑定；挂载、重挂或资源临时失效时不构造无效弹簧，恢复后提交当前目标。已有动画保留其已捕获规格，不以 Expressive 常量补齐配置。

勾号形变及选中/取消颜色动画规格由组件 Token 引用系统 motion，经主题传入 Indicator 配置属性；动画只读取当前有效规格，不在内部重新解析 Token 或补 Expressive 默认。完整 CheckBoxColors 与描边的 null 语义保持不变。

固定基线 `isCheckboxStylingFixEnabled=false`：画布为 20 DIP、外留白 2 DIP、圆角 2 DIP、
默认布局槽 48 DIP。不提前采用 flag 开启后的 18 DIP 画布或新勾号坐标。
`DisabledCheckmarkColor` 保留公开槽，但此分支仍用 checkedCheckmarkColor 绘制禁用勾号。
透明色使用透明黑，不能用 Avalonia 透明白替换而改变颜色插值。
默认描边按 `floor(2 * density)` 取物理像素宽度，显式 Stroke 则将 DIP 直接乘 density；
Dashes / DashOffset 也是绝对 DIP，不是 Avalonia Pen 的笔宽倍数。

`SelectionRowLayout` 的受限居中先按正常 48 DIP 槽舍入，再对受约束偏移截断，不能合并为一次连续计算。
有 Content 时透明根布局让整行参与命中；无 Content 时只保留默认 24×24 DIP 指示器命中区域。
该组合对应上游 `CheckboxWithTextSample` 把 toggleable 放在外层行上的用法，
不意味着 Checkbox Composable 自带标签槽。RTL 镜像内容行，指示器绕过自动镜像以保留勾号方向。

Indicator 不写原生状态。勾号片段以 Skia PathMeasure 绘制，draw fraction 和中心吸附共享 Transition：
进入选中/不确定使用 DefaultSpatial；离开至 false 的相关分支保留 100ms Snap delay。
颜色消费 Animatable，选中使用 DefaultEffects，未选中使用 FastEffects；
禁用 box/border 直接到目标，重新启用时从新目标建立颜色状态，勾号颜色仍走自身动画。
目标在共享时钟的相应重组帧合并；只有状态目标改变才启动 Transition 帧循环，完成即取消等待，
避免 idle 异步唤醒让首帧注册漂移。detach 和模板替换释放订阅、帧等待与动画。

Surface 与共享交互控制器提供无界、固定 20 DIP 半径的 ripple。输入、命令和自动化仍属于
原生 CheckBox；不要用共享反馈控制器再次切换状态。

`CheckBoxAppearance.InteractionSource` 将源通过模板传到 Indicator，挂载后连接已有交互控制器。
null 使用该模板实例的内部源；替换源重建 indication，清除旧 ripple 和状态层，不重放旧事件。
卸载/模板替换断开源，原生未结束输入通过对应 Cancel/Exit 事件结束。选择和三态循环仍由原生控件负责。
此入口对应固定 CheckboxImpl 的 triStateToggleable interactionSource 参数，两份固定上游文件一致。
焦点环使用同一 ripple 的订阅生命周期，切换 Opacity / InsetRing 更新配置并保留活动反馈。
描边、波纹和焦点轮廓配置独立于 IndicatorSize / IndicatorPadding。共享规则见 [Interaction](../../Foundation/Interaction/README.md)。

## 3. 已确认决定与已知差异

确认依据与历史观测保留自[拆分前组件记录](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/cbbd37e1f85ea992287108235a707b8d87bf30eb/src/Material3Expressive/Components/CheckBox/README.md)。

2026-10-03，维护者要求合并为原生 CheckBox，并确认“这两方面保留原生状态切换和键盘行为即可。按这个方案实施”。
因此复用两态/三态循环、默认双向绑定、状态先于 Click/Command 的顺序和 Enter 按下激活，
避免两套相似控件及转发 API。Compose 的外部状态写回、三态只请求动作及 Enter 松开激活不同；
这一接受仅覆盖原生适配，不批准其他视觉或语义偏离。

自定义描边另有明确例外：固定 Core 的 SkiaBackedPaint 缓存初始 Join 为 Round，底层实际为 Miter；
首次请求 Round 可跳过底层赋值。独立 Paint 诊断将 `checkbox.static.stroke.round.on` 差异定位在勾号转角。
维护者同日要求“这是上游 bug，始终按参数画出圆角”。本地始终将 Cap / Join / MiterLimit 写入真实 Paint，
默认 Miter 不受影响；仅适用于 CheckBox 自定义描边，不构成修复所有上游 bug 的通用授权。

`CheckBoxDisplay` 继承 TemplatedControl，
复用 CheckBoxIndicator 的全部绘制/动画，主题只保留 padding、requiredSize 与居中。
对应固定 `CheckboxImpl` 的 `onClick=null` 分支，不创建输入、indication 或 ToggleProvider，也不读取交互最小尺寸。
`SelectionDisplayLayout` 与 RadioButtonDisplay 共用 requiredSize 的受限居中溢出；不是新的交互层。
原生 CheckBox 的已接受状态/键盘行为继续有效，无破坏性迁移。

共享反馈与桌面焦点由[键盘职责](../../../../docs/DECISIONS.md)及
[Core Desktop 焦点](../../../../docs/DECISIONS.md)维护。

`CheckBoxStroke.PathEffect` 对应固定 `Checkbox.kt` 传给勾号与外框的 Stroke。
组件本来就在 Skia 物理像素坐标绘制，直接设置 Paint.PathEffect 保留同一语义。
沿用 ProgressIndicatorStroke 的物理像素、调用者持有资源约定；非 null 效果覆盖 DIP dash 便捷参数，
null 恢复 dash/default。交互与展示入口共享绘制和状态动画。
默认交互控件的焦点轮廓是 24 DIP 反馈区域的 25% 圆角。
文字栅格、真实辅助技术、完整桌面输入和非 Windows 平台未经双端验收。selection-source 部分 Core 重复捕获出现最大单通道 1 的变化，稳定性门禁保留原始失败。

## 4. 验证入口

- `SelectionDisplayTests` 检查 null-callback 展示尺寸、自动化操作缺席、父级输入所有权、绑定与动态 Token；双端 `selection-display` 覆盖三态、禁用、主题、RTL、紧约束及反向动画。

- `CheckBoxTests` 和 `SelectionControlHitTests` 检查原生输入、状态/命令顺序、内容命中、主题及生命周期。
- `SelectionDensityTokenTests` 检查尺寸与留白的动态资源覆盖。
- `SelectionInteractionSourceTests` 检查配对、源替换、重挂及外部交互反馈。
- `CheckBoxPathEffectTests` 检查实际像素变化、清除恢复、DIP/物理像素密度、显式效果优先级和调用者资源存活；
  `checkbox-path-effect` 双端用例覆盖 corner、dash、组合效果、三态/RTL、途中反向与运行时替换。
- 双端 `CheckBoxCases.cs` / `CheckBoxCases.kt` 的族名为 `checkbox`，共享源用例为 `selection-source`。精确比较保留第 3 节已接受的原生适配及已知像素差异。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter 'FullyQualifiedName~CheckBoxTests|FullyQualifiedName~SelectionDensityTokenTests|FullyQualifiedName~SelectionInteractionSourceTests'
./tests/VisualParity/parity.ps1 self-test --family checkbox
./tests/VisualParity/parity.ps1 self-test --family selection-source
```

指示部件的动画随[当前挂载](../../../../docs/DECISIONS.md#77-随视觉挂载存活的动画本轮授权)创建。
同一轮移到另一个容器，旧父级的延迟清理不会取消新挂载的动画。
`SelectionDisplayTests.SelectionStillAnimatesAfterMovingToAnotherScope` 同时检查中间值、终点和离树后的帧等待。
