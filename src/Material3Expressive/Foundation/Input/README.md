# 分页与日历的桌面输入

## 动作归属（本轮授权）

`ScrollInput.Motion` 按[当前挂载](../../../../docs/DECISIONS.md#77-随视觉挂载存活的动画本轮授权)延迟取得时钟和动画作用域，
输入接收、程序定位、焦点滚入与松手吸附共用它。曾经各自获取作用域，祖先重建会截断同一批输入。
同一滚轮样本在轮播中只走了首段 6 DIP，完整轨迹停在 336 DIP。
真正脱离视觉树时清理队列和作用域。各控件仍决定是否接管、如何中断和何时吸附。
取消某次移动只取消它的令牌。轮播还需立刻释放位置的动画优先级绑定，所以为每次绑定单建子作用域。
若回退到各阶段分别取作用域，需要在重建时保留未完成的输入、目标和位置。

## 视口内外的焦点搜索

在扩展布局前用当前焦点、方向和像素密度创建 [LazyLayoutFocus](LazyLayoutFocus.cs)。
`Find` 只访问调用方传入的容器。先用原始焦点矩形比较同轴重叠与远边，再按固定权重比较距离。
轮播的反向临时页会改变当前页的位置，重复搜索应保留原来的实例。原生 Tab 顺序仍由窗体处理。

固定的 `LazyLayoutBeyondBoundsModifierLocal.kt` 每次只增加一项。`ExtraItemLimit`
给出最多可以额外检查多少项，先到数据边界则停止。轮播传入一屏的页数，等宽月份传 1，
年份网格传入一屏的完整行数，却仍逐个检查年份。视口内已有可用目标时无需申请额外项。

## 滚轮

`ScrollField`、经典 `HorizontalCarousel`、日期选择的月条、年份和月份纵列共用 `MaterialScrollInput`。原生 Windows 窗口跟随系统横向字符数、纵向行数或整页设置。无可用元数据时按每格一单位计算。

可在控件或祖先上按事件提供 `WheelScrollSettings`。返回 null 沿用平台，`Amount = 0` 不移动，`Smooth = false` 立即消费整次位移。非 Windows 宿主还可传入方向与事件 Delta 一致的整数 `WheelRotation`，供精细滚动判定。当前输入序列的首个事件决定是否平滑。

```csharp
using Material3Expressive.Foundation.Input;

// 保持旧版本的每格一单位行为。
MaterialScrollInput.SetWheelSettingsProvider(window, _ => new WheelScrollSettings());

// 仅这一棵子树立即翻动整页。
MaterialScrollInput.SetWheelSettingsProvider(carousel, _ => new(ByPage: true, Smooth: false));
```

从旧版本迁移无需修改模板。输入算法、参考和回退见[共享决定](../../../../docs/DECISIONS.md#33-pager-组件的桌面滚轮算法复用)。

## 触控板平移

能提供真实 Begin、Update、End 的宿主使用 `RaisePan`，在控件树内从命中的控件开始路由。一个手势保持相同目标和编号。以下输入的竖向滚动量为 24 DIP，时间以单调时钟的毫秒表示。正数向右或向下滚动，横向 RTL 在接收端反转。可用 `ScrollGestureEventArgs.GetNextFreeId()` 取得编号。

```csharp
var id = ScrollGestureEventArgs.GetNextFreeId();
MaterialScrollInput.RaisePan(target, id, PanPhase.Begin, new(default, 100));
MaterialScrollInput.RaisePan(target, id, PanPhase.Update, new(new Vector(0, 16), 132),
    [new(new Vector(0, 8), 116)]);
MaterialScrollInput.RaisePan(target, id, PanPhase.End, new(default, 148));
```

返回值表示事件是否由分页或日历控件接收。起始位移为零时还未取得手势。捕获丢失时改发 `PanPhase.Cancel`。结束会启动控件自身的惯性或吸附。平台已有 Avalonia `ScrollGesture` 序列时直接使用该序列，包含惯性阶段的序列只在结束时做零速吸附。同一次输入只走一条路径。仅有 `PointerWheelChanged` 的后端继续使用滚轮规则。

## 嵌套滚动

滚轮选择器、经典轮播和日历把用户手势与释放过程交给视觉祖先。物理 `ScrollViewer` 自动接收未消费的部分。仅按项数滚动的视口由应用决定如何换算。

- 在父级调用 `MaterialScrollInput.SetNestedScrollConnection(parent, connection)` 选择一个 `IMaterialNestedScrollConnection`。它只替换此节点的默认处理，设回 null 可撤销。
- 自定义子控件用 `MaterialScrollInput.DispatchScroll(child, Orientation.Vertical, delta, Consume)` 分发。正值代表内容向下，横轴正值向右。返回值与回调返回值都是实际消费的物理像素。
- 释放时用 `await MaterialScrollInput.DispatchFlingAsync(child, axis, velocity, ConsumeVelocityAsync, token)`，消费量单位为物理像素每秒。回调在衰减期间调用上述位移入口，并传 `isUserInput: false`。
- 若应用本来就处理了父级滚动，调用 `MaterialScrollInput.SetNestedScrollEnabled(child, false)` 避免重复分发。设置可继承。直接写位置和 `DispatchRawDelta` 不触发嵌套分发。
- 本轮授权将此开关扩展至共享物理视口。在主 `ScrollViewer` 上调用 `MaterialScrollInput.SetNestedScrollEnabled(viewer, false)` 会一并退出应用栏、刷新、底部面板和浮动工具栏的自动联动。原生滚动仍可用。只想跳过一个子控件时请只对该子控件设置。调用 `viewer.ClearValue(MaterialScrollInput.NestedScrollEnabledProperty)` 恢复继承。
