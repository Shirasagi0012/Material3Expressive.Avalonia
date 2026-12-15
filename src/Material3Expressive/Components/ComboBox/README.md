# ComboBox

在原生 Avalonia `ComboBox` 上提供 Material Filled / Outlined 外观，以及只读 Exposed Dropdown Menu 的单组菜单。
选择、文本匹配、键盘、滚轮和自动化仍由 `ComboBox` 管理。

先完成[公共接入](../../../../docs/GETTING_STARTED.md)，包括主题和字体。
实现与移植依据见 [INTERNALS.md](INTERNALS.md)。

## 最小示例

以下内容放在已初始化的窗口或视图中；后续片段沿用同一命名空间。

```xml
<StackPanel xmlns="https://github.com/avaloniaui"
            xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
            xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
            Spacing="16">
    <ComboBox m3:MaterialComboBox.Label="城市" PlaceholderText="选择城市" SelectedIndex="0">
        <ComboBoxItem>上海</ComboBoxItem>
        <ComboBoxItem>杭州</ComboBoxItem>
        <ComboBoxItem>南京</ComboBoxItem>
    </ComboBox>
    <ComboBox Theme="{StaticResource MaterialOutlinedComboBoxTheme}"
              m3:MaterialComboBox.Label="城市"
              IsEditable="True"
              PlaceholderText="输入或选择" />
</StackPanel>
```

默认菜单与字段同宽。若希望短选项收窄菜单、长选项在菜单项的固有宽度上限内展开，可在任一外观上设置：

```xml
<ComboBox m3:MaterialComboBox.MatchAnchorWidth="False" ItemsSource="{Binding Cities}" />
```

未指定 `Theme` 的 `ComboBox` 使用 Filled。显式选择主题时：

| 外观 | Theme 资源 | 默认标签位置 |
| --- | --- | --- |
| Filled | `MaterialFilledComboBoxTheme` | `Inside`，容器内 |
| Outlined | `MaterialOutlinedComboBoxTheme` | `Cutout`，描边缺口 |

两种字段都可以使用基础菜单。默认 `MenuVariant="Expressive"` 显示分组轮廓和动画选中勾。`Baseline` 支持文本及两侧的可选图标，使用基础菜单容器色与圆角。选中值和键盘操作仍由原生 ComboBox 管理。例如 Catalog 的可编辑筛选字段使用：

```xml
<ComboBox IsEditable="True" m3:MaterialComboBox.MenuVariant="Baseline" ItemsSource="{Binding Cities}" />
```

在应用级加载 `MaterialTheme` 即可启用隐式 `ComboBox` 主题。

## 字段轮廓

Filled 和 Outlined 可设置 `MaterialComboBox.Shape`。逻辑切角和百分比随 FlowDirection 和字段尺寸更新。清除 Shape 可恢复原生 CornerRadius 或主题默认圆角。

```xml
<ComboBox Theme="{StaticResource MaterialOutlinedComboBoxTheme}" m3:MaterialComboBox.Label="城市">
    <m3:MaterialComboBox.Shape>
        <m3:CutCornerShape TopStart="20%" BottomEnd="12" />
    </m3:MaterialComboBox.Shape>
    <ComboBoxItem>上海</ComboBoxItem>
</ComboBox>
```

形状控制字段背景、底线或描边，标签缺口仍跟随动画。弹层可单独使用 MenuShape、MenuBackground、MenuBorderBrush、MenuBorderThickness、MenuTonalElevation 和 MenuShadowElevation。描边在菜单内绘制，显式路径使用均匀线宽。MenuTonalElevation 仅在使用主题 Surface 色时参与着色。Catalog 的 Outlined 城市字段同时展示字段和菜单的不同形状。

```xml
<ComboBox m3:MaterialComboBox.MenuBorderBrush="SteelBlue" m3:MaterialComboBox.MenuBorderThickness="2"
          m3:MaterialComboBox.MenuShadowElevation="6">
    <m3:MaterialComboBox.MenuShape><m3:CutCornerShape TopEnd="24" BottomStart="16" /></m3:MaterialComboBox.MenuShape>
    <ComboBoxItem>上海</ComboBoxItem>
</ComboBox>
```

表现型菜单中的每个 `ComboBoxItem` 可通过 `MenuAppearance.Shape` 和 `MenuAppearance.SelectedShape` 分别定制普通与选中轮廓。清除任一属性会恢复该状态的默认轮廓。Catalog 的选项预览支持连续切换，观察切角动画反向。

```xml
<ComboBoxItem Content="杭州">
    <m3:MenuAppearance.Shape><m3:CutCornerShape TopStart="12" BottomEnd="12" /></m3:MenuAppearance.Shape>
    <m3:MenuAppearance.SelectedShape><m3:RoundedCornerShape TopStart="35%" BottomEnd="35%" /></m3:MenuAppearance.SelectedShape>
</ComboBoxItem>
```

为表现型菜单的选项设置 `MenuAppearance.SupportingText` 可在主标签下显示说明，`MenuAppearance.TrailingContent` 在同一行的末端显示附加信息。两者都有同名的 `*Template` 属性，支持单独提供模板。选择框继续显示选项的主内容。

```xml
<ComboBoxItem Content="杭州" m3:MenuAppearance.SupportingText="浙江省"
              m3:MenuAppearance.TrailingContent="{m3:Symbol Train}" />
```

## 文本、状态与事件

沿用原生 `Items`、`SelectedItem`、`SelectedIndex`、`SelectionChanged`、`IsDropDownOpen`、`PlaceholderText` 和 `IsEnabled`。
可编辑模式使用原生 `IsEditable` 与 `Text`。绑定示例假设视图已有包含 `City`、`HasError`、`CityHint` 的 DataContext；
启用编译绑定的项目还需声明对应 `x:DataType`。

```xml
<ComboBox SelectedItem="{Binding City, Mode=TwoWay}"
          m3:MaterialComboBox.Label="城市"
          m3:MaterialComboBox.IsError="{Binding HasError}"
          m3:MaterialComboBox.SupportingText="{Binding CityHint}"
          m3:MaterialComboBox.ErrorMessage="请选择城市" />
```

- `IsError` 或 Avalonia 绑定验证的 `:error` 都会触发错误外观；状态颜色优先级为禁用、错误、聚焦、普通
- `ErrorMessage` 提供错误状态的无障碍 HelpText，不会自动变成可见的错误文字；需要显示时同时设置 `SupportingText`
- 字符串 `Label` 自动提供无障碍名称，字符串 `SupportingText` 提供普通 HelpText；应用显式设置的 `AutomationProperties.Name` / `HelpText` 优先
- 可编辑时，完整文本的大小写不敏感匹配会更新选择，没有匹配则清空选择，选择也会写回文本。筛选列表由应用自己维护
- 打开菜单会尝试聚焦已选项。程序展开无选择的只读框时不会主动聚焦输入框，需要时先调用 `box.Focus()`。可编辑模式关闭后回到文本框并选中全部文本
- 选择一项会立即更新选择并请求关闭。菜单缩小、淡出后触发 `DropDownClosed`；退出途中再次将 `IsDropDownOpen` 设为 true 可重开。上下键、聚焦时的滚轮和 ComboBox 自动化语义保持原生行为

## 标签与内容槽

`Label`、`SupportingText`、`LeadingIcon` 接受任意内容及对应的 `*Template`。
字段图标在 Standard 下为 24 DIP，槽位保留 48 DIP。Compact 下分别为 18 和 28 DIP。默认尾部箭头在菜单打开时立刻旋转 180°。设置 `MaterialComboBox.TrailingIcon` 或 `TrailingIconTemplate` 可替换它，自定义内容按自身尺寸居中，不自动旋转。设置 `ShowDropDownArrow="False"` 并留空尾部内容会释放整个图标槽。
标签模板中可绑定继承的 `MaterialTextField.LabelMinimizedProgress`，或在子控件上调用 `MaterialTextField.GetLabelMinimizedProgress(child)`。值为 0 时展开、为 1 时收起，空间弹簧中途可越过端点。Filter 示例同步显示百分比。
展开和收起的标签可分别用 `ExpandedLabelAlignment`、`MinimizedLabelAlignment` 设置 Start、Center 或 End，方向跟随 FlowDirection。Above 标签只使用收起对齐。设置 `AlwaysMinimizeLabel="True"` 可让空字段同时显示标签和占位符。Catalog 的 Filter 字段展示两个对齐端点，Required 字段展示居中的轮廓缺口。
前后缀使用与 TextBox 共用的 `MaterialTextField.Prefix`、`Suffix`、`PrefixTemplate` 和 `SuffixTemplate`。展开的空标签占用输入行时，前后缀隐藏；聚焦、选中值或输入文字后淡入。它们只做装饰，编辑值不会包含单位。

```xml
<ComboBox m3:MaterialComboBox.Label="搜索"
          m3:MaterialTextField.Prefix="范围"
          m3:MaterialComboBox.TrailingIcon="{m3:Symbol Info}"
          PlaceholderText="选择范围"
          m3:MaterialComboBox.LeadingIcon="{m3:Symbol Search}"
          m3:MaterialComboBox.SupportingText="菜单宽度跟随字段" />
```

复杂标签内容请显式设置 `AutomationProperties.Name`。

## 菜单

弹出层使用官方只读 Exposed Dropdown 样例的单组外观：Standard 容器、大圆角、可选中项和选中勾。
可编辑与只读共用这一套菜单。菜单默认与整个控件同宽，长菜单根据字段上方和下方较大的一侧限制高度，并留出 48 DIP 的窗口边距。可用 `MaxDropDownHeight="200"` 保留原先的高度上限；更短的菜单仍按内容测量。

本轮授权让菜单默认避开系统栏。边距变化时自动调整位置和可用尺寸，保留字段宽度、`MatchAnchorWidth` 和 `MaxDropDownHeight` 的绑定。
应用先前已经自行处理系统栏时，可用 `m3:MaterialComboBox.UsePlatformInsets="False"` 恢复全客户区坐标。
菜单不能画出窗口之外。
选中勾使用固定上游向量，宽度与透明度随选择过渡，支持中途反选和 RTL；未选中时仍保留 8 DIP 的前导间距。

桌面视图可以在资源中显式启用 [Compact](../../../../docs/GETTING_STARTED.md#compact-布局密度)。无标签的闭合字段最小高度从 56 DIP 降至 32 DIP，Expressive 和 Baseline 的短选项从 48 DIP 降至 28 DIP。菜单打开时可直接切换密度。放大字号、换行或添加辅助文字时，选项会随内容增高。

两种选项都接受 `MenuAppearance.InteractionSource`。可监听原生指针和焦点事件，
或向源发送配对的 `Press` / `Release` 来显示反馈。外部反馈不会更改选项或关闭菜单。
源属于每个选项容器；设为 null 后使用该模板自己的交互源。Catalog 会显示预览选项收到的事件。

Baseline 选项可设置 `MenuAppearance.LeadingIcon`、`TrailingContent` 或对应模板。
Standard 的图标槽最小宽度为 24 DIP，图文间距为 12 DIP。Compact 下分别为 18 和 6 DIP。移除槽会释放间距。
Baseline 选中后仍显示同一组内容。Catalog 的可编辑 Filter 示例展示了这种组合。

Expressive 选项通过 `MenuAppearance.LeadingIcon` 和 `SelectedLeadingIcon` 提供普通与选中图标；
两者均支持同名的 `*Template`。两种图标同时存在时原位替换；只有选中图标时播放显隐动效。
设置 `ShowDefaultSelectionIndicator="False"` 可取消内置选中勾，自定义选中内容仍然有效。
这些属性作用于弹出选项；字段自身的图标仍由 `MaterialComboBox.LeadingIcon` 配置。

```xml
<ComboBoxItem Content="Favorite station" m3:MenuAppearance.LeadingIcon="{m3:Symbol Place}"
              m3:MenuAppearance.SelectedLeadingIcon="{m3:Symbol Favorite}" />
```

项内容默认按逻辑起点排列，可通过 ComboBoxItem.HorizontalContentAlignment 覆盖。
Catalog 另有独立项预览按钮，可在不关闭弹层的情况下观察快速反选效果。

Expressive 菜单使用共享的 `MenuAppearance.ColorStyle`。设置 `Vibrant` 会同时切换弹出表面、普通行、选中行、禁用行和勾号的色彩，单项可以单独覆盖。勾号槽与文字的默认间距为 8 DIP，可通过 `Comp.ComboBox.ItemLeadingSpacing` 定制。配色和间距支持在菜单打开时更新，显式 `MenuBackground` 优先。

```xml
<ComboBox m3:MenuAppearance.ColorStyle="Vibrant"
          ItemsSource="{Binding Cities}" />
```

Expressive 行支持 `m3:MenuAppearance.HorizontalArrangement`。例如 `<ComboBoxItem m3:MenuAppearance.HorizontalArrangement="SpaceBetween">Hangzhou</ComboBoxItem>` 将勾号与文字分置两端。可逐项或通过容器样式设置。C# 可传入 `MaterialHorizontalArrangement.SpacedBy(-4, HorizontalAlignment.Center)`，也可传入调用方自己的排列。清除属性后恢复菜单默认间距。Catalog 的 Filled 城市字段展示默认、SpaceBetween 与 Center 三种排列。

Catalog 入口是主窗口的 ComboBox demo，也可以用 `dotnet run --project src/Material3Expressive.Catalog -- --combo-box` 直接打开。

需要输入与选择解耦时，可使用独立的 [ExposedDropdownMenuBox](../ExposedDropdownMenu/README.md)。

## 菜单透明度（本轮授权）

开合动画期间，整个菜单先绘制再合成。若自定义内容为旧版逐层叠色做过补偿，可去掉额外的半透明背景。要保留旧效果可使用自有模板及逐层透明度。选择、键盘和关闭通知的时机不变。退出中的选项不再接收指针，重新打开即可继续选择。
