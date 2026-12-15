# TimePicker / TimeInput / TimeScroll

这三个控件对应 Compose Material3 的时间内容。`TimePicker` 是钟面，`TimeInput` 是小时和分钟文本框，`TimeScroll` 是上下滚动的小时和分钟。
它们都精确到分钟，不包含秒。打开、关闭和确认由应用负责，对话框容器是 [TimePickerDialog](../TimePickerDialog/README.md)。
Catalog 的 “Picker dialogs” 页面用模式按钮在 `TimePicker` 和 `TimeInput` 之间切换，确认后才写回时间。

Avalonia 原生时间滚轮，包括秒和步长，使用 [原生日期与时间主题](../DateTimePicker/README.md)，不要把 `TimeScroll` 当成那个控件。

首次使用请完成[公共接入](../../../../docs/GETTING_STARTED.md)。

## 跨模式保留输入

在需要切换钟面、文本输入或滚轮的界面，为各控件设置同一个 `State`。例如：

```csharp
var state = new TimePickerState(14, 30, is24Hour: false);
dial.State = input.State = scroll.State = state;
```

`SelectedTime` 始终表示有效时间，确认按钮可绑定 `state.IsInputValid`。切换模式可保留数值草稿、选中栏和时制；按键原文与光标归编辑框，重建后由数值恢复显示。草稿属性和有效分量的写入规则见 [TimePickerState](TimePickerState.cs)。Catalog 的 Date and time pickers 页面展示三者共享状态。

宿主可用 `state.Save()` 保存整分时间、时制与选中栏，重建时调用 `new TimePickerState(saved)`。恢复时从有效值初始化两个输入栏。

### 自动化编辑（本轮授权）

读屏客户端通过编辑框的 `IValueProvider.SetValue` 提交整段文字。禁用或只读时保留原值。接受替换后光标在末尾，格式错误时保留原选区。小时和分钟均声明两位输入提示。可解析的越界草稿（如 75 分）仍可见，`IsInputValid` 为假。应用主动校时请写 `SelectedTime` 或共享 `State`，无需操作模板字段。

## 最小示例

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <StackPanel Spacing="24">
    <m3:TimePicker Name="Dial" SelectedTime="{Binding Time, Mode=TwoWay}" Is24Hour="True" />
    <m3:TimeInput SelectedTime="{Binding #Dial.SelectedTime, Mode=TwoWay}"
                  Is24Hour="{Binding #Dial.Is24Hour}" />
    <m3:TimeScroll SelectedTime="{Binding #Dial.SelectedTime, Mode=TwoWay}"
                   Is24Hour="{Binding #Dial.Is24Hour}" />
  </StackPanel>
</UserControl>
```

`Time` 是 `TimeOnly`。绑定同一个属性时，三个控件同步有效时间。
某一侧还没形成合法小时或分钟时，该控件的 `IsInputValid` 为 false，不会把草稿写进 `SelectedTime`。

应用改写 `SelectedTime` 的小时或分钟后，对应的输入字段和钟面指针会跟随新值。例如，有效分钟为 30、分钟草稿为 `75` 时，仅将小时改成 05 会保留 `75` 和分钟选区。

在同一个 `TimeInput` 上改变 `Is24Hour` 会保留编辑文本、选区和当前焦点，按新时制重新校验草稿。
切换本身不会提交草稿。例如上午输入 `13` 后切到 24 小时制，提示会消失，已提交时间保持原值。重新输入 `13` 才会提交 13 点。

控件生成的小时、分钟和钟面刻度使用当前区域的数字。例如，埃及阿拉伯语的 05 显示为 `٠٥`，波斯语显示为 `۰۵`。编辑时可输入不同文字系统的十进制数字，原始草稿和选区会保留；重新创建编辑器时，会按当前区域从数值生成文本。小时和分钟选择按钮向自动化客户端提供本地化名称和当前显示值。

12 小时制的上午与下午按钮属于同一个有本地化名称的自动化选择组。辅助技术可查询当前时段，也可直接选择另一个时段。使用侧栏模式按钮的 24 小时制布局仍保留该组，此时没有时段选项。
仅绑定 `SelectedTime` 时，新控件从有效时间初始化。需要保留无效的数值草稿时复用同一个 `TimePickerState`。

## 常用属性

[Compact](../../../../docs/COMPACT_DENSITY.md) 使用直径 208 DIP 的钟面。Standard 与 Vibrant 时间输入框的高度分别为 60、68 DIP，
滚轮高 88 DIP。带模式侧栏时输入框和滚轮均高 94 DIP，侧栏按 32 DIP 高的操作区排布。

- `Is24Hour`：24 小时不显示 AM/PM。默认跟随当前文化的短时间格式里有没有 AM/PM 标记。
- `Selection` 为 `Hour` 或 `Minute`。已进入指针模式时，选完小时自动切到分钟。键盘确认小时保持当前字段。文本框在小时输完两位后也会切过去。
  本轮授权对齐固定桌面参考的首帧行为。如果从键盘模式切到指针模式，首次按下和松开都在下一帧之前，仍停在小时。后续点击按最后提交的输入模式处理。程序若要求每次都切换字段，可显式设置 `Selection`。
- `TouchExplorationEnabled`：钟面和 `TimeInput` 由宿主绑定触摸探索状态。启用后指针及辅助技术选择小时、输入小时数字都不自动切到分钟，用户仍可显式激活分钟字段。默认 false，不代表库已经探测系统辅助技术状态。
- `Layout`：`Vertical`、`Horizontal` 或 `Automatic`。水平布局只影响钟面，把数字和时间盘左右排列。`Automatic` 在宿主宽度大于高度时使用水平布局。本轮授权修复复用模板时的跨窗更新，无需主动调整窗口尺寸。强制竖排仍会按新宿主的方向选择 Vibrant 24 小时数字宽度。
- `Variant`：`Standard` 或 `Vibrant`。`TimeScroll` 默认是 `Vibrant`。
- `Toggle` / `ToggleTemplate`：放在时间数字旁边的应用内容，例如切换钟面和输入的按钮。库不替应用切换控件。

设置 `TimeFieldShape` 可定制钟面和文本输入的两个数字字段。编辑、选中和错误状态共用轮廓，清除属性恢复当前变体的圆角。Catalog 的 Vibrant 钟面与输入页分别演示切角和百分比圆角。

```xml
<m3:TimeInput Variant="Vibrant">
  <m3:TimeInput.TimeFieldShape>
    <m3:CutCornerShape TopStart="24" BottomEnd="24" />
  </m3:TimeInput.TimeFieldShape>
</m3:TimeInput>
```

12 小时模式的 AM/PM 是互斥选择：重复激活当前时段不会取消；切换时只改变小时的半天部分，保留分钟。选中时段加粗，按钮在按压和选中状态使用 12dp 圆角。
本轮授权将按钮背景、文字颜色、字重和叠放顺序调整到下一帧同步更新。绑定与自动化选择仍即时生效。自定义时段样式要同步绘制时可用 `.time-period.selected`，读取业务状态仍用 `SelectedTime`。

`TimeInput` 只有当前 `Selection` 对应的字段是编辑器；点击另一字段的数字会切换选择并聚焦编辑器，保留已有草稿与选区。
本轮授权将编辑框和另一字段的数字按同一文字样式居中。旧模板若手动补过基线偏移，迁移时去掉该补偿。原生 TextBox 的输入、撤销和焦点入口保留。

本轮授权修复切换时制时的未提交输入。在下午输入 `03` 后立即切换到 24 小时制会显示 `15`。原有绑定无需修改。时制切换不再重建两个输入框，不依赖失焦或重新加载来提交。替换整个 `State` 仍以新对象为准。

Standard 显示小时/分钟提示，Vibrant 在有效输入时不显示提示。无效输入显示对应 12/24 小时制或分钟错误，并以 polite live region 提供给辅助技术。
时间提示、AM/PM 和错误文案读取 `CultureInfo.CurrentUICulture`。应用可在创建控件前设置 UI 语言。
本轮授权在现有 TimeInput 更新时同步刷新当前错误、按钮、自动化名称和程序生成数字。
只切换语言时，可在 UI 线程调用下列方法，保留键入的原文、选区和时间值。

```csharp
CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-HK");
input.RefreshCulture();
```

原先依赖旧语言读屏名称的调用方应改用当前界面语言，或显式设置 AutomationProperties.Name。
应用只更新小时会保留尚未处理的分钟输入，更新同一分量或替换 State 仍以新状态为准。
回退可移除新方法调用并撤销时间输入的对应提交。
每栏接受最多两位十进制数字，支持本地数字。选中后粘贴带符号或超过两位的内容会恢复原文和选区。
在已有两位数字的栏内直接插入一个数字时，只保留新数字。在完整有效小时的末尾继续按数字键会转入分钟。
分钟开头的 Backspace 不切换字段，Enter 可确认有效小时并转入分钟。

Vibrant 输入及滚动模式可只提供 `ToggleTemplate`：AM/PM 和模式按钮组成侧栏；24 小时制只保留下方的模式按钮。侧栏会为较长的时段文字或自定义按钮加宽。
例如由应用命令切换输入方式：

```xml
<m3:TimeInput Variant="Vibrant" SelectedTime="{Binding Time, Mode=TwoWay}" Toggle="{Binding}">
  <m3:TimeInput.ToggleTemplate>
    <DataTemplate>
      <m3:IconButton Symbol="Schedule" AutomationProperties.Name="切换到滚动输入"
                     Command="{Binding SwitchEntryMode}" />
    </DataTemplate>
  </m3:TimeInput.ToggleTemplate>
</m3:TimeInput>
```

模板的绑定上下文来自 `Toggle`；命令来自视图模型时，将 `Toggle="{Binding}"` 一并设置，或使用视图中的命名控件绑定。
本轮授权调整了运行中的替换行为。只换按钮、数据或模板时，原输入框、选区和滚动状态继续使用。小时和分钟仍在正常的输入通知中提交。需要取得当前编辑值的调用方应监听输入通知，避免用换按钮来触发提前提交。首次提供或完全移除按钮内容及模板仍会重新排布。

不需要数据的模板可省略 `Toggle`。Catalog 的 “Date / time pickers” 用事件展示模板按钮在输入和滚动模式之间切换，二者共享有效时间。

12 小时模式下，小时文本接受 1 到 12，午夜写回 `TimeOnly` 的 0 点，中午写回 12 点。分钟只接受 0 到 59。
钟面 24 小时的外圈是 0 到 11，内圈是 12 到 23。拖动分钟可以落到任意一分钟；手柄连续跟随拖动，选中文字颜色只覆盖手柄经过的部分。点击按 5 分钟取整。
**表盘输入时序（本轮授权）** 需要在事件中读取时间时，请使用 `SelectedTime` 或绑定的状态。
刻度确认后，本帧已能读到新时间，字段按钮里的数字随下一帧刷新。键盘和辅助技术确认的指针也在该帧到达，
拖动时指针即时跟随。若自定义测试读取按钮文字或刻度选中状态，请在送出下一帧并完成布局后检查。

允许自动切换时，点击小时会先完成指针旋转，再等待 100ms 切到分钟。拖动小时在松手时切到分钟。
本轮授权按桌面 Core 处理输入模式。首次触摸沿用初始键盘模式，保持小时页。
先用鼠标按键切为指针模式再触摸，则可以自动切换。首次鼠标手势若在模式提交帧前已结束，也保持小时页。
宿主需要指定字段时可设置 `Selection`。两个刻度盘交叉淡入淡出。程序设置 `Selection` 后可立即读取新字段，表盘标签在下一帧更新。键盘在表盘内移动焦点时同步更新目标刻度。
捕获丢失不会自动确认或切换字段，移出视觉树会取消动画和延迟。

**焦点反馈（本轮授权）** 小时和分钟按钮按背景角色显示状态层，Vibrant 的选中字段保留 2 DIP 描边。
自定义主题若依赖原生按钮的焦点边框，可在字段按钮的 `:focus-visible` 样式显式指定边框。
时间编辑框仍使用自身的输入焦点样式。

键盘先聚焦小时或分钟选择器，再按 Enter/Space 进入当前刻度。本轮授权调整了初次进入的时机。
按键后的下一帧布局完成时才聚焦刻度，字段选择仍立即生效。如果先把焦点移到别处，表盘会保留新的焦点归属。
依赖同步聚焦的应用可监听刻度的 `GotFocus`。右/下移到下一刻度，左/上移到上一刻度；
24 小时制在外圈和内圈之间接续循环，方向键不会直接改变时间。Enter/Space 松开时确认当前刻度，
确认小时不会自动跳到分钟。Tab 离开钟面，Shift+Tab 回到当前字段；分钟之后进入 AM/PM，24 小时制则进入后续控件。
字段切换的指针动画未结束时，上游会拒绝刻度确认；动画结束后可以再次确认。

宿主已有触摸探索状态时可直接绑定：

```xml
<m3:TimePicker SelectedTime="{Binding Time, Mode=TwoWay}"
               TouchExplorationEnabled="{Binding IsTouchExplorationEnabled}" />
```

Catalog 的时间页面提供该状态开关，并展示绑定到同一时间的 Standard 与 Vibrant 钟面。

## 钟面选择组（本轮授权）

辅助技术可从当前刻度取得所属选择组，组名随已显示的小时或分钟切换。请通过组查询当前刻度，
避免缓存上个时制的节点，也无需扫描淡出层。切换时制会重建表盘，原有节点不再返回旧的选中项。
需要回退时可单独撤回表盘分组，原来的数字按钮与激活动作保持独立。

## 钟面画笔（本轮授权）

默认令牌仍为 `Color`。需要渐变时，直接覆盖该表盘的手柄或选中文字资源。手柄、轨道和圆心共用表盘坐标。

```csharp
picker.Resources[MaterialTokens.Comp.TimePicker.ClockDialSelectorHandleContainerColor] =
    new LinearGradientBrush
    {
        StartPoint = RelativePoint.TopLeft,
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops = [new GradientStop(Colors.RoyalBlue, 0), new GradientStop(Colors.DarkBlue, 1)]
    };
picker.Resources[MaterialTokens.Comp.TimePicker.ClockDialSelectedLabelTextColor] = Colors.White;
```

原先使用非实色画笔时指针会消失。需要恢复默认值时移除这两项覆盖。渐变点、变换和画笔透明度改变时，静止表盘也会刷新。
`ImageBrush`、`DrawingBrush`、`VisualBrush` 在录制表盘时读取来源。更换来源可触发重绘，内部图像或子树有变化时请替换来源，勿用表盘自身作为来源。

## 限制

需要将整个控件作为一层淡出时，可在父容器启用 Avalonia 的完整透明度合成。

```xml
<Border xmlns="https://github.com/avaloniaui"
        xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
        RenderOptions.RequiresFullOpacityHandling="True">
  <m3:TimePicker Opacity="0.5" />
</Border>
```

默认逐次绘制透明度会影响手柄与文字的混合。[两种方式的实测差别](INTERNALS.md#表盘画笔和透明度本轮授权)可用于选择宿主配置。
时间分隔符按当前字体的实际单行高度在固定槽内居中，再上移 4 DIP（本轮授权）。自定义字体和奇数物理像素高度下位置可能变化。Standard 输入的冒号跟随 `Comp.TimeInput.TimeFieldLabelTextFont`，默认 45sp。时段组与输入框顶对齐，去掉原先按提示高度做的负边距补偿。新增生效的 `Comp.TimeInput.PeriodSelectorContainerHeight` 共同控制标准输入的时段组和冒号槽，未覆盖时仍跟随 `TimeFieldContainerHeight`。Vibrant 焦点颜色从透明黑开始插值，需要保留旧的透明白过渡可在原生主题中显式覆盖非焦点画笔。

Catalog 的钟面透明度滑块使用上述父容器配置。双端透明像素和字体仍存在差异，详见维护说明。

滚动列使用共享 [ScrollField](../ScrollField/README.md)：支持触摸拖动、惯性、吸附、鼠标滚轮、点击相邻数字和聚焦后的 Up/Down。
小时与分钟分别循环，不进行进位；12 小时模式跨越 12 点保留当前 AM/PM。
外部 `SelectedTime` 按字段变化同步。用户拖动期间保留手势优先级；分钟惯性期间也不会被外部分钟更新打断，下一次选中变化继续写回时间。
滚动数字在选中时从 DisplayMedium 过渡到 DisplayLargeEmphasized，颜色从 Outline 过渡到 OnSurface；切换途中可以反向。
运行时更换 12/24 小时制会根据已选时间重新定位小时列。无需按原先的页码补偿一小时。可覆盖对应的 Typography、颜色和 FastSpatial 动效 Token。滚动项默认高度为 `200 / 3` DIP，可通过 `Comp.TimeScroll.ItemHeight` 覆盖，改变高度不会改变所选时间。
可覆盖对应的 Typography、颜色和 FastSpatial 动效 Token。普通滚动项中心相距 52 DIP，带模式侧栏时相距 60 DIP。Compact 下分别为 38、41 DIP。
两者分别用 `Comp.TimeScroll.ItemHeight` 和 `Comp.TimeScroll.ItemWithToggleHeight` 覆盖，改变高度不会改变所选时间。
分页器与时间的同步在帧提交阶段进行。无容器时间输入和滚轮的 AM/PM 按钮高 40 DIP。手指可点按整个 48 DIP 高的分配区，鼠标按可见按钮命中。双端中间帧和文本栅格见维护记录。
视觉用例包含真实时间数字；失配需要单独看，不表示外观已经被接受。维护说明见 [INTERNALS.md](INTERNALS.md)。
Catalog 的 “Date / time pickers” 页面同时放了这三种入口。确认对话框见 “Picker dialogs”。
