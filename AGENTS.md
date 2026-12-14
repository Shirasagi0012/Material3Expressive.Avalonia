# Material 3 Expressive

基于 Avalonia 实现 Material 3 Expressive，以固定版本的 Compose Material3 为依据，忠实移植其逻辑、视觉效果和交互行为。

## 项目结构

- `src/Material3Expressive/`：控件库；`Components/` 按组件组织，`Foundation/` 提供共享能力，`Tokens/` 和 `Baseline/` 提供 Token 定义与默认值。
- `src/Material3Expressive.Catalog/`：组件展示应用。
- `tests/Material3Expressive.Tests/`：控件库测试。
- `tests/VisualParity/`：Compose 参考端、Avalonia 捕获端、比较器及系统自身测试。
- `modules/`：ComposeAnimation、MaterialShapes、阴影、字体、SmoothScroll 等仓内源码模块；颜色和图标通过 NuGet 接入。

## 开始工作

- 环境、依赖和运行命令见 [README.md](README.md)。
- 移植或修改组件前，按下方“上游源码”直接定位参考，阅读 [移植指南](docs/PORTING.md)和[架构说明](docs/ARCHITECTURE.md)中相关能力；组件文档遵循 [组件文档与维护规约](docs/COMPONENT_DOCS.md)。
- [视觉一致性测试](tests/VisualParity/README.md)：运行命令与结果阅读；新增用例见[用例编写](tests/VisualParity/AUTHORING.md)。
- 修改基础能力前，阅读架构说明并检查实际调用方；检查能力说明及 `docs/DECISIONS.md` 中相关共享决定的适用范围。组件用法放在 `Components/<组件>/README.md`；组件内部机制、移植差异和已确认决定放在同目录 `INTERNALS.md`。通用能力与接入规则留在架构说明，跨组件的共享能力决定留在 `docs/DECISIONS.md`。VisualParity 的设计决定见其[测试目录文档](tests/VisualParity/DECISIONS.md)。
- 提交使用惯例式提交风格的提交信息。

## 本地开发

需要 .NET 10 SDK 和 PowerShell。

准备好后执行：

```powershell
dotnet restore Material3Expressive.slnx
dotnet build Material3Expressive.slnx --no-restore
dotnet test tests/Material3Expressive.Tests/Material3Expressive.Tests.csproj --no-restore
dotnet run --project src/Material3Expressive.Catalog
```

## 桌面验证与控制权

- Computer Use 仅用于当前需要操作或观察真实窗口的短段验证；构建、测试和日志分析优先使用命令行，已有截图通过文件工具查看。
- 当前 UI 检查完成或暂时不再需要桌面时，立即使用当前工具提供的结束／释放会话机制交还控制权，再继续读代码、编辑、构建、测试、等待或分析。不得为稍后可能再次验证而持有控制权，也不得等到整轮任务结束才释放。
- 交还控制权后，需要继续 UI 验证时再重新获取并观察窗口。应用可以保持打开；关闭窗口、停止发送输入、发送进度消息都不等于已释放控制会话。
- 使用前确认当前工具文档中的释放方式；不猜测接口，不以终止辅助进程或重置运行时替代已确认的释放机制。若工具没有明确的主动释放能力，先说明限制，不在长时间自主工作中默认开启持续占用桌面的会话。
- 用户按 Escape 或明确接管后，立即停止桌面操作，不自动重新获取控制权；独立的源码与命令行工作可以继续。

## 上游源码

| 参考 | 本机仓库 | 固定版本字段（`docs/upstream-baseline.json`） |
| --- | --- | --- |
| AndroidX：Material3 与 Ripple | `D:\source\androidx` | `androidx.commit` |
| AndroidX：Compose UI、Foundation、Runtime 与 Animation | `D:\source\androidx` | `androidx.composeCommit` |
| AndroidX：Material3 Adaptive | `D:\source\androidx` | `adaptive.androidxCommit` |
| Compose Multiplatform Core：桌面实现与可执行参考的源码 | `D:\source\compose-multiplatform-core` | `composeMultiplatformCore.commit` |

按 JSON 中的 commit 读取，不以本地 HEAD 或浮动版本替代。在项目根目录可这样读取 Button：

```powershell
$upstream = Get-Content docs/upstream-baseline.json -Raw | ConvertFrom-Json
git -C D:\source\androidx show "$($upstream.androidx.commit):compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Button.kt"
git -C D:\source\compose-multiplatform-core show "$($upstream.composeMultiplatformCore.commit):compose/material3/material3/src/commonMain/kotlin/androidx/compose/material3/Button.kt"
```

涉及平台实现时查看 Core；发现两者行为不同则明确提出，不自行混用。其他机器可使用不同的本地路径，
仓库 URL 和固定 commit 仍以 JSON 为准。
[基线选择与核验记录](docs/UPSTREAM_BASELINE.md)仅在升级上游、调查版本差异或维护参考产物时按需阅读，日常组件移植不必通读。

## 设计取向

以下是帮助取舍的默认偏好，不是机械规则。允许为明确需求承担复杂度，但应能解释其收益。

- 优先让源码直接呈现领域概念、数据关系和执行过程。简单操作应有相称的表达成本。
- 新增类型、接口或中间层，应解决当前明确的问题。局部变化若需要多层包装、转发或相似类型，应重新审视建模。
- 用数据和组合表达适合统一的差异，同时保留有意义的语义区别。不要为每种参数组合建立专门类型，也不要为减少类型数量引入更复杂的通用框架。
- 可扩展性、可检查性和防御性机制应有实际用途；调用入口简短不足以证明内部设计合理。
- 未经任务授权，不为统一风格而扩大重构范围。

## API 与移植

- 能直接移植的逻辑直接移植，保留算法、数据关系、状态转换、执行顺序和有意义的职责划分。不因本地写法更熟悉而重新设计或省略行为。
- 先检查已有基础能力及其限制。能力不足时指出具体缺口，不在组件内静默建立重复机制，也不自行降级效果。
- 框架适配必须说明具体原因与语义影响；已有明确决定可在其适用范围内直接复用。“更符合 Avalonia”本身不足以支持改写。
- 新的非平凡 API、共享抽象、职责调整和上游语义偏离由维护者决定。先提供具体问题、推荐方案、必要的调用示例和影响，确认后实施；已有授权不重复确认，普通等价转换不增加审批步骤。确认后的重要决定按移植指南简要记录。
- 分别说明尚未实现、未经验证和已接受的差异。本地现有代码或编译成功不能独自证明上游一致性，也不能证明某个设计已获批准。不得自行修改规范来迁就实现。
- 重视经过使用场景推敲的统一 API；相似操作采用一致的命名、参数结构和返回语义。
- 实现前先了解已有基础能力和对应的上游实现。影响效果的算法、参数、状态转换与边界条件应便于与 Compose 对照。
- 框架集成和对外 API 结合 C# 与 Avalonia 的使用方式设计。发生一致性、平台约束与复杂度的冲突时，说明具体取舍，不自行以近似效果替代既定目标。

## 函数与局部组织

- 长度适中、没有复用需求的流程默认保留在一个函数中，便于连续阅读；不要仅为给步骤命名而拆分私有方法。
- 函数过长、存在实际或具体可预见的复用，或具有清晰的独立职责时，考虑提取；不采用固定行数阈值。
- 接受局部函数；仅服务当前方法的辅助逻辑不必提升为类成员。

## MVVM

- 使用 CommunityToolkit.Mvvm 且工具链支持时，ViewModel 的可观察属性优先采用 `[ObservableProperty]` partial property，让源码直接呈现属性声明。

## 版本与发布

各可发布项目在自己的 csproj 中声明包版本；外部依赖版本由相应的中央包配置管理。
[手动发布工作流](.github/workflows/publish-nuget.yml)构建所选 ref，按各项目版本打包
ComposeAnimation Runtime/Avalonia/TestSupport、MaterialShapes、Shadow、Roboto 与主库，
再按依赖顺序推送至 nuget.org。发布使用 NuGet Trusted Publishing，配置见下方接入指南。
工作流不会从 tag 名推导或统一覆盖这些版本。
发布包的使用与版本核对见[接入指南](docs/GETTING_STARTED.md#源码接入与发布包)。
