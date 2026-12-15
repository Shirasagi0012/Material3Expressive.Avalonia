# DatePicker / DateRangePicker

这两个控件对应 Compose Material3 的日期选择内容：月历与文本输入是同一控件的两种显示模式。
它们不包含打开、关闭或确认按钮。把选中值写回表单由应用负责。
Avalonia 原生年月日滚轮、文本框和下拉日历使用另一套主题，见
[原生日期与时间主题](../DateTimePicker/README.md)。

首次使用请完成[公共接入](../../../../docs/GETTING_STARTED.md)。命名空间为
`https://github.com/Shirasagi0012/Material3Expressive.Avalonia`。

## 最小示例

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia">
  <StackPanel Spacing="24">
    <m3:DatePicker SelectedDate="{Binding Date, Mode=TwoWay}"
                   DisplayMode="Picker" />
    <m3:DateRangePicker SelectedRange="{Binding Dates, Mode=TwoWay}" Height="640" />
  </StackPanel>
</UserControl>
```

`Date` 是 `DateOnly?`。`Dates` 是 `DateRange`，包含可空的 `Start` 和 `End`。
只有起点、终点为空表示范围还在选择中。片段假设 DataContext 提供这两个属性；编译绑定需声明 `x:DataType`。

## 共享和恢复日期选择状态

需要保留当前月份、选择和输入模式时，可将同一个状态交给多个选择器，或在重建控件时恢复它。

```csharp
var state = new DatePickerState(new DateOnly(2024, 2, 29));
var picker = new DatePicker { State = state };
DatePickerSavedState snapshot = state.Save();
var reopened = new DatePicker { State = DatePickerState.Restore(snapshot, culture) };
```

范围使用 `DateRangePickerState`，一次设置 `SelectedRange` 即可同步两个端点。
`Save()` 也保留只有起点的范围。恢复时传入当前文化并按需重新设置 `IsYearSelectable` 和
`IsDateSelectable`。每个控件单独持有输入草稿、焦点和年份面板。

设置 `State` 后，控件的选择、月份、模式和可选性属性与它同步。年份范围和文化在状态构造时指定，
需要更换时替换状态。对状态写入显示模式会定位到选中日期或范围起点所在月，包括写入相同模式。
单独更改选择不会移动显示月份。只需要表单值的场景可以继续直接绑定控件属性。

## 常用属性

- `DisplayMode`：`Picker` 为月历，`Input` 为数字日期。`ShowModeToggle` 控制标题栏里的切换按钮。
- `DisplayedMonth`：第一个仍可见的月份，取该月 1 日。向后翻页动画中旧月份完全离开后才更新；向前翻页时前一月份一出现就更新。空闲时赋值直接定位，选择或切换模式时会跟着有效日期移动。首月和末月分别禁用上月和下月按钮。
- `MinYear` / `MaxYear`：默认 1900 到 2100。超出范围的日期会被清空。
- `IsDateSelectable` / `IsYearSelectable`：返回 false 的日期或年份不可选。
- `Culture`：决定星期起始日、输入顺序、标题和校验文字。输入数字时自动显示区域日期分隔符，例如 `02/29/2024`
  ；也可以粘贴同格式日期。占位符使用大写格式，例如 `MM/DD/YYYY`。
- `Title`、`Headline` 及对应模板：不设置时使用当前语言的 Material 文案。`ShowHeadline` 可以隐藏大标题。

例如 `picker.Culture = CultureInfo.GetCultureInfo("zh-CN")` 使用简体中文，`zh-TW` 使用繁体中文，
`pt-PT` 使用葡萄牙地区文案。先查语言和地区，再查语言，最后回退英语；仅 `zh` 没有对应上游译表。
Catalog 的日期语言按钮会同时更新单日和范围选择器。

日期范围用一次赋值更新起止，避免两个独立双向绑定产生中间状态。终点早于起点，或只有终点没有起点时，范围会整个清空。这与固定版本
Compose 的 `setSelection` 相同。

### 输入模式下的状态同步（本轮授权）

应用直接写入的日期会检查年份和范围顺序。若该日被 `IsDateSelectable` 或 `IsYearSelectable` 禁用，
输入框提示不可用，仍保留应用设置的日期。修改可选规则只重新校验，不自动提交草稿。
更新已选范围的一端保留另一端的草稿和选区。需要清空一条记录的全部本地编辑时，换用新的 `State`。

键入或通过自动化写入已接受的内容时，选择现在同步更新，可在同一回调里安全切换模式。
依赖原生最终光标位置的逻辑仍放在 `TextChanged`。若已有延迟一轮再读取选择的代码，可直接读取当前选择。
要保留原通知时机，可由订阅方通过 `Dispatcher.UIThread.Post` 调度自身工作。

键入、自动化替换和粘贴现在整次校验。可以粘贴八位数字或当前地区的完整带分隔符日期。
请先从外部文本中取出日期，超长字符串不再自动截取可用前缀。输入中的非空草稿沿用桌面的格式和年份校验。
若只差最后一个字段的部分数字，能解析时也会检查禁选日期，仍需八位才会选中。清空后提示消失。监听 `SelectedDate` 或 `SelectedRange` 获取已提交的日期，
无需解析内部输入框。方向键每次移动一个数字。

## 内容槽与定制

**自定义日期显示**

`DateFormatter` 接受 `IDatePickerFormatter`，单日与范围共用同一接口。`FormatMonthYear`
格式化月份标题，`FormatDate` 格式化已选日期；`forContentDescription` 为 true 时用于朗读描述。
两者接收控件的 `Culture`，日期为可空 `DateOnly`。返回 null 使用默认占位文案，返回空字符串则保持为空。

```csharp
sealed class IsoDateFormatter : IDatePickerFormatter
{
    public string? FormatMonthYear(DateOnly? date, CultureInfo culture)
        => date?.ToString("yyyy-MM", CultureInfo.InvariantCulture);
    public string? FormatDate(DateOnly? date, CultureInfo culture, bool forContentDescription = false)
        => date?.ToString(forContentDescription ? "D" : "yyyy-MM-dd", culture);
}
// picker.DateFormatter = new IsoDateFormatter();
```

替换 formatter 会更新标题、月份、日按钮的无障碍描述和禁选日期错误文字，保留输入草稿、焦点和滚动位置。
本轮授权统一输入提示刷新。此时也会重新调用可选日期规则，请让谓词可以重复求值。
它不改变日期输入的解析规则。修改配置时替换 formatter 实例；接口不监听实例内部状态。
显式 `Headline` / `HeadlineTemplate` 仍由应用负责标题内容与无障碍描述。
Catalog 的 “Custom date format” 按钮展示单日和范围入口。

**独立标题内容**

`DatePickerTitle` / `DateRangePickerTitle` 与 `DatePickerHeadline` / `DateRangePickerHeadline`
可以放入应用自己的页头、对话框或选择摘要；不需要创建月历。标题接受 `DisplayMode`、`Culture`，
大标题另外接受 `SelectedDate` 或 `SelectedRange`、`DateFormatter`。改变这些属性立即更新文案和朗读描述。

```xml
<StackPanel Spacing="8">
  <m3:DateRangePickerTitle DisplayMode="{Binding Mode}" Culture="{Binding DateCulture}"
                          m3:MaterialText.Style="{m3:Typography LabelLarge}" />
  <m3:DateRangePickerHeadline SelectedRange="{Binding Dates}" DisplayMode="{Binding Mode}"
                             Culture="{Binding DateCulture}" DateFormatter="{Binding Formatter}"
                             m3:MaterialText.Style="{m3:Typography TitleLarge}" />
</StackPanel>
```

本轮授权将默认标题和日期标签统一到 Material 文本度量。`DatePickerTitle`、`DateRangePickerTitle` 和
`DatePickerHeadline` 通过 `MaterialTextBlock` 继续继承 `TextBlock`，原样式键和模板入口保留。
依赖原生行高或基线的独立标题可以设置 `UseNativeLineMetrics="True"`，完整日历仍可传入自己的标题模板。
范围月历的月份标题现在读取 `Comp.DatePickerModal.RangeSelectionMonthSubheadColor`，可用它覆盖文字色。
月份标题随列表内缩，默认从起始侧 36 DIP 开始。若曾手工补上遗漏的 12 DIP，请从
`RangeMonthTitleMargin` 的起始侧去掉这部分。要恢复原位置，可把默认的 24 DIP 调成 12 DIP。

这些内容不附加外层 Padding 或固定标题字号，排版由容器提供；`Foreground` 可覆盖默认标题颜色。
单日大标题只显示一行，范围使用三个独立文本槽，以 4 DIP 间距排列“起点 / - / 终点”，受限宽度内分别换行。
大标题提供 polite live region；范围朗读为一个合并描述，不重复朗读分隔符。
范围内容只显示传入的日期，不执行完整选择器的起止合法性校验。

完整 DatePicker / DateRangePicker 的默认标题也使用这些控件。已有 `Title`、`Headline` 和模板继续优先；
自定义模板的默认数据上下文仍是原字符串，应用无需迁移。若应用曾读取模板内部
`PART_Headline.Content` 并假定它是字符串，应改为读取新内容控件或实际文本节点。
未指定 `DateFormatter` 时，已选日期和范围端点按桌面 Core 的本地化中等长度格式显示。例如，2024 年 2 月 10 日在 en-US 为 `Feb 10, 2024`，在 de-DE 为 `10.02.2024`。禁选日期的输入错误也使用这个格式。默认朗读包含本地化的星期和完整日期。提供 `DateFormatter` 可覆盖日期显示与朗读描述。

## 月份交互

单日月历的左右按钮平滑切月；触摸横滑会连续移动月历，松手后吸附到当前或相邻月份。
桌面触控板的横向滚动也会吸附；竖向滚轮留给外层页面，鼠标左键拖动不触发月份滚动。
可以在动画中再次点击箭头或开始触摸来中断。年份选择仍直接定位到该年同月。
日期按钮的方向键可跨月移动，PageUp / PageDown 移到上月 / 下月的相应日期。
左右方向键跳过禁选日期。首个可选日期的 Shift+Tab 返回“下月”按钮；最后一个可选日期的 Tab 向下移出月历。
打开年份网格后聚焦当前显示年份；方向键移动焦点，Enter 选择年份。
年份的 Shift+Tab 返回月份标题，Tab 离开年份网格；从月份标题按 Tab 可重新进入当前年份。

范围月历的每个月份标题提供本地化的“显示上个月”和“显示下个月”无障碍动作。
应用也可调用 `rangePicker.TryScrollToPreviousMonth()` / `TryScrollToNextMonth()`：
从当前第一个可见月份向前或向后定位，保留已选日期和日历实例，不播放切月动画。
到达对应边界、禁用、输入模式或未挂载时返回 false；接受定位请求时返回 true。
设置范围控件的 `DisplayedMonth` 同样定位已有月历；末尾受剩余内容高度约束。
Catalog 的 “Range: previous / next month” 演示这两个入口。

范围月历支持连续纵向触摸拖动、释放惯性以及竖向滚轮，不吸附到月份边缘。
拖动日期按钮时，超过手势阈值后取消日期点击；滚动中再次按下或设置 `DisplayedMonth` 会中断运动。
从任意日期按 Tab 直接离开月历到后续控件；Shift+Tab 返回标题中的模式切换按钮，隐藏该按钮时返回前一个控件。
左右与上下方向键继续在日期中导航。

## 对话框

确认和取消使用 [DatePickerDialog](../DatePickerDialog/README.md)。对话框只提供表面和按钮，`DatePicker` 或
`DateRangePicker` 放在 Content 里。
Catalog 的 “Picker dialogs” 页面在确认时才写回选中值；取消或关闭不改原值。

## 紧凑表头与输入模式

[Compact](../../../../docs/COMPACT_DENSITY.md) 将单日与范围选择器的最小宽度设为 268 DIP。
每周七个 36 × 32 DIP 的日期格，选中圆面和范围色带均高 28 DIP。单日输入框宽 244 DIP，
范围输入框各宽 119 DIP。切换密度不需要重新创建选择器。

`ShowTitle`、`ShowHeadline` 和 `ShowModeToggle` 可以独立绑定。隐藏标题会释放标题所需的最小高度。三个槽都隐藏时，月历或输入框直接从顶部开始，分隔线也会消失。例如在已有外部标题的对话框内可使用紧凑布局：

```xml
<m3:DateRangePicker ShowTitle="False" ShowHeadline="False" ShowModeToggle="True" Height="480" />
```

保留模式按钮时，悬停、键盘聚焦和长按可读当前操作提示。进入输入模式后图标切换为日历。Catalog 的 “Cycle date headers” 依次演示完整、紧凑和无表头。自定义模板继续使用 `PART_ModeToggle`；默认模板现在用独立 TooltipBox 承载按钮。如依赖原模板的直接父级，应从按钮查找提示锚点。图标采用 24 DIP 的 Edit / DateRange 矢量资源。

## 输入焦点

本轮授权调整了输入布局。单日字段填满可用宽度，范围字段平分间距以外的区域，默认上边距从 24 改为 10 DIP。
无错误时也预留辅助文字行。切换显示宽度不会清除输入或选区。
固定尺寸布局若要沿用原宽度，可在选择器资源中设置
`MaterialTokens.Comp.DatePickerModal.SingleInputWidth` 为 `312d`，`RangeInputWidth` 为 `152d`。
设置为 `double.NaN` 恢复自动分配。原上边距对应 `InputMargin` 的 `new Thickness(24, 24, 24, 16)`。
较窄的容器建议保留自动宽度。

本轮授权将区域日期格式保留在输入字段的自动化名称中，例如 `Start date, MM/DD/YYYY`。
依赖标签精确匹配的 UI 测试可按新名称定位，或在字段上显式指定 `AutomationProperties.Name`。
可见标签不变。

进入输入模式后，单日选择器等待 300 毫秒聚焦日期字段，范围选择器聚焦开始日期。关闭 `AutoFocusInput` 可保留已有焦点；在字段已经呈现时调用 `TryFocusInput()` 可主动聚焦并取得是否成功。自动焦点设置在字段挂载时读取。卸载会取消等待，重新挂载会重新计时。Catalog 中 “Focus date input on entry” 同时作用于两个选择器。

## 月份导航

点击月份文字或下拉箭头打开年份面板。再次点击可回到日期面板，辅助技术会读出当前可执行的操作。月份文字支持礼貌播报。左右翻月按钮在 RTL 下镜像；悬停、键盘聚焦或长按会显示本地化提示。年份展开时这两个操作及其提示退出。

## 选择颜色与动效

本轮授权补上日期与年份的悬停、聚焦和按压反馈。未选中单元使用选择器的 `Foreground` 作为环境色，
选中背景匹配主题色时使用它的对应内容色。自定义主题如需撤回反馈，可在日期单元模板内将
`MaterialSurface.StateLayerBrush` 设为透明。

改变 `SelectedDate`、`SelectedRange` 或在年份面板打开时改变 `DisplayedMonth`，已呈现的单元会按 Material 动效更新。年份的文字和底色分别过渡；范围内日期立即换色。禁用日期的选中文字和填充分开合成。Catalog 的 “Change selected day” 可反复切换选中日期。

## 限制

控件选择的是日期，不包含时分秒。范围月历需要有限高度：放在有界 Grid 中会使用标题下方的剩余高度；
放在 StackPanel、WrapPanel 或外层 ScrollViewer 中时显式设置 `Height` / `MaxHeight`。
迁移：原 `DatePickerModal.RangeMonthListHeight` Token 已移除，改用范围选择器的标准高度约束；
范围日历不再固定为 400 DIP 的内部视口。单日月历的自然高度不变。
年份面板按三列显示，在打开和滚动时按需创建可见行。可用滚轮、触摸拖动或上下方向键浏览整个年份范围。Catalog 的 “Years 1–9999” 可直接试用。
自定义年份布局资源时，用已有的 `CalendarHorizontalPadding` 设置边距，`SelectionYearContainerWidth/Height` 设置按钮尺寸，
`YearRowSpacing`（Thickness 的 Bottom）设置行距。原 `YearGridWidth`、`YearGridVerticalMargin`、`YearCellWidth`、`YearCellHeight` 已移除。
单日月历、范围月历和年份面板已接入[嵌套滚动](../../Foundation/Input/README.md#嵌套滚动)。
父级可接收同一笔手势到达边缘时的余量。若应用已另行转发滚动，可在外层设置
`MaterialScrollInput.SetNestedScrollEnabled(parent, false)` 关闭默认交接。直接更改显示月份不会触发协议。
视觉比较允许真实日期文字，但文字或像素不一致不代表已经接受为正确外观。维护说明见 [INTERNALS.md](INTERNALS.md)。

### 月历宽度与标题迁移

本轮授权将单日和范围默认模板的 360 DIP 改为受父级约束的期望最小宽度。先前 MinWidth 设置会撑出窄窗口。
若应用要求固定保留 360 DIP，可直接设置 `MinWidth="360"`。模板用 ContainerWidth 令牌设置期望值，
外层显式 MinWidth、MaxWidth 和 Width 仍由宿主控制。低于 360 DIP 时末列会被压缩，触摸场景建议保留完整宽度。
默认模板中星期行与日期行共用 DayCellWidth 和 CalendarHorizontalPadding。星期显示窄名，读屏提供全名。
不再依赖内部 UniformGrid 类型。自定义模板可继续按 date-weekday 类选择标题或直接给日期尺寸令牌赋值。

### 月份菜单颜色

本轮授权让下拉图标随 `DatePicker.Foreground` 更新。月份标签和前后月箭头继续使用导航色。
依赖旧固定颜色的应用可以把选择器前景显式设为 `OnSurface`，或回退月份图标颜色提交。

### 跨月键盘导航

单日月历的左右键会跳过禁选日期和整月禁选的月份。标题显示焦点所在的整月，按 Enter 才改变选择。
到达相邻月份后最多再查两个月。如果这段范围内找不到可选日，焦点继续移到月历后的控件。反向到头时返回月份导航栏。
本轮授权修复异步翻月结束后旧请求抢焦点的问题。已有绑定无需更改，依赖旧焦点行为的应用应在需要时显式聚焦目标。
不要把动画途中的 `DisplayedMonth` 当成已选日期，业务提交请读 `SelectedDate`。
撤销跨月焦点提交即可回退，空月会恢复丢焦，移焦后的 Enter 也可能误选日期。

### 年份键盘导航

本轮授权修复滚动后重新进入年份菜单会跳回原年份的问题。Tab 先找可见的当前年份，找不到时
就近进入可用年份，全部禁用时跳过网格。打开期间宿主主动转移的焦点会保留。无需修改调用，
需要定位年份时可先设 DisplayedMonth 再打开。回退可单独撤销年份焦点提交。

本轮授权修正上下键的目标。原实现总是优先下一行的同列或邻列。现在在可见区域内比较实际距离，
离开视口才按方向逐个查找额外年份，达到查找上限就离开年份区域。左右布局均如此。
依赖固定年份步长的应用应直接设置 `DisplayedMonth`，无需变更选择绑定。回退可撤销年份网格提交。

### 历法与地区覆盖

本轮授权调整默认格式，`CultureInfo.GetCultureInfo("ja-JP-u-ca-japanese")` 现在产生和历日期标题及月份导航。
支持显式 `buddhist`、`roc`、`islamic-umalqura` 和 `rg` 地区覆盖。标题和详细描述按参考 JDK 显示，
区域格式为空时使用同历法的上级语言格式，未知历法或超出支持期的日期回到当地公历格式。月份导航遵循独立的桌面格式规则。
选中日期和年份范围仍用公历 DateOnly。纯数字输入按参考地区组织字段，佛历用佛历年份，
和历输入用四位公历年，避免丢失纪元。

升级时，依赖旧标题或年月文字的应用可通过 DateFormatter 固定格式。按日期值读写数据，
避免解析展示文本。需要旧数字输入顺序时显式提供原地区的 Culture，完整回退可撤销本次日期格式提交。

原生 Windows 窗口现在跟随系统滚轮设置。调整每格单位、整页和平滑行为见[桌面输入](../../Foundation/Input/README.md#滚轮)。
