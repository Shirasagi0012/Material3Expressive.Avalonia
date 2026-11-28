# MaterialTextBlock

用于显示标题、说明和长度可变的正文。可为多行文字预留空间，避免相邻控件随短文案上下移动。

## 基础用法

```xml
<m3:MaterialTextBlock xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
                      Text="配送说明" MinLines="3" TextWrapping="Wrap"
                      m3:MaterialText.Style="{m3:Typography BodyMedium}" />
```

## 变体与属性

`MinLines` 默认为 1，`MaxLines` 为 0 时表示不限行数。两者均设置时，最小行数须小于或等于最大行数。
行高、字形和行距决定预留高度。内容超过最小行数时继续按实际文本测量。

## 内容槽与定制

使用原生 TextBlock 的 Text、Inlines、Padding、TextWrapping、TextTrimming 及排版属性。原生自动化客户端可以读取文本。

## 使用限制与注意事项

较小的父级高度仍会限制可用空间。最小行数只影响布局，读取 Text 或复制内容时不会得到额外换行。
Catalog 首页可编辑示例文案，比较短文本与自动换行时的占位高度。[维护说明](INTERNALS.md)
