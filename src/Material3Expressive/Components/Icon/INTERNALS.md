# Icon 内部机制与维护说明

## 1. 上游基线与职责映射

固定 AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c`、Core `81dc27113bb08670ce8db88a70bdb2bff2328c06` 的
`compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Icon.kt` 相同。
测量与对齐来自 `androidx.composeCommit`（`ac6d2ce3d991b07d9b981d616bddc6d3ab461eab`）的
`compose/ui/ui/src/commonMain/kotlin/androidx/compose/ui/draw/PainterModifier.kt`。

| 上游符号 / 职责 | 本地类型 / 成员 |
| --- | --- |
| Icon painter / bitmap / imageVector 入口 | MaterialIcon.Source 的 IImage / Bitmap / DrawingImage |
| defaultSizeFor / SmallIconButtonTokens.IconSize | DefaultSize 主题绑定；仅无固有尺寸或两轴无限来源使用 |
| PainterNode.modifyConstraints / ContentScale.Fit | MeasureOverride，Float 物理像素计算及整数像素测量 |
| PainterNode.draw / Alignment.Center | Render，取整尺寸定位，保留未取整绘制尺寸 |
| LocalContentColor / Color.Unspecified | 继承 Foreground / IsTintEnabled=false |
| Role.Image / contentDescription | Image automation peer / ContentDescription；null 为装饰节点 |

原生 `PathIcon` 的隐式主题以 Avalonia `12.1.5`（`5825bf8c66fba0c11e67c980d8ece6444576bffa`）为依据。
`src/Avalonia.Controls/PathIcon.cs` 声明 `Data`，`IconElement` 通过 `TemplatedControl` 继承原生 `Foreground`。
`src/Avalonia.Themes.Fluent/Controls/PathIcon.xaml` 提供 `Border`、`Viewbox` 与 `Path` 的模板结构。

## 2. 关键机制与架构契约

不是固定 24×24 图片：部分有限的固有轴按 PainterModifier 分支处理；调用方固定尺寸/最小约束先参与 Fit，
再产生受限测量结果。绘制中心定位使用整数物理像素，绘制尺寸仍为 Float 计算所得值。
控件绕过原生 FlowDirection 图案镜像，AutoMirror 显式启用；位置仍由父布局决定。

着色用 source alpha 作 opacity mask、前景画笔作源，保留 SrcIn 的透明度相乘关系。
DrawingBrush 的 SourceRect/DestinationRect 明确使用实际布局边界，避免内部整数 DIP 的绘制数据包围盒再次缩放小数尺寸。
Bitmap.Draw 的源矩形实际使用像素，SizedImage 将 IImage DIP 源矩形映射到完整 PixelSize；矢量和自定义 IImage 保留原坐标契约。
Avalonia 12.1.5 的 DrawingImage.Draw 把目标平移与源平移一起乘以缩放，非零 Fit 偏移因而被再次缩放，
并被目标矩形裁掉。SizedImage 仅对 DrawingImage 将目标平移
放到外层 DrawingContext，传入原点开始的目标矩形；保留 Viewbox/源坐标变换，不改 Bitmap 或第三方 IImage 接收的 destRect。
依据是框架 DrawingImage 的 `translate * scale` 与 IImage.Draw 的输出矩形契约；三来源的 Fit、RTL、
透明重叠和动画均由 toggle-fab-icon 双端覆盖，原 icon 族补充回归。
DrawingImage.Invalidated 在挂载期订阅，换源/卸载解除，重挂恢复；不持有或释放调用方图片的所有权。

`PathIcon` 的外层控件处理 `Width`、`Height` 和布局取整。模板内的 `Path` 用 `Stretch="Uniform"`
将几何边界移到原点，`Viewbox` 在分配区域内保持比例并居中。`Viewbox` 内关闭布局取整，避免将源几何的
小数尺寸取整后再缩放。`Data`、`Foreground` 和 `Background` 使用模板绑定，几何变化沿用原生失效机制。

## 3. 已确认决定与已知差异

字体图标的继承尺寸提示属于 MaterialSymbol。`MaterialIcon` 使用 IImage，相关迁移与角色见[共享决定](../../../../docs/DECISIONS.md)。

`MaterialSymbol.DefaultSizeProperty` 用 `NaN` 表示未给定槽位提示。若使用 24 作为原始默认值，祖先从未设置改为显式 24 或反向清除时，Avalonia 视为等值，子图标不会重新测量。
`GetDefaultSize` 先取槽位的有限值，自动时读取主题提供的独立图标尺寸。显式宽、高仍由原生布局逐轴处理。见 `CompactDensityTokenTests.SlotAndLocalSymbolDimensionsWinOverStandaloneIconSize`。

- 控件用 Foreground 与 IsTintEnabled 表达着色及原色，
  原生绑定可提供动态颜色，未引入平行 Painter 框架或回调式状态系统。AutoMirror 在控件端表达方向性矢量元数据。
- 框架适配：Bitmap 固有大小遵循 Avalonia 的 DPI 元数据，Compose BitmapPainter 使用像素固有大小和当前 density。
  两端用例提供等效逻辑尺寸；这不宣称任意缺失 DPI 元数据的素材在两个框架中自然大小相同。
- 本轮授权继续让 `IImage` 承担 Painter 的固有尺寸与绘制职责。固定 `GraphicsLayerModifier.kt` 的 `toolingGraphicsLayer()` 只在 Compose 调试检查器开启时添加标识层。Avalonia 的 `MaterialIcon` 自身是可检查的 Visual，保留该节点和图像自动化角色，不复制 Compose 的调试协议。真实辅助技术、第三方后端与复杂渐变逐像素表现仍需单独验证。
- `IAffectsRender` 是 Avalonia 内部接口。可变图片使用公开的 `INotifyPropertyChanged`，`DrawingImage` 使用包含内部绘图变动的原生事件。属性变化时仅在固有尺寸变化后重新测量，换源和卸载都会解除订阅。对应 `PainterModifier.kt` 的尺寸变化与绘制失效，见双端 `icon.dynamic.intrinsic`。
- 固定 Avalonia 的 `CroppedBitmap.Draw` 将裁区起点转成 DIP 后交给需要源像素的 `Bitmap.Draw`。旧路径在 192 DPI 下可直接画出空白。现在对该组合保留像素起点，按裁区范围换算源矩形一次，`SourceRect` 改变或底图清空都会重新检查尺寸。固定 `BitmapPainter.kt` 也接收源像素位置与大小。双端 `icon.dynamic.crop` 验证 384 DPI 的非零起点、修改裁区及撤销着色。[迁移与回退](README.md#裁剪高-dpi-位图本轮授权)
- 原生 `PathIcon` 的隐式主题用 `Comp.IconButtonSmall.IconSize` 提供 24 × 24 DIP 默认框。
  Fluent 12.1.5 的对应默认框为 20 × 20 DIP。可按轴设置局部宽高以适应图标槽。
  混用主题时，后加载的隐式主题优先，控件显式指定的 `Theme` 优先于隐式查找。

## 4. 验证入口

- `MaterialIconTests`：固有尺寸、约束、Token、动态绘图、继承/覆盖、卸载重挂和 automation。
- `NativePathIconThemeTests`：Headless Skia 下的明暗前景、不同 DPI、非零起点、图形替换与清空、
  局部宽高、按钮点击及混合主题顺序。
- 双端 `IconCases.cs` / `IconCases.kt`，族 `icon`：实际 painter、BitmapPainter、VectorPainter，缺失/部分固有轴、
  小数尺寸、RTL、透明来源、动态前景色/换图/尺寸及镜像。运行 `./tests/VisualParity/parity.ps1 self-test --family icon`。
- Catalog `IconDemo`：XAML 矢量、运行时位图、方向开关及按钮组合。
