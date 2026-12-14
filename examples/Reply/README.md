# Reply

使用 Material3Expressive 的自适应窗格实现的 Avalonia 桌面示例。
布局、邮件数据、头像和浅／深色配色改编自 Android 官方 Compose Reply。

## 运行

在仓库根目录执行以下命令。

```powershell
dotnet run --project examples/Reply/Reply.csproj
```

依赖准备见仓库的 [接入指南](../../docs/GETTING_STARTED.md)。独立的 [Reply.Tests](../../tests/Reply.Tests) 使用真实 App 资源及 Headless 窗口。可按用例运行 `dotnet test tests/Reply.Tests/Reply.Tests.csproj --filter FullyQualifiedName~PermanentNavigationFitsInsideTheDrawersAvailableHeight`。

## 已实现

- 原始 12 封示例邮件、会话阅读、图片预览、头像和主题配色。
- 600 DIP 以下使用底部导航，600 DIP 起使用 NavigationRail，1200 DIP 起使用常驻抽屉。
- 840 DIP 起同时显示列表和详情，更窄时显示当前列表或选中的邮件详情。
- 主题头像菜单中的 Light、Dark、System 切换。勾选 Compact layout 可切换当前窗口的紧凑布局。
- 按主题或发件人全名前缀搜索，Ctrl+F 展开并全选，Enter 或 Escape 收起并保留查询。左侧返回键清空查询，点结果打开对应邮件并退出多选。收起后 Escape 依次取消多选、清空查询或返回列表。
- 收藏、点击头像多选、批量操作、单栏返回、侧栏抽屉。

## 本轮授权的写信与回复

原示例的三个动作只保留禁用入口。现在从任一 Compose 按钮开始写信，或在阅读卡片中选择
Reply、Reply All。后一项在发件人之外加入同一封样例邮件的其他联系人，略去自己并去重。
例如 Brazil trip 有两位额外收件人。与固定版 `LocalEmailsDataProvider.createReplyTo`
相同，初始主题取原邮件主题。正文留空，避免把预填的演示内容当成用户输入。

- 收件人可填本地姓名。收件人和正文均有内容时，Add to Sent 将邮件加入当前身份的本地 Sent
  并打开副本。不会向任何人发送邮件。头像菜单可以重新打开 Sent。
- Keep draft、点外侧或 Escape 暂存草稿。再从同一入口打开可继续编辑。每个身份的
  Compose 和每封邮件的两种回复分别保留 `TextFieldState`。关闭窗口会丢弃这些临时数据。
- 沿用旧展示方式时可禁用写信与回复按钮。定向验证见 [DraftTests](../../tests/Reply.Tests/DraftTests.cs)，
  包括四种开始写信的入口、切换账户、保存后的历史清空及两种回复的收件人。

## 本轮授权的本地身份切换

头像菜单首项显示当前身份，在子菜单中可选择另两个账户。身份和头像对应
[官方三份样例资料](https://github.com/android/compose-samples/blob/405974aeabd9792f7d06b597e520094978ddd0c2/Reply/app/src/main/java/com/example/reply/data/local/LocalAccountsDataProvider.kt#L27-L57)，
Personal、Hiking、Work 用于区分本地身份。原示例在所有场景写死相同的头像。
现在绑定 `ProfileImage`，需要单身份时只保留 `ReplyAccount.All` 首项即可。

每个身份首次使用时独立加载同一套 12 封样例，保留各自的收藏和文件夹。切换时回到收件箱，
取消旧的操作提示和多选，替换 `SearchBox.EditingState`。只清空搜索框时撤销可以
恢复上个身份的搜索词。回归见 `AccountMenuIsolatesMailboxStateAndCancelsTheOldUndo`。
这里不提供真实账户登录。

## 本轮授权的阅读与附件迁移

原来的详情直接显示固定的七封演示邮件，可能不含所选正文，所有时间都显示为 20 分钟前。
现在用 `Email.Messages` 作为阅读数据源，所选邮件排在首位。收件箱按原顺序附上七条示例中的
其他在箱邮件，去重并排除已移走的邮件。每张卡片显示自身的 `CreatedAt`，消息计数按实际显示计算。
仅复现旧样例列表时可绑定 `Email.Threads`。示例会话只演示布局，未按真实邮件头归组。

[官方邮件数据](https://github.com/android/compose-samples/blob/405974aeabd9792f7d06b597e520094978ddd0c2/Reply/app/src/main/java/com/example/reply/data/local/LocalEmailsDataProvider.kt#L140-L165)
中的巴黎邮件带有四张图片。使用同版打包的照片和描述。点缩略图打开本地原图，
Escape 关闭预览并保留当前邮件。预览仅读取程序集资源。

## 本轮授权的归档与删除迁移

详情菜单只移动打开的邮件。列表操作只移动勾选的邮件。点 Archive 归档，点 Delete
移入 Trash。每次移动后可以从提示条撤销最近一次操作。头像菜单可以打开 Archive 或
Trash，在其中点 Move to inbox 恢复原件，点左箭头回到收件箱。搜索范围跟随当前列表。

原来的 `RemoveSelection()` 删除内存对象并优先处理多选，详情操作可能误删另一封。
复用示例的调用方根据入口改用 `MoveOpenedTo(folder)` 或 `MoveSelectionTo(folder)`。
传入 `MailFolder.Trash` 即可从当前列表移除。没有永久删除入口，重开示例重置状态。
撤销和移回均复用原始对象。定向回归覆盖菜单操作、旧提示失效、空目录及恢复后的顺序。

## 本轮授权的导航迁移

原来四种布局各声明四个入口，其中三个始终禁用。上游 `ReplyNavigationActions.kt`
用一份目的地表，但 `ReplyApp.kt` 的三个分类只是占位页。现在四种布局绑定同一份
`Destinations`，保留本地排列和默认收件箱。新增分类时在该表指定图标、名称和
`EmailCategory`，在 `Assets/emails.json` 标注归属即可。

分类是本地样例决定。私人往来归入 Direct Messages，通知及推广归入 Articles，
聚会及多人出行归入 Groups。默认 Inbox 仍列出全部 12 封。换页清除多选和查询，
保留仍在当前页的阅读对象。复用邮件模型的代码需给新邮件指定 `Category`。
只需收件箱的示例可只保留首个目的地。四种布局的鼠标与搜索回归见
`DestinationsSelectAndSearchTheSameMailboxAtEachWidth`。

## 本轮授权的搜索迁移

早期缺少停靠搜索控件，示例直接过滤收件箱，导致搜索覆盖原有列表。现在采用
[ReplyAppBars.kt](https://github.com/android/compose-samples/blob/405974aeabd9792f7d06b597e520094978ddd0c2/Reply/app/src/main/java/com/example/reply/ui/components/ReplyAppBars.kt#L57-L167)
的独立结果面板。复用此示例的代码可将原来的搜索结果绑定从 `Emails` 改为 `SearchResults`。
收件箱继续绑定 `Emails`，搜索过程中保留列表顺序和多选。需要旧式就地过滤时，可在有查询时
将列表数据源切换到 `SearchResults`。验证见 `SearchingUsesPrefixesAndDoesNotChangeInboxOrSelection`
和 `SearchOpensAResultWithoutReplacingTheList`。后者通过 Headless 窗口原生事件走完整个搜索流程。

## 本轮授权的窗格布局迁移

此前 `ContainerQuery` 同时控制网格列、可见性和两边各 8 DIP 外边距，无法表达中等宽度
折叠姿态或保留正在退出的页面。现在由 [MainWindow.Panes.cs](MainWindow.Panes.cs)
读取库的 `WindowAdaptiveInfo` 分级，驱动导航、返回和 `ListDetailPaneScaffold`。
普通双栏保留 [官方等分与间距](https://github.com/android/compose-samples/blob/405974aeabd9792f7d06b597e520094978ddd0c2/Reply/app/src/main/java/com/example/reply/ui/ReplyListContent.kt#L78-L100)，
仅分配一次剩余像素。首帧及窗口动画倍率设为零时直接定位，其他切换使用 `AnimatedPane`。
只需即时布局的调用方可将 `AnimateToAsync(target)` 换为 `SnapToAsync(target)`。

- 宿主可更新 `MainWindow.Posture`，传入客户区 DIP 坐标。中等宽度下，
  书本姿态或竖向分隔用左右两栏，桌面折叠或横向分隔用上下两行。平展、无遮挡且不分隔的折痕不会截短窗格。
  同时存在多个折叠特征时，示例只采用首个有效特征。横向分隔偏离中线时允许额外留白以避免遮挡。
- 两个窗格共享平台安全区及停靠软键盘标尺。已用 [PaneTests](../../tests/Reply.Tests/PaneTests.cs)
  注入客户区边距与姿态，实测 840/841 DIP 分配、单栏逐帧进入和 Ctrl+F 返回。
  Windows 桌面默认平展，未验证 Android 系统栏、折叠硬件和虚拟键盘的真实事件。

## 适配范围
- 邮件操作只修改本窗口的内存数据，不读写个人邮件、持久化文件或邮件服务。
- 图标使用库中的 Material Symbols Rounded，字形与原版打包的向量图标有差异。
- 常驻侧栏使用 `VerticalContentAlignment="Stretch"` 分配安全区内的可用高度。本轮授权移除了对抽屉总高度的绑定，避免覆盖上下系统留白。
- 本轮授权保留默认尺寸，紧凑布局在本窗口按需加入 `CompactDensityTokenSource`。导航栏条目间距跟随同一 token，邮件和会话卡片共用内边距样式，头像与操作按钮的点击区域不变。取消勾选可恢复默认布局。

## 来源

- [官方 Reply](https://github.com/android/compose-samples/tree/405974aeabd9792f7d06b597e520094978ddd0c2/Reply)。本轮授权将示例对照固定到初次移植提交 `39132cca` 时点之前最后一次修改 Reply 的版本，单独用于样例流程。组件实现仍遵循[项目锁定的 Material3 版本](../../docs/upstream-baseline.json)。
- 邮件与账户数据来自 `data/local`，布局来自 `ui/components` 和 `ui/navigation`，颜色来自 `ui/theme/Color.kt`。
- 原始素材许可保留在 `ASSETS_LICENSE`，Apache 2.0 许可保留在 `LICENSE`，改编范围见 `NOTICE`。
