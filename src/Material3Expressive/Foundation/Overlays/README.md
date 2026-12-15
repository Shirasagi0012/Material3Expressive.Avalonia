# Dialog 与模态弹层

`Dialog` 是窗口客户区内的基础模态容器，提供居中内容、遮罩、焦点约束和进出场动画。
它不包含 Material AlertDialog 的标题、按钮排列、尺寸 Token 或 Surface；这些属于组件层。

## 接入

嵌套弹层可以在初次显示前就请求打开。内层在自己的 Loaded 时重新检查请求，外层关闭时随内容卸载。需要取得实际窗口位置或焦点时，请在弹层已呈现后读取。原先自行延后打开内层的代码可以保留。关闭 Dialog 后内容保留在声明中，替换模板时旧的内容槽自动释放。见[决定 71](../../../../docs/DECISIONS.md#71-嵌套弹层的挂载与释放本轮授权)。

引入 `MaterialTheme`，在可视树中声明 Dialog；声明本身不占布局空间。
Material 提供[标准 Window 默认主题](../../Components/Primitives/README.md)，其中包含
名为 `PART_VisualLayerManager` 的 VisualLayerManager，Window 应用该模板时即启用内部 PopupOverlayLayer。
自定义 Window 模板必须保留同名部件；仅在 Content 内放置启用普通 OverlayLayer 的
VisualLayerManager 不满足此条件。主题另提供 OverlayPopupHost 的内容模板。

```xml
<m3:Dialog IsOpen="{Binding IsDialogOpen}"
           Width="360" UsePlatformDefaultWidth="False" DismissRequested="OnDismissRequested">
    <m3:MaterialSurface Padding="24" CornerRadius="28">
        <TextBlock Text="Dialog content" />
    </m3:MaterialSurface>
</m3:Dialog>
```

```csharp
private void OnDismissRequested(object? sender, DismissRequestedEventArgs e)
{
    // Application state decides whether to accept the request.
    ViewModel.IsDialogOpen = false;
}
```

| API | 语义 |
| --- | --- |
| Content / ContentTemplate | 普通 Avalonia 内容及模板，保留本地资源和 DataContext 继承 |
| IsOpen | 调用方的目标状态，默认双向绑定 |
| IsPresented（只读） | Popup 仍在显示；退出动画中可为 true，而 IsOpen 已为 false |
| DismissRequested | Escape、Back、PointerOutside 请求；不自行改写 IsOpen |
| DismissOnEscape / DismissOnBack / DismissOnPointerOutside | 分别控制上述请求，默认 true |
| AnimateTransition | 默认 true；false 在下一次状态切换直接到终点 |
| UsePlatformDefaultWidth | 默认 true；客户区短边 <480 / 480–599 / ≥600 DIP 时，上限分别为 320 / 440 / 580 DIP，仍受客户区宽度限制 |
| UsePlatformInsets | 默认 true，按系统安全区限制内容并居中，遮罩始终铺满客户区 |
| UseSoftwareKeyboardInset | 默认 true，与系统安全区逐边取较大值，避免累加底部导航栏 |
| ScrimBrush | 默认黑色、alpha 0.6；动画 alpha 另行叠加 |
| Width / Height / MinWidth / MaxWidth / MinHeight / MaxHeight | 约束居中的内容区域 |

本轮授权以实际 Popup 的关闭事件统一释放对话框。旧的主动关闭和关闭事件都清理，
从 `IsPresented` 变为 false 的通知里立即重新打开会被前一次关闭覆盖。现在先释放旧内容层、动效和 Insets，
最后通知一次。初始焦点回调中撤回打开请求则不发布已呈现状态。仅重建动画作用域时，入场进度和退出快照继续到完成。
应用可直接在关闭通知中重新打开，无需等待一次 Dispatcher 投递。若回退到旧实现，要保留延后重开的应用代码。
[定向回归](../../../../tests/Material3Expressive.Tests/DialogTests.cs)同时覆盖有无过渡、通知中卸载和中途重建。

普通非模态浮层继续由组件直接持有 Avalonia `Popup`，设置 `ShouldUseOverlayLayer = true`、
`PlacementTarget`、`Child`，使用 `Open()` / `Close()`；没有新增公开 Popup 包装或中央服务。
Popup 声明须接入所属控件的逻辑树与可视树，以保留资源继承、键盘路由和卸载生命周期。
原生 ContextMenu/ComboBox 的 Popup 是否采用 overlay，仍由它们自身及 Avalonia 平台设置决定。

## 共享职责与适配

每个组件拥有自己的 Popup。内部 `ModalPresenter` 覆盖客户区，处理焦点、Tab、Escape/Back 和关闭清理，
不持有组件状态或动画。Dialog 与 ModalWideNavigationRail 复用它；Rail 仍拥有原有 State、拖动及动画。
Presenter 按实际 PopupOverlayLayer 子项顺序判定最上层模态，不建立全局注册表。
本轮授权将窗口返回顺序交给实际 OverlayPopupHost 的 ZIndex 和同层顺序。之前先订阅的父对话框或背景抽屉可能先收到请求。
现在可聚焦独立菜单即使禁止关闭也会消费返回，普通非聚焦菜单不拦截。需要同步收起多层的应用可在子层的 DismissRequested 中显式处理。
焦点归属沿子 Popup 的 PlacementTarget 链判断。Dialog 内打开的 ExposedDropdownMenu 优先接收未被编辑器处理的 Escape/返回。菜单收起后，再次请求才交给所属 Dialog。见 [嵌套关闭回归](../../../../tests/Material3Expressive.Tests/ExposedDropdownMenuTests.cs)。
Tab 仍委托 Avalonia 的焦点导航；关闭恢复打开前的有效焦点，关闭较早的兄弟弹层不抢占后开的弹层。
退出期间保留遮罩和模态输入作用域；卸载立即清理。普通 OverlayLayer 留给 ConnectedAnimation 等视觉覆盖。

同窗口宿主与组件职责的依据见 [共享决定 §7](../../../../docs/DECISIONS.md#7-dialog-与-popup-的窗口内宿主与模态职责)。

动画与桌面关闭语义依据 `docs/upstream-baseline.json` 固定 Core 的
`compose/ui/ui/src/skikoMain/kotlin/androidx/compose/ui/window/Dialog.skiko.kt` 及
`compose/ui/ui/src/skikoMain/kotlin/androidx/compose/ui/animation/Animation.skiko.kt`：
进入 200ms，退出当前 progress × 100ms，ease-out 为 `-p * (p - 2)`；
alpha 为 `0.2 + 0.8p`、scale 为 `0.95 + 0.05p`、Y 位移为 `10(1-p)` DIP。
外部指针主键在遮罩释放时请求关闭；从内容区开始的手势不算外部点击。
固定 Core 的 Desktop `ComposeSceneMediator` 将未消费的键传给 `BackNavigationEventInput`，
Dialog、BasicAlertDialog 和 AlertDialog 在未消费的 Escape KeyDown 请求关闭；
ModalWideNavigationRail 保留其现有 KeyDown/KeyUp 配对策略。

平台宽度依据固定 Core `ComposeSceneLayerMeasurePolicy.kt`，由内部 DialogLayout 在显式尺寸之前限制可用宽度。
`UsePlatformDefaultWidth` 默认启用。宽于平台上限的 Dialog 若需保留原宽度，
显式设置 UsePlatformDefaultWidth="False"；Material BasicAlertDialog 的 280–560 DIP 默认范围由组件继续应用。

上游退出时冻结 GraphicsLayer；本地使用实际 RenderScaling 下的 RenderTargetBitmap 冻结内容。
快照源矩形以物理像素表示、目标布局以 DIP 表示，避免高 DPI 下退出内容放大、裁切。
DialogPresenter 局部提供整层透明度合成选项：Avalonia 在子视觉层自己的 RenderOptions 生效前已压入其 opacity，
所以选项设置在父 presenter，保持 GraphicsLayer 的背景与内容一次性合成语义。
纯色遮罩先将动画 alpha 乘入颜色再量化，与 Core scrimColor 更新顺序一致。
动画效果在呈现首帧安装，再由下一帧建立起始时间戳；入场中关闭仍消费关闭重组帧再冻结进度。
重开创建新的入场作用域，旧冻结层和遮罩继续独立退出。卸载或替换模板立即释放全部任务和位图。
不要把基础 Dialog 的桌面动画套到 Rail：Rail 的遮罩、水平运动和拖动仍使用自己的上游逻辑。

## 系统安全区与软件键盘（本轮授权）

Dialog、BasicAlertDialog、AlertDialog 及日期、时间对话框自动读取 TopLevel 的 InsetsManager.SafeAreaPadding 和 InputPane。平台没有上报的边距按零处理。软件键盘停靠在底部时，按实际遮挡区域顶端避让。浮动键盘不生成底部边距。原有自行留白的模板可将 UsePlatformInsets 和 UseSoftwareKeyboardInset 分别设为 False，恢复原来的客户区布局。

自定义宿主可直接传入窗口的物理左、上、右、下边距，单位 DIP。软件键盘的底边距包括下方的系统栏。窗口变化时更新对应值，设置为 null 恢复平台读数。

```csharp
MaterialWindowInsets.SetSystemBarsOverride(window, new Thickness(12, 24, 8, 16));
MaterialWindowInsets.SetSoftwareKeyboardOverride(window, new Thickness(0, 0, 0, 208));
MaterialWindowInsets.SetSoftwareKeyboardOverride(window, null);
```

弹层在完整客户区选择平台宽度档位，随后受安全区内剩余尺寸约束。缩放、边距和键盘变化会重新测量，已呈现的退出快照随之移动。固定 Core 在实际像素下分别截断视口和内容的半宽半高再相减，奇数尺寸可能比原生居中偏移一个设备像素。用例及适用范围见[决定 68](../../../../docs/DECISIONS.md#68-弹层的系统边距与物理坐标本轮授权)。

## 连续返回（本轮授权）

Avalonia 的 `TopLevel.BackRequested` 只报告完成。宿主已经有连续手势时，可在 UI 线程调用 `OverlayBackGesture`。按住期间保留同一个实例。示例中的 `window` 是当前 TopLevel。

```csharp
if (OverlayBackGesture.TryBegin(window, out var gesture))
{
    using (gesture)
    {
        gesture.Update(0.25f);
        gesture.Update(0.5f);
        gesture.Commit();
    }
}
```

- `Update` 接收原始 0 到 1 进度，失去前台或已结束返回 false。越界或非有限值会抛出参数异常。取消用 `Cancel()` 或释放实例。
- `Commit()` 只发送一次窗口返回。true 表示事件已处理，应用仍自行决定是否更新 IsOpen。若平台已发送 BackRequested，只转发进度与取消，完成时由该事件结束预览，避免再发送一次。
有返回边缘和触点时，每次使用 `gesture.Update(progress, fromLeftEdge, touchY)`。边缘是物理方向，`touchY` 是相对窗口顶边的 DIP。第一次采样给出竖向偏移的起点。只提供进度时按无起始左边缘、零纵向位移处理。提交会保留当前手势的归属直到关闭回调返回，回调内请勿再次提交。

- 支持 Dialog 派生控件、独立菜单、展开菜单、[模态底部面板](../../Components/BottomSheet/README.md#预览系统返回)、[模态宽导轨](../../Components/WideNavigationRail/README.md#预览系统返回)和两种[全屏搜索](../../Components/SearchBar/README.md)。无法预览时 `TryBegin` 返回 false，请继续使用窗口原有返回路径。焦点、遮罩和弹层结构不被进度接管。关闭 DismissOnBack 或对话框 AnimateTransition 可禁用相应预览。
- 新的可处理返回的弹层覆盖旧目标后，旧手势立即取消。不同窗口可分别跟踪。抽屉、树内底部面板、内联搜索和窗格导航继续使用各自带方向或导航语义的进度 API。

有关退出帧和上游差异见[决定 69](../../../../docs/DECISIONS.md#69-窗口返回与可选连续预览本轮授权)。

## 窗口捕获保护（本轮授权）

`Dialog` 及其派生类型、`DropdownMenuPopup` 及其派生类型可在第一次打开前设置 `RequireCaptureProtection="True"`。默认 false，沿用宿主原有策略。保护请求影响整个窗口，直到窗口销毁。保护后该窗口内的 Dialog 关闭时直接移除，避免将内容复制到退出位图。独立菜单的正常退出不复制位图。

```xml
<m3:AlertDialog Title="Private details" RequireCaptureProtection="True"
                x:Name="PrivateDialog" IsOpen="{Binding DetailsRequested}" />
<TextBlock Text="Window capture protection is unavailable."
           IsVisible="{Binding #PrivateDialog.IsCaptureBlocked}" />
```

若平台无法确认保护，弹层保持隐藏，`IsPresented` 为 false，`IsCaptureBlocked` 为 true，原 `IsOpen` 请求仍属于应用。可在界面上提示用户，关闭请求，修复宿主后重新打开。运行中启用失败也会立即移除弹层。启用前已显示的内容无法追溯保护。

初次聚焦发生在 `IsPresented` 通知前。旧实现用该属性判断是否检查新请求，错过了这段时间。
本轮授权改为检查已打开的底层弹层，拒绝时不再发布可见或启动动效。菜单也会在呈现通知和聚焦后复查同次挂载。
应在打开前设置保护需求。若回退这项时序修复，只在打开前设置，保留默认拒绝和禁止截图的路径。
见[窗口保护回归](../../../../tests/Material3Expressive.Tests/WindowCaptureProtectionTests.cs)。

需要在创建敏感内容前检查时，可在 UI 线程对已取得原生句柄的窗口调用以下方法。

```csharp
if (!WindowCaptureProtection.TryProtect(window)) return;
detailsDialog.RequireCaptureProtection = true;
detailsDialog.IsOpen = true;
```

Windows 的内置实现只作用于当前应用的顶层 HWND。其他平台或有专用策略的应用，在使用前调用 `WindowCaptureProtection.SetProvider(window, TryProtectOwnedWindow)`。宿主函数为 `bool TryProtectOwnedWindow(TopLevel owner)`，须可重复调用并在保护已经生效、能够持续至窗口销毁时才返回 true。设置 null 恢复默认实现。程序错误会继续抛给应用，不会自动降级。

此设置仅请求操作系统支持的窗口捕获限制。未覆盖其他独立窗口、进程内读回、辅助技术、外部相机或应用自己的数据处理。已经保护的窗口不会因关闭某一个弹层或切换标志而解除保护。若要恢复默认行为，下一次创建窗口时不要申请保护。详见[决定 70](../../../../docs/DECISIONS.md#70-窗口级捕获保护本轮授权)。

## 当前边界

- Material [BasicAlertDialog / AlertDialog](../../Components/AlertDialog/README.md) 已接入此宿主。
- 已接受的宿主适配：限定当前客户区的 PopupOverlayLayer，不创建独立 Window，不设中央管理器。
- 未经验证：真实 OS 输入法组合、原生 popup 窗口混用、屏幕阅读器的模态隔离、触屏、
  多显示器 DPI 切换与跨平台冻结一致性。Headless 的中文文本输入不代表 OS IME 验收。

`DialogTests` 覆盖嵌套、焦点还原、真实 TextBox/ContextMenu、Tab、关闭请求、内容模板与资源更新、
窗口尺寸改变、退出/重开/卸载及与 Modal Rail 叠放。Catalog 提供嵌套 Dialog、编辑框与下拉框供桌面验证。
退出快照另覆盖 1×、1.25×、1.5×、2×、4× 的完整四象限内容，整层透明度与多次重开卸载均有回归。
AlertDialog 的验证范围与复现入口见[维护说明](../../Components/AlertDialog/INTERNALS.md#一致性边界与验证)。

Modal Rail 的叠放及滚动验证见 [Rail 维护说明](../../Components/WideNavigationRail/INTERNALS.md)。
