# SwipeToDismissBox 内部机制与维护说明

## 1. 上游基线与职责映射

固定基线见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)，AndroidX `919e948eaa351c590e7e6fc89d4014fad7a6e78c` 与 Core `81dc27113bb08670ce8db88a70bdb2bff2328c06`。
两端 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/SwipeToDismissBox.kt` 的当前非废弃 API 一致，平台拖动依据 Core Foundation。

| 上游符号 / 职责 | 本地类型 / 成员 |
| --- | --- |
| `SwipeToDismissBox` / `SwipeToDismissBoxState` | 同名控件及状态类型 |
| Foundation `AnchoredDraggable.kt` 的锚点、互斥与重启 | `SwipeToDismissBoxState` 私有状态算法 |
| `AnchoredDraggableDefaults.flingBehavior` / `SnapFlingBehavior` | 最近锚点、位置与速度阈值、300ms tween |
| `DraggableAnchorsNode` / matchParentSize | `SwipeToDismissBoxLayout` |
| Core `Draggable.kt` | 控件手势与共享 Lsq2 `Lsq2VelocityTracker` |

## 2. 关键机制与架构契约

- 锚点按 Settled、StartToEnd、EndToStart 排列，距离相等时后者胜出。内部使用 Float 物理像素，公开 offset 和阈值使用 DIP。RTL 在 roundToInt 前反转物理 offset。
- 零速度释放取最近锚点，低速非零释放使用位置阈值，默认 56 DIP；125 DIP/s 起选择速度方向的下一锚点。鼠标 slop 为 0.125 DIP，触屏为 18 DIP。上述数值属于行为配置，布局尺寸由内容决定。
- 程序化动画持有 dragTarget，普通 fling 使用无目标 anchoredDrag。CurrentValue 在半程更新，SettledValue 在提交时更新，取消拖动以零速度 settle。
- 尺寸或方向变化在重组对应帧先采样已有动画，再提交锚点并从最新 offset 重启。ResetAsync / DismissAsync 直接取得互斥操作。
- 背景匹配最终布局，前景决定自然尺寸并独立移动。背景槽按 BadgedBox 的 presenter 注册与 LogicalChildren 模式维护 DataContext 和父级归属。
- 状态通过 StateAnimationHost 持有窗口子作用域（决定 74），控件另持配置和回调作用域。该窗口最后一个视图卸载或调用者取消时结束旧操作。本轮授权改用 Foundation/Input/HorizontalDrag。原来 Tunnel 阶段登记候选，后续只跳过已消费的单次移动，Slider 轨道和文本选区会丢失捕获。现在按下与移动均在 Bubble 判断，子内容占用一次即退出本次候选。普通行按钮与整行共享按下，仍可点击或转入消除。程序开合被新输入打断时，只有已启动的拖动拥有捕获。恢复旧实现会重现 DescendantOwningPartOfAPressKeepsTheRestOfIt 的三种失败。
- IsEffectivelyEnabled 变化立即取消捕获并以零速度 settle，覆盖祖先禁用。GesturesEnabled 的取消在下一对应帧处理。
- 取消候选拖动仅释放本控件拥有的 capture；子 Button 的捕获归子控件所有，父手势开关不合成子按压取消。
- Dismissed 观察提交状态。初始已消除状态可能在首次测量前通知，此时 direction 可为 Settled；动画提交同帧通知，外部 snap 在后续重组帧通知。卸载、换状态或回到 Settled 撤销待发通知。

## 3. 已确认决定与已知差异

- 组件独立持有锚点算法，复用 ComposeAnimation 与共享速度追踪器。
- **目标锚点移除**：目标被删除时，以最新 offset 和速度按原 300ms tween 向 Settled 重新起播。正常完成后不发 Dismissed；显式请求从未存在的锚点仍走上游无位移状态提交分支。固定上游用 `latestTarget` 计算动画体，结束时却写回原目标，删除锚点时会产生 NaN，继而 `requireOffset` 抛异常。本地提交最后一次重启使用的目标，参考异常场景继续保留。
- 原始位移保留严格比较。既有采样曾出现 Tween/Easing 的 Float/Double 数值差；当前共享插值的覆盖范围见[共享决定](../../../../docs/DECISIONS.md)。
- 兼容构造器捕获 Density，并使用带目标的 settle，分别处理释放时否决、速度衰减及最终状态否决。实际触屏、多指、嵌套滚动仲裁、跨屏 DPI 与非 Windows 桌面未经双端验证。

## 4. 验证入口

`SwipeToDismissBoxTests` 覆盖早/晚移除两个方向的锚点、回到 Settled 且不发 Dismissed、重新启用后再次消除。固定 Core 的 remove-anchor / remove-end-anchor 在 LTR、RTL 均可能抛出 `AnchoredDraggableUninitializedException`，不能用于证明双端相等。

- `AnchoredContainerInputTests` 与双端 `anchored-child-input` 验证按住子按钮后关闭父手势，再释放仍产生一次点击；
  另覆盖原生 Thumb 拖动，行为测试使用真实 Slider。原生 Thumb 的 `DragStarted` 结束父级候选手势，
  对应子级已消费拖动；不能仅依赖 PointerMoved.Handled，也不取消普通子按钮的候选点击。
  `./tests/VisualParity/parity.ps1 self-test --family anchored-child-input` 复核这组输入用例。
- `tests/Material3Expressive.Tests/SwipeToDismissBoxTests.cs` 覆盖状态、阈值、布局、反向、中断、禁用、子控件输入和回调中卸载。
- 双端用例为 `SwipeToDismissBoxCases.cs` / `SwipeToDismissBoxCases.kt`，族名 `swipe-to-dismiss`。
- 目标锚点移除场景单独执行，避免参考端异常影响其他用例。Windows Catalog 可检查鼠标消除、复位和 RTL。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~SwipeToDismissBoxTests
./tests/VisualParity/parity.ps1 self-test --family swipe-to-dismiss
./tests/VisualParity/parity.ps1 self-test --case swipe-to-dismiss.dynamic.remove-anchor
```

双端 `swipe-confirmation` 覆盖 LTR/RTL 快拖、低速回退、程序化消除及直接跳转时允许或否决状态提交。

### 不同宽度共用状态（本轮授权）

见[决定 74](../../../../docs/DECISIONS.md#同一状态对应不同宽度本轮授权)。方向限制跟随实际拖动行。接管后原稳定方向没有锚点时，恢复 Settled 并撤销旧的 Dismissed 通知。AnchorLayout 在尺寸、密度和两个方向均相同时复用有序锚点。
