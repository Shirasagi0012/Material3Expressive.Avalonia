# 待处理清单

以下按领域记录已核验的修复、有意保留的差异和仍需外部证据的边界。每项结论只覆盖列出的路径。用例名可在 [VisualParity](../tests/VisualParity/README.md#运行) 的 `list` 中查找。每个组件的完整覆盖范围和已确认的平台适配仍见[组件索引](COMPONENTS.md)。

[仍需外部证据的边界](#参考端与实机验证边界) · [两条独立修改路径](#两条独立修改路径)

## 本轮授权下的处理记录

来源包括起点 `1d9bdc0c` 的本清单、同仓库历史交付和当前检查。基线记录中的整套结果只反映起点。下列测试按方法或用例筛选，未改变比较阈值。涉及平台策略的决定及迁移见相应组件或模块文档。

### 参考入口、窗口时钟与文本状态

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 多选双端用例漏跑 | `de4362d8` 修正多次指定 `--case` 只取首项的问题。2 项发现测试、4 项显式列举及第二项无效时返回 2。旧命令的成功退出不能证明每个选项都执行过。 |
| 全屏搜索更换形状 | `145de1c2` 在默认与显式分支间重建外轮廓，显式间保留。由固定 Core 节点身份追踪确认。2 项先失败，修复后 4 项通过。`search-shape.dynamic.{full,contained}` 的 6 个正反向场景中，含替换后 32/64/96ms 的 54 个样本相同。未送帧的 24 个快照单列。 |
| 有限重复初速度 | `3347027a` 依两份固定源码及桌面 jar 实测修正第二轮起的速度传参，保留无限重复的独立规则。原 6 行失败，修后 18 项采样和 11 项边界检查通过，两组有重叠。 |
| 初速度重载 | `50361689` 保留 `AnimateToAsync` 两种签名，省略时接续当前速度，显式零必须归零。目标与衰减只转换一次初速度。5 项速度、抢占和衰减检查通过。[重载用法](../modules/ComposeAnimation/docs/usage/runtime/overview.md) |
| 无限动画策略 | `07f9f35c` 接入启动及取帧两个拦截点，模式替换取消等待中的变形提交。5 项运行时和 6 项指示器检查通过，LoadingIndicator 模式切换和卸载双端在原容差内。[决定 44](DECISIONS.md) |
| 普通窗口时钟与弹窗 | `19feeb16` 首次访问取得默认根，移除 52 处初始化及文件选择器异常兜底。保留显式时钟注入及父级作用域的取消、倍率和策略传播。2 项先失败，修后 7 项作用域、6 项 Catalog 和 3 项文件选择器检查通过。[决定 45](DECISIONS.md) |
| 文本与密码模块互相引用 | `8ecfc6be` 密码组件实现显示投影，普通编辑器按客户端能力处理选区。14 项预编辑、保密、命中和按键检查通过。[边界](../src/Material3Expressive/Components/SecureTextField/INTERNALS.md) |
| 密码编辑状态及跨账号隔离 | `27533dcb` 新增可选 `EditingState`，旧输入法、撤销、剪贴板和过滤器不能将换源前的输入带到新状态。9 项编辑、4 项粘贴检查和示例编译通过，3 个 PIN 场景的 21 个样本在原容差内。[迁移与明文边界](../src/Material3Expressive/Components/SecureTextField/README.md#由应用持有编辑状态) |
| 密码键盘及布局 | `72042047` 支持 Pin、语言提示更新、延迟唤起、直接提交和排版回调，保留敏感及禁建议限制。15 项定向检查、Catalog 编译和组合提交用例通过。Next 委派和 Done 替换的 8 帧提交次数、路由、焦点和长度相同，空行高度及实机行为另列。[键盘与排版](../src/Material3Expressive/Components/SecureTextField/INTERNALS.md#键盘与排版本轮授权) |
| 代理对内样式 | `eb4357dc` 的 `state-text-field.cluster-edit.{filled,search}.{high,low}` 证实 (79,72) 点击后 Delete 会使固定 Core 留下孤立的 D83D。保留本地完整标量及相应字形、点击和删除差异。4 项本地点击、删除、复制及撤销回归通过。[原始码元证据](../src/Material3Expressive/Components/TextField/INTERNALS.md#簇内着色和标量边界本轮授权) |
| 多标记局部着色 | `eb4357dc` 核验字形后恢复字符来源，修复前两个颜色都缺失。新增逐像素三色回归通过，并通过 8 项裁剪及 3 项回退与选区检查。两端 `cluster-edit.*.marks` 的两个点击、删除与分色区域已核对，蓝色标记相差 0.25 DIP，原生 run 元数据、行基线和栅格仍有差异，未声明整例一致。 |
| 延迟过渡的终点速度 | `6030e7a6` 按固定 JVM 参考确认，49 ms 延迟的弹簧在终点采样得到 0.040660225，原实现错误复用普通弹簧的零速度。新增回归先失败，修复后相关 5 项通过。 |
| 输入框标签反向与过冲 | `4ec7887f` 改为同一个相位过渡，区分测量与坐标取整。17 项定向回归通过。原生聚焦和反向 42 帧完全相同，外部焦点连续反向 30 帧的全部测量值相同。保留只有原生焦点显示光标的边界，不能由注入焦点触发真正的编辑交互。 |
| 禁用时的装饰 | `4ec7887f` 一并回查 `text-field-indicator-line.{disable,reverse}`，在原容差内。保留 [AndroidX 的连续装饰回落](../src/Material3Expressive/Components/TextField/INTERNALS.md)，不模拟 Core 桌面菜单分支重新挂载编辑器。禁用时标签等 4 个中间样本不同，静态禁用和回落终点一致。 |
| 空编辑行与换行约定 | `4644e9b6` 删除搜索专用的单行视口覆盖，复用到普通、状态式和密码框。3 项先失败，修复后 28 项通过。Roboto 下 `secure-keyboard-action.{next.delegate,done.replace}` 和 `text-field-keyboard-action.next.delegate` 的 12 帧在原容差内。默认系统字体与本地 Roboto 的初始高度仍为 58.5 / 57.5 DIP，保留各自的字体选择。Windows 原生多行 Enter 沿用 `TextBox.NewLine` 的 CRLF，状态框已默认 LF。见 [迁移](../src/Material3Expressive/Components/TextField/README.md#单行高度迁移本轮授权)。 |
| 段落与最小行数 | `3f5754ed` 使用物理字体度量和首尾行裁剪，保持 Material 角色的行距。原生模式保留旧断言，另用固定 Skiko 1 倍与 4 倍测量校验新默认值。18 项定向回归通过，`material-text-lines` 六例 12 帧均在原容差内。回调中首末基线、行数和高度相同。固定高度内首行墨迹纵坐标均为 14.25 DIP，字形边缘仍有横向子像素差异。见 [迁移](../src/Material3Expressive/Components/Text/README.md#行距迁移本轮授权)。 |
| 自动字号与省略 | `3f5754ed` 修复原生折叠仍报告完整源长度时漏报溢出，4 项复验通过。`text-auto-size.custom.ellipsis` 的三档试排溢出标志一致。固定 Core `SkikoParagraph.isLineEllipsized` 恒为 false，保留本地实际省略状态及窄宽度下较小字号。[取舍](../src/Material3Expressive/Components/Text/INTERNALS.md#自定义选择策略) |

### 组件依赖、搜索、日期与本地化

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 表面和按钮的双向依赖 | `96160aa9` 由按钮宿主指定高度配置，Surface 只持有当次挂载的播放对象。24 项回归通过，覆盖自定义模板、空配置、旧挂载释放、形变和光学居中。[职责](../src/Material3Expressive/Components/Surface/INTERNALS.md) |
| 应用栏、搜索栏和 Scaffold 的环 | `380a3ded` 把主视口和栏的组合归到 Scaffold。新增 `ComponentDependencyTests` 先报告 AppBar → SearchBar → AppBar，修复后含此检查的 15 项通过。当前检查可定位的编译类型不再有组件间环或 Foundation 到组件的反向引用。[范围与入口](ARCHITECTURE.md#整体分层与目录职责) |
| 导航抽屉开合与中断 | 本轮授权 [8f751440](../src/Material3Expressive/Components/NavigationDrawer/INTERNALS.md#指针输入与生命周期) 恢复 Modal 和 Dismissible 滑动。保留 IsSwipeEnabled=false 兼容入口。原先偏移错误的开关、快速、回退、RTL 五组现在达标，切换方向只有未送帧的 changed 几何不同，保留平台同步镜像与命中。鼠标、模拟触摸、换绑、卸载和子控件回归通过。 |
| 侧滑删除抢占捕获 | `8f751440` 将竞争规则收回 [HorizontalDrag](../src/Material3Expressive/Foundation/Input/HorizontalDrag.cs)，保留行按钮与抽屉按钮各自的起拖策略。`DescendantOwningPartOfAPressKeepsTheRestOfIt` 三例先失败后通过，嵌套拖动被 Snap 打断的两例通过。原有禁用中断、反向和 RTL 三组消除双端精确相同。 |
| 搜索栏未送帧与 RTL | 本轮授权保留原生属性、布局及命中同步生效。`145de1c2` 形状场景的 24 个非帧快照仍有差异，32/64/96ms 形状一致。`search-bar-gap.dynamic.anchor` 送帧前移动和改宽可见，在 16/32ms 几何一致。`5c5b0d85` 按实际镜像链选择局部四角再逐点变换。3 项先失败，9 项通过。RTL 有罩、无遮罩和停靠静态 3 场景全等，显式翻转仍可见。 |
| 搜索结果滑出 | `305d17ef` 由 AnimatedVisibility 的 AfterFrame 提交驱动。原 1088ms 的 4.5 DIP 误差消除，gap-default 开关和反转达到原门限。 |
| 应用栏关闭时胶囊 | `305d17ef` 统一可见性表达式和图层提交，7 项定向通过。新增 `search-layer-alpha` 直接验证图层。固定 Core 在应用栏先挂载时，1040/1088ms 请求隐藏仍保留不透明层；仅调换挂载顺序的 `popup-first` 18 个样本完全一致。保留 [本地顺序无关的行为](../src/Material3Expressive/Components/SearchBar/INTERNALS.md) 与原始失败对照。 |
| 下拉字段展开与箭头 | `459ea1ce` 按 SideEffect 提交展开产生的焦点交互，键盘焦点仍同步转移。18 项含首帧前返回与卸载通过。只读 String 和可编辑 state 的标签动画均达标，图标正反向切换精确相同。[迁移说明](../src/Material3Expressive/Components/ExposedDropdownMenu/README.md) |
| 区域日期和历法 | `c4ab310a` 按固定 JDK 核对和历、佛历、民国、乌姆古拉和地区覆盖。12 项先失败，单日与范围等 36 项通过，新增空地区模式后相关 11 项通过，六表可复现。保留和历纯数字输入用四位公历年，空标题与读屏提示逐样式查找同历法父语言。上游未支持的历法回退当地公历。[迁移](../src/Material3Expressive/Components/DatePicker/README.md#历法与地区覆盖) |
| 年份网格与键盘 | `861073d2` 修复 Tab 跳回离屏年份和初次布局抢回焦点。两项先失败，相关 9 项通过，全部禁选及正反向 5 项复验通过。`date-keyboard.year-grid.ltr/rtl` 在显式聚焦 2024 时一致。按固定 YearPicker 的 requestFocus 意图保留本地打开即聚焦、方向键和 Enter 选择，固定参考打开未聚焦年份，方向键后仍为 2024。[键盘取舍](../src/Material3Expressive/Components/DatePicker/INTERNALS.md) |
| 月历、月份标签和翻月锚点 | `893fb22f` 消除重复边距造成的首尾各 9 DIP 误差与箭头 4 DIP 偏移。原 320 DIP 被撑至 360 的窄月历已按约束布局。3 项先失败，布局等 13 项、地区及滚动 22 项通过。`date-month-navigation` 同字体的宽窄和 RTL 初始测量全部相同，默认系统字体标签宽度仍为 93 / 92 DIP。未宣称整图一致。[宽度和标题迁移](../src/Material3Expressive/Components/DatePicker/README.md#月历宽度与标题迁移) |
| 校验中模板名称不再更新 | `d09671d3` 移除布局对象反复写入低优先级名称的路径。普通输入框最小复现两项先失败，含密码和时间联动的 9 项通过。[优先级与复现](../src/Material3Expressive/Components/TextField/INTERNALS.md#自动化名称和帮助的优先级) |
| 切换区域与时间草稿 | `98c6d1ee` 保留待处理分钟，更新当前语言的名称、错误和生成内容。3 项先失败，直接与共享状态、模板重建等 25 项通过。保留 [显式刷新](../src/Material3Expressive/Components/TimePicker/README.md) 和外部更新实际分量的路径，固定 Core 在 `time-input-presentation.digits.ar-eg/fa-ir` 可保留旧语言和未更新的编辑值。 |
| 时间侧栏与时段选择 | `98c6d1ee` 统一时段按钮创建，两个 press 场景在 97000µs 均为 14 时。保留原生选择与小时同步变更，参考 112000µs 才显示已选 PM。`5c5b0d85` 后 RTL 输入侧栏 12 帧实际四角、盒和中心一致。[验证范围](../src/Material3Expressive/Components/TimePicker/INTERNALS.md#时段释放帧与-rtl) |
| 时间对话框环境色 | `98c6d1ee` 保留主题 OnSurface。显式同色下，自定义背景深色和透明背景浅色两例精确一致。默认根有黑色与 #1D1B20 的差异。[局部设置](../src/Material3Expressive/Components/TimePickerDialog/README.md#环境内容色) |
| 语言选择与漏译 | `b3ce410c` 合并两条语言链，补回 as、in、is 共 45 条窗格文案，修复立陶宛语分钟占位符和 zh-Hant-HK 搜索及面板默认值。7 项先失败，真实控件和共享路径 36 项通过。[只读脚本](ARCHITECTURE.md#桌面翻译) 已按锁定 Core 的两组源码核对六份独立译表。[兼容与回退](DECISIONS.md#48-桌面语言选择和数字占位符) |

### 刷新、分页、轮播与嵌套滚动

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 下拉刷新中断、卸载与恢复 | `14a58661`、`723f0f76` 恢复取消、隔离迟到的外部释放并按固定 Saver 保存距离。SmoothScroll 6 项、刷新 31 项通过。回调取代释放及两种 `detach-commit` 同帧卸载双端一致或在原容差内。保留直接移除用例，Core 重组前多采一次，Avalonia 保留卸载前已发布值。[依据和迁移](../src/Material3Expressive/Components/PullToRefresh/INTERNALS.md) |
| 指示器反向与刷新切换 | `5ddd4484` 为 Crossfade 增加双端真实图层观测，修复反向错过的速度和 Float 精度。5 项弹簧、6 项生命周期通过。6 组圆形、Expressive 和外部状态双端样本的图层数、透明度与状态一致，图像在原容差内。 |
| 正文惯性 | `9c53b667` 用[合成线程样条](DECISIONS.md#50-嵌套正文的纵向释放)替代已接入触摸的指数衰减。14 项滚动与 8 项协调器和宿主测试通过。`pull-refresh-host.body-fling`、`pull-refresh-host.reverse`、`pull-refresh-box.dynamic.expressive.reverse` 共 45 帧同端稳定，双端位置一致，图像相同或在容差内。 |
| 轮播中途扩大视口 | `a7af7add` 依据本帧实际消费位移的网格结束焦点滚入，消除原有五帧 0.5–0.75 DIP 误差。新增扩大视口回归，`carousel-resize` 的 LTR、RTL 增长和 LTR 缩小，以及两个焦点滚入对照，在原图像容差内。 |
| 经典轮播非对称遮罩 | 同批复核 `carousel-shape.classic` 的 MultiBrowse 和 CenteredHero 两方向共四个 asymmetric 样本，均在原容差内，未改动遮罩算法或基准。 |
| 滚轮选择器首次按压 | `92bfcbe5` 按 Clickable 惰性建立波纹，7 项交互回归通过。`scroll-field-touch.dynamic` 下 touch-fast.ltr、touch-backward.ltr、touch-small.rtl 共 87 帧全等。 |
| 文字过渡与数字残影 | `f9bc6301` 恢复连续字重，`e6a4a686`、`84c285c2`、`a3d81607` 修正回退字形、基线、物理像素居中和缩小时的残影。三种语言 51 帧中的 408 个文字观测值一致，图像在原容差内。按钮的 [角色行距](DECISIONS.md#54-排版角色的行距继承本轮授权) 也由同一实现处理，见 `e8b96d6b`。 |
| 自动预取 | `6820629a` [可选预取](../src/Material3Expressive/Components/Carousel/README.md#可选预取) 保持桌面默认关闭。定向 4 项覆盖模板复用、反向、换源、卸载和准备中取消。 |
| 程序式二维焦点 | `9abe38fe` 使用固定版矩形搜索与临时钉住页顺序。10 项焦点测试通过，`carousel-focus-search` 的 uncontained.ltr.nav-move、uncontained.rtl.nav-move-sparse、multibrowse.ltr.nav-move-sparse 共 75 帧全等。另测实体 Tab，观测相同，保留 [平台焦点框](../src/Material3Expressive/Components/Carousel/INTERNALS.md)。 |
| 通用页位置自动保存 | `21910e0f` 引入 [PagerSaveState](DECISIONS.md#53-pager-的自动位置保存本轮授权)，两种分页控件共用。新增测试先暴露主题把第 49997 页覆盖为 50000 的问题，修正并复测。另验空集合、替换保存源、显式恢复优先和旧 JSON。 |
| 时间滚轮反向、选中与卸载 | `eadbd484` 对齐选中通知和已在采样的数字。修正前在 96ms 仍为起始字号。`time-scroll.dynamic` 的 selection、reverse、detach-commit 共 42 帧达到原阈值。保留直接 detach 的即时差异，见 [时间选择](../src/Material3Expressive/Components/TimePicker/INTERNALS.md)。 |
| RTL 时段文字 | `f1227220` 保留绝对排列，标签继承真实方向。两种时间控件的来回改向用例通过，`time-scroll-input` 的键盘、触摸 12h RTL 同色对照 36 帧达到原阈值。保留默认色对照和色盘差异。 |
| 卸载期间换绑滚轮 | `778949c7` 新用例复现同页不同选项数时错误显示旧编号。换绑清空旧页，页面重建、点击、取消和自动保存共 4 项通过。 |
| 设备专用滚轮参数 | `b94f160a` 接入 Windows 窗口系统行数、页滚动和宿主提供者，四种接收器共用[桌面设置](DECISIONS.md#33-pager-组件的桌面滚轮算法复用)。定向校验继承、换源和队列，轮播 burst、reverse、wheel-stop-user 和滚轮选择器 wheel-reverse 共 124 帧达到原阈值。未声称真实硬件已验证。 |
| 触控板惯性 | `62ddbb47` 复用 Core 采样，增加分阶段平移、历史样本、原生惯性去重和终止。8 项定向检查通过。`pager-pan` 的 coast、rtl、snap、fast、reverse 共 135 帧达到原阈值，coast 112ms 已由 240 移至 258.75，最终 497。 |
| 捕获与手势方向 | `ef4bb77b` 让外层物理视口在内层处理同轴拖动前保留捕获。7 项定向检查及模块中内层滚动、双指缩放 2 项通过。正交手势仍归原方向视口。 |
| 嵌套的位移、释放及归位 | `6eed63d8` 修复同一笔 60 px 输入丢失 43 px 的问题，`866623c5` 处理父级分页的预消费、惯性中断、零速归位。14 项和 4 项定向通过。`3e172c8f` 另验日历末月纵向和横向两方向的 120 + 44 px。`7a7ef3dd` 从真实年份格子输入 57 px，祖先预消费 5 px，年份回退 32 px，剩余 20 px 交回祖先。关闭继承接线后不调用祖先，含月份和 RTL 的 5 项通过。保留各自的布局，理由见[滚轮选择器](../src/Material3Expressive/Components/ScrollField/INTERNALS.md)。 |
| 跨组件滚动接线 | `f17d68de` 复用应用栏、浮动工具栏、面板和下拉刷新的行为。7 项定向通过，包含 2 倍密度下搜索栏跨界整笔消费。[接入和回退](DECISIONS.md#57-分页与日历的嵌套滚动本轮授权)。另复查触摸、平移、滚轮和用户取消的 5 例 141 帧，2 例全等，其余达到原阈值。 |
| MultiAspect 的可见项、平滑遮罩与示例 | `7dd9b132` 的两种间距边界双端全等。`a4fad99c`、`ecdd1353`、`c27d8a82`、`33a5dc51` 在物理合成帧同步位置、裁剪与视差，覆盖独立解绑、命中和恢复。`70d48412`、`6b411366` 共享轮廓与着色，9 组原生和平滑快照逐字节相等，加 3 项形状回归通过。`8587458e` 的 4 个 smooth 双端用例共 24 帧全部读数相同，12 帧图像全等，12 帧原容差内。`b74db02d` 的三个 Catalog 示例均通过窗口实测。任意 UI 形状和画刷的物理位置快照及回退见[决定 58](DECISIONS.md#58-物理滚动的同步遮罩本轮授权)。 |

### 时序、导航、面板与自适应布局

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 测试入口与事件时间 | `ac38eeff` 收回分散在 12 个控件测试及 12 个捕获文件的 Headless 原始输入接线。12 项控件输入和 2 项时钟测试通过，覆盖真实捕获、相同时间戳、越界和取消。`1779687f` 两端从当前场景时间推导毫秒。搜索滚轮、确认对话框全等，滚轮列表和 Tab 拖动在原容差内，时间侧栏仍有上列已说明的 97 ms 选择差。 |
| 小型 Scrim 的首次触摸、移动和遍历 | `33c7f23b` 复用时段按钮命中搜索，首次触摸的 24 DIP 边缘及父级消费在修改前失败。25 项通过，6 个双端用例 20 帧全等。`f864e069` 用实际模板顺序表达固定 traversalIndex，5 项面板顺序、外部点击与 Escape 回归通过。独立宿主的接线见 [Scrim](../src/Material3Expressive/Components/Scrim/README.md)。真实辅助技术、物理设备仍需另验。 |
| BottomSheet 中断与越界伸缩 | `7e0ec4b4` 两个层按各自高度共享拉伸算法，5 项回归通过。5 个双端场景 44 帧 offset 全部一致，普通 reverse 全等。两种 expand 的 5 帧实际图像相同，原生矩阵包围盒仍严格不同。用实测比例和顶点按 Core 运算复现坐标，保留原生 Double 合成及原始 different 结果。[取舍和重审条件](../src/Material3Expressive/Components/BottomSheet/INTERNALS.md) |
| 默认标签与范围日历 | `f76096f8` 让 9 个使用方从 Text 获取共有的字符串模板，13 项通过。`7fcfe3c4` 统一日期标签度量和范围副标题色，恢复父列 12 DIP 边距，24 项通过。固定字体的中文范围和英语标题通过原阈值，宽窄与 RTL 导航测量相同，副标题原 48 px 偏移消除。栅格仍有字形边缘差异。[迁移](../src/Material3Expressive/Components/DatePicker/README.md#内容槽与定制) |
| 年份与日期的悬停、按压与聚焦 | `79a5cab2` 在 DateCell 模板按容器动画的实色解析反馈，2 项先失败、5 项通过。年份滚轮两方向各 6 帧测量一致，1664 ms 原先空白处可见悬停。保留本地环境色和键盘可见焦点，整图仍不同。[像素记录](../src/Material3Expressive/Components/DatePicker/INTERNALS.md#日期与年份的反馈色本轮授权) |
| Tab 指示器与滚动换绑 | `7b55ae34` 将原状态立即隔离、在下一帧发布新视口，3 项先失败、13 项通过。`c31cce2a` 双端直接使用 Catalog 双边弹簧，内容重测在帧末更新，选择仍直接响应。消除 6 帧 0.25–0.5 DIP 和 4 帧换绑误差。10 个场景 74 样本逐项相同。[迁移](../src/Material3Expressive/Components/TabRow/README.md) |
| 交互源换绑与应用栏 | `77ec4f9c` 把 FAB 和 IconButton 的帧末换绑放在同一入口，保留未结束按压，旧来源解绑后其事件不再生效，替换前的新热流事件不回放。先失败 2 项，修后 20 项通过。IconButton 78 样本相同，AppBar 两方向 30 样本在原容差内。记录热流和记忆状态的[区别](DECISIONS.md#60-交互源换绑的提交时机本轮授权)。 |
| 提示框的显示、关闭与计时 | `de5297d8` 新增单次运行的帧末提交，10 项动画检查通过。`5af6d772` 修复禁用按钮点击后在原地重开及长按 501ms 时多挂的弹层，超时对照读取 `ShowAsync` 的 false 结果。30 项定向检查通过。12 组共 128 样本，95 相同，33 在原容差内。[迁移与回退](../src/Material3Expressive/Components/Tooltip/README.md) |
| 工具栏内容与反向动画 | `8c486b12` 将物理像素投影及返回弹簧放回显隐通道，用实际工具栏相同的固定槽替换内部内容。首版延迟所有在途尺寸，后续由 `bb7ac0ed` 限定到换槽。直接换宿主 Content 仍会释放作用域。1 项取整回归先失败，17 项动画及 15 项组件检查通过。双向更换内容、反向及居中场景匹配。[说明](../src/Material3Expressive/Components/FloatingToolbar/INTERNALS.md) |
| 物理坐标与滚动限位 | `5049e7b0` 统一实际视觉镜像链的计算，纠正 RTL 相反方向父级下的限位及父级单独缩放后旧值。四种父子方向先失败，修复后含弹层、快照及进度条共 57 项通过。复查 9 组工具栏 116 样本均在原容差内。[决定 63](DECISIONS.md#63-镜像与滚动退出位置本轮授权) |
| 内容重测和换槽 | `bb7ac0ed` 修订 `8c486b12`，只延迟应用槽的换入尺寸，已挂载子项继续实时重测。8 项动画和 15 项组件通过，连续替换再查 3 项。工具栏两方向替换全等，停靠搜索两种读取时机分别在原容差内。[决定 62](DECISIONS.md#62-显隐尺寸的像素投影与提交本轮授权) |
| 显隐中断与合成 | `c3f62626` 在中断时取当前显示密度，1×、2×、4× 三项先失败，修复后 19 项通过。`c57a9ecd` 淡入淡出使用单图层，11 项通过。停靠搜索 256 ms 的自绘分隔线由 #79747E 变为 #908B95，参考 #918C96。[依据及回退](DECISIONS.md#62-显隐尺寸的像素投影与提交本轮授权) |
| Catalog 的实时筛选 | `4830c501` 修复空提示的尺寸，加测输入与结果视口。筛选和反向共 40 样本，行数、查询全部一致，24 定时帧所有测量一致。640 ms 回到 296.5 DIP。保留十次帧间编辑关联的 1.5 DIP 即时占位高度变化。实用图标和文字整图仍不同。[证据](../src/Material3Expressive/Components/SearchBar/INTERNALS.md#停靠筛选与快速反向本轮授权) |
| 桌面参考配色 | `218da08d` 用固定 Core 生成 48 对明暗颜色，替换 82 文件 262 处赋值。静态逐项验证目标、值、条件和顺序。脚本只读校验通过，暗色卡片、浅色 RTL 搜索全等。导航默认 7 张本地图保持不变。[用法](../tests/VisualParity/AUTHORING.md) |
| 导航状态与布局 | `e4f4de90` 保留 `SnapToAsync` 同步状态，按帧末提交布局。1 项先失败，4 项通过，5 个双端场景 62 帧全等。`7fffe688` 新增相同主题输入，三种容器的 21 个样本全等。原生配色对照继续保留。[说明](../src/Material3Expressive/Components/NavigationSuite/INTERNALS.md) |
| 宽轨、短栏指示器混色 | `2167a227` 遵循 ModulateAlpha，删除两个中间层。7 场景 53 帧中 46 全等，7 在原容差内。宽轨差异像素从 160068 降到 846，退选残余最大通道差为 1。[依据](../src/Material3Expressive/Components/WideNavigationRail/INTERNALS.md) |
| 四类导航项、RTL 按压、短栏过冲 | `8499da94` 在按压映射前后做物理镜像，2 项先失败，22 项通过。`ac7d17fd` 只在实际分配内居中一次，双方向先失败、21 项通过、56 个双端样本通过。`9bf6b66b` 共享物理像素原点换算，普通轨 1.25× 用例先失败，18 项通过，组件依赖无环。[决定 64](DECISIONS.md) |
| 选择动效、历史传统重载与配色 | `702da2fa` 短栏复用 AnimatedState，18 项通过，反向、选中和按压等 82 个双端样本在原容差内。传统 item 已由同一目的地集合的 Classic 分支提供，不另加 DSL。`8ef3c0fa` 修正自定义底色回退到正文前景的错误，1 项先失败、7 项通过，匹配父前景时底栏与窄轨共 18 帧全等、2 帧在原容差内。保留默认不同前景的 8 帧色差。[继承与回退](../src/Material3Expressive/Components/NavigationSuite/INTERNALS.md) |
| 分隔手柄释放、速度与浮层拖拽 | `0c440034`、`a29bc728`、`934a3274` 合并鼠标换位采样、触摸越界量与释放计算，14、40、10 项定向测试通过。释放后首个请求量 113.09435 → 112.767876 px，72 个样本全等。`20cae610` 修正桌面夹具触发距离与速度上限，移除 20 处重复配置。拖拽首个回调 31.875 → 31.5 px，快速手势等 37 帧全等。[机制和回退](../src/Material3Expressive/Components/PaneScaffold/INTERNALS.md) |
| 反向滑动、手势取消和中断 | `c875b2ce` 统一物理像素投影，4 项先失败、24 项通过。`e155bd10` 按固定 Transition.kt 让换向帧只推进旧段，13 项通过，左右中断和中栏滑动共 56 帧全等。`07164b75` 修复层级更换后残留 2 列像素，支持窗格与单、三栏共 60 帧全等。列表详情双栏进度、栈与终态相同，保留取消时的可见坐标，仍报告 6 帧图像差。[复现与裁决](../src/Material3Expressive/Components/PaneScene/INTERNALS.md#快速取消与重复预览) |
| 窗格阴影、场景节点缺失和普通布局的帧顺序 | `bdc33126` 裁剪内移，整毫秒采样后浮层第 6 帧从 714790 像素差降至 27 个像素各差 1，11 项测试与 42 帧通过。`461a6cc6` 只在目标提交后创建新入场内容，2 项先失败、5 项通过，原来未配对的 8 个样本和其他 60 帧全等。`98042560` 保留脱离窗口时的即时测量，普通窗格按帧提交，9 项通过，布局与对照 68 帧全等。[场景迁移](../src/Material3Expressive/Components/PaneScene/README.md) · [布局迁移](../src/Material3Expressive/Components/PaneScaffold/README.md) |
| 动画内容、可见性与分段按钮图标 | `f20bbeff` 去掉中断时的重复 TransitionSpec 求值，10 项通过。`fb331e2b` 统一目标捕获、撤销和时序，默认即时，14 项通过。`ff84e9cc` 移除图标内部循环，9 项通过，Exit.None、反向和重挂 9 条轨迹 110 帧全等、17 帧在原容差内。`4ec5163c` 同步去掉下拉刷新重复队列，5 项通过，49 个采样的节点数与透明度对齐。[图标](../src/Material3Expressive/Components/SegmentedButton/INTERNALS.md) |
| 表盘节点、指针与作用域 | `bbb852c4` 显式结束仍挂载的测试作用域时，父级先排队，10 项通过。`6dcea9fc` 删除独立标签动画循环，17 项与角度调度复查 9 项通过，反向切换时 48 个标签恢复到参考的 24 个。`5662195a` 补齐鼠标松开前位移，表盘及 RangeSlider 先复现再修复，17 项通过。固定 Core 新场景精确重放旧分钟测试的 16 → 30，含正常拖动和方向切换的 78 个采样时间、角度及刻度均相同。区间滑块的标签显隐仍单列。 |
| 表盘颜色、刻度反馈和输入高度 | `642ebf1c` 聚焦反馈和选中色按固定 ClockText 接入，13 项与 2 项分隔拖柄回归通过。颜色随刻度提交，UIA 仍即时。`8fe775e2` 并测原生、投影和实排高度后修正探针，中、英、阿萨姆语为 32.5、32、50.25 DIP。`d45cede1` 自动标签采用物理居中，12 项通过，表头文字平移归零，首帧通道差从 221 降至 17。键盘套件还含不同默认色和字形，字体声明仍不可比。[表盘证据](../src/Material3Expressive/Components/TimePicker/INTERNALS.md) |

### 布局约束、交互反馈、图标与描边

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 徽标与卡片列的分数像素居中 | `c683c775` 两组件内部坐标原本一致。共享测试宿主改用 MaterialCenter 后修复 RTL 整组 0.25 DIP 偏移。检查 58 处调用，迁移 3 处 Grid 假定。矩形与 Chip 夹具 6 项通过，双向徽标、卡片列和 3 个受影响的重挂及配色用例 28 帧全等。[迁移](../tests/VisualParity/AUTHORING.md) |
| Surface、Card 与最小交互尺寸 | `89c173fd` 补上显式尺寸的真实双端探针，`8786d532` 让 Surface 直接内容遵守上下限，Card 列与最小交互尺寸容器只限制可用上限。移除权重宿主的重复高度缓存。32 项定向通过，双向紧约束、放宽和重新分配等 19 例 65 个样本全等。[规则与迁移](DECISIONS.md#66-直接内容的尺寸约束本轮授权) · [绑定与重挂](../tests/Material3Expressive.Tests/ContentConstraintTests.cs) |
| 按钮模板的内部上限 | `2393b0f1` 复现 5 种按钮在 78×50 空间里仍按 124×68 绘制。13 处模板改由布局根绑定实际尺寸、上下限，去掉重复声明。17 + 16 项定向通过，7 个场景 15 个样本全等。[分层边界](../tests/Material3Expressive.Tests/ButtonLayoutConstraintTests.cs) |
| ButtonGroup 分配与桌面描述 | `7ebdbbad` 在外框相同的项目上证实根控件的 24 与 64 高度差。`1e282672` 直接传约束，删除继承属性及按钮反查接口。复现取消权重后卡在 53 的问题，补验 21、74、12 的连续变化。13 项通过，4 个显式内容及最大高度、权重、溢出回归均对齐。`398d79fb` 消除单独的地区回退规则，7 张译表与固定 Core 核对，8 项通过。按压反馈和字形见下方分项。[迁移](../src/Material3Expressive/Components/ButtonGroup/README.md) |
| 按钮组的按压、释放和重按 | `3b782443` 统一两次物理居中与真实绘图节点的镜像，18 + 7 项通过，68 样本各点读数对齐。`cea4f69c` 把模板选色与 Split 选中层移到下一组合帧，16 项通过。含双向 connected 的 8 个轨迹中，58 张图全等、16 张在原容差内。保留 8 处帧间原生选中值与两组 Enter 按下激活的区别。[公开时序](../src/Material3Expressive/Components/ToggleButton/README.md) |
| 重放波纹的参考端波动 | `a1c6981a` 自检输出增加像素数量与通道差，严格自检不放宽，4 项通过。RTL 单次按压可稳定复现，LTR 重按的 3 个 Core 图像相邻两次最大通道差均为 1，Avalonia 和额外读图稳定。保留外部参考限制。[证据](../src/Material3Expressive/Components/ButtonGroup/INTERNALS.md) |
| 参考端的私有布局及语义读取 | `c66774aa` 统一 45 个场景源文件中重复的反射或语义遍历。离线安装和 15 组定向双端采集无执行错误。对照改前 4 组 33 个 Core 样本，观测值与 PNG 哈希均不变。[入口及升级规则](../tests/VisualParity/DECISIONS.md#core-布局与语义读取本轮授权) |
| 指示器的悬停、禁用与按压 | `5af6d772`、`e252fe27` 5 组共 30 个样本，实际名称、盒、菜单开闭读数对齐，28 张图在容差内。仅 zh-TW 原始场景的两帧提示字形有差异。同回退字体场景全部在容差内。本轮决定保留按 UI 地区选择字形。[依据](../src/Material3Expressive/Components/ButtonGroup/INTERNALS.md) |
| 列表长按、按住换模式和重选 | `1888c92f`、`a247e9d6` 撤销旧激活，下一组合帧按实际模式重建呈现，旧自动化入口会复查。30 项定向通过，15 个轨迹 169 次采样，147 张图全等、19 张在容差内。`18fc66cc` 清除六路颜色的平行缓存，13 项通过，复查 50 个样本。[ListItem](../src/Material3Expressive/Components/ListItem/INTERNALS.md#切换交互模式本轮授权) |
| 列表空格焦点层与非对称描边 | `d61c7702` 直接从 Skia 圆角轮廓取差集。此前 6 帧超差，复查双向 48 张图均在原门槛内，含 24 张全等。14 项定向通过。软件回退验证到位图，第三方后端合成仍开放。[Surface](../src/Material3Expressive/Components/Surface/INTERNALS.md#非对称圆角描边本轮授权) |
| 本轮复查的选中覆盖与画刷 | `c760f777` 限定上一帧快照的拥有者，直接使用 Surface 时仍响应选中属性。Split 的 15 张图全等，3 处帧间原生属性保留即时值。`aff4a305` 统一监听可变纯色，原地改色时修复色调门控、覆盖、遮罩，移除时钟和导航栏的重复订阅。先复现 3 处失效，修复后 12 项通过。[接入规则](ARCHITECTURE.md#颜色图标与阴影) |
| 通用描边换向 | `4d97e9d9` 对照固定版本的节点遍历。方向变化未传到 Core 的缓存委托，尺寸变化则会。8 条轨迹 56 帧，仅 8 帧换向超差。两组像素断言证实本地在尺寸不变时也与背景和裁剪同步，本轮决定保留并在上游升级后复查。[依据](../src/Material3Expressive/Components/Surface/INTERNALS.md) |
| RTL 多边形弧形边缘 | `a086aa28` 对真实布局镜像作物理换算，统一焦点环与普通路径描边的图像定位和缓存。23 项通过，15 组双端 20 张图全等、50 张在原容差内。本地扇形 8 对 LTR/RTL 图最大通道差从 104 降到 0。[依据](../src/Material3Expressive/Components/Surface/INTERNALS.md#通用路径的物理像素本轮授权) |
| 零宽、半透明与可变渐变描边 | `09583fdc` 先用固定 ToggleButton 证明旧预期有误。`d3f3f72f` 修正零宽和动画透明度，12 项通过，3 个新用例全等。7 组共 29 张图全等、1 张容差内、4 处帧间布尔读数保留差异。`ef5d5c83` 修正偏移渐变的原地更新，16 项通过，保留 Outlined 文本框一像素细线。[迁移](../src/Material3Expressive/Components/ToggleButton/README.md#自定义描边本轮授权) |
| 同帧悬停、按下与 Label 挂载 | `cd535cbe` 先复现 8 处过早开闭。`4d5b11a3` 保留交互身份和外部点击的清除顺序，改在组合帧挂载。13 项通过，双向 22 个采样逐像素一致，原生滑块横纵各 13 次挂载一致。变换另验 20 帧，图像一致，4 个旋转外接框仍有约 0.000003 DIP 的浮点差。[边界](../src/Material3Expressive/Components/Tooltip/INTERNALS.md) |
| 聚焦拇指的约束与轨道间隙 | `edf8aa30` 采集真实回报尺寸，`3874fa8b` 统一两种滑块的焦点测量和变更回调。16 项通过，单值横纵紧、松约束 52 帧全等，范围含自定义与零间隙 30 帧在原容差内。`334b56c8` 保留原生焦点事件，消除松开后的半宽残留。原生数值契约保留，原始轨道边缘仍有差异，重设同值后横纵 8 帧全等。[迁移](../src/Material3Expressive/Components/Slider/README.md#内缩焦点环) |
| 单独运行原生控件用例偶发找不到主题 | `e3f04e9d` 依据 Avalonia 12.1.5 程序集名前缀匹配，替换 87 处完整主题查找。单独启动原生 Slider 输入对照由 7/8 到 8/8。公开 URI、独立样式及装配 8 项通过。强类型接入前后两组 23 张 Avalonia 图像哈希相同。[规则](ARCHITECTURE.md#token-与主题资源系统) |
| 滑块拇指换源、禁用与释放 | `c23e9654` 修复命中区域更新后悬停残留，13 项通过。`fc1e7ef7` 将组合撤销和普通用户取消分开，去掉父级重复的交互回放，22 + 17 项通过。6 条生命周期轨迹 34 张图全等。增加帧间探针后，7 组 58 张图有 56 张在原容差内，余下是释放请求时的尺寸和禁用请求时的颜色。失焦、退出与取消仍即时通知，下一组合帧对齐。[时序](../src/Material3Expressive/Components/Slider/INTERNALS.md) |
| 扩展浮动按钮的受限宽度与反向 | `d76086ae` 加入实际内容尺寸探针与 RTL 宿主修正。`104fafb0` 修复内容测量、间隔和标签裁剪。19 项通过，双向 12 组 66 张图在原容差内，外框、图标和标签读数相同。[依据](../src/Material3Expressive/Components/FloatingActionButton/INTERNALS.md) |
| 数字框与单行最小高度 | `9d70258f` 在真实 1× Core 上逐一验证有无标签、输入与两种框型，原有 5 个失败来自不同段落或把最小值当固定高度。保留数字 5 的 56 DIP 断言，补测空值 57 DIP 和顶部缺口。10 项通过，4× 的 4 组同字体双端在原容差内。`17acdf35` 合并 8 个文件的像素读取，10 项通过。[依据](../src/Material3Expressive/Components/TextField/INTERNALS.md#单行编辑视口本轮授权) |
| 切换浮动按钮的图标层与裁剪 | `9e4cc243` 恢复先裁剪再画背景，11 项通过。`7910ae52` 接入动态 Child，保留 Source。16 项及导出复查 7 项通过。`a8cf8d80` 接入 Catalog，2 项与单独重查通过。探针加入前后 18 张 Core 原图哈希相同。两个动态来源各 4 帧保留即时重绘，缩放 64 ms 的裁剪栅格差 2 在两个独立后端复现并接受，原门槛保留。[用法](../src/Material3Expressive/Components/FloatingActionButton/README.md#动态子控件的整层着色本轮授权) · [证据](../src/Material3Expressive/Components/FloatingActionButton/INTERNALS.md#子树图层本轮授权) |

### 提示、弹层、菜单、系统边距与返回

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 提示条缺少消息首基线 | `eabf174d` 在动作有首基线时居中，保留其余 Legacy 分支。16 项通过。13 个双端样本中仅左右 clear 两处有意偏离。Core 的屏外动作仍单独显示差异，实际点击与恢复均通过。[依据](../src/Material3Expressive/Components/Snackbar/INTERNALS.md) |
| 提示条外部阴影与缩放层 | `bf85f85c` 修复中断后外溢，5 项生命周期与 1× 边缘测试通过，4× 双端 52 帧相同、18 帧原容差内。`9878bffa` 把离屏边界接入四类呈现层，13 项通过。复查富提示框中断及下拉反向，25 帧完全一致。原生菜单宿主分开核验。[决定 §67](DECISIONS.md#67-缩放与半透明层的像素边界本轮授权) |
| 窗口内弹层与原生菜单反向 | `0e5b8449` 将 6 处样式合并，修复原生菜单放大边缘，16 项通过。`b4d490e8` 恢复用户仍未转移的焦点。方向键选择第二项，入场中关闭重开后 Enter 从 0 次恢复为 1 次，13 项通过。`76646834` 修复整体透明度，5 项生命周期与 1× 红底蓝块对照通过。4× 双端 32 张相同、12 张在原容差内。18 处坐标尾差小于 0.00001 DIP，保留原报告。显式 BottomEdgeAlignedLeft 换锚点后继续按指定方向放置，独立菜单另用 Core 候选。[依据](../src/Material3Expressive/Components/Menu/INTERNALS.md) |
| 菜单栏主题与示例 | `beb8b1ea` 保留公开名 MaterialMenuBarItemTheme，新增可选 MaterialContainedMenuBarTheme，复用同一原生菜单与模板。6 项通过。原 Catalog 第二条菜单栏抢占 Alt，现保留所有命令并在一个主菜单上切换，2 项通过。[迁移](../src/Material3Expressive/Components/Menu/README.md) |
| 菜单栏 F10 | `7df21b2f` 补齐 IMainMenu 文档列出而 12.1.5 实际未处理的 F10。应用显式启用，5 项定向回归、KeyBinding 对照及 Catalog 3 项通过。[用法](../src/Material3Expressive/Components/Menu/README.md) |
| 原生菜单与 ComboBox 的动画重复 | `b27e2075` 统一两轨 Transition、临时隐藏、焦点恢复和合成。20 项及 2 项父层还原检查通过。原生菜单 22 张图不变。ComboBox 普通开合下方菜单区域的通道差降至 1，反向首帧阴影及无选择只读框程序打开后的焦点差异见[范围](../src/Material3Expressive/Components/ComboBox/INTERNALS.md#菜单开闭过渡)。 |
| 原生子菜单开闭 | `a9d0c4b9` 新增 [AnimateSubmenus](../src/Material3Expressive/Components/Menu/README.md#原生子菜单开合本轮授权)，默认关闭。早退隐藏帧重开时首项无法聚焦的用例先失败后通过。17 项定向、9 项默认路径、2 项 ComboBox 点击和 Catalog 编译通过，28 张截图在提取前后完全相同。 |
| 原生 Flyout 分组和形变 | `0b310e86` 新增 [MaterialGroupedMenuTheme](../src/Material3Expressive/Components/Menu/README.md#原生分组本轮授权)，用原始项目索引和已有 DropdownMenuGroup。8 项及 Catalog 编译通过，覆盖动态数据、主题切换、键盘、命令与悬停。左右布局两例自测稳定，26 张图均达标。8 个缩放样本的原始坐标差最多 0.0000124 DIP，未改比较条件。 |
| 退出层仍执行命令 | `1e41a244` 接受关闭即结束命中和命令激活，保留取消关闭、重开和退出动画。鼠标与 Enter 在两级菜单的 4 个复现先失败，22 项相关检查通过。补充按压源后复现了通知泄漏，修复后 6 种输入顺序与 7 项导航等检查通过。[输入截止点](../src/Material3Expressive/Components/Menu/INTERNALS.md#退出时的输入本轮授权) |
| 双端弹层宿主 | `d127a50b` 以 `AvaloniaHost.UsePopupLayer` 收回 11 处窗口模板装配。保留需要注册呈现器、背景绑定的不同模板。5 例共 56 张图、58 份样本按字节核对不变。 |
| 对话框的安全区和软键盘 | `2fd666b4` 窗口与键盘边距逐侧取大，保留整个客户区的宽度分档，实时层与冻结层共用物理定位。19 项与同视口换档用例通过。固定 Core 注入平台上下文，左右各 5 帧完全相同。[决定 68 及回退](DECISIONS.md#68-弹层的系统边距与物理坐标本轮授权) |
| 独立菜单的系统栏 | `d69c00b4` 按 Core 把锚点和窗口转换到安全区，轴心先于裁剪。140 DIP 最小高度突破 90 DIP 视口的用例先失败，修后 11 项通过。菜单左右布局各 5 帧完全相同，含单独切换键盘时位置不变。真实系统输入另验。[迁移](../src/Material3Expressive/Components/Menu/README.md) |
| ComboBox 约束与动态分组 | `b93bc9d6` 合并位置与窗口约束，13 项通过。`e1a1cef8` 删除重复面板，按生成和换序事件更新实际容器。12 项通过，覆盖首尾增删、虚拟化、同宽平移、辅助文字及 Esc 重开。四组原双端几何用例在容差内。[迁移](../src/Material3Expressive/Components/ComboBox/README.md) |
| 已选模板与空锚点 | `904ab7e3` 保留 `items-3.selected` 的空字段对照，用固定 Core decorator 放置同一项。`selected-content.{ltr,rtl}` 各自可重复，选值 48×16 的位置与全部测量相同，截图在原容差内。[边界](../src/Material3Expressive/Components/ComboBox/INTERNALS.md) |
| 顶层返回与背景页面 | `0c79caec` 按真实弹层顺序处理。菜单及背景抽屉三项先失败，修复后 25 项通过。`13deae91` 按固定 BackHandler.kt 共用返回曲线，`cb51abdd` 阻止背景窗格弹栈和底部面板预览，10 项及子菜单覆盖面板的检查通过。[决定 69](DECISIONS.md#69-窗口返回与可选连续预览本轮授权) |
| Dialog 和菜单连续返回 | `d0ae8c57` 补充单次、绑定实际弹层的 [OverlayBackGesture](../src/Material3Expressive/Foundation/Overlays/README.md#连续返回本轮授权)。7 项预览及 7 项窗体隔离、锚点与冻结回归通过。`26aa1f3a` Catalog 示例的预览、重置、完成检查通过。连续效果为宿主自选，普通事件仍只报告完成。 |
| 安全窗口策略 | `bd6887c4` 显式 RequireCaptureProtection 申请整个宿主窗口保护，未知状态不显示内容。回调撤销的两项先失败，修复后 11 项通过。两个真实但未显示的 Avalonia 窗口读回 0x11 与 0。保护到窗口销毁，不提供降低原策略的开关，不为受保护窗口的新退出层复制位图。[决定 70](DECISIONS.md#70-窗口级捕获保护本轮授权) |
| Tooltip 的坐标与系统栏 | `18eb273d` 复用 TooltipPopup 的窗口订阅与定位，按固定 Core 区分捕获完整窗口的方向提供器和读取安全区的提供器。48 项定向用例通过，原有 25 个样本的截图和测量逐字节保持，旋转边界两处浮点差仍在。新 LTR / RTL 场景共 10 个样本匹配且重复稳定。 |
| 自动补全建议的窗口边界 | `6af0ef98` 跟踪原生建议窗口的安全区边界，手动覆盖时才自行翻转和滑移。8 项建议与键盘用例通过。 |
| 停靠搜索的键盘高度与弹层焦点 | `4811c48d` 将 IME 留白放回 Surface 外。首轮量得 240，固定 Core 为 465 DIP。修复后 26 个样本几何完全一致，22 张整图一致、4 张容差内。`cc127912` 分离键盘归属和返回处理，19 项窗口测试通过，普通与间隙弹层 18 个样本均一致且重复稳定。[接入说明](../src/Material3Expressive/Components/SearchBar/README.md) |
| 首次嵌套、关闭与替换模板 | `bf762870` 修复首次测量修改活动集合、关闭后内层重开及更换模板双父级。13 项定向用例通过，包括撤回未加载请求及直接卸载已打开模板的正文和按钮。[决定 71](DECISIONS.md#71-嵌套弹层的挂载与释放本轮授权) |
| 全屏搜索的边距来源 | `2cef8d45` 固定 Core 先证实页面外的祖先消费不进入全屏场景，输入位置为 (12, 28)。原 (8, 20) 断言移到弹层自身消费场景。9 项定向测试、全屏/contained 的 11 个双端样本及停靠对照均通过。显式零和非零主题值覆盖自动安全区。[迁移依据](../src/Material3Expressive/Components/SearchBar/INTERNALS.md#全屏安全区本轮授权) |
| 全屏搜索连续返回与重入 | `d32a5117` `721d07f5` 由窗口手势提供起始边和触点位移，重入时旧提交不清除新预览。10 项路由回归。锁定 JVM 的真实布局函数接收事件后，普通与 contained 共 22 个读数相同，20 张原图相同，另外两张共 6 个像素最大通道差 1。[桥与实机边界](../src/Material3Expressive/Components/SearchBar/INTERNALS.md#全屏返回的布局与宿主本轮授权) |
| 系统栏、键盘与宽导轨 | `145e4255` `41a382ba` 按固定 Core 平台语义剔除已由 Dialog 处理的键盘。9 项定向回归，宽导轨三形态 21 样本双端一致。共用测试平台后，6 例 32 个原参考图哈希不变。[窗口默认值与迁移](DECISIONS.md#72-窗口边距的默认来源与选边本轮授权) |
| 应用栏、导航、搜索和 Scaffold 的自动边距 | `2058f345` 每个主题选择所需的边。剩余边距先从外层最小高度扣除，修复空传统栏 98→72、高短栏 91→80 DIP。6 项覆盖跨窗口、缩放、资源优先级和消费。5 例 23 样本双端完全一致。 |
| 面板安全区、RTL 与声明祖先 | `0846d8b3` `db16d91e` 修正独立与模态安全区、祖先抵扣、模板内容二次留白。固定参考先确认 RTL 的实际消费是 (13,7,8,11)，修订了旧断言。数值与 8 个场景全同，常驻面板一处像素差 1 与改动前一致。7 项内容及变换、8 项模板作用域通过。[外部迁移](../src/Material3Expressive/Components/BottomSheet/README.md) |
| 顶栏与导航的逐槽绑定 | `1f088ef3` 删除专用父级绑定与首帧额外测量。首次检查 23 项有 1 个生成容器遗漏，已补到 ContainerPrepared；14 项定向复查通过。21 样本布局全同，2 张各差 1 像素、通道差 1。[作用域规则](DECISIONS.md#73-已消费边距沿实际布局传播本轮授权) |
| 模态底部面板与宽导轨的窗口返回 | `7b689da2` 面板复用窗口手势已变换的进度，提交仅执行一次部分收起或关闭，前景菜单优先，首轮 4 项和后续窗口路由回归通过。`cf9f77a4` 宽导轨按物理边和布局方向进行双层缩放，取消回弹，拖动和换源撤销，保留应用拒绝分支。9 项图层与 15 项路由及接管验证通过。固定 Core 的实际布局接受受控进度，两个方向重复稳定，26 张图中 14 张全等、12 张在原容差内，浮点坐标最大差小于 0.000034 DIP。系统手势来源仍需设备核验。[决定 69](DECISIONS.md#69-窗口返回与可选连续预览本轮授权) |
| 导轨非活动内容与嵌套关窗 | `19d46d07` 收起移除展开内容，隐藏式栏移除内联根，换模板释放生成器、标题和旧动作。模态呈现器在弹层遍历子项前卸载，修复关闭窗口时集合越界。`06cbd73b` 在模板名字域取得未挂载的遮罩并保留自动化断言。20 项窗口释放、26 项生命周期与 3 项旧句柄回归通过。[决定 71](DECISIONS.md#71-嵌套弹层的挂载与释放本轮授权) |
| 隐藏式栏的两段关闭 | `cf89063f` 外部目标在同一帧末提交位移与遮罩，6 组双端样本的导航项横坐标最大误差从 27.25 DIP 降至 0。`3dfb57c4` 换宽继续到新锚点，重拖终止关闭，实际完成帧启动外部收起。27 项回归及双端拖动和遮罩交接点复测通过，33 张图全等。7 帧屏外纵向分数坐标仍报告差异，保留既有连续排版决定。[依据与回退](../src/Material3Expressive/Components/WideNavigationRail/INTERNALS.md#模态遮罩的目标与绘制) |

### 动画所有权与原生容器

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 多视图跨窗时钟 | `54972c66` 六个状态共用挂载与释放路径。最先关闭窗口的三组回归都先失败，修复后 17 项通过。抽屉、宽导轨与滑动行允许同 UI 线程跨窗交接，搜索栏、下拉刷新与导航套件维持单窗约束。Headless 的不同窗口各有根作用域，物理显示器切换仍另验。[决定 74](DECISIONS.md) |
| 同一状态与不同宽度 | `b87d6920` 原四个场景均失败。120 和 360 DIP 两个视图共用状态时，锚点跟随首个布局或当前手势，保留关闭位置、局部方向限制与指针捕获。跨窗解除时钟不提交半途删除。47 项定向检查通过，含前一批重复项。抽屉缩放和滑动删除缩放、中断三例共 24 个双端样本满足原门禁，两组滑动删除相同。 |
| 同属性双动画 | `486e5762` 按属性让 Avalonia Transitions 接管，移除时恢复，防止改目标后把 Width 40 当成 Opacity。原冲突与改绑先失败，12 项覆盖共享样式、重定向和挂回。[O6 迁移](../modules/ComposeAnimation/docs/usage/components/animated-properties.md) |
| 换父和跨窗重建 | `04ba50c6` 在取消前保存几何、属性及状态动画采样，换时钟只重置时间起点。先复现丢帧、丢动量与 30 秒时差下的跳变，38 项模块及 12 项控件检查通过。`d40188aa` 补续空闲窗中再次过期的帧，8 项通过。`7d7ebb93` 保留同窗自有过渡起点，8 次移动后的进度从 0.32 修至 1，15 项通过。[O3、O7 时序](../modules/ComposeAnimation/docs/usage/animation-scope.md) |
| 续订次序与分配 | `41e4cb99` 取消每帧单独的续订任务。18 项调度与上下文检查和 3 项控件动效通过。手动帧源到 10 和 200 个动画的总分配均从每帧 664 B 降到 528 B，额外定向复核 Debug 为 528 B。未将数字外推至真实窗口。[D4 与 O2](../modules/ComposeAnimation/docs/usage/animation-scope.md) |
| 写入所有权与取消重入 | `3ae2e643` 按固定两仓的 InternalMutatorMutex 先公布新请求再打断。取消回调与等待期间的 6 项先失败，修后 28 项运行时和 13 项提示框、标签行、时钟回归通过，删除重复的锁与过期队列。 |
| 卡片列权重和固有高度 | `b842e8bc` 保留显式容器，普通子项可直接设置权重、填充与对齐。内容变化后两条路径都能从 45 重算至 84。26 项控件测试通过，12 个场景 33 个双端样本稳定且相同。`97c7eb90` 拆出独立示例，面板交互和主窗口导航分别通过。[用法](../src/Material3Expressive/Components/Card/README.md) |
| 数值令牌转厚度 | `49060172` 按目标类型统一处理标量厚度，修复单值转换异常，删除 3 个转换分支与 4 处外层绑定。14 项动态别名、局部覆盖及装配检查通过。[决定 75](DECISIONS.md) |
| 原生分组框及展开项样式 | `681482bb` 分组框按需使用 3 种卡片表面。`321b2484` 分隔线位于展开动画外，保留默认主题。16 项分组框及 12 项展开布局测试通过，两个 Catalog 入口分别验证标题、禁用绑定和 3 条分隔线。 |

### 安全编辑、文字绘制、选区及导出

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 短暂显示及作用域结束 | `6b59a557` 重现聚焦时作用域结束后仍显示已输入单元和预编辑。取消、失败、到期同步遮蔽，12 项计时及重新输入检查通过。 |
| 补充字符、程序换文及换源重入 | `473801cb` 仅揭示本次已接受的单元。换源后等原生写入结束再同步，防止旧内容或选区污染新状态。6 项先失败，修后 34 项通过，另含重叠的 10 项撤销及换源复查通过。42 个双端样本重复稳定，29 个在原容差内，13 个保留与固定上游的有意差异，截止后恢复一致。[合成数据复现、迁移及回退](../src/Material3Expressive/Components/SecureTextField/INTERNALS.md) |
| 原生长度上限与补充字符 | `4641a853` 三项先失败，普通、状态及密码输入都只接收完整前缀，保留 `InputTransformation.MaxLength` 整次拒绝。24 项编辑和 4 项自动化、历史检查通过。 |
| 过期输入客户端及异步写入 | `62e6fead` 换源及切换保护时撤销旧客户端。`77eaef77` 两类状态框共用编辑版本，原生写入结束优先同步新草稿。6 项先复现，分别 10 项、37 项及 8 项剪贴板检查通过。 |
| 桌面光标及选区 | `f7be6cf8` 保留平台字体并加入同字体对照，原 24 张图和测量文件哈希不变。`552f177f` 按物理像素对齐，保留原生闪烁。含交集的 30 项编辑、23 项画刷及 12 项方向检查通过。4 组 Roboto 输入的 48 帧从全部超限到全部在原容差内。原 24 帧语义相同，跨平台默认字体的像素差仍可见。[范围](../src/Material3Expressive/Components/TextField/INTERNALS.md) |
| 草稿字符样式和撤销 | `bcb36264` 给普通状态框、过滤器和保存恢复接入样式，安全输入仍仅处理明文。固定桌面制品复现整段替换、扩张、样式撤销及恢复，22、11、25 项交叠的编辑检查和 Catalog 草稿回读通过。双端 26 帧草稿范围、字重、颜色及撤销一致。[迁移](../src/Material3Expressive/Components/TextField/README.md) |
| 参考端桌面按键 | `0b13521c` 共用 AWT 输入构造。5 组旧配置的 61 张参考图与观测值不变。 |
| 滚动后对齐和点击 | `b2fc5a6f` 解决合成抵消实际布局以及宽内容右端被裁掉。初始像素原为 (0,0)，正确为 (40,30)。16 项覆盖缩放、RTL、重挂载、对齐、像素与命中。[兼容方式](../modules/SmoothScroll.Avalonia/README.md#合成位置与内容对齐本轮授权) |
| 独立样式的编辑器行框 | `a2985c17` 用共享段落度量同步文字、光标、选择与命中。1 倍的半像素取整和 4 倍的基线先失败，修后 27 项通过。10 个双端配置重复稳定，草稿 26 帧和匹配字体的输入 48 帧均进入原容差。原文复制、簇内原生颜色报告及回退字体栅格保留已说明差异。[私有布局接口](../src/Material3Expressive/Components/TextField/INTERNALS.md#独立行高与编辑行本轮授权) |
| 链接颜色与截断 | `5e5cba4c` 仅让宿主主色与固定主题匹配，42 张原参考图哈希不变。`0bc9a61e` 3 个用例先复现短行被截、窄行过早截断，22 项点击、双向、极窄和自动字号回归通过，单行链接 11 帧在原容差内。仍报告实际可见的省略号，保留与固定 Core 恒为 false 的标志和依赖该值的自动字号差异。[依据](../src/Material3Expressive/Components/Text/INTERNALS.md#末行省略本轮授权) |
| 文字抗锯齿 | `f78c565d` 将 11 处相同设置移至文字组件。8 项覆盖外部指定渲染模式、原生隔离及数字变更。日期标题、表盘和滚动数字的 16 张本地截图哈希不变，普通换行回调进入原容差。[迁移](../src/Material3Expressive/Components/Text/README.md#文字抗锯齿迁移本轮授权) |
| 下划线与下伸部 | `45c29168` 固定 Core 关闭绕过墨迹的缺口。半透明 `help` 在第 86 个物理像素先复现断线，修后 13 项通过，39/42 个旧样本已达标，其余交互状态见下。 |
| 同时按键和指针焦点 | `73a2c28e` 固定两仓按键码区分激活，桌面参考端按住两键后收到两次点击。旧单键断言据此替换，七项和链接先失败，修后 34 项通过。五种导航项、Tab、分段按钮、Surface 和链接按同一规则配对。45 个双端样本激活次数相同，点击后 Tab 次序一致。[影响和迁移](../src/Material3Expressive/Foundation/Interaction/README.md#交错按键迁移本轮授权) |
| 链接的显式主题和首帧 | `0e6e32ea` 两次预热仍能复现首次颜色差异，换主题还会丢失新前景。改后 13 项验证动态应用、清除和解除订阅。8 组共 76 帧重复稳定且均在原容差内，含旧 42 帧。[依据](../src/Material3Expressive/Components/Text/INTERNALS.md#显式主题与首次交互本轮授权) |
| 布局回调和链接各自换算字符与可见范围 | `d5878dba` 共享塑形字簇和 UTF-8 比例，`e90a917e` 加入最终段落坐标、词边界、双向光标和选区，链接改用同一可见字素。32 项定向通过。`text-layout-callback.dynamic.geometry*` 七组 28 个样本的读数全等，彩色 emoji 两帧光栅仍超差。原有省略标志保留真实折叠信息。[查询用法](../src/Material3Expressive/Components/Text/README.md) |
| 只选择连字中的部分字母或半个组合字符 | `a86ea949` 证明光标和背景干扰原前景测试，隔离画刷后保留全部逐像素比较。`caa86a5e` 用显示行字素涂选区，格式化前缀前后共 8 个超差样本修复。9 项定向通过。三组双端 42 样本稳定，37 在原容差内。换格式化器未触摸时不显示拖动手柄，另 5 帧按本轮决定保留。[原因与回退](../src/Material3Expressive/Components/TextField/INTERNALS.md#选区背景与输入方式本轮授权) |
| 连字光标与删除 | `2d6a11a1` 保留原字形，把独立字素之间的停点接到点击、键盘与删除。原先 office 的光标从 1 跳到 4，Delete 得到 oce。修复后与固定 Core 一样移到 2 并得到 ofice。16 项定向检查和两组 16 帧双端通过，已有 19 个选区样本图像和测量不变。 |
| 纯文本拖入 | `566c1f3a` 按 AndroidX 的落点选择和过滤顺序接入，固定 Core 桌面入口关闭，故由普通状态框显式启用复制。34 项含原始路由、拒绝、换源、敏感输入和依赖检查及 1 项 Catalog 回归通过。[接收范围](../src/Material3Expressive/Components/TextField/INTERNALS.md#纯文本拖入本轮授权) |
| 自动化整段替换 | `38288c5a` 修复普通状态框在 MaxLength 为 1 时仍整段写入两个 UTF-16 单元的问题。复用密码框的拒绝、完整前缀与主动清空规则。1 项先失败，修复后 11 项通过。 |
| 最大长度辅助信息 | `0a73453d` 取顺序组合中最后一个明确声明的长度，提示尊重原生截断与应用覆盖。16 项通过，双端 `state-text-field.dynamic.{filled,outlined}.filter.roboto` 共 28 个样本稳定、原门限内，语义从 4 变为未设置。[验证范围](../src/Material3Expressive/Components/TextField/INTERNALS.md#最大长度语义本轮授权) |
| 密码显示与导出 | `ef858bd9` 用合成输入复现旧安全主题自动化读取及状态框复制、剪切问题，6 项先失败。旧安全主题固定原生遮蔽，专用编辑器控制显示。58 项定向检查、18 项含重新挂载的复查（两组有重叠）及 2 项 Catalog 检查通过。[迁移旧模板](../src/Material3Expressive/Components/SecureTextField/README.md#旧安全主题迁移本轮授权) · [状态框与派生 peer](../src/Material3Expressive/Components/TextField/README.md) |

### 排版、日期时间交互与测量

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 输入框的段落范围 | `4e55da56` 接入编辑、过滤、显示、草稿恢复与 Catalog。首次双端比较中间范围时从一行修为三行。区间交叉在固定 Core 抛错，本地仅在显示时分片，支持撤销。30 项数据、24 项布局和 56 项相关验证有重叠，Catalog 1 项通过。两款输入框 26 帧均重复稳定，18 帧原容差内。尾随换行刻意保留前后两个编辑位置，其余读数仅浮点尾差。[回退与范围](../src/Material3Expressive/Components/TextField/INTERNALS.md#段落边界与布局本轮授权) |
| Windows 灰度字形边缘 | 独立 CPU 画布及段落用例中同一字形均覆盖 678 像素，Skiko 和 SkiaSharp 的红通道差值总和分别为 134467 和 132508。保留原生后端，未调阈值，段落中六张长文本图仍超差。升级后端时[按同一条件复验](../src/Material3Expressive/Components/Text/INTERNALS.md#windows-灰度边缘本轮授权)。 |
| 首尾裁剪、行距和标签端点 | `4ee1d138` 段落、文字和编辑器共用行距比例及裁剪。4 个端点断言先失败，修后 61 项通过。`material-text-lines.style.*` 八例 16 帧稳定且在原容差内，原段落 13 帧未变。固定 Skiko 未区分 Mode。[使用与边界](../src/Material3Expressive/Foundation/Typography/README.md#行距策略本轮授权) |
| 中文输入标签和辅助文字 | `1f131e63` 复用自动字符串模板。1 倍 Skiko 单字行高和 4 倍双端真实中文输入都确认聚焦端字体增量。60 项定向测试通过，两例 20 帧稳定，12 帧全等，其余 8 帧保留已决定的过冲尺寸限制。[原断言与证据](../src/Material3Expressive/Components/TextField/INTERNALS.md#字符串槽与回退字体本轮授权) |
| 非整 DIP 的输入宽度 | `a039828b` 三类字段均重现 119.75 变为 120。`e1362f5b` 修复日期固定宽度、辅助槽和标题增高时的模式按钮。共 33 项定向测试通过，日期四例涵盖单双栏、RTL、奇数物理像素、无效闰日及改宽，24 帧均稳定且在原容差内。[迁移和回退](../src/Material3Expressive/Components/DatePicker/INTERNALS.md#日期输入布局本轮授权) |
| 原生光标与采集时钟 | `75ecfc99` 日期焦点及模式切换的两个重复样本各变动 368 像素，先复现原生定时器未按场景时间触发。原生队列按需接入事件时钟，8 项测试通过，含 500 ms 光标和被动截图。五例 49 帧均重复稳定，跨端默认字体的字形和高度仍有差异。[接入限制和版本核对](../tests/VisualParity/DECISIONS.md#原生计时器与主动绘制本轮授权) |
| 日期朗读格式 | `018a4169` 24 处原先缺少格式的标签均与参考一致，德语、应用覆盖值及恢复等 9 项通过。`f7144e4d` 单窗重新挂载保留事件时钟，格式化器不再随机切换焦点与光标，2 项原生计时回归和 4 个场景 15 帧重复稳定。默认字体仍有差异，静态单日高度差 0.5 DIP。[名称来源](../src/Material3Expressive/Components/DatePicker/INTERNALS.md#日期输入的朗读名称本轮授权) |
| 日期选择、校验和焦点 | `6433bf81` 程序写入不再被异步清空。两个端点各自持有草稿和选区，输入校验只回写当前字段，退出模式时取消延迟聚焦。10 处失败修复后 45 项通过，四组布局 24 帧稳定且均在原容差内。保留外部清空的本地含义。[通知时机与迁移](../src/Material3Expressive/Components/DatePicker/README.md#输入模式下的状态同步本轮授权) |
| 日期键入、粘贴与数字位置 | `2b9b31ac` 在编辑前校验完整提案，9 处失败中包括连续输入错位及粘贴前缀误提交。35 项输入与键盘及 1 项剪贴板补测通过。22 步跨端按键回放的日期、显示、选区、错误标志和焦点逐步一致。`ac8e8c4d` 辅助文字测量使用实际列宽，57 项回归通过，额外换行消失。默认英文字体组与相同 Roboto 组分别判读。[输入证据和回退](../src/Material3Expressive/Components/DatePicker/INTERNALS.md#日期键入本轮授权) |
| 日期短末项与格式化回调 | `20a09ce4` 按桌面 JDK 严格解析非空短末项，只在八位完整时提交。18 项回归通过，英中 34 步日期、文本、选区、焦点和错误内容全部一致。`ae26b8c0` 删除被拒日期的重复缓存，重入切换状态或格式化器的两项先失败，修后 18 项通过。[日期证据](../src/Material3Expressive/Components/DatePicker/INTERNALS.md#日期键入本轮授权) |
| 单形状按钮与尺寸重载 | `e2bee685` 将单形状重载的 4 组内边距复用于按钮组、分段按钮纵向及测试中的普通按钮。5 项通过，含局部资源独立性和组件依赖。保留 Expressive 尺寸默认值。[用法](../src/Material3Expressive/Components/Button/README.md#最小示例) |
| 标准动效来源 | `eb8bc455` 由各自动效规格导出资源及回退，保留单标量覆盖，12 项通过。`81550929` 移除 8 个宿主各自设置某一速度的重复参数，Switch 实测 11 帧、标准表盘拖动在数字修复后 14 帧均在容差内。另 6 个入口核对了调用分支并编译，未逐项捕获。[接入](ARCHITECTURE.md#动效运行时接入) |
| 时间字段的焦点和按压 | `28d5fd1e` 按容器色给状态层着色，保留 Vibrant 选中描边。两项先失败，修后 8 项通过。`6e9028cd` 补相同输入及帧间测量，`468b0f1f` 等新刻度布局后再转交焦点，防止用户切走后被抢回。18 项通过。键盘两个方向、两种时制合计 54 帧均在原容差内，24 小时 Core 同端重复仍有两帧不稳定。[证据和复现](../src/Material3Expressive/Components/TimePicker/INTERNALS.md#验证入口) |
| 表盘拖动、按键与辅助技术激活 | `4490c10c` 保留同步时间和无障碍描述，拖动角度即时变化，按键及刻度调用按 SnapSpec 等首帧。固定 Core 证明旧用例的同步指针预期错误。改为先后两组断言。18 项通过，实际调用 8 帧和标准拖动 14 帧均在原容差内。未涵盖真实读屏软件。[输入和显示](../src/Material3Expressive/Components/TimePicker/INTERNALS.md#表盘输入和显示提交本轮授权) |
| 日期提示、行首字距和文字测量 | `4be6042f` 修正精度进位、紧宽度半字距、换行和七类连写脚本的间距。保留原生行度量开关和 Windows 换行索引。65 项通过，紧排、混排、硬换行、居中与 RTL 回调及两种语言日期键入共 21 组 76 帧重复稳定，均在原容差内。日期提示原 8 帧偏移消失。其他字体和双向标点需分别验证。[定位与回退](../src/Material3Expressive/Components/Text/INTERNALS.md#字距与段落宽度本轮授权) |
| 连写输入与遮蔽前的显示缓存 | `88cba361` 6 帧复现原生字距差异。调整到分行前，显式区分变换前后的两个偏移。新场景 8 帧稳定且在原容差内，既有分段 13 张图保持逐张相同。诊断读数在切换遮蔽后残留明文及双向文字顺序出错的两项先失败，修后含相关文字、选区、预编辑和遮蔽回归 81 项与 20 项通过。[原因、范围和回退](../src/Material3Expressive/Components/TextField/INTERNALS.md#连写与显示坐标本轮授权) |
| 表盘非实色画笔 | `90721c9e` 修复任一非实色使指针消失，保留固定版清除和混合顺序。14 项像素与描边、25 项镂空和指针检查通过。普通调用的 8 张图逐张相同，两组透明度回放重复稳定。父级整层合成 5 帧在原容差内，逐项合成仅 ancestor 帧超差，宿主设置保持可选。[取舍和回退](../src/Material3Expressive/Components/TimePicker/INTERNALS.md#表盘画笔和透明度本轮授权) |
| 应用模式按钮和时间草稿 | `6177039a` 原先换数据也会提前提交小时并替换两列。4 项先失败，30 项通过。增删按钮和切时制两种入口保留原生即时增删，固定 Core 在 33/97ms 仍是旧布局。64/112/320ms 的组名、选中与位置均已核对。 |
| 跨窗复用钟面模板 | `efc40962` 两种布局曾在 900×600 窗口沿用竖窗的 132 DIP 宽度，现为 100。两项先失败，15 项及最后 5 项复验通过。[迁移](../src/Material3Expressive/Components/TimePicker/README.md) |
| 时制与实际选中文字 | `850761c0` 24 个样本同端稳定。固定 Core `time-picker-side-control.dynamic.scroll.clock-format.fixed` 在 64ms 的值为 02:30，选中页为 01:30。保留本地按当前时间定位，四项换制检查通过。见[滚轮取舍](../src/Material3Expressive/Components/TimePicker/INTERNALS.md)。 |
| 数字输入的基线与居中 | `b6f7c53c` 保留原生撤销并共用 Material 绘制。38 项通过。原先活动数字首行基线比固定 Core 高度读数多 0.925 DIP。4 倍 12 帧均已核对。1 倍时固定 Skiko 的 51/63 像素行底使单行视口比 52/64 像素整行短一像素，另验实际垂直位置。 |
| 输入时制与焦点 | `7858858f` 将时段选项从整行重建中分出。下午键入 03 后立即切到 24 小时制，直接和共享入口原来分别显示 03:30 和 14:30。都已按原时制提交为 15:30。8 项先失败，50 项定向通过。替换状态对象继续隔离旧编辑器。 |
| 时间输入时段、冒号及边框渐变 | `274ae8e8` 修正支持文字导致的 19.5 DIP 位移、45sp 分隔符和透明端点。4 项先红，37 项通过。15 帧复测稳定，切时制 64ms 边框 RGBA 同为 111/97/148/255。移除模式按钮后 RTL 112ms 的光标出现时机仍不同。原生直接赋值对照仍保留。 |
| 时间整串替换、选区和只读约束 | `c3bc4c62` 已复现只读和禁用时从 30 改成 45、先发布错误内容再撤回、换行错误截断。用同一个提案解析器在写入前拒绝。45 项通过。`time-input-presentation.automation` 两种外观 4 帧稳定，错误草稿、选择区间和有效时间都与 Core 一致。字体声明格式按平台保留。见[说明](../src/Material3Expressive/Components/TimePicker/INTERNALS.md#时间输入的自动化替换本轮授权)。 |
| 渐变光标的单行边界和跨行颜色 | `037e3a58` 原先第一行出现第二行颜色，时间输入的 90% 截止线多出一行。10 项测试通过，标准初始图和两种整串替换的 5 帧图像在原容差内且重复稳定。字体声明仍单列未比较。[光标作用域](../src/Material3Expressive/Components/TextField/INTERNALS.md#渐变光标本轮授权) |

### 控件时钟与物理滚动生命周期

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| Headless 初始化偶发跨线程 | 历史的清理异常发生于下一次 `DefaultRenderLoop.Add`，工作线程抢先创建了全局 UI 调度器。`98ce9a92` 在已关窗的回调上确定复现并消除这条路径。19 项调度和取消检查、17 项原失败方法及相关检查通过。旧堆栈无法还原每次竞争的发起者，不推断所有来源均已排除。[回放方法](../modules/ComposeAnimation/docs/usage/animation-scope.md#计时与取消的线程归属本轮授权) |
| 滚动条空闲截止时刻 | `fb5605db` 所在轮的 `Fade_DelayRestartsOnObservedOffsetsAndScrollInterruptsFade` 在 544ms 提前淡到 0.298954189。旧 `Task.WhenAny` 已由 `f35a1d93` 改为按最后观察时间续期，延迟分派回归和该方法包含在上述 17 项。`non-interactive-scrollbar.dynamic.{horizontal-rtl.restart,vertical.reattach}` 的 32 帧相等且重复稳定。原生滚动条按 [12.1.5 源码复查](../src/Material3Expressive/Components/ScrollBar/INTERNALS.md)，两者各自验证。 |
| 未连接合成器的导航完成通知 | `ce9670b5` 将排队通知限定在发起它的视图、请求及其调度器。旧消息误完成后续同轴请求或同号新视图请求的 6 项失败已复现，修后 10 项通过。`51ca6e43` 将开始回调后的归属核对收回两类操作各自的入口。26 项通过，含尚未连接时滚动、缩放可分别完成的反例。 |
| SmoothScroll 测试宿主 | `27ee0cdb` 统一四处真正需要驱动合成的测试宿主，按 Avalonia 12.1.5 每次复制帧的契约回收渲染用位图。保留原帧数，读取像素的调用仍持有自己的快照。9 项通过。 |
| 空闲、关闭与开始回调的重入 | `a1daa8b7` 先取下两个旧操作、保存终值，再通知空闲和完成。4 项失败，修后 14 项通过。`32bade88` 处理开始期间关闭窗口或反向切换操作。关闭和替换各复现 4 项失败，分别经 21 和 36 项验证。新请求继续保留自己的来源、结果和唯一一次完成通知。[行为与测试入口](../modules/SmoothScroll.Avalonia/README.md) |
| 惯性修饰的旧待办 | 起始版本及本轮全仓只有 `TryUpdatePositionWithAdditionalVelocity` 的内部声明及四个实现，未找到请求协议、动态引用或调用方。`0ad80cb6` 删除无入口的旧分支。实际滚轮及释放走 `ApplyWheelDelta`、`StartInertia` 和 `CreateVerticalFling`，22 项通过。没有新增独立的任意速度注入 API。 |
| 会话结束后的跨线程通知 | 继续核对历史 Headless 清理异常，发现两个能独立抢占下一次调度器的来源。`60e9ad96` 让合成响应跟随原合成器，`c52e3815` 让后台提示条通知回到原宿主并复核订阅。各有一项在修复前失败。滚动混合验证初次被测试自身同步等待阻塞，查看栈后修正测试交接，原组 22 项通过。提示条与排队取消等 17 项通过。[合成](../modules/SmoothScroll.Avalonia/README.md) · [提示条](../src/Material3Expressive/Components/Snackbar/INTERNALS.md) |

### 交互顺序、挂载周期与跨窗口接续

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 文本拖放和控件反馈共用来源 | `246e3366` 将开始身份、配对与状态类型收回事件定义。保留各组件实际关心的状态和独立的清理时机。修复前 7 种卡片及 Chip 的拖动高度从 9 降到 2，滑块保留文本拖放对象。8 项先失败，修后 40 项通过。[取舍](DECISIONS.md#76-配对事件的收集范围本轮授权) |
| 重新启用时鼠标悬停 | `146ed56f` 补上 Avalonia 12.1.5 刷新场景时的再次进入。先复现 2 项失败，修后 22 项通过，含解除遮挡后首次进入。7 个双端场景 102 帧，Filled 和 Vibrant Standard 的 `content-ink` 在 576 和 800 ms 全等，普通按钮、图标按钮重新启用后 418 和 600 ms 全等，列表项的禁用和长按重挂全等。原生属性写入和取消发生时的无帧采样仍单列。[依据](DECISIONS.md#悬停重检本轮授权) |
| 按钮、卡片、Chip 帧间换源及卸载 | `23d5b23a` 两个新双端用例在修前 800 ms 时仍多出 3 DIP 高度。4 个控件的取消回调还能复现原来源丢失的空引用。49 项中 48 项通过，SplitButton 和另查的图标按钮标签测试仍漏掉已验证的挂载帧。修正两条测试并增加帧前断言后 20 项通过。11 例 154 帧仅保留 Toggle 原生松开时的两个即时选中值，另 5 例重复 67 帧稳定并在原容差内。已核对 Catalog 的拖动和标签调用。[外部迁移](../src/Material3Expressive/Foundation/Interaction/README.md#运行中更换交互源本轮授权) |
| 取消帧末任务会打乱同批顺序 | `af9ece63` 按首次登记顺序去重，保留分批采样、重入与撤销。原集合重用已取消的位置，1、2、3 实际执行为 3、1、2，真实按钮因此漏掉换源后的悬停。两层都先复现，修后动画与组件各 16 项通过。[用法](../src/Material3Expressive/Foundation/Interaction/README.md#运行中更换交互源本轮授权) |
| 同一轮换父级后仍收到旧源交互或丢失动效 | `2065f20c` 分开一次视觉挂载与随父作用域结束的任务。6 种按钮换源、卡片与 Chip 的阴影以及移除旧容器先失败。修后 16 项动画和 32 项组件检查通过，覆盖换窗口、嵌套移动、普通子任务取消及帧末换源。[决定与回退](DECISIONS.md#77-随视觉挂载存活的动画本轮授权) |
| 复选、单选和开关 | `411a1e7e` 统一挂载规则，删除开关重复的作用域重建代码。移动后复选和单选的中间值原来都停在 0。37 项相关检查通过，三种只读展示控件的 36 个反向样本全等。两份固定 RadioButton.kt 都在减半笔宽前判断正值。112 和 320 ms 的桌面参考再次出现中心 2 DIP 圆点，保留本地[消除闪点](../src/Material3Expressive/Components/RadioButton/INTERNALS.md)的决定。RTL 开关按压后拇指读数相同，464–720 ms 的波纹仍按[跟随中心](../src/Material3Expressive/Components/Switch/INTERNALS.md)保留差异。 |
| 图标按钮及分段按钮的即时读数 | 本轮授权复核后保留[原生颜色更新](../src/Material3Expressive/Components/IconButton/INTERNALS.md#原生颜色刷新的事件帧本轮授权复核)和[按键激活](DECISIONS.md#12-共享交互反馈与键盘激活职责)。10 个双端场景 165 帧包含上行选择控件。图标按钮来源的禁用和启用仅未送帧时不同，Filled 切换反向及 Filter Chip 来源禁用均在原容差内。SplitButton RTL 反向的两次原生选中值和主区 Enter 按下至释放前的 3 个点击计数提前变化，5 张图全等。分段按钮禁用时原生画面即时变化，下一帧恢复。没有改写命令、绑定或自动化。 |
| 菜单、列表行和下拉框移动 | `b14ea0bc` 移除两套重复订阅恢复。菜单项切角原先停在 4，拖动列表行高度应到 9 却停在 0。先复现这两项，修后 23 项通过，含原生子菜单、锚点卸载、重开及图标宽度、透明度恢复。[菜单](../src/Material3Expressive/Components/Menu/INTERNALS.md) |
| 首次启动与父级的无限动画策略 | `513daa50` 解决新挂载仍被旧父级跳过的情况。修前旧策略被调用了两次，修后 8 个作用域检查通过。与 `48afe23c` 合并验证的 24 项覆盖来回移动加载指示器、两种圆形进度、浮动按钮 RTL 中断、分段内容与提示条清理。[策略继承](DECISIONS.md#77-随视觉挂载存活的动画本轮授权) |
| 数字及标签在换父级后停滞 | `b595539e` 将数字的两个动画和前景绑定交给同一作用域。原本数字露出了绿色底色，改为每次模板创建独立子控件后，标签进度也可复现停在 0。修后 27 项通过，含旧位置和换父级、恢复绿色、日期焦点和搜索状态替换。[数字颜色](../src/Material3Expressive/Components/ScrollField/INTERNALS.md) |
| 帧末一次性操作的存活与顺序 | `40e7b99e` 增加控件重载，移除四处重建后重排或提前显示的路径。14 项动画与 37 项组件检查通过，含同批先卸载再到达旧操作、滑块末次命中、标签与下拉、滚动时间、窗格内容及文本链接。[迁移](../modules/ComposeAnimation/docs/usage/animation-scope.md#分开采样值与提交后的-effect) |
| 作用域重建时误关面板、清空焦点和重启表盘 | `1703c0eb` 移除四处各自重连的逻辑。修前 `IsPresented` 连变两次，仍聚焦的 Card 和 Chip 焦点环归零，指针落后同一时钟的另一只表盘。修后检查中间角度、内容身份、焦点环及按钮组等 23 项通过。[表盘](../src/Material3Expressive/Components/TimePicker/INTERNALS.md) |
| 拖动、悬停、工具栏和指示器仍属于旧容器 | `6874578f` 让应用栏、滚动条、标签、下拉刷新及浮动工具栏用当前挂载的动画。换容器后悬停原来仍为 `#1f34313a`，现在为 `#8034313a`。刷新箭头重建后访问已释放对象的异常也已复现并修复。26 项通过。[原生悬停](../tests/Material3Expressive.Tests/ScrollBarTests.cs) |
| 滑动消除事件和窗格目标丢失 | `4e6de3bd` 用控件挂载维持状态动画和两步的普通布局提交。旧版在两步的任一处重建都可显示错误窗格，尺寸停在 127，消除事件未发。修后验证 150、恰好通知一次、带动画窗格换容器、抽屉与宽轨等 28 项。[两帧顺序](../tests/Material3Expressive.Tests/ThreePaneScaffoldTests.cs) |
| 弹层进出、回调中重开和启用窗口保护 | `684b88a4` 统一对话框关闭事件清理。旧版会停在 29% 入场、丢失退出快照，或重开后再次发出关闭通知。提示框退出也可停滞。首次聚焦期间要求保护原来没有调用宿主，菜单收到拒绝后仍启动已释放的动效。26 项定向通过，含合成内容拒绝、撤回、重开和卸载。[时序与接入](../src/Material3Expressive/Foundation/Overlays/README.md) |
| 接收、移动和吸附的时钟归属 | `13cad6b3` 将三步挂在同一个 [ScrollInput](../src/Material3Expressive/Foundation/Input/README.md) 上。换父级后滚轮原本只走了 6 DIP，日期续滚会访问已释放的作用域，数字轮提前停止。5 项先失败，修后 30 项通过，包含实际移除、反向和换状态。 |
| 接续长按和嵌套惯性 | `21cd30b7` 复现 499ms 时重建丢长按、外层视口丢惯性和正文结束后应用栏仍停在 −20。改用挂载期任务，合成器只读窗口时钟。[长按](../tests/Material3Expressive.Tests/ListItemTests.cs)、[视口](../tests/Material3Expressive.Tests/PagerNestedScrollTests.cs)和应用栏共 20 项通过。 |

### 几何、动效边界、图像和原生模板

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 极小圆角、退化变形与加载缩放 | `082e51e3` 复现 32、64 角星形和加入点形状后的整组 NaN。方向按固定源码保留非零向量，点轮廓归一化到中心，旋转余量排除点，保留变形端点。无方向圆弧改为明确报错，见[外部迁移](../modules/MaterialShapes/README.md)。形状 16 项、加载 8 项通过，956 个输入均有限，原有 954 个有效输入坐标摘要不变。 |
| 轮廓构造的中间副本 | `092bad6d` 统一首角切分及过滤顺序，固定容量后转交不可变数组，快照间共享已验证的几何。先在原实现验证 3 个边界，改后定向 21 项及边界框 4 项通过。956 个输入共 36,990 段曲线的坐标摘要不变。单线程各创建 1,000 次，圆角十二边形平均分配从 25,608 降至 11,528 字节，复制从 13,264 降至 48 字节。[边界回归](../modules/MaterialShapes/MaterialShapes.Test/RoundedPolygonTest.cs) |
| 旧 Full 值与显式 1000 DIP | `c6623ea5` 由 [CornerShape](../src/Material3Expressive/Foundation/Interaction/CornerShape.cs) 统一解释旧值。保留普通 50%、分裂按钮外角 100% 和显式绝对长度。15 项形状、5 项时钟检查通过。表盘键盘与调用共 35 个双端样本在原阈值内，Avalonia 图片与改前相同。[旧标签模板](../src/Material3Expressive/Components/TimePicker/INTERNALS.md#表盘与时段的圆形轮廓本轮授权) |
| 动画的完成帧与倍率来源 | `6517243a` 按两份固定 `SuspendAnimation.kt` 保留完成帧与接续起点的同一时间戳。半速样例理论 140ms 到达，实测下一帧 165ms 完成，接续也从 165ms 开始。6 项通过。更正[根作用域倍率的读取时机](../modules/ComposeAnimation/docs/usage/runtime/overview.md)。 |
| 重复动画的末端速度与快进 | `004a9ea7` 修复 `GetEndVelocity()` 叠加快进偏移溢出、反向映射与有限总时长取整误差。5 项先失败，修后 21 项通过，保留首轮速度与方向规则。[刻度和总时长](../modules/ComposeAnimation/docs/usage/runtime/animation-specs.md) |
| 过渡续播和极端倍率 | `45f8d928` 将帧时刻和已播放位置分开保存。修前 50ms 续播退回零，正倍率相乘可变成零或无穷大。6 项先失败，修后计时 23 项、交接 14 项通过，部分重合。明确零才关闭动效，超出可表示时间的无限重复停留在最后可表示的相位。[倍率边界和兼容](../modules/ComposeAnimation/docs/usage/animation-scope.md) |
| 位图裁剪和自定义图片更新 | `71c10906` 以图像物理像素处理裁剪，订阅可观察图片的内容及尺寸变化。原先 192 DPI 裁剪出现白块，换裁剪后仍沿用旧尺寸。4 项先失败，修复后 18 项通过。6 个双端场景 14 帧全等。另一切换浮动按钮 9 帧中的 4 帧保持既有即时更新差异，两端所有图片都与上次结果逐字节相同。[图片实现及迁移](../src/Material3Expressive/Components/Icon/README.md) |
| 数字输入与原生步进策略 | `f1981e29` 的 `PART_Spinner` 即使脱离图标槽也跟随编辑器，原生实现判断设备方向导航、允许步进及方向边界，已处理的图标滚轮不重复修改值。6 项先失败。14 项通过，行尾光标前置条件修正后复查 2 项通过。[设备与迁移](../src/Material3Expressive/Components/NumericUpDown/INTERNALS.md) |
| 原生选择器行列尺寸 | `2c2cb508` 清除五个令牌在属性默认值和网格字符串中的重复数值，挂载前、清除恢复、动态密度与原生确认 8 项通过。[原生模板](../src/Material3Expressive/Components/DateTimePicker/INTERNALS.md) |
| 组件索引与历史路径 | `2d1a081c` 将进度和差异归还组件契约，移除三项过期结论。`CatalogRegistryTests.Component_index_links_each_component_to_its_own_guide_and_contract_once` 在旧索引失败，补齐后 66 个组件均可定位。`620ae076` 修复动画迁移、源码和滚动说明等路径，已移除的探针保留历史出处。静态复查 205 份 Markdown 的 2302 个相对路径与 505 个片段。 |
| 窗口缩放与点光源 | `3c9a2500` 窗口变宽时固定尺寸表面不再保留过期光源。初测同一点灰度为 249，重录为 242，修后两条路径相同，7 项通过。[依据](../src/Material3Expressive/Components/Surface/INTERNALS.md) |
| 阴影离开后残影 | `09325da6` 以设备投影与变换计算局部重绘边界。高窗和两种缩放时机原先留下 238 或 252，修后撤销阴影均恢复白色。绘制 7 项、模块 7 项、变换和解绑 6 项通过。6 个双端场景 19 帧均在原容差内，Snackbar 两端各 14 张图与前一次边界修复结果逐字节相同。[决定 20](DECISIONS.md#20-阴影坐标接入与固定原生曲线分支) |
| Windows OpenGL 阴影 | 在 `2b8453ee` 复核 `09325da6`，固定 Skiko 和 Avalonia 的真实 GPU 绘制操作分别在 RX 7800 XT 的 WGL 离屏画布读取 BGRA。普通、圆角、两种圆、非均匀缩放、曲线、多轮廓与旋转的 8 对数据逐字节相同。独立进程复跑，16 份读数均与首轮相同。[平台范围](../modules/MaterialSkiaShadow/README.md#validation-boundary) |

### 分栏、邮件示例与布局等待

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 按窗格坐标避让系统栏及键盘 | `e3548a21` 为[窗格边距标尺](../src/Material3Expressive/Components/PaneScaffold/README.md)增加两个独立选项。共用一次窗口观察，支持局部覆盖和换窗。定向 5 项通过，单栏 LTR、双栏 RTL 双端共 14 步相同。展示页 Release 编译无警告。系统真实输入见文末。 |
| Reply 已选状态与抽屉高度 | `08017242` 删除第二份选择记录，由邮件驱动汇总。移除强制总高度，留出窗口安全区。旧版直接变更已选状态不会更新汇总，抽屉上缘在 2 而非 22。两项先失败，修复后通过。[示例及锁定版本](../examples/Reply/README.md) |
| 共享过渡的保留状态 | `e616f686` 在没有普通准备租约时，手动定位仍会撤销共享会话的保留状态。统一定位和释放清理。旧版定位后 `IsActive` 仍为真，修复后定位及端点释放 10 项通过。[状态测试](../modules/ComposeAnimation/ComposeAnimation.Test/TransitionPreparationTest.cs) |
| 隐藏祖先与测量等待 | `c6e3a3af` 的[布局等待](../modules/ComposeAnimation/docs/usage/runtime/transitions.md#只等待测量时的帧请求本轮授权)保留首测和退出内容，不再反复请求没有工作可做的帧。Reply 点击后卡在 MouseUp 的 Headless 队列，采样定位到时钟和过渡。首测和退出各按正常和零时长复现，4 项原来总有 1 个请求，修后 17 项通过。重新显示、公开准备接口与兄弟通道仍正常。 |
| Reply 停靠搜索 | `aad9c003` 按固定示例的前缀规则独立显示结果，查询不影响收件箱或选择。模型及键鼠两项通过，切回默认时钟后单独复查点击、空结果提示、快捷键与收起。见[迁移](../examples/Reply/README.md#本轮授权的搜索迁移)。 |

### 延迟通道、显隐裁剪与遮罩

| 项目 | 依据、变更及定向验证 |
| --- | --- |
| 子树完成与边界时长 | `e045705c` 提交整棵定位树，修复父级已到终点而子级仍在场的两项失败，定位与收尾 13 项通过。`9f6ab0c1` 修复延迟叠加超出 TimeSpan 的溢出，先失败，修复后含边界及旧速度的 38 项通过。见[过渡](../modules/ComposeAnimation/docs/usage/runtime/transitions.md)。 |
| 显隐和内容切换的视口 | `764f890a` 修复原生模板默认裁剪截断平移、遮盖尺寸动画 Clip=false 的问题。两项先失败，32 项通过。搜索下拉 18 步通过原阈值，日期模式 4 步相同。依赖宿主边界的应用按[显隐](../modules/ComposeAnimation/docs/usage/components/animated-visibility.md)和[内容切换](../modules/ComposeAnimation/docs/usage/components/animated-content.md)显式设置裁剪。 |
| 保留旧起点并按完整时长定位 | `3d35526b` 让活动通道在同一布局共用注册时刻，换向后按顺序交回。修正补间舍入与[窗格首测](../src/Material3Expressive/Components/PaneScaffold/INTERNALS.md)。定向 38、32、7 项通过，组间有重叠。中断和中栏共 28 帧全等，浮层 14 帧通过原阈值，浮动工具栏 17 步相同。列表详情双栏取消的原有六帧差异不变。三个 `visibility-seek` 自检稳定，45 张图逐像素相同。比较器仍报告固定端已完成却回跳到起点的 5 个读数，依据见[显隐内部说明](../modules/ComposeAnimation/ComposeAnimation.Avalonia/AnimatedVisibility/INTERNALS.md)。 |
| 局部和父布局遮罩 | `2f13681a` 接入 UnveilIn、VeilOut、内容槽及动效展示。接线前可检出 28 张缺失画面。接线后 11 项定向测试通过，`visibility-veil` 四个双端自检稳定，52 帧全等，4 帧受宿主居中取整影响偏 1 物理像素，均通过原标准。展示项目编译和动作发现通过，未启动桌面。 |
| 手势速度的权威来源 | `b5bda045` 将 LSQ2 估计器下沉到动画运行时，迁移所有原指针调用方，避免两个方向的项目依赖。用锁定 Core 的 `VelocityTracker1D(false, Lsq2)` 对照 10 组速度的 Float 位值。运行时 10 项和组件手势 10 项通过，详见[决定](DECISIONS.md)。 |
| 空闲采样和延迟取消 | `220242f1` 纠正首个活动帧和空闲取消后首次合成的顺序。原来复现两处起点错位，追加立即确认用例暴露 0.6 对 0.8，修后定向 11 项通过。见[运行时](../modules/ComposeAnimation/docs/usage/runtime/transitions.md)。 |
| 交还手动变换 | `300636f6` 为[显隐](../modules/ComposeAnimation/docs/usage/components/animated-visibility.md#用手势预览显隐)接入五种手动效果、预览和交接速度。初次缺少手势的 85 帧有 61 帧不同。修后定向 11 项通过，`visibility-transform` 七组双端自检稳定，137 帧逐像素相同。移动中开始拖动时采用[实测桌面取样顺序](../modules/ComposeAnimation/ComposeAnimation.Avalonia/AnimatedVisibility/INTERNALS.md)，不外推 Android 帧循环。 |
| 可空内容键及预览 | `1c8a141a` 修复空键误开第二个槽位并清除未读字段，定向 6 项通过。`7f6e1b36` 接入挂起页测量、替换和取消，按页面保留退出方向。四项预览和两项改向先失败，修后 14 项通过。日期内容已固定设置模式标签。旧空键回退见[内容键](../modules/ComposeAnimation/docs/usage/components/animated-content.md)。 |
| 内容页交接与退出恢复 | `6a088b21` 分别采样两侧手势，修正预览确认后容器仍为 48 而非 88、重叠区多一帧旧顺序的问题。`dcafe4f6` 释放旧呈现并保留前页退出效果，按[决定 61](DECISIONS.md#61-共享过渡状态的提交本轮授权)帧末读取挂起状态，交接上次摆放值。先复现错误状态、位置和速度，修后 24 项定向测试通过，`content-transform` 五组双端自检稳定，120 帧像素及读数全等。显隐中断两组另查 52 帧全等。[使用与回退](../modules/ComposeAnimation/docs/usage/components/animated-content.md#预览下一页) |
| 共享端点与页面作用域 | `95efc96c` 修正 `AnimatedContent` 页内漏配、被外层显隐接管、重新连接时旧父级已销毁。3 个页面场景及生命周期问题先失败，修后 13 项通过。`c2e42b3f` 删除反射工厂，定位中错误挂载与公开工厂直接抛出相同异常。原先多包一层 `TargetInvocationException`，修后含原有会话、超时与注册共 17 项通过。见[接入与迁移](../modules/ComposeAnimation/docs/usage/components/shared-transition.md#端点与注册时机)。 |
| 共享预览、取消及反向中断 | `2c02e4f3` 复现并修正预览空白、子动效抢走原点、取消错误淡化和目标页仍在移动时过早交接。13 项通过。`fd7c2218` 按固定版 `DeferredSharedElementTest` 给速度采样接入测试时钟，消除原始轨迹浮点波动，保留弹簧和所有读数。`shared-preview` 五组自检稳定，111/120 帧全等，3 组静止页的第 5、6、7 帧有意响应显式刷新，固定 Core 等到松手才更新 8 DIP。见[依据与回退](../modules/ComposeAnimation/docs/usage/components/shared-transition.md#手势预览与交接)。 |
| 逻辑对齐与共享边界缩放 | `498f4343` 收回散在五个文件的 13 处显隐动效依赖，保留连续位置与物理取整，7 项通过。`be19b639` 按上游 `SkipToLookaheadSizeNode` 接入七种策略和分组透明度，11 项通过。双端边界淡变原有 7 帧差异消除，剩余 3 帧已计入上项。默认缩放由拉伸调整为等比按宽居中，见[迁移与回退](../modules/ComposeAnimation/docs/usage/components/shared-transition.md#共享内容的缩放迁移)。 |
| 重建列表时保持共享配对 | `b6b1c579` 只保留原有可见来源和运行中的配对。移除一个键不再误取消整批，卸下的目标也不再与下一版模板争用。[生命周期](../modules/ComposeAnimation/docs/usage/components/shared-transition.md#端点与注册时机) 4 项先失败，复查 20 项及分支释放、部分超时 2 项通过。`7eb50cfa` 删除六处静态卡片及反查字典，只保留数据源与一个模板。Headless 的 `shared/list-detail` 回程断言曾失败，修后 23 项断言通过。迁移前后各 5 张截图逐像素相同，另实测三张卡片的标题点击、返回和卸载重挂。 |

### Reply 窗口与交互

| 问题 | 处理与验证 |
| --- | --- |
| Reply 密度与分类导航 | `22584d34` 接入窗口级紧凑布局，双窗实测导航间距 4 → 2 → 4 DIP，另一窗口不变。`07f2d187` 用一份目的地表替代四处复制，三个禁用入口先失败，修后在底栏、导航轨、两种抽屉实测切换与分类搜索。见[本地分类与迁移](../examples/Reply/README.md#本轮授权的导航迁移)。 |
| 详情误删与恢复 | `3ee865fd` 先复现打开 A、勾选 B、点详情归档却删除 B。修正操作范围，分开归档与垃圾箱，含过期提示、撤销、搜索和同一对象按原顺序恢复共 4 项通过。见[迁移](../examples/Reply/README.md#本轮授权的归档与删除迁移)。 |
| 阅读目标与照片 | `556bafc7` 原首封快递正文缺失，阅读视图显示应用更新。修正顺序、去重、时间和跨目录重现。四张照片对照固定版 Git 对象，窄窗点开及 Escape 返回等 4 项通过。[来源及回退](../examples/Reply/README.md#本轮授权的阅读与附件迁移) |
| 样例账户及历史隔离 | `b6cc7b13` 按需创建三个独立邮箱。只清空查询时在第二个身份撤销恢复了上个身份的搜索词。替换整个编辑状态后，身份切换、正常搜索两项通过。详见[本地身份](../examples/Reply/README.md#本轮授权的本地身份切换)。 |
| 写信和两种回复 | `3c8b6721` 用独立编辑状态补齐三种动作。窗口内只创建 Sent 副本，保留各身份的未完成草稿。四种入口的鼠标和焦点、键盘输入与暂存、收件人去重及保存 5 项通过，另验身份隔离。[范围与回退](../examples/Reply/README.md#本轮授权的写信与回复) |
| 文本框模板释放图标 | `f9550231` 从 Reply 的退场错误追到图标槽清空时自写回。原生与附加图标两项原先均失败，断开回调后加上尾部按键、模板尺寸和回退共 5 项通过。[卸载顺序](../src/Material3Expressive/Components/TextField/INTERNALS.md) |
| Reply 分栏、折叠和焦点 | `24d84e2f` 删除独立断点与两套窗格边距规则。先复现返回焦点丢失、平展折痕截短 395 DIP、奇数宽度丢 1 DIP。修后逐帧与零时长返回、模拟折叠和边距、三个宽屏写信入口 6 项通过。实机姿态见[迁移与边界](../examples/Reply/README.md#本轮授权的窗格布局迁移)。 |

### 复合内容的文字基线

| 问题 | 处理与验证 |
| --- | --- |
| 自定义容器、重排与空锚点 | `1b0f73ed` 按实际放置坐标合并，删除 Catalog 手算。5 项先失败，修后连同锚点共 9 项及 Catalog 真实切换通过。4 组双端自检稳定，28/32 帧几何相等且图像通过原阈值。其余 4 帧在清除锚点行后保留有效兄弟行，避免将未指定值变为极负坐标，见[决策 24](DECISIONS.md)。 |
| 两种列表的辅助内容 | `d5b3480e` 与两端 ListItem.kt 一致按所有行判定。先复现一条路径误报 72 DIP，改后含两种列表在 88 / 72 间切换、换行与方向的 6 项通过。 |
| 自定义动作与原生模板 | `4d901dd4` 去掉 Snackbar 对按钮布局的扫描与高度推算，仅读取注册呈现器。两种按钮模板先缺失，改后含点击、文字和依赖约束 14 项通过。 |
| 页签空基线与原生变更 | `4b4e795b` 修正原生和受控页签非文字内容消失。3 项先读到 −2147483593，改后含原生覆盖和实际多行的 11 项通过。[迁移](../src/Material3Expressive/Components/TabRow/README.md) |
| 应用栏的末行与合成 | `ee184737` 测量一次，供排列与合成使用。两种栏旧代码均读到 0，修后读到 29。20 项定向验证通过。相邻三处共验 7 个双端配置，4 帧相同，18 帧通过原容差，`snackbar.dynamic.baseline.false.false` 清空消息基线的 1 帧保持已记录的可点击行为。 |

### 辅助技术、操作与本地化

| 问题 | 处理与验证 |
| --- | --- |
| 丰富提示键盘操作 | `f2975a1c` 保留桌面打开不抢焦点。按 Tab 进入动作，正向退出、反向回锚点，取消或执行后仅恢复仍属于提示的焦点。4 项先失败，修后含换绑、重入、UIA 在挂载前后的时序 11 项以及两种 Catalog 入口通过。3 个原有非交互标记配置共 35 帧双端相同，实际按键见 [TooltipBoxTests](../tests/Material3Expressive.Tests/TooltipBoxTests.cs)。 |
| Surface 语义 | `abd41e4a` 独立静态表面暴露分组，不合并内部控件。旧代码缺少分组。覆盖子树替换、装饰层隐藏、交互、选择和真实窗格共 5 项。 |
| 提示播报 | `1d328ab6` 采用 Core 已提供的译表代替 Skiko 写死的英文，显式名称优先，禁用时不再暴露调用。84 个语言地区的 8 表校验和 4 项英文、简繁中文及挂载回归通过。 |
| 模拟表盘 | `cb6e406e` 把已提交页面映射到选择组，刻度指回当前组。原先无分组，时制变更后旧组清空且新组有 12 个刻度。切页、选择、键盘、本地化与指针 6 项通过。 |
| 桌面编辑菜单 | `aa9a99c0` 沿固定 Desktop UI 的平台入口同步 84 个语言地区，补上普通框全选，安全框仍只有粘贴与全选。5 项先失败，改后编译绑定实际执行、换绑、只读、全选方向、剪贴板与语言共 14 项通过。9 个 Core 表回读一致。[接入](../src/Material3Expressive/Components/TextField/README.md) |
| 步进、通知和折叠命令 | `2225bdb2` 溢出入口原提示被短标签覆盖。现在单一标签同时提供提示和播报，两个步进模板共享名称。4 项先失败，改后名称、覆盖及点击等 9 项通过。 |
| 原生日期时间 | `3b8bffd2` 独立维护模板的 25 个标签。中文与法语先读到英文。清空后恢复默认词、确认取消、时间步进、日历等 9 项通过。[迁移](../src/Material3Expressive/Components/DateTimePicker/README.md) |
| 文件选择器与滚动条 | `5f59f011` 保留全部 26 个字符串键。翻页按钮和菜单统一，局部覆盖可撤销。3 项先复现，改后含 RTL、换向、带花括号文件名、临时目录覆盖确认与资源检索 21 项通过。7 张本地表的新增完整性检查与 4 项界面语言检查通过。每张本地表包含 24 个语言地区，词义未逐语言母语审校。[来源与维护](ARCHITECTURE.md#桌面翻译) |

### 数值边界与主题解析

| 问题 | 处理与验证 |
| --- | --- |
| 阴影录制与回放 | `16a6a205` 记录前按设备像素校验边界，回放保留原始透明度。8 项先失败，修后 18 项不同的契约检查与 8 项窗口栅格检查通过。RX 7800 XT 上另验 8 种离屏回放，与固定 Skiko 的 BGRA 逐字节相同。[过大视口的异常迁移](../modules/MaterialSkiaShadow/README.md#recording-and-numeric-inputs) |
| 多层别名的文字偏好 | `f7942691` 修正组件样式别名多消耗一层派生深度的问题。实际按钮原为 16 DIP，修后跟随偏好变为 21、28、14 DIP，与直接读样式一致。含原有循环、超限断言共 10 项通过。[来源和回退](DECISIONS.md#79-令牌别名与派生深度本轮授权) |
| 弹簧输入与采样 | `ed97d518` 在两个精度下验证构造、赋值、各维阈值，求值时只读取本次目标。7 项先失败，28 项含固定 Core 数值通过。保留无阻尼和未指定阈值。[迁移](../modules/ComposeAnimation/docs/usage/runtime/animation-specs.md) |
| 主题失效和恢复 | `718b7329` 弹簧与派生透明度在消费侧拒绝无效值，11 项先失败。按[首次无规格时显示所选形状](../src/Material3Expressive/Components/Surface/MaterialSurface.cs)修正本轮新增用例中的假设，26 项不同用例通过，覆盖实时恢复和松手动画。[决定 80](DECISIONS.md#80-弹簧参数与透明度失效本轮授权) |
| 组件直接接收规格与跨窗口共享 | `f1c6bcb1` 用一处规则替代 27 个文件的参数检查。两个 Headless 窗口共享导轨，原先第二个窗口会捕获错误的本地规格。现在保留目标，配置恢复后能再次收起。25 项通过，含导航、工具栏、边框、滚动数字和面板反向动画。[边界](../src/Material3Expressive/Components/WideNavigationRail/README.md#使用边界) |

### 预布局与独立预测

| 问题 | 处理与验证 |
| --- | --- |
| 约束缓存与原生重测 | `ac156529` 保留完整请求。相同最大尺寸下第二次测量原来缩为 30×20，修后保留 100×80，失效的原生桥也能暴露。2 项先失败，改后含切换原生测量等 16 项通过。[重测与切回](../modules/ComposeAnimation/docs/usage/advanced/custom-lookahead-containers.md#重测与切回原生布局本轮授权) |
| 尺寸、位置与滚动容器 | `8f2d7117` 统一预布局和实排的 Padding、最小约束和滚动范围。7 项先失败，含物理方向与嵌套的 16 项通过。[使用](../modules/ComposeAnimation/docs/usage/components/animated-bounds.md#预布局内边距本轮授权) |
| AnimatedContentSize | `e398e4aa` 默认模板把边框、内边距及非拉伸对齐计入目标，保留内容的半 DIP 精度。4 项先失败，含原 139.5 DIP 回归等 10 项通过。[装饰与自定义模板](../modules/ComposeAnimation/docs/usage/components/animated-content-size.md#在预布局中使用装饰本轮授权) |
| 混合样式与嵌入控件 | `7f27d25f`、`3a19055b` 与原生 TextBlock 实排对照，3 项和 4 项分别先失败，修改后分别通过 11 项与 12 项。用实时增删、换行和几何断言替换原来的拒绝 Run 断言。覆盖双向文字、独立预测基线、显式原生边界。Avalonia 升级时复核内部文本入口。[约束与迁移](../modules/ComposeAnimation/docs/usage/components/animated-bounds.md#富文本目标测量本轮授权) |
| 示例与测试入口 | `af5b1e9a` 删除 8 个测试宿主的空递归和无用参数，13 项通过。`c0e95bc9` 在 [Catalog](../modules/ComposeAnimation/Catalog/README.md) 接入实际尺寸、内边距、Run 和行内标记，两条操作从 12 项断言扩为 14 项并通过，另核对起始、重排与换栏中途截图。 |

### 样式投影和插值

| 问题 | 处理与验证 |
| --- | --- |
| 字段传播 | `72770e26` 由样式投影表决定标签刷新。XAML 注册时同时给出对应转换，删除名称列表与字符串分派。全字段检查在旧实现先通过，改后含编译绑定、继承、撤销及标签共 19 项通过。 |
| 文字装饰 | `b397a5a5` 接入普通文字、Run 和输入框标签，端点在 0.5 切换。只给记录加字段时 6 项失败，接通后以实际塑形的文字核对装饰，含下划线像素共 8 项通过。[装饰线](../src/Material3Expressive/Foundation/Typography/README.md#文字装饰本轮授权) |
| Oklab 混色 | `e15447a9` 统一双行顶栏、合成滚动参与者及 Toggle FAB。固定桌面制品的 6 个读数中原有 3 个透明度相差一级。改后含三种密度下顶栏普通、合成及切回逐帧像素对照共 32 项通过。[依据及影响](DECISIONS.md#按进度混色本轮授权) |
| 浮点与字重 | `1a1567ef` 按固定 MathHelpersKt 的实际位模式和字重偏移修正 5 项失败，改后含浮动按钮、标签、工具栏、导航与搜索共 27 项通过。`50807631` 复用同一运算，合并轮播的两套有界映射，轮播、滑块、波纹、圆角和复选框 19 项通过。[外推及整数规则](DECISIONS.md#长度和整数插值本轮授权) |
| 平台文字选项 | `04a947c3` 经原生外层和呈现器分别试验，接入可撤销的 TextOptions。编译 XAML、原生覆盖保留、标签与像素共 12 项通过，普通段落、原生行高、三行编辑器、隐藏密码逐帧对照原生值且布局对象不变。桌面字体合成与几何变换没有对应绘制行为，不提供空开关。[接入与范围](../src/Material3Expressive/Foundation/Typography/README.md#栅格化选项本轮授权) |
| 字形阴影 | `7fcd8fa6` 接入显示段落和编辑器，先用固定 Skiko 证明零偏移规则与图层顺序。2 倍下 0.25 DIP 从 595 个像素恢复到参考 870 个，1 和 2 倍的八个模糊遮罩 SHA-256 完全一致。两组硬阴影外框与数量相同，灰度差异保留。含密码、裁剪、行内控件及即时画布共 27 项通过。[后端范围与迁移](../src/Material3Expressive/Components/Text/INTERNALS.md#字形阴影本轮授权) |

### Catalog 首页、窗口与诊断

| 问题 | 处理与验证 |
| --- | --- |
| 悬停源的归属 | `166209f1` 参照两端 Hoverable.kt 修正原先只收开始事件的断言，换源与卸载先失败。修后 3 项通过。`998701c0` 拆开选择和悬浮按钮，保留原开始对象，单独移除、重挂与主窗口 6 项通过。 |
| 窗口名单与启动参数 | `c278c866` 三个底部面板原先只有启动参数，3 项先失败。47 个全局入口从 [DemoWindows](../src/Material3Expressive.Catalog/DemoWindows.cs) 生成，核对 25 个参数与工厂优先级，主窗、独立入口及重复打开 10 项通过。按钮改按标题排列，复选框的路径效果留在所属示例。 |
| 文案与选择 | `20b6ea82` 文案短长和宽度更改共同驱动三种试排，1 项通过。`fa29a859` 初始勾号与原有图标 4 项先失败，交给局部选中样式处理，含分段单选、多选和键盘共 6 项通过。 |
| 窗口生命周期 | `cd88d61a` 单独卸载后 Snackbar 旧请求仍等待。取消当前和排队消息，重挂后显示新消息。含位置与独立导航 3 项通过。`8c1b44ea` 滑块恢复不跨实例、嵌套弹层先关内层、徽标与辅助名称同步 3 项通过。 |
| 布局诊断 | `eafd87e1` 旧状态误通知先抛错。换绑后解除订阅，共享状态逐栏记录。显式参数及 4 份 JSONL 内容共 3 项通过。`b54bdba7` 派生栏与派生项先抛错，改按声明类型读取。4 项通过，字段耦合留在[显式诊断工具](../src/Material3Expressive/Components/WideNavigationRail/INTERNALS.md#跟踪诊断入口)。 |
| 主窗组装 | `531fba15` 归组前后 55 组 XAML 元素的结构和属性相同，导航顺序调整见[演示应用](../src/Material3Expressive.Catalog/README.md)。主窗交互和高度绑定 4 项通过。`bd4e7c66` 跨内外栏的事件保留在主窗，不再从 Tag 和另一栏的项推断目标。2 项通过。 |

### 原生页签位置与转场

| 问题 | 处理与验证 |
| --- | --- |
| TabControl 声明方位与实际不符 | `60185409` 原方位 7 项有 6 项失败，按原生 12.1.5 换边和换列，保留同一对页面呈现器，侧栏断开横向滚动。修复后方向与选择 19 项、换边与滚动 3 项、Legacy 与自定义 9 项通过，组间有重叠。`3b9e5439` 实际运行 Catalog 窗口换边通过。[用法与回退](../src/Material3Expressive/Components/TabRow/README.md) |
| 实际页面切换 | `ce33782d` 原生 PageSlide 横向和纵向两项在 Windows Headless 读取半程两页及打断后的像素，验证旧页离树。系统桌面合成另验。 |
| 单项模板和反向选择 | `67f56f9f` 单项覆盖先失败，复用 TabbedPage 的模板来源，22 项通过。双端随后发现滚动中反向选择多画 24 DIP 短线，本地 RTL 重复捕获也有差别。`ee6c3c55` 由标签头独占单项显示条件，17 项通过。横栏两种入口、现代与旧版共 7 例 69 样本双端逐项相同，两端重复捕获稳定。侧栏由 Avalonia 提供，无固定横栏对应项。[依据](../src/Material3Expressive/Components/TabRow/INTERNALS.md#原生标签方位本轮授权) |

### 物理视口缩放与边界

| 问题 | 处理与验证 |
| --- | --- |
| 栏目接入后无法缩放，松手丢失捏合速度 | `ed2f872f` 原目标 2 实际 1。参与者可显式接收缩放，合成线程提供实际高度，释放时先采样缩放速度。10 项缩放和 7 项释放回归通过。`d5a19424` 去掉 AppBar 的冗余高度副本，8 项通过，包括 1200 到 2400 的实测、视口变化与滚轮。`4f83f639` 下拉刷新、面板和工具栏共用视口，6 项通过。[决定 18](DECISIONS.md#18-普通物理滚动与-appbar-的合成接入) |
| 模板前后目标不同，初值和范围分散 | `fb0a5a02` 5 项目标和 1 项收紧范围先失败，修后 10 项与 4 项通过。`f1c05bfd` 客户端 0 倍、合成端 1 倍和非法直写问题原有两项失败，追踪器、捏合、动画及惯性 17 项通过。[范围、迁移和回退](../modules/SmoothScroll.Avalonia/README.md#缩放范围本轮授权) |
| 独立呈现器缺少校验，跟踪器惯性读数失真 | `9ecf3abb` 4 组运动参数及一个锚点先失败，复用注册规则，原有属性标识保留。12 项模块、3 项 Material 模板与输入通过。`9a9663ad` 首帧从 120 降至 114 但客户端衰减率为 0，另有非法数值进队。16 项通过。[迁移](../modules/SmoothScroll.Avalonia/README.md#运动参数和触摸回弹本轮授权) |
| 非默认弹性、长帧和取消 | `8ebc2b06` 重算边界让触点位移减半或翻倍，6 项通过。`09f23803` 低帧率或高倍率回弹越界，极大有限值产生 NaN。用临界阻尼解析解核准过大步长，7 项通过。`e0435276` 取消与运行中关闭弹性原先都滞留在边界外，两侧反向拖动与中断 13 项通过。 |
| 栏目与正文的越界联动 | `5e48da4a` 仅在前置、正文和后置都处理后拉伸，反向先收回。19 项位移、8 项释放、11 项范围和 1 项跨边界回归通过，各组有重叠。`f0c3ea69` 保持固定 Core 桌面的默认关闭，主视口显式开启。1x、2x 像素与原始触摸 10 项，外观变更打断拉伸先失败后含开关 8 项通过。`354090e8` Catalog 实际 Ctrl 滚轮在两种惯性设置下均能放大并恢复。物理设备仍需另验。[用法](../src/Material3Expressive/Components/AppBar/README.md#验证边界) |

### 采集依据、首次输入与时段选择

| 问题 | 证据与处理 |
| --- | --- |
| 文档链接在 Windows 可用，检出后失效 | `f20c68c4` 的 [CI 检查](../scripts/Test-DocumentationLinks.ps1) 按 Git 记录核对本地路径和大小写，修正宽导轨指向测试工程的链接。正反样本覆盖大小写错、丢失和带编码路径。当次 2487 个目标通过。 |
| 动画层读数和指针类型分散在用例 | `5c4ba706` 让 18 处观测共用固定 GraphicsLayer 入口，3 例旧值 360 项、31 张图不变。`fff21e0e` 被动读取按钮已提交的层，5 例每端旧值 673 项、60 张图不变。`062460d6` 复用时段坐标与动效读数，原 PM 143 项、13 张图不变。`30e1c9f3` 将鼠标与无按键触摸共用的时间、坐标、调度与记录收回两端宿主，3 条旧路径每端 648 项、35 张图不变。 |
| 鼠标首按和模板替换引发的悬停 | `0875bdbc`、`7b1acddc`、`e9c7b7ac` 分开无历史坐标、已有坐标跳入和移入按下。`6cee9f66` 按固定 Core 的移动、布局、释放顺序重判。输入框同步失焦重排仍会提前 16ms，`692a44cd` 改到首帧检查，之后重排不多等一帧。15 项定向通过，5 例 64 帧无图超差。保留 4 个即时选中值差异。[迁移](DECISIONS.md#首次鼠标按下的悬停顺序本轮授权) |
| 时段的选中色、字重与堆叠次序 | `97124941` 在表盘、输入和滚动三种形态复现松开时提前变色，统一在下一帧呈现。原生 IsChecked 和辅助技术仍立即报告。8 项和 9 项定向通过，独立 ToggleButton 继续使用自己的选中状态。[时段选择](../src/Material3Expressive/Components/TimePicker/INTERNALS.md) |
| 先点或拖动，35ms 时已松手，第二个小时被写成分钟 | `e71a979b`、`fb13797f` 将窗口模式提交和表盘是否自动推进的判断对齐。两条测试从 3:30 或 4:30 恢复到 6:00，分别核对快速手势、常规手势与触摸探索。3 例 40 张图同端重复稳定，双端在原容差内。 |
| 无按键触摸误切换模式，按钮聚焦迟到 | `4129ffd7` 按桌面 Clickable 先聚焦再按下，保留当前模式。直接触摸与先点鼠标再触摸的按钮焦点层分别为 0.10 和 0，直接触摸表盘留在小时。改前三项失败，修后含取消、重入与不可聚焦的定向检查通过。合并前述失焦重排修正后，7 例 83 帧同端均稳定，双端保留 6 帧同步值和 2 帧原生失焦光标。非硬件触摸结论。[平台依据](DECISIONS.md#桌面单指触摸的焦点和输入模式本轮授权) |

### 应用栏阈值与日期键盘

| 问题 | 证据与处理 |
| --- | --- |
| 双行标题刚出现时丢掉很淡的文字 | `5c7eaad3` 复现 Avalonia 对极小有效透明度的剔除，3 组先失败。原图有 4 组各 32000 个像素相差一级。统一容器色与标题计算，只在剔除区间投影到 Skia 的八位透明度。249-title-projection 6 项、相邻状态 41 帧通过，6 个明暗交界场景的整图和重复采集均相同。 |
| 折叠比例在边界两边作出相反决定 | `a4d6c4a6` 原 7 项失败，按固定浮点运算顺序判定顶栏、底栏和搜索栏的 1% 与 50% 边界。27 项通过，双端 44 帧相同，搜索栏拉伸 11 帧在原容差内。搜索栏继续使用衰减前的折叠比例。 |
| 月份回收后仍收到选择和格式变更 | `a8dddf23` 单日、范围各保留一个已移出按钮，原先均随新月份改名。删除弱引用列表，直接使用当前月份条或范围列表保留的页面。格式化、选择、共享状态与范围导航 8 项通过。 |
| 移焦后日历仍响应 Enter，遇到整月禁选失焦 | `396271bd` 观察固定 Core 的实际确认结果。`6eb4dc5c` 区分完成与取消、移焦和视图替换，跨空月查找相邻有效日期，查到边界则按顺序离开。原 9 项失败，补测禁选整年和回调次数后 18 项通过。`0131a17b` 固定新场景的字体与地区，14 组 70 帧重复稳定，焦点与选择一致。8 帧的月份标题有意匹配可选日，保留像素差异。[选择与回退](../src/Material3Expressive/Components/DatePicker/README.md#跨月键盘导航) |
| 参考用例恢复语言时丢失格式和界面地区 | `19ebfd07` 迁移 21 个文件。旧代码把日语界面和法国格式还原成美式英语。独立检查嵌套、动态切换、抛错恢复通过。四组既有中英阿场景的 636 个读数和 9 张整图保持不变。[用例约定](../tests/VisualParity/AUTHORING.md) |
| 月份菜单箭头不跟随日期选择器的内容色 | `8b9df31c` 对照固定 YearPickerMenuButton，去掉箭头和反馈上的固定灰色。257-bounds-tint-before 复现，257-ambient-carousel 的 4 项日期回归通过。改为绿色后文本和翻页箭头仍使用独立的橙色导航角色。默认裸根与已提供主题的宿主分开看。 |
| 从禁选月连续前进时无界查找 | `01e8e988` 直接观察固定 Core 的焦点管理器。二月出发，移到三月后最多再查两个月，三至五月都不可用时不跳到六月。`af746706` 把轮播的物理方向和查找限制移到 [共享输入能力](../src/Material3Expressive/Foundation/Input/README.md)，9 项轮播回归通过。`41067785` 修订上面的跨空月处理，先复现误跳，修后 13 项日期检查通过。两组 10 帧焦点和确认结果相同，整月标题差异同上。 |
| 年份查找固定按三列跳转 | `01e8e988` 的 Core 读数表明末列 2040 下移时，下一行先出现的 2041 已能接收焦点，连续禁用两项才到 2043。宽网格有可见候选时按实际矩形选取。`e24c79b6` 以共享规则替代逐按钮处理，先复现 8 项，再按证据修订原末列断言。17 项通过，9 组 51 帧年份焦点相同。桌面物理键绑定和焦点查找分开验证。 |
| 年份跨行定位最后偏移 1 DIP | `48a723f3` 将新行进入时的偏移定位到第七帧，固定参考 y 为 250，本地 249.25。`02d91092` 恢复测量中丢弃首行后的重测标志，14 项通过。260-positions 的 88 个样本、5817 个非图像读数相同，26 张年份图仍有像素差异。范围焦点与改宽共 46 帧相同。 |

### 抽屉焦点与编辑器的显示边界

| 问题 | 证据与处理 |
| --- | --- |
| 打开动画停稳后少了一帧键盘反馈 | `53762898` 在原有观测上增加焦点、状态层和超调期间的实际变换，4 组 84 帧重复采集稳定。自定义弹簧开到 528 ms 时焦点晚到一帧，576 ms 状态层仅有一半透明度。两种抽屉各有 200913 个像素不同。`960e1006` 在落定帧提交焦点。2 项先失败，262-settle-end 17 项通过，改宽 58 帧相同，立即打开和反向重开保持原容差。 |
| 欠阻尼抽屉的边缘拉伸和内容等比 | 261-drawer-probe 在左右方向都观测到 304 ms 偏移 98.67263，外层约 1.27409 倍、内层约 0.784873 倍，内容仍宽 360。26 张整图在原容差内。保留局部转根坐标时的浮点尾差。 |
| 重设抽屉形状后按回车仍能触发却看不到焦点 | `3b107bec` 6 组 54 帧稳定。固定 Core 在形状重置后失焦，回车触发 0 次。本地仍有键盘焦点，原来只清掉指示。`f5387f7d` 按本轮授权保留桌面焦点、状态层和焦点环，回车仅一次。2 项先失败，264-focused-feedback 8 项通过，264-shape-hover 复查四种形状切换。 |
| 安全输入的选区变化与末字符揭示 | `a4871d02` 用合成文字比对显示串、选区、光标与删除。`8f22f85b` 用户移动选区结束揭示，是否注册应用过滤器不再改变行为。程序设置选区保留原倒计时。266-change-before 有 4 项失败，修后 8 项通过。前置代理对和程序替换的保护决定仍有效。 |
| 遮蔽字符与输入字母形成连字时 Delete 多删 | `bce47a5e` 在可见字符串上求字素，再用显示偏移表定位原文。原先 ABi 在偏移 1 删除只剩 A，f😀B 在开头删除只剩 B。现在分别保留 Ai、😀B。4 项先失败，267-masked-boundaries 15 项、267-caret-hit 8 项通过，含过滤、原生输入和撤销。6 组 39 次双端读数一致。 |
| 安全输入裁剪到装饰最小槽而非可见首行 | `3d3cbdc8` 分别读取段落、布局和真实裁剪层。四倍缩放下阿拉伯文遮蔽的自然高度 85 px，布局高度 84 px。原先视口高 96 px，底缘最大通道差 233。`8eed1874` 由呈现器测量、视口对齐，保留外部槽高和原生多行滚动。状态式与安全设置共用行限制。269-measured-fit 32 项通过。269-measured-pair 39 帧读数一致、图像在原容差内，普通和日期相关 16 张整图未变，时间输入 4 个字体声明依旧不可比。 |
| 初始打开的抽屉在首帧前漏掉 Enter | `f89fcd63` 复现四组挂载后尚未聚焦。`1804e706` 在 Loaded 移焦，运行中仍按帧提交，跳过禁用项，不会在用户改选后抢回焦点。271-drawer-key 2 项先失败、修复后 13 项通过。挂载和首帧共 8 个样本相同，普通打开 194 个读数和 11 张整图与 262 批本地结果相同，3 帧双端根坐标尾差仍报告。 |

### 轮廓与自动化边界

| 问题 | 证据与处理 |
| --- | --- |
| 切换按钮在动画中更改约束、混用超大逻辑角和百分比 | `a4bfed37` 在选中动画内两次改短边。272-toggle-through 两个方向 46 帧重复稳定，34 帧读数相同且图像符合原标准。12 个突变当帧保留同步原生属性与下一帧重组的差异。272-toggle-resize 的填充及抬升型 64 ms 悬停高度相同，旧尾差未复现。 |
| 合法的角半径越过零后伸出轮廓 | Core 在 144 ms 抛错，本地两种轮廓均得到 −1.521 DIP。`524eb562` 共用同侧两角的归一化，只限制轮廓。2 项先失败，273-fit-surfaces 29 项通过。修复前后 598 个读数和 46 张图相同，切角与混合形状另 18 帧在原容差内。[负半径复现和授权差异](../src/Material3Expressive/Components/ToggleButton/INTERNALS.md#一致性边界) |
| 范围滑块焦点环是否计入可读边界 | `8e9f6b36` 直接比较固定 Core 的 SemanticsNode 和实际 AutomationPeer，274-slider-bounds 与 274-tight 共 60 帧 120 个端点框相同。保留核心高度，环本身不扩展边界。 |
| 范围滑块与线形进度条在分数缩放下的可读边界 | `6aeb3224` 复用固定两仓的单侧物理像素取整规则，125% 两侧合计由 25 变为 26 px。4 项先失败，275-axis-bounds 13 项通过。紧约束与 RTL 20 帧回归在原容差内。原生节点和圆形进度不变。 |
| 浮层切角和圆角的边缘偏深 | `a4ce10f3` 用固定 AndroidX 的阴影和内容修饰符在真实桌面 Scaffold 槽单独对照。276-pane-outline 10 帧原已在容差内，原始通道差仍达 60。`cbefeb4c` 在浮层内部再次使用相同轮廓，保留普通 Surface 规则。277-pane-events 8 项通过，左右方向圆角图完全相同，其余最大差 1。固定 Core 没有 AnimatedPane 形状参数，运动中的自定义形状图像仍无同等参考。 |

### 物理视口的手势与宿主接管

| 问题 | 证据与处理 |
| --- | --- |
| 搜索栏首次 24 DIP 拖动漏掉 6 DIP | `0649cb16` 把三处临时阈值合到共享视口。首次移动、已有设置、多参与者和断开等 18 项通过。 |
| 同步松手慢一帧，父级收到预先取整的位移 | `2fc9be1e` 区分当次输入和 pre-fling 等动画后的首帧。仅正文按物理像素累计。引擎 16 项、协调器与消费者 9 项。`pull-refresh-host` 自由与反向 30 帧相同。 |
| 搜索栏落点相同但内容累计量差 0.00061 DIP | `7850d49d` 用原始窗口坐标和 Runtime 的 Float LSQ2，取消原生的最低速度放大。引擎 11 项通过。`search-app-bar-scroll.touch.{fling,reverse}` 重复稳定，58 个采样点滚动读数相同，整图在原标准内。 |
| 搜索短拖超出 20 轮渲染，自定义吸附不能连接 | `eae64ea2` 窗口时钟接手 post-fling，3 个参与者复用速度换算。17 项通过。`touch.{snap,tween}` 默认弹簧与线性吸附 58 帧稳定且达标。未延长渲染上限。 |
| 手动分发与物理连接重复处理 | `21a7081c` 将 `NestedScrollEnabled` 延伸到物理视口。运行中接管等 16 项及启动时让出跟踪器 1 项通过。[宿主迁移](../src/Material3Expressive/Foundation/Input/README.md#嵌套滚动) |
| 设置窗口主题后仍没有呈现器 | 首次设置 Content 早于挂载隐式主题时，刷新框的滚动视口没有 presenter。`99200584` 修正 5 处同序测试宿主，复验长按、优先级、卡片和真实锚点共 18 项。[窗口加载顺序](GETTING_STARTED.md) |

### 两条独立修改路径

| 真实需求 | 起点的同步点 | 本轮修改与独立验证 |
| --- | --- | --- |
| 普通新窗口与 Popup 可直接使用动效 | 每个示例或入口要先配置时钟，文件选择器还要捕获未初始化异常 | `19feeb16` 已删除 52 个初始化点。普通窗口由 ComposeAnimation 的根解析器兜底，新窗口不用改动画模块。定制时钟仍需宿主在首次使用前注入。已实测作用域、Material Catalog 和选择器。Reply、ComposeAnimation Catalog 分别做了 Release 编译，均无警告和错误，未逐窗手工操作。 |
| PIN 输入更换账号且不携带上个账号的撤销和预编辑 | 密码投影与普通编辑器互相识别具体类型，公开输入状态只接到普通框 | `8ecfc6be` 隔离投影，`27533dcb` 实际接入状态和 PIN 示例，已实测切换、剪贴板、IME 客户端及 PIN 双端。继续调整密码策略只需安全框及其测试。更改共同的偏移或输入协议才需同时验证普通框。 |

两项实现不要求共同编辑中央注册表或公共枚举。上表包含实际改动和验证，后续新增窗口或调整密码策略的路径为静态推演。两者同批发布仍会共同更新本清单。只有新增默认样式、令牌源、包版本或测试依赖时才涉及相应装配文件。

## 参考端与实机验证边界

- **捕获限制与移动平台。** Windows 验证了程序自有窗口的标志及回读，未截取屏幕或验收第三方应用。非 Windows 宿主须在测试设备上接入可确认结果的 Provider，用无敏感信息的样例验证允许和拒绝两条路径。设备可用时另验原生系统栏及软键盘事件、连续返回与窗口切换。[接入与边界](../src/Material3Expressive/Foundation/Overlays/README.md#窗口捕获保护本轮授权)

- **拖动中换绑抽屉的双端验证。** 单独准备 `navigation-drawer-gesture.dynamic.modal.state.ltr` 可复现固定参考 `fling → settle → requireOffset` 在布局前抛错。保留原用例，参考制品能捕获此状态后复查四种容器与方向组合。本地旧输入隔离已由 [NavigationDrawerTests](../tests/Material3Expressive.Tests/NavigationDrawerTests.cs) 验证。
- **参考端无法给出稳定结果的场景。** 切换按钮的 152→7 DIP 弹簧在 144 ms 被 Core 拒绝，后续帧仅能验证本地边界，待可完成该段动画的参考版本重新比对。固定宽度使 ButtonGroup 溢出时，`button-group.static.arrangement.absolute-spaced.false.100.none` 可在 Core 以非法约束抛错。保留触发用例，用自然宽度另验排列。重叠波纹的 Core 截图、物理惯性以及光标闪烁需先比较同端重复捕获。[ButtonGroup](../src/Material3Expressive/Components/ButtonGroup/INTERNALS.md) · [VisualParity 的判读规则](../tests/VisualParity/MEASUREMENTS.md)
- **触屏、笔、触控板及系统返回。** 在目标设备上测试边缘命中、捕获取消和返回手势。嵌套下拉已有首次 Escape／返回先关菜单、再次输入才按模态策略处理的窗口路由回归；需在实际系统输入链验证同一顺序。[嵌套下拉回归](../tests/Material3Expressive.Tests/ExposedDropdownMenuTests.cs) · [时间输入](../src/Material3Expressive/Components/TimePicker/INTERNALS.md)
- **系统 IME 与辅助技术。** 用实际输入法检查预编辑、候选窗、选区和提交。用屏幕阅读器检查弹层焦点、动作、密码保护和长度提示。在目标桌面用第三方应用向 Catalog 的普通多行草稿拖入合成文本，复查只复制、只读拒收及一次撤销。平台适配器与 automation peer 测试只覆盖程序可观测的部分。[SecureTextField](../src/Material3Expressive/Components/SecureTextField/INTERNALS.md) · [弹层宿主](../src/Material3Expressive/Foundation/Overlays/README.md)
- **跨平台渲染。** 非 Windows 后端、运行中跨屏 DPI 切换、其他 GPU 后端与驱动的最终合成、复杂文字回退需要相应平台的捕获。Windows raster 的结论和已明确接受的桌面取舍各自限于原范围。[阴影依据](DECISIONS.md#20-阴影坐标接入与固定原生曲线分支) · [上游基线](UPSTREAM_BASELINE.md)
