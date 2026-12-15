# Scrim 内部机制与维护说明

## 1. 上游基线与职责映射

AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c` 的 Material3 `Scrim.kt`、`tokens/ScrimTokens.kt`；
Core `81dc27113bb08670ce8db88a70bdb2bff2328c06` 的同名文件与 Foundation `gestures/TapGestureDetector.kt`。
固定 Material3 两端逻辑相同。

| 上游职责 | 本地对应 |
| --- | --- |
| Scrim Canvas、alpha lambda、Color.Unspecified | `Scrim.Render`、`Alpha`、nullable `Color` |
| onClick / null、contentDescription | `Click` / `IsDismissEnabled`、`AutomationProperties.Name` |
| ScrimDefaults.color | `ScrimTokenSource`，Sys.Color.Scrim × .32 |

## 2. 关键机制与架构契约

没有动画时钟、模态宿主或共享状态。颜色透明度与 Alpha 相乘后绘制矩形；Alpha 只在绘制时钳制。
null 与透明颜色不同：前者省略自然尺寸、绘制和点击，后者保留点击。
装饰分支以 Style 优先级关闭命中，应用显式配置仍保留 Avalonia 属性优先级。
首个未消费主键按下开始手势，消耗 down 与最终 up；区域内移动不应用点击距离阈值。
越界或已处理的移动取消本次点击，不能移回恢复；捕获丢失、配置变更与卸载取消活动指针。
多指等待所有已接入指针释放。触屏边界留白按 48 DIP 最小目标计算，鼠标不增加留白。
自动化以 Custom + Invoke 投影上游未指定 Role 的 click 节点；装饰/无颜色分支不进入 control/content view。

## 3. 已确认决定与已知差异

独立 Scrim 用于 ModalBottomSheet。Dialog、Drawer 和 Rail 保留各自的遮罩与关闭职责。
本轮授权下接入[共享触摸命中](../../../../docs/DECISIONS.md#59-小型控件的首次触摸本轮授权)。原先只有按下后的移动允许触点留在 48 DIP 内。固定 Core 的 20 DIP 遮罩在中心外 24 DIP 接受按下，25 DIP 不接受。两处现在共用 TouchBounds。由 RoutedEvent.RouteFinished 在冒泡结束时检查移动是否已被消费，对应 TapGestureDetector.kt 的 Final 检查。观察者无实例状态，不保留控件。

固定版 Scrim 设置 traversalIndex=1，ModalBottomSheet 使用独立的遍历组。Avalonia 12.1.5 的 ControlAutomationPeer 从父级视觉子项顺序构造自动化树，没有等价的子级排序属性。本轮授权下直接在消费方按遍历顺序声明子项，绘制顺序由 ZIndex 保持。独立使用时由父容器决定顺序，不能改变任意第三方父级的自动化树。未引入通用排序属性。

验证覆盖 20 DIP 目标、同距与异距重叠、直接按钮优先、祖先裁剪、捕获取消、双指释放与祖先消费。新增四个小尺寸用例及原有 tap、outside-return 双端 20 帧全等。真实触屏、笔、OS 屏幕阅读器与其他平台尚未实测。

## 4. 验证入口

`ScrimTests` 覆盖 null/透明、区域内移动、越界后返回、按压中禁用、装饰点击穿透和 Invoke。
双端 `scrim` 用例覆盖默认/自定义/透明/未指定色、Alpha 边界、无回调、明暗主题及属性和输入变化。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~ScrimTests
./tests/VisualParity/parity.ps1 prepare-reference --family scrim
./tests/VisualParity/parity.ps1 run --family scrim --require-equal
```
