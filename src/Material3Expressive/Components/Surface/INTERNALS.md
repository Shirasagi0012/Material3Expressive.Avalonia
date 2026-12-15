# Surface 内部机制与维护说明

## 1. 上游基线与职责映射

固定版本以 [upstream-baseline.json](../../../../docs/upstream-baseline.json) 为准。AndroidX Material3 使用
`919e948eaa351c590e7e6fc89d4014fad7a6e78c`；Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。
下列 Material3 文件位于 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/`。
Foundation 的源码版本按 `androidx.composeCommit` 读取。

| 上游文件 / 关键符号 | 本地入口 |
| --- | --- |
| [Surface.kt](https://github.com/androidx/androidx/blob/919e948eaa351c590e7e6fc89d4014fad7a6e78c/compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Surface.kt)：`Surface`、`LocalAbsoluteTonalElevation` | [MaterialSurface.cs](MaterialSurface.cs)：Child、绘制层次与 tonal elevation 继承 |
| `ColorScheme.kt`：`surfaceColorAtElevation`、`applyTonalElevation` | `ResolveEffectiveBackground` 与 `TonalOverlayAlpha`，通过现有 ColorComposite 合成 |
| `compose/foundation/foundation/src/commonMain/kotlin/androidx/compose/foundation/border/BorderLogic.kt` 的 `drawBorder` / `createRoundRectPath` | [SurfaceOutline.cs](SurfaceOutline.cs) 负责物理像素描边与圆角内缩 |
| `internal/AnimatedShape.kt` 与共享 indication / ripple | [AnimatedCornerRadius](../../Foundation/Interaction/AnimatedCornerRadius.cs)、[MaterialInteractionController](../../Foundation/Interaction/MaterialInteractionController.cs)，Surface 只呈现其结果 |
| Material 表面与内容颜色默认值 | [Surface.axaml](Surface.axaml)：隐式主题使用 Surface / OnSurface；组件模板的绑定优先 |
| `Surface(onClick)` / `Surface(selected, onClick)` / `Surface(checked, onCheckedChange)` | `ClickableSurface` / `SelectableSurface` / `ToggleableSurface`；复用 MaterialSurface、ButtonLayout 与共享输入事件流 |

静态 MaterialSurface 的交互输入、语义及点击执行仍属于外部 owner；三个交互组件作为独立 owner
消费相同绘制能力。固定 AndroidX 与 Core 的 Surface.kt 内容相同。

## 2. 关键机制与架构契约

`Shape` 接入共享 `MaterialShape`，映射固定 Foundation `shape/CutCornerShape.kt` / `CornerBasedShape.kt`，
通用边框映射 Foundation 的 `BorderLogic.kt::createDrawGenericBorderWithImageBitmap`，
焦点边框映射 material3-ripple 的 `Border.kt::createDrawGenericBorder`。
普通描边用实际路径的物理边界裁定线宽上限和是否填满，边界可以小于或超出布局盒。
离屏位图按路径宽高向上取整，任一轴超出已有缓存时重建，缩小时只取当前路径大小的源区域。
焦点环的线宽上限仍按反馈区域和各自内缩量计算。
四个 `RelativeScalar` 保留 DIP/百分比，先在物理 Float 坐标归一化，再返回 DIP。
切角全部为零时按 Rectangle 分支呈现边框与焦点。通用路径的焦点环共用同一轮廓，内外描边各自缓存遮罩，先画内环再画外环。
路径快照的 FillRule 与 Transform 必须传到 Skia；多轮廓 EvenOdd 尤其不能在 AddPath 后恢复为 Winding。
Shape 变更与尺寸/方向变化同步更新几何；只在挂载期间订阅其属性，换源先退订，重挂读取最新值。
交互状态层透明度与波纹动画帧仅刷新交互覆盖层，不重建轮廓路径；`UpdateShape` 按轮廓输入缓存快照，输入未变时复用既有 `PathGeometry`。
`MaterialSurface` 显式实现 `ICustomHitTest`，直接对 UI 线程同步轮廓（或圆角矩形）与有效背景做命中判定，避免 Avalonia 12 新建 `Geometry` 在合成器批次提交前 `ServerCompositionSimpleGeometry.GeometryImpl` 为 `null` 导致的穿透帧。
普通 `CornerRadius` 仍独立保留；Shape 清空后恢复。同族 CutCornerShape 复用现有播放器的四角尺寸插值，
自定义路径直接切换，不执行任意路径插值。通用边框的渐变尺寸取 ceil 后的路径缓存，原点保持在布局坐标原点；
遮罩单独移到路径 bounds，不能把画刷原点一起移到 bounds，也不能只移动裁剪区域而不移动遮罩。
API 与历史范围修订见 [共享决定 §35](../../../../docs/DECISIONS.md#35-surface-与-card-的显式路径形状)。

Surface 主题将系统 Shadow、Surface、SurfaceTint、EffectsDefault 和四个 state-layer opacity
Token 绑定到内部配置属性；绘制、形状动画和共享交互控制器只消费属性有效值，不自行解析 Token
或回退到另一套 Material 常量。ShadowColor 的 null 仍明确表示使用主题 DefaultShadowColor。
[形状动画](MaterialSurface.ShapeMotion.cs)同时记录普通、按下和选中状态的形状实例与角值，能识别同一实例上的原位修改。
Button 和 IconButton 按整组形状重建，SplitButton 在动画规格和形状类别不变时保留当前动画，只按所选目标重新定向。

模板的 ButtonSurfaceState.ShapeSpec 是可选的形状规格输入，非 null 时优先于 ShapeAnimation；
ShapeAnimation 是必须就绪的内部可空输入，null 仅表示绑定暂未提供规格，不代表另一个默认值。
在无可用或合法 spring 时不初建形变、不提交新目标；已运行的效果继续使用已捕获的合法规格。
规格恢复后沿原 composition 队列重读当前 pressed/checked 目标，保留 ResetOnShapeChange、defer
和 effect 取消/等待顺序，不补 Expressive fallback。显式 ShapeSpec 的 null 仍表示继承 ShapeAnimation，
显式无效规格不越过它选择主题默认。资源、主题和挂载位置的更新由绑定传入，状态与动画
生命周期仍由现有 Surface/controller 负责。

Surface 通过 [IInteractionPresenter](../../Foundation/Interaction/IInteractionPresenter.cs) 提供模板坐标、实时状态层透明度和绘制回调。
控制器以实际绘制节点的布局镜像决定波纹坐标，圆角和自定义形状使用同一规则。
控制器持有挂载租约，替换呈现器时先重置旧呈现器的动效，再释放动画作用域。
本轮授权将 [高度绑定](MaterialSurface.Elevation.cs) 改为由宿主通过 Avalonia 属性元数据指定配置来源。
[普通按钮](../Button/Button.cs) 与 [悬浮按钮](../FloatingActionButton/FloatingActionButtonElevation.cs) 各自实现 `ISurfaceElevation`，负责选择交互、判定是否更新配置和维护动画。两者共用按压、悬停和焦点的到达顺序，拖动不参与高度选择。
表面只读取当前宿主声明的属性并持有本次挂载的播放对象。更具体的宿主声明优先，即使配置是空值也不会转用基类策略。这样自定义模板仍可用自己的静态表面高度，且无需重复绑定或同步配置副本。
更换或移除呈现表面时，`ResetMotion` 先解除此表面的高度绑定，再清理形状和描边，最后由交互控制器释放作用域。

本轮授权修正阴影光源更新。固定 Core 的 `RootNodeOwner.skiko.kt` 在容器尺寸或画布位置变化后调用 `SkiaGraphicsContext.setLightingInfo`。Avalonia 在 `Render` 时记录窗口光源，`CompositingRenderer.Resized` 不会重录位置和尺寸不变的子树。只在已挂载且阴影高度为正时通过 [ObserveViewport](../../../../modules/MaterialSkiaShadow/README.md#retained-shadow-bounds) 监听 `ClientSize`、缩放及影响模糊范围的祖先变换，失效重绘但不触发布局。高度归零或卸载后解绑。零面积窗口跳过绘制，恢复尺寸后重新取光源。

绘制顺序为 Surface 自身阴影与背景、`_chrome` 中被裁剪的 Child、交互覆盖、独立描边；
Toggle/Split 的内部选中覆盖按其额外状态接入。仅接入 ButtonInteraction 的切换按钮使用上一提交帧的选中值。
Split 的 :checked 样式可早于 IsCheckedChanged 写入目标形状，不能等到事件发出后才冻结覆盖层。
未接入该收集器或已经解绑时直接读取 ButtonSurfaceState.IsChecked。
Avalonia Border 的自身 Render 不能覆写，且
BorderThickness 会改变内容测量，因此描边不能简单移回 `_chrome` 或 Surface 的前置 Render。

`_chrome` 承担 Child 的逻辑继承关系、Padding、测量和排列，Background 保持为空；
Surface.Render 按同一有效圆角绘制 tonal tint 后的背景，对应上游 background(shape).clip(shape) 顺序，
避免背景抗锯齿覆盖再次乘内容裁剪的覆盖。覆盖层仅为视觉子节点。
描边不占布局，不接受输入；它不再次套用背景 clip，避免圆角抗锯齿覆盖被乘两次。
纯视觉节点不继承 Avalonia 的 FlowDirection。描边、交互层和选中覆盖层显式绑定 Surface 的方向，
非均匀描边的原生 Border 子层也绑定其父层方向，使各层沿用 Surface 的同一局部坐标，避免 RTL 二次镜像。
该绑定跟随运行时方向变化；没有交换公开 CornerRadius 的角值，也没有改变内容的逻辑继承关系。
均匀线宽沿固定上游物理像素 ceil 后向内绘制；非均匀 Thickness 保留 Avalonia Border 分支。
普通零线宽无描边。Toggle 在非正动画线宽时同样不绘制，Split 沿用普通表面。
Outlined 文本框显式开启 Foundation 的零宽 hairline。
见 [Surface 圆角描边决定](../../../../docs/DECISIONS.md#14-surface-圆角描边) 和 [Toggle 动画依据](../ToggleButton/INTERNALS.md)。

Tonal elevation 在 `_chrome` 上传递累积值，当前 Surface 读取祖先值后加上自己的非负值。
着色门槛是纯色画刷的 Color 与当前 Surface Token 精确相等；Background 属性本身不被改写，
只换实际绘制画刷。主题、资源、父级与 elevation 变化需重新解析；阴影高度不参与累加。
着色 alpha 为 `((4.5 * log(elevation + 1)) + 2) / 100`，颜色合成保留画刷 Opacity。
本轮授权将可变纯色画刷的原地变化纳入着色判定。背景色改变时可进入或退出着色，
状态层与选中覆盖重新读取当前颜色和透明度。替换画刷时解除旧弱订阅。

仅当 TemplatedParent 是启用 `MaterialInteraction.IsInteractive` 的 Control 时，Surface 才在
attach 接入 owner 的控制器。独立 Surface 不注册一套输入状态机。detach 释放 attachment，
由控制器清理呈现者动画；不能为各个视觉层分别创建独立交互状态。

按压形状、选中形状、静止形状依次选择目标，形状更新在共享时钟帧合并。取消旧 effect 后再启动
下一目标，保留速度和上游记忆键规则；Button 与 Split 的配置更新策略并不完全相同。
Button、IconButton、ToggleButton 和 SplitButton 模板通过 [ButtonSurfaceState](ButtonSurfaceState.cs) 向表面传入状态。
路径和圆角都优先读取模板的 `IsPressed`，显式的 `false` 同样有效。仅在值为空时使用交互控制器。
两条路径保留各自缺少按压目标时的处理。路径回到默认形状，圆角仍可使用选中半径。
[AnimatedButtonBorder](AnimatedButtonBorder.cs) 由表面在动画作用域内创建，向同一 `SurfaceOutline` 提交笔画宽度和颜色。
其换源重建 indication 时使用现有控制器的保留 Surface motion 选项，不能连带取消记忆中的形变。
IconButton 通过宿主属性元数据声明形状实例重建还会使 ripple 的 focusRingShape 身份改变，须清除旧 indication；首次配置和
每帧形变采样不会触发这次清理，详见该组件的 [生命周期说明](../IconButton/INTERNALS.md#外部交互源与形变生命周期)。
分裂按钮模板已声明使用全宽外角。其子布局需要未经归一化的圆角，形变时沿用这一条件重新排列，无需识别具体子控件。
背景、描边、阴影、ripple clip 必须共用实际圆角；尺寸变化与 spring 过冲还要归一化轮廓。
静态目标同样参与归一化，不再依赖是否存在形状动画。内部 CornerShape.Defined 将公开 CornerRadius
中精确的 1000 值按既有 Full 约定解析为 50%，普通数值保持 DIP；Split 的静止/按压 Full 为 100%，
选中 Circle 为 50%，由模板显式提供上下文。旧属性无法区分 1000 DIP 和 Full。
本轮授权保留旧值，[CornerShape](../../Foundation/Interaction/CornerShape.cs) 统一提供 Full、百分比解析及旧 Chip 构造器的单位转换。
需要 1000 DIP 时用 `new RoundedCornerShape(1000)`。搜索只识别四角全为 Full 的默认形状，保留自身的进度和返回手势规则。
动画先按当前尺寸解析端点并插值，再按 CornerBasedShape 的两侧比例限制生成外圆角；后端圆角路径
仍执行 Skia 的重叠半径 fit。第三目标保存带固定进度的 CornerShape.Blend，不冻结为旧尺寸的数值。
反向保留进度/速度翻转，0/1 边界复用端点。Split 光学偏移读取归一化前的角值。
Chip/Menu 的外部形状动画通过 SetAnimatedCorners 提供已解析的 DIP 值，结束托管时清除；该值不会
再次被解释为 Full，也不覆盖 CornerRadius 的配置绑定。
通用输入/激活职责见[共享决定](../../../../docs/DECISIONS.md)，
具体公开形状 API 见 [Button](../Button/INTERNALS.md)、[ToggleButton](../ToggleButton/INTERNALS.md)
及 [SplitButton](../SplitButton/INTERNALS.md)。

可选 InsetRing 通过独立视觉子节点置于普通 outline 与 checked overlay 之上，
跟随 EffectiveCornerRadius；内部 FocusRingCornerRadius 可用于上游焦点形状与背景不同的组件。
该部件持有自己的动画与订阅，默认延迟到启用环后创建，不占内容尺寸；CheckBox / RadioButton / ListItem
的单一 ripple 跨焦点模式保留订阅，因此挂载时即创建呈现部件，在 Opacity 下只收集交互。
内部 `SetAnimatedCorners` 的 shapeStateChanged 输入保留可观察形状进度的绘制失效，即使重定向首帧
仍求得同一轮廓；这不改变纯主题色更新的静止绘制缓存。详情见
[Interaction](../../Foundation/Interaction/README.md)。静态 Surface 不注册输入或显示焦点环。

## 3. 已确认决定与已知差异

共享的轮廓求值、背景裁剪、描边、交互激活和阴影坐标选择见 [DECISIONS.md](../../../../docs/DECISIONS.md)，适用范围随各条决定维护。

Tooltip 的内部 `SetContainerGeometry` 接入背景、内容 clip 与阴影的路径并集，不参与测量；清空后恢复既有圆角路径。
它仅供无独立描边/交互的 Tooltip 模板使用，不代表任意形状的边框、波纹或焦点环已经完成；授权和范围见共享决定 §27。

- 交互入口分别提供 Click/Command、IsSelected + Click、IsChecked + CheckedChangeRequested。
  不建立共享交互控件基类；ClickableSurface 的两个派生类仅表达 Surface 自身重载。
- 三个入口的内容色复用 ContentColorFor，禁用保留颜色和最小交互留白。`Sys.MinimumInteractiveSize`
  默认沿用上游 LocalMinimumInteractiveComponentSize 的 48 DIP，Compact 为 28 DIP。继承环境可覆盖，Surface 没有独立的组件 Token 表。
  Surface 的两个 elevation 直接绑定，不引入 Button/Card 按交互改变高度或形状的行为。
- 组件负责 Enter/Space 的按键释放激活，保留原生指针捕获和 Command.CanExecute。
  固定 Core `foundation/Clickable.kt` 按 keyCode 独立记录 press；本地按键集合保留双键重叠、重复抑制、
  未匹配释放不激活，换源/禁用/失焦/卸载清理。共享 controller 继续负责每个键的事件配对和波纹。
  原生输入连到一个私有或外部 MaterialInteractionSource，换源取消旧的自身输入并重建 indication，
  卸载断开源；外部事件不产生业务操作。模板绘制部分继续由 MaterialSurface 自身释放。
- 固定两端 `Surface.kt` 的静态重载设置 `isContainer = true`，并保留独立子项。此前复用 Avalonia
  的默认空角色，直接使用时分组不进控件视图。本轮授权由静态表面的 Group 暴露原生子树。
  模板零件仍使用空角色，窗格和调整手柄的代码生成绘制层指定 Raw。回退见[使用限制](README.md#使用限制与注意事项)。
  交互重载共用一个默认 Custom 角色及原生 Invoke。SelectionItem 和 Toggle 分别保留状态通知与受控请求。
  角色与名称可由应用覆盖。没有照搬 Compose 的修饰符树或用第二个 Invoke 覆盖点击，
  上层提示的长按显示仍由声明的 UIA 动作提供。
  `StandaloneSurfaceGroupsItsLiveChildrenWithoutAddingTemplateControls` 和 `PaneResizeTests`
  验证隐藏、替换、控件角色和声明层。屏幕阅读器实际表现未经验证。
- 本轮授权按固定 `Surface.kt` 的 `Box(propagateMinConstraints = true)` 传递内容约束，
  见[共享决定 §66](../../../../docs/DECISIONS.md#66-直接内容的尺寸约束本轮授权)。
  独立表面处理直接子项。组件模板中作为绘制零件的 MaterialSurface 不接管宿主布局。
  交互式表面的默认模板把拥有者的实际宽高和上下限绑定给呈现器，最小交互留白留在外层。
  只有 Stretch 轴传播下限，其余对齐仍允许小内容。
- 非均匀 Thickness 描边沿用原生绘制。
- 既有阴影坐标与栅格差异按共享决定的特定范围保留。
- 各真实桌面后端、设备 DPI 切换和全部调用方组合的视觉一致性未经验证。
- **方向单独改变时保持背景、裁剪和通用描边同步（本轮授权）。**
  固定 AndroidX 与 Core 的 foundation/Border.kt:165 把 CacheDrawModifierNode 挂到
  BorderModifierNode 下。ui/node/LayoutNode.kt:755 以不带类型的 headToTail 发送方向变更。
  NodeChain.kt:685 只遍历外层节点，DelegatingNode 未向委托转发。DrawModifier.kt:313
  虽声明 onLayoutDirectionChange 会清缓存，单独换向时收不到。尺寸改变则经
  NodeCoordinator.kt:263 的 visitNodes(Nodes.Draw) 和 dispatchForKind 通知委托，
  DrawModifier.kt:291 在 onMeasureResultChanged 清缓存。
  `material-shape.dynamic.{click,card,elevated,outlined}.resize.{ltr,rtl}` 共 56 张图，
  仅 8 张 33 ms 的方向切换图超差，Core 描边仍指向旧方向，49 ms 恢复尺寸后都在原容差内。
  本地保留按最新方向失效的行为，避免在不再调整尺寸时边框一直与命中区分离。
  GenericOutline_FollowsBackgroundAndClipBeforeAnyResize 检查无尺寸变化的两次换向。
  无外部迁移。升级 Core 时复跑这 8 例，若通知链已修正便删除本差异记录。
  同族 Button 快速反向的少量 Core 重复/额外截图也可能不稳定，Avalonia 重复稳定；分别读取 case.yaml，
  不把两端 withinTolerance 等同于参考重复性通过。

固定两端 MaterialShapes.kt 的 RoundedPolygon.toShape 使用 internal/ShapeUtil.kt 构造物理方向路径。`RoundedPolygonShape` 按起始角构造三次曲线，源形状或角度变化时重建。每次请求独立返回按目标尺寸缩放和居中的轮廓。未归一化输入原样传入，RTL 保留多边形的物理朝向。

### 通用路径的物理像素（本轮授权）

原先在镜像后的本地路径上描边、求差再翻转位图。浮点布尔运算与覆盖率采样在两种方向下不对称。
[PathBorderDrawing](../../Foundation/Rendering/PathBorderDrawing.cs) 先合并布局的实际镜像与路径变换，
再按物理方向生成遮罩，回放时抵消该镜像。路径本身的变换、逻辑切角方向与内容布局保持独立。
普通描边和焦点环共享快照、位图和位置缓存。轮播圆角仍在已平移的局部原点重放。
形状换源时释放显示图像，保留上游按布局尺寸复用较大 Alpha8 缓冲的规则，卸载时释放两者。

复查 `polygon-shape.{card.fan,surface.live}.{ltr,rtl}`。卡片单帧和缩放、旋转、换向共 8 对
本地 LTR/RTL 图像的最大通道差从 78、104 降到 0，和 Core 一样方向间逐像素相同。跨端的 16 张图均在原容差内。
PhysicalPolygonBorder_KeepsItsRasterAcrossLayoutDirectionChanges 只画边框，回退后可独立复现差异。

### 非对称圆角描边（本轮授权）

固定 foundation、material3-ripple 的 Border.kt 都从外圆角矩形减去按各角独立收缩的内轮廓。
焦点环还包含外层的 inset。Core 的 SkiaBackedPath 用逆时针圆角矩形，原先的 SVG 弧转写在布尔差集边缘
会有不同的覆盖率。实色非对称描边现在共用 RoundedBorderDrawing，直接在物理像素中保留圆锥曲线。
已验证半透明父层、可变画刷、1.5 和 2 倍密度、宽描边与双向切换。无 Skia 画布时验证了相同路径转成位图的
尺寸及 alpha，第三方后端合成仍待实机。渐变沿用 Avalonia 画刷坐标和原生差集，非均匀粗细继续交给 Border。
回退此批会恢复原生弧段差集，ListItem 的 4 条空格轨迹可复现边缘差异。

## 4. 验证入口

Core 1.13.0 下，`material-shape.dynamic.{click,card,elevated,outlined}.resize.{ltr,rtl}` 的八个方向切换与缩放用例、
`material-shape.dynamic.click.focus.{cut,hole}` 两个路径焦点用例均为 `withinTolerance`。
`material-shape.static.path.oversized.thick` 的粗描边结果为 `equal`。这些结果仅覆盖上述 11 例。
真实 GPU 和 DPI 切换需另行验证。

- `MaterialSurfaceTests` 覆盖主题、模板优先级、描边布局、tonal gate、嵌套累积及重挂。
- `MaterialShapeTests` 覆盖切角归一化、百分比、RTL、真实模板、孔洞 FillRule、快照、命中及生命周期。
  `material-shape` 双端族覆盖 Surface/Card/Button/Chip/IconButton/ToggleButton 的路径、阴影、裁剪、
  波纹、焦点、按压反向、三目标形变和中途尺寸变化。新增 Catalog 示例位于 SurfaceDemo 与主窗口。
- `InteractiveSurfaceTests` 覆盖三个交互入口的自然尺寸、最小留白、描边、内容色、键盘释放/取消、
  受控绑定、automation、命令禁用、源替换与重挂；Catalog `SurfaceDemo` 提供完整接线。
- `MaterialSurfaceRenderTests` 用 Skia headless 渲染检查阴影、覆盖、圆角、hairline、超出布局盒的路径和缓存扩容。
  `InsetFocusRingTests` 检查切角内外环的叠色、反馈缓存与形状重绘。
- 方向回归覆盖 LTR → RTL → LTR 的非对称描边（均匀及非均匀分支）、悬停层与选中覆盖层。
- 双端 `SurfaceCases.cs` / `SurfaceCases.kt` 的族名为 `surface`。共享修改还应选择 Button、Chip、Toggle/Split、ListItem 等实际调用方回归。
- `surface` 的透明/实色容器覆盖低高度与高高度阴影、圆形及变形轮廓。固定 Skiko 原生曲线分支与物理像素路径见[共享阴影决定](../../../../docs/DECISIONS.md)。
- `interactive-surface` 的键盘重叠和换源波纹另需检查 Core 重复截图。`surface-focus` 检查三个入口的环样式、反向、禁用、换源及重挂。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter 'FullyQualifiedName~MaterialSurface|FullyQualifiedName~InteractiveSurfaceTests|FullyQualifiedName~InsetFocusRingTests'
./tests/VisualParity/parity.ps1 self-test --family surface
./tests/VisualParity/parity.ps1 self-test --family interactive-surface
./tests/VisualParity/parity.ps1 self-test --family surface-focus
```

ListItem 的单一 indication 在 clip(shape) 内，独立 Surface 焦点 indication 在外。ListItem 实现 ISharedFocusIndication，使控制器在挂载模板前就能确定 HasSeparateFocusIndication，焦点呈现器据此保留该顺序。Ripple Border.kt 在 inset=0
仍发出 Clear hairline；仅焦点 PathBorderMask 开启 eraseInset，普通边框不受影响。外部 SetAnimatedCorners
也可为 ListItem/Menu 的切角提供已求值四角，绘制复用同一路径管线；不增加任意多边形插值。

<a id="公开逻辑圆角与混合形状2026-11-08"></a>

### 阴影与内容分别裁剪（本轮授权）

普通 Surface 仍只对内容裁剪一次。只有同时拥有内部子控件和其 Clip 的模板可以使用 `ClipChildToShadow`。当前只由[浮层窗格](../PaneScaffold/INTERNALS.md#浮层拖拽尺寸)选择。两层共用当前方向和尺寸下的路径或圆角。透明背景不遮盖阴影，零高度不留第二层裁剪。

## 公开逻辑圆角与混合形状

RoundedCornerShape 按固定 Foundation RoundedCornerShape.kt/CornerBasedShape.kt 保留逻辑 DIP/百分比，
不会经过旧 Full=1000 转换。Surface 识别圆角分支并维持 RoundRect 绘制；同族/异族动画由既有
CornerShape 与 AnimatedCornerRadius 处理，ListItem/Menu 同样保存值快照。圆角保持 RoundRect；显式形状的范围见共享决定 §35。

`RoundedShapeTests` 和 `rounded-shape` 覆盖混合配置、布局方向及运行中切换。Split 选中事件当帧和列表键盘焦点反馈曾有超差，部分反向按压的 Core 重复截图也有波动。

## 色调高度环境

`ColorScheme.kt.LocalTonalElevationEnabled` 对应继承附加属性
`MaterialTonalElevation.IsEnabled`（默认 true），MaterialSurface 在现有颜色门控处消费。
AndroidX/Core ColorScheme.kt 仅 toString 实现不同；applyTonalElevation 与环境默认值相同。
关闭环境只跳过着色，不清零 LocalAbsoluteTonalElevation 对应的内部累计值，也不改变 shadow。
后代可重新开启，按完整祖先累计高度着色；资源更新、重挂与移入其他环境沿 Avalonia 继承属性更新。
内部 ApplyTonalElevation 仍表达 ListItem/PullToRefresh 等非 Surface 上游容器的专属门控，不能被环境重新开启。

行为入口：TonalElevationEnvironmentTests；双端入口：tonal-elevation，覆盖四个 Surface 入口、明暗、继承/覆盖、
自定义色、阴影和运行时开关/累计高度更新。没有改变已有 tint 公式、动画规格或比较容差。

## 背景与裁剪的先后（本轮授权）

默认仍按 `Surface.kt` 的 `background().clip()` 绘制。仅在固定上游把 `drawBehind` 放在 `graphicsLayer(clip = true)` 内的模板中设置内部 `ClipBackground`。阴影继续在外部。两种次序的区别可见于部分覆盖的抗锯齿边缘，不可把所有 Surface 的背景移进裁剪层。
