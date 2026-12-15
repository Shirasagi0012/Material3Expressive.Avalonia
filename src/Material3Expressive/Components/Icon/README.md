# Icon

`MaterialIcon` 显示位图或矢量绘图，并用当前内容色着色。字体图标继续使用 `MaterialSymbol`，可点击图标放入 `IconButton`。

## 基础用法

```xml
<m3:MaterialIcon xmlns="https://github.com/avaloniaui"
                 xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
                 ContentDescription="下载">
  <DrawingImage>
    <GeometryDrawing Brush="Black" Geometry="M 4,0 L 12,0 L 12,10 L 16,10 L 8,18 L 0,10 L 4,10 Z" />
  </DrawingImage>
</m3:MaterialIcon>
```

加载 Material 主题后，可将 `Source` 绑定到 `Bitmap`、`DrawingImage` 或自定义 `IImage`；图片资源由调用方管理和释放。

## 变体与属性

- 默认 `IsTintEnabled=True`，使用继承的 `Foreground`，保留来源透明度；显式 Foreground 可覆盖。
- `IsTintEnabled=False` 保留来源的全部颜色，适合多色标志。
- 来源有固有尺寸时使用它，保持宽高比并以 Fit 缩放；无固有尺寸时默认 24 DIP。Width / Height、最小尺寸及父约束仍有效。
- `AutoMirror=True` 在 RTL 下翻转方向性图案；默认关闭，普通图片不自动翻转。
- `ContentDescription` 提供本地化无障碍名称；null 表示装饰图标，不新增可聚焦操作。

## 内容槽与定制

`Source` 是内容属性，支持 XAML 内联 DrawingImage 和绑定。控件直接绘制，不提供 ControlTemplate。
在按钮、菜单或导航图标槽中使用时，前景色继承对应槽的实际状态色，显式 Width / Height 选择槽内尺寸。

```xml
<m3:MaterialIcon Source="{Binding Artwork}" Width="24" Height="24" IsTintEnabled="False" />
```

独立的 `MaterialSymbol`、无固有尺寸的 `MaterialIcon` 和原生 `PathIcon` 的默认框沿用 `Comp.IconButtonSmall.IconSize` Token，
Standard 为 24 DIP，[Compact](../../../../docs/COMPACT_DENSITY.md) 为 18 DIP。具有固有尺寸的图片仍保留自然大小。
`DrawingImage` 内的几何、画笔和 Viewbox 变化会自动刷新。自定义可变 `IImage` 可以实现 `INotifyPropertyChanged`，每次修改尺寸或画面后发送属性变更。图标在挂载时监听，尺寸不变的换色只会重绘。没有通知的图片仍可替换 `Source` 或主动触发重新测量、绘制。

### 裁剪高 DPI 位图（本轮授权）

`CroppedBitmap.SourceRect` 使用源像素。192 DPI 下的 32 × 16 像素区域占 16 × 8 DIP。改变裁区后图标自动更新，原色和着色使用同一区域。

```csharp
var crop = new CroppedBitmap(bitmap, new PixelRect(32, 16, 32, 16));
icon.Source = crop;
crop.SourceRect = new PixelRect(0, 0, 16, 16);
```

若旧调用曾手动按 DPI 缩小或放大裁区，请改用原图像素坐标。需要回退到旧版时可以使用提前裁好的独立位图。图标不释放图片，注意 Avalonia 的 `CroppedBitmap.Dispose()` 同时释放其底图。

若需要读取 `MaterialSymbol` 的有效尺寸提示，使用 `MaterialSymbol.GetDefaultSize(symbol)`。直接读取或订阅
`MaterialSymbol.DefaultSizeProperty` 得到的是槽位提示，未设置时原始值从 24 改为 `double.NaN`（自动）。
原先用它给独立图标绑定宽高的代码可以省略绑定，或直接绑定 `Comp.IconButtonSmall.IconSize`。

## 使用限制与注意事项

Bitmap 的自然大小使用 Avalonia IImage 的 DIP 尺寸，完整像素区域用于绘制；高 DPI 图片应提供正确 DPI 元数据或明确 Width / Height。
文字图标的字体轴、字体注册与光学尺寸由 MaterialSymbol 管理。真实屏幕阅读器和非 Skia 后端尚需专项验证。
Catalog 的 “Bitmap / vector icons” 展示原色、着色、缩放、RTL 和按钮内容继承；移植机制见 [INTERNALS.md](INTERNALS.md)。
