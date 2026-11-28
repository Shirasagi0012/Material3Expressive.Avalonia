# SwipeToDismissBox 内部机制与维护说明

## 1. 上游基线与职责映射

固定基线见 [upstream-baseline.json](../../../../docs/upstream-baseline.json)，AndroidX `f3ed195f0c9ef9eafe437351d974c9ec49ecc2ea` 与 Core `a9e47e8aa04c95cfe572ab4297c770f3cbfb234e`。
两端 `compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/SwipeToDismissBox.kt` 的当前非废弃 API 一致，平台拖动依据 Core Foundation。

| 上游符号 / 职责 | 本地类型 / 成员 |
| --- | --- |
| `SwipeToDismissBox` / `SwipeToDismissBoxState` | 同名控件及状态类型 |
| Foundation `AnchoredDraggable.kt` 的锚点、互斥与重启 | `SwipeToDismissBoxState` 私有状态算法 |
| `AnchoredDraggableDefaults.flingBehavior` / `SnapFlingBehavior` | 最近锚点、位置与速度阈值、300ms tween |
| `DraggableAnchorsNode` / matchParentSize | `SwipeToDismissBoxLayout` |
| Core `Draggable.kt` | 控件手势与共享 Lsq2 `VelocityTracker` |

## 2. 关键机制与架构契约

- 锚点按 Settled、StartToEnd、EndToStart 排列，距离相等时后者胜出。内部使用 Float 物理像素，公开 offset 和阈值使用 DIP。RTL 在 roundToInt 前反转物理 offset。
- 零速度释放取最近锚点，低速非零释放使用位置阈值，默认 56 DIP；125 DIP/s 起选择速度方向的下一锚点。鼠标 slop 为 0.125 DIP，触屏为 18 DIP。上述数值属于行为配置，布局尺寸由内容决定。
- 程序化动画持有 dragTarget，普通 fling 使用无目标 anchoredDrag。CurrentValue 在半程更新，SettledValue 在提交时更新，取消拖动以零速度 settle。
- 尺寸或方向变化在重组对应帧先采样已有动画，再提交锚点并从最新 offset 重启。ResetAsync / DismissAsync 直接取得互斥操作。
- 背景匹配最终布局，前景决定自然尺寸并独立移动。背景槽按 BadgedBox 的 presenter 注册与 LogicalChildren 模式维护 DataContext 和父级归属。
- 状态持有窗口子作用域，控件另持配置和回调作用域。状态替换、卸载与调用者取消结束旧操作。Bubble 阶段处理移动，保留子控件消费优先级；按下可立即打断程序化动画，尚未开始拖动时保留子按钮点击。
- IsEffectivelyEnabled 变化立即取消捕获并以零速度 settle，覆盖祖先禁用。GesturesEnabled 的取消在下一对应帧处理。
- 取消候选拖动仅释放本控件拥有的 capture；子 Button 的捕获归子控件所有，父手势开关不合成子按压取消。
- Dismissed 观察提交状态。初始已消除状态可能在首次测量前通知，此时 direction 可为 Settled；动画提交同帧通知，外部 snap 在后续重组帧通知。卸载、换状态或回到 Settled 撤销待发通知。

## 3. 已确认决定与已知差异

- 引入提交 `b806d7f3` 保留组件私有锚点算法及现有动画、速度追踪能力。
- **目标锚点移除适配**：本轮依据用户扩大授权重新决定，带目标动画完成时提交本次重启的 `latestTarget`。
  既有 `ApplyAnchors` 在目标被删除时选择 Settled，仍从最新 offset、速度按原 300ms tween 重启；
  完成后 Task 正常结束，状态为 Settled，不发 Dismissed。显式请求一个从未存在的锚点仍保留上游的无位移状态提交分支。
  固定 AndroidX/Core `AnchoredDraggableState.anchoredDrag(targetValue)` 的动画体使用 latestTarget，
  最终却写回原 targetValue；原目标已删除时会写 NaN，实际参考随后在 requireOffset 抛异常。
  原实现照搬这一终值提交，本轮回归在两个方向及早/晚移除时均复现布局异常。
  替代方案是取消任务后另开恢复动画或保留已删除锚点；前者引入第二次操作生命周期，后者违背方向配置，均未采用。
  这是对历史待定项作出的本地适配，不宣称修复了参考端，不删除原失败场景或放宽严格 offset 检查。
- Tween/Easing 的 Double 中间运算与 Compose Float 存在精确数值差异，普通消除 64ms 样本约为 0.000008 DIP。共享运行时的精度变更尚未批准。
- 已按本轮授权补齐兼容 confirmValueChange 的构造路径。早先优先支持动态方向锚点，仍作为默认路径；固定基线的旧构造器另行捕获 Density 并使用 targeted settle，因而须单独处理释放时否决、速度衰减和提交时否决。触屏、多指、完整嵌套滚动仲裁、跨屏 DPI 及非 Windows 桌面未经双端验证。
- 历史验证使用仓外缓存及同版本依赖产物，当时 locked restore 受包源鉴权阻塞；本轮已能按锁文件恢复，不沿用该旧阻塞作为当前结论。

## 4. 验证入口

2026-11-05 当前实现的 Swipe / AnchoredContainerInput 39 项测试通过，包含两个方向的早/晚移除、
任务完成且不发 Dismissed、重新启用后可再次消除。`swipe-anchor-regression` 与
`lifecycle-isolated-swipe-to-dismiss.*` 合并覆盖 47 例：31 equal、12 different、4 参考端异常。
可完成的 43 例均重复/额外截图稳定，different 为原始 motion 精度读数，不放宽比较。
四个 remove-anchor / remove-end-anchor × LTR/RTL 场景在固定 Core 抛 AnchoredDraggableUninitializedException，
无法给出端到端相等结论。`lifecycle-actual-{1,2}-swipe-to-dismiss.dynamic.*remove*` 两次本地捕获
均完成；每例 18 个图像/样本文件哈希一致，终态 offset=0、Settled、无消除回调。

- `AnchoredContainerInputTests` 与双端 `anchored-child-input` 验证按住子按钮后关闭父手势，再释放仍产生一次点击；
  另覆盖原生 Thumb 拖动，行为测试使用真实 Slider。原生 Thumb 的 `DragStarted` 结束父级候选手势，
  对应子级已消费拖动；不能仅依赖 PointerMoved.Handled，也不取消普通子按钮的候选点击。
  Swipe 的 LTR/RTL 四例原始事实和截图 equal，重复及额外截图稳定。命令：
  `./tests/VisualParity/parity.ps1 self-test --family anchored-child-input`。这不证明任意嵌套拖动仲裁已实现。
- `tests/Material3Expressive.Tests/SwipeToDismissBoxTests.cs` 覆盖状态、阈值、布局、反向、中断、禁用、子控件输入和回调中卸载。
- 双端用例为 `SwipeToDismissBoxCases.cs` / `SwipeToDismissBoxCases.kt`，族名 `swipe-to-dismiss`。
- 目标锚点移除场景单独执行，避免参考端异常影响其他用例。Windows Catalog 可检查鼠标消除、复位和 RTL。

```powershell
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --filter FullyQualifiedName~SwipeToDismissBoxTests
./tests/VisualParity/parity.ps1 self-test --family swipe-to-dismiss
./tests/VisualParity/parity.ps1 self-test --case swipe-to-dismiss.dynamic.remove-anchor
```

双端族 swipe-confirmation 的 12 例共 108 个采样（20261128-210340-3e6a1591）。LTR/RTL 快拖、低速回退、程序化消除和直接跳转涵盖允许与否决，逐次回调参数、状态、位移及图像全部严格相等，重复稳定。Swipe 与 AnchoredContainerInput 共 42 项行为测试通过。
