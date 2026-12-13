# 分页与日历的桌面输入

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
