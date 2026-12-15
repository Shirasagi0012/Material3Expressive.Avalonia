# 自适应导航场景

`PaneSceneHost` 从应用的返回栈选出同一场景的页面，以列表－详情或主辅窗格显示。适合已经维护导航历史、希望在宽窗口并排显示相关页面的应用。

## 基础用法

```xml
<m3:PaneSceneHost x:Name="Display"
    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
    xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia" />
```

```csharp
var inbox = new PaneSceneEntry("inbox", () => new TextBlock { Text = "Inbox" })
{
    ListDetailPane = new(ThreePaneScaffoldRole.Secondary, "mail"),
    DetailPlaceholder = () => new TextBlock { Text = "Select a message" },
    PreferredWidth = 280
};
var mail = new PaneSceneEntry("message-42", () => new TextBlock { Text = "Train itinerary" })
{
    ListDetailPane = new(ThreePaneScaffoldRole.Primary, "mail")
};
var stack = new List<PaneSceneEntry> { inbox, mail };
var strategy = new PaneSceneStrategy(PaneSceneLayout.ListDetail)
{
    Directive = PaneScaffoldDirective.Calculate(WindowAdaptiveInfo.Calculate(window)),
    ShouldHandleSinglePaneLayout = true
};
Display.Scene = strategy.CalculateScene(stack);
```

当窗口配置或返回栈改变时重新计算场景。

## 变体与属性

列表－详情使用 Secondary 显示列表、Primary 显示详情。主辅变体使用 `PaneSceneLayout.Supporting` 和条目的 `SupportingPane` 标记，Primary 为主内容、Secondary 为辅助内容。两种变体都可以使用 Tertiary 显示额外页面。同一条目可以分别标记在两种布局中的角色。

默认单窗格时策略返回 null，应用可交给下一个策略或普通单页宿主。开启 `ShouldHandleSinglePaneLayout` 可继续使用窗格动效。场景的 `PreviousEntries` 是按 `BackBehavior` 返回后的完整栈；可以用它更新应用栈，再次调用 `CalculateScene`。

## 内容槽与定制

每个角色显示最后一个匹配条目。列表可以提供空选中时的详情页。支持按 DIP 或整个宿主的比例设置首选尺寸、按条目提供进入、退出与边界动效。列表－详情的详情边界动画采用列表项的规格。设置 `PaneExpansionDragHandle` 和 `PaneExpansionState` 可启用双栏分隔手柄。

## 使用限制与注意事项

内容工厂应返回可由宿主独占的控件，需跨页面卸载保留的编辑数据由应用按内容键保存。

本轮授权调整了隐藏窗格随场景切换而入场时的创建时机。宿主在提交新目标的下一帧调用内容工厂。
在此之前移除页面会取消创建。应用应在更新返回栈时写入业务状态，在工厂或控件挂载时获取页面引用。
初次显示的内容以及已显示窗格的内容替换仍立即创建。Catalog 的 **Adaptive navigation scenes** 可打开邮件、查看发件人、返回及切换主辅布局。[维护说明](INTERNALS.md)
## 场景内返回

应用订阅每条记录的弹栈请求。一次返回可能跨过多个相同内容键的条目。没有场景内返回目标时，宿主将事件留给外层导航。

```csharp
Display.PopEntryRequested += (_, _) =>
{
    stack.RemoveAt(stack.Count - 1);
    Display.Scene = strategy.CalculateScene(stack);
};
```

窗口内未消费的 Escape 和平台返回请求会完成返回。提供连续手势的应用可调用 `TryUpdateBackProgress(0..1)`、`TryCancelBackProgress()` 和 `TryCompleteBack()`。页面控件可通过 `PaneSceneHost.GetSceneHost(control)?.ScaffoldState` 观察当前目标和 `MotionProgress`。Catalog 中先打开邮件，再点击 **Preview back**，可取消预览或完成返回。
