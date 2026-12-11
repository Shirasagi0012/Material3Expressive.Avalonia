# ControlCatalog 页面编写规范

本文面向维护者与协作 AI Agent，规定 `examples/ControlCatalog` 新增与迁移页面的结构、文案、视觉与工程约束。

编写具体组件页前，先阅读对应的 `src/Material3Expressive/Components/<组件>/README.md`；不臆造公开 API，也不向使用者暴露内部 Controller、上游 Kotlin 符号或开发流水账。

---

## 1. 核心定位与代码即示范

ControlCatalog 是面向库使用者的**可交互使用手册**，只服务两个目的：

1. **知道有什么**：通过五章导航覆盖全部原生主题、专属组件、页面骨架与通用能力。
2. **知道怎么用**：通过干净的交互卡片与真实源码示范呈现公开用法。

**不在 UI 中内嵌代码字符串**：

- 不在页面里拼接或手写 XAML/C# 文本块，避免示例文案与真实 API 脱节。
- 每个页面对应独立的 `Pages/<Chapter>/<Name>Page.axaml(.cs)` 文件，卡片从上到下的顺序与 XAML 源码结构一致。
- **严禁在演示区用局部 Hack 样式掩盖库默认值**；需要演示定制能力时，直接通过公开属性、命名 `Theme`、附加属性或局部 `MaterialResource` 表达，使 `.axaml` 源码本身成为可直接参考的标准写法。

---

## 2. 文案与文字规范（强约束）

所有面向用户的界面文案（导航、Header、卡片标题、描述、按钮、输入框标签与占位符、状态读数、弹窗、沙盒窗口）**一律使用精简英文**，遵循 `m3.material.io` 的克制编辑风格。

### 2.1 四条写作铁律

1. **全英文，零混排**：禁止中英混写或加中文注释（如 `Button · 按钮`、`原生模板覆盖 · Primitives`）。
2. **绝不复述肉眼可见的内容**：用户已经能直接看到下面有几种主题、几个尺寸、有哪些控件；标题和描述禁止数数量、列举显而易见的列表或写“点击下方按钮体验某某效果”。
3. **描述非必填，有信息量才写**：仅当存在**肉眼看不出的默认值、状态所有权、交互前提、隐藏边界或按键操作提示**时，写 1 句简短英文（建议不超过 18 词）；若标题 + `ApiTags` + 控件本身已经自明，直接省略 `Description`。
4. **示例数据简短自然**：控件里的演示文字使用真实、短小的英文业务词（`Save`, `Name`, `Email`, `Amount`, `Inbox`, `Booking reference`），不用 `Test 1`、`Demo Button`、`Lorem ipsum`。

### 2.2 各区域文字标准

| 位置 | 规则 | 推荐示例 |
| --- | --- | --- |
| **Header `Title`** | 简短单一英文名（1–3 词），同时作为右侧 `On this page` 页标题 | `Button`、`TextField`、`Primitives`、`Color & Density` |
| **Header `Subtitle`** | 1 句极短定位描述（建议 ≤ 12 词），不罗列细节 | `Native Avalonia buttons with Material themes, sizes, shapes, and feedback.` |
| **卡片 `Title`** | 2–4 词短名词短语，同时作为右侧目录条目，避免折成多行 | `Theme Variants & States`、`Sizes & Leading Icon`、`Shape Morphing`、`Shared Draft & Undo` |
| **卡片 `Description`** | **可选**；最多 1 句，只交代非显性默认行为或交互前提 | `Filled is the default theme when Theme is unset.` / `Press Tab to move keyboard focus across the buttons.` |
| **卡片 `ApiTags`** | 逗号分隔的 2–6 个核心公开符号（类名、Theme 键、Classes、附加属性），不堆全量属性 | `Classes=xsmall\|medium\|large\|xlarge, m3:MaterialButton.Icon, {m3:Symbol ...}` |
| **双轨选型横幅 `DualEntryGuide`** | 仅用于双入口共享页；最多 2 句，直接说明何时选原生、何时选 `m3:` | `Use native TextBox for standard bindings. Use m3:StateTextField for shared drafts, input/output transformations, or undo snapshots.` |

### 2.3 正反对照（Do / Don't）

| 场景 | 避免这样写（Don't） | 应该这样写（Do） |
| --- | --- | --- |
| Header 标题 | `原生模板覆盖 · Primitives` / `Button · 按钮` | `Primitives` / `Button` |
| Header 副标题 | `Provides 5 Material themes (Filled, Elevated, Tonal, Outlined, Text), 5 sizes, icons, and disabled states.` | `Native Avalonia buttons with Material themes, sizes, shapes, and feedback.` |
| 卡片标题 | `Five Theme Appearances and Disabled States` | `Theme Variants & States` |
| 卡片标题 | `Five Button Sizes with Leading Icon Slot` | `Sizes & Leading Icon` |
| 卡片描述（复述可见内容） | `Click the buttons below to compare Filled, Elevated, Tonal, Outlined, and Text variants.` | `Filled is the default theme when Theme is unset.` |
| 卡片描述（已自明的卡片） | `Try RepeatButton, HyperlinkButton, and DropDownButton below.` | *（直接省略 `Description`）* |
| 卡片描述（状态边界） | `This card shows error state, read-only state, disabled state, multiline text, and icons.` | `IsError applies error colors without creating visible error text.` |

---

## 3. 五章目录归属与路由规则

每章在 `Services/CatalogRegistry.<章节目录名>.cs` 维护分组和顺序。大多数章节在同一文件登记页面，例如 [Expressive](Services/CatalogRegistry.Expressive.cs)。
[Native](Services/CatalogRegistry.Native.cs) 的四个分组独立维护入口和工厂，新增页面只改所属分组的 `CatalogRegistry.Native.<分组>.cs`。
[CatalogRegistry](Services/CatalogRegistry.cs) 从章节顺序生成导航和搜索索引。启动参数先匹配入口 `EntryId`，再按 `PageId` 选择目录中第一个入口，忽略大小写。

| 章节 | Rail 标签 | 归属规则 | 页面文件目录 |
| --- | --- | --- | --- |
| 第 1 章 | `Overview` | 接入检查单与样板导览 | `Pages/Overview/` |
| 第 2 章 | `Native` | Avalonia 原生控件主题，入口名使用原生类名（如 `Button`、`TextBox`、`Separator`） | `Pages/Native/` |
| 第 3 章 | `Material 3` | `m3:` 专属控件，入口名使用库控件名（如 `SplitButton`、`StateTextField`、`Chip`） | `Pages/Expressive/` |
| 第 4 章 | `Scaffolds` | 窗口级骨架、导航栏与依赖 `TopLevel` 断点/模态的场景 | `Pages/Scaffolds/` |
| 第 5 章 | `Foundations` | 跨组件共享系统与调试实验台 | `Pages/Foundation/` |

### 3.1 双入口共享页（同族原生与 `m3:` 并存）

同属一个组件族、既有原生入口又有 `m3:` 控件的 8 组页面（`TextField`、`SecureTextField`、`Slider`、`Menu`、`TabRow`、`Tooltip`、`ProgressIndicator`、`Scroll Viewport`）：

- **保持单个共享页面**（放在 `Pages/Shared/`），不要拆成两页或复制示例。
- 在第 2 章与第 3 章分别注册各自的 `EntryId`，标记 `IsSharedEntry: true`，指向同一个 `PageId`；第 3 章入口通过 `AnchorId` 定位到页内 `m3:` 小节。
- 在第 3 章用 `Page(...)` 定义页面并填写 `dualEntryGuide`。第 2 章只添加引用同一个页面 ID 常量的 `CatalogNavEntry`，保留原生入口的标签与锚点。

### 3.2 同场景异构实现

底层行为与外观来源完全独立的两套组件（如原生 `DatePicker`/`TimePicker` vs `m3:DatePicker`/`m3:TimePicker`、原生 `ComboBox` vs `m3:ExposedDropdownMenu`）**各自保持独立页面**，不合并。

### 3.3 独立沙盒窗口（仅限第 4 章骨架/模态场景）

- 仅依赖真实 `TopLevel` 客户区断点（`WindowSizeClass`）、`WindowInsets` 根消费链或窗口级模态层的组件（如 `NavigationSuite`、`PaneScaffold`、`Scaffold`、`AppBar`、`BottomSheet`、`NavigationDrawer`、`SearchBar`）才使用独立沙盒窗口；其余组件一律在主窗口卡片内直接交互。
- 主窗口侧栏点击此类条目时**不得直接弹窗**，必须先在主窗口展示文档页（含 `Sandbox Window` 启动卡、断点/状态所有权卡片）。
- 沙盒窗口必须继承 [SandboxWindow](Controls/SandboxWindow.axaml)，并通过 `context.SandboxWindows.OpenOrActivate(...)` 启动（已打开窗口自动置顶并调整尺寸，不重复弹出）。

---

## 4. 单页排版与工程约束

### 4.1 单页结构

- 根容器使用 `<StackPanel Spacing="22">`，纵向排列若干 `<controls:ExampleCard>`。
- 页面内容较多时（如双轨共享页、带基础/定制分层的组件），用 `<TextBlock m3:MaterialText.Style="{m3:Typography HeadlineSmall}" />` 作为分组标题，并在 code-behind 中设置 `Tag = new CatalogSectionAnchor("anchor-id", "Title")` 供锚点跳转。
- **每张 `ExampleCard` 都必须设置唯一的 `AnchorId`**（小写连字符，如 `button-shapes`），[CatalogPageShell](Controls/CatalogPageShell.axaml.cs) 会自动生成右侧 `On this page` 粘性目录与滚动高亮。
- 卡片按“基础必读 → 进阶与边界”排序：前 2–3 张展示日常最常用形态，后置卡片展示显式 `Shape`、受控状态、共享交互源或边界条件。

### 4.2 控件与图标约束

- **图标一律使用 `Material3Expressive` 封装的 `MaterialSymbol`**（XAML 写 `{m3:Symbol ...}` 或 `<m3:MaterialSymbol Symbol="..." />`；C# 引用 `Material3Expressive.Foundation.Rendering.MaterialSymbol` + `MaterialSymbols.MaterialSymbolCodepoint`），它默认使用已注册的 `IconStyle.Rounded`。
- **禁止**在 C# 中直接实例化 `MaterialSymbols.Avalonia.MaterialSymbol`（默认 `IconStyle.Outlined`，运行时会因未注册字体抛异常），也禁止用 Unicode 箭头/几何字符代替图标。
- **导航与壳层优先复用库组件**（如 `NavigationRail`、`PermanentNavigationDrawer`、`NavigationDrawerItem`、`Dialog`、`FilterChip`）。

### 4.3 状态与主题响应约束

- 所有页面必须同时适配 **Dark / Light、动态 `ColorScheme` 种子色、对比度、Compact 密度与 RTL**，禁止在页面中写死 `RequestedThemeVariant`、固定白底/黑字或硬编码颜色（专门演示显式颜色覆盖的卡片除外）。
- **禁止在状态切换回调中反复调用未释放的 `Bind(prop, GetResourceObservable(...))`**：
  - 优先使用组件内置状态属性（如 `NavigationDrawerItem.IsSelected`、`FilterChip.IsSelected`）或 XAML `:selected` 样式 + `{m3:Token ...}`；
  - 若必须在 C# 中动态切绑 Token 画刷，必须通过 [TokenBindings.cs](Controls/TokenBindings.cs) 的 `BindTokenBrush` / `ClearTokenBrush`（自动释放旧订阅），避免切换主题后历史项残留高亮。
- 每个带 `.axaml` 的视图类必须保留 `public <ClassName>()` 无参构造函数，避免 Avalonia 产生 `AVLN3001` 告警。

---

## 5. 新增页面的标准步骤与验收清单

参考样板：

- 纯原生页：[ButtonPage.axaml](Pages/Native/ButtonPage.axaml)
- 双入口共享页：[TextFieldPage.axaml](Pages/Shared/TextFieldPage.axaml)
- 沙盒窗口页：[NavigationSuitePage.axaml](Pages/Scaffolds/NavigationSuitePage.axaml) + [NavigationSuiteSandboxContent.axaml](Pages/Scaffolds/NavigationSuiteSandboxContent.axaml)
- 通用能力页：[ThemeAndColorPage.axaml](Pages/Foundation/ThemeAndColorPage.axaml)

接入步骤：

1. 在对应章节目录新建 `<Name>Page.axaml` 与 `<Name>Page.axaml.cs`（带无参构造函数）。
2. 在所属章节分组中用 `Page(new(...), ...)` 同时声明入口和工厂。默认页标题取入口标签，独立标题用 `title` 指定。源码路径按工厂返回类型的命名空间和类名生成，保持与实际目录一致。
3. 如涉及独立沙盒窗口，派生 `SandboxWindow` 并在页面卡片中通过 `SandboxWindows.OpenOrActivate` 启动。
4. 执行编译与冒烟验证：

```bash
# Debug 与 Release 均须在告警视为错误下 0 Warning / 0 Error 通过
dotnet build examples/ControlCatalog/ControlCatalog.csproj --no-restore -p:TreatWarningsAsErrors=true
dotnet build examples/ControlCatalog/ControlCatalog.csproj -c Release --no-restore -p:TreatWarningsAsErrors=true

# 检查入口、共享锚点、搜索及所有页面工厂
dotnet test tests/Catalog.Tests --filter FullyQualifiedName~CatalogRegistryTests

# 单独检查一个入口的页面工厂和源码、文档链接
dotnet test tests/Catalog.Tests --filter "DisplayName~native.auto-complete-box"

# 直达目标入口验证渲染、滚动高亮、明暗/种子色/Compact/RTL 切换
dotnet run --project examples/ControlCatalog/ControlCatalog.csproj --no-build -- --entry <entry-id>
```

提交前快速自检：

- [ ] 全页无任何中文字符，Header 仅保留短标题 + 一句话短副标题。
- [ ] 无复述肉眼可见内容的冗余标题或描述，自明卡片已省略 `Description`。
- [ ] 每张 `ExampleCard` 都有唯一 `AnchorId` 且 `ApiTags` 均为真实公开符号。
- [ ] 无局部样式篡改库默认外观，无硬编码浅色/深色背景或文字颜色。
- [ ] 切换 Dark/Light、种子色、Compact 密度、RTL 后视觉正常且无状态残留。
