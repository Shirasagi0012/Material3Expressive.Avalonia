# Material 3 Expressive for Avalonia

Avalonia 的 Material 3 Expressive 主题/控件库，以尽可能在视觉效果和动效上还原 Compose material3 为目标。

## 注意事项

> [!WARNING]
> 项目大量借助 Codex 来移植 Compose material3 的组件，并且目前只有基座能力（Baseline、Tokens、Foundation 与仓内动画运行时）经过审查，多数组件的代码没有仔细审查，个别行为可能与固定上游存在差异，见[待处理清单](docs/OPEN_ITEMS.md)。

> [!WARNING]
> 使用 SkiaSharp V4 以提供对 MaterialSymbols VF 的支持。MaterialSymbols 的可变字体轴需要 SkiaSharp 4.x 的 instancing API，该版本覆盖了 Avalonia 12.1.5 的声明依赖范围；版本固定与边界见根目录 `Directory.Packages.props` 的注释。

## 组件

到目前为止已经实现了多数基础组件，较全面的基础能力，不过很多依赖复杂功能的组件还没有实现。

- [全部组件](docs/COMPONENTS.md)：按用途浏览组件用法与维护说明，也是当前覆盖范围的完整清单
- [待处理清单](docs/OPEN_ITEMS.md)：仍有差异的场景、待决设计和实机验证入口

## 安装与使用

发布包名为 `Shirasagi0012.Material3Expressive.Avalonia`，目标包源为 nuget.org：

```powershell
dotnet add package Shirasagi0012.Material3Expressive.Avalonia
```

安装时以包源实际可用版本为准，不要把源码项目文件中声明的默认 Version 当作已经发布的证明；配套模块的版本也不能推断主库的可用版本，见[接入指南的发布说明](docs/GETTING_STARTED.md#源码接入与发布包)。使用随仓库提供的 Roboto 字体时，再安装独立包 `Shirasagi0012.MaterialTypography.Roboto`。

最小接入只需要三件事，完整工程（含六个文件的放置位置与中文输入示例）见[最小桌面应用](docs/GETTING_STARTED.md#最小桌面应用)：

应用级只加载 `MaterialTheme`，它已经覆盖 Avalonia 默认 Fluent 主题所包含的原生类型主题，不需要另行引用 `Avalonia.Themes.Fluent`：

```xml
<Application xmlns="https://github.com/avaloniaui"
             xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
             xmlns:styles="clr-namespace:Material3Expressive.Styles;assembly=Material3Expressive"
             x:Class="HelloMaterial.App"
             RequestedThemeVariant="Default">
    <Application.Styles>
        <styles:MaterialTheme />
    </Application.Styles>
</Application>
```

在 `AppBuilder` 中注册字体与图标（使用自己的字体时可省略第一项，但仍应配置排版资源，不要假设每台机器都装有同名字体）：

```csharp
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .WithRobotoFont()
    .UseRoundedSymbols()
    .LogToTrace();
```

每个 TopLevel 窗口在加载 XAML 或内容前初始化动画作用域，不要遗漏，也不要为单个控件各建一个作用域：

```csharp
public MainWindow()
{
    AnimationScope.Initialize(this);
    InitializeComponent();
}
```

## 文档导航

- [接入指南](docs/GETTING_STARTED.md)：源码与依赖准备、最小桌面应用、主题/字体/动画初始化，以及先运行 ControlCatalog 检查本机依赖的最短路径
- [架构说明](docs/ARCHITECTURE.md)：Token 与主题资源系统、Foundation 各子系统职责；跨组件已确认的共享决定见[决定记录](docs/DECISIONS.md)
- [移植指南](docs/PORTING.md)：移植工作的依据与步骤，固定上游版本见 `docs/upstream-baseline.json`；文档分工见[组件文档与维护规约](docs/COMPONENT_DOCS.md)
- [Compact 布局密度](docs/COMPACT_DENSITY.md)：桌面密度变体的启用方式与各组件行为

## 仓库结构

- `src/Material3Expressive`：控件库，内含 `Components/`（具体控件与主题样式）、`Foundation/`（跨组件共享能力）、`Tokens/` 与 `Baseline/`（Token 定义与默认资源）。
- `src/Material3Expressive.Catalog`：按组件组织的 Demo 展示应用。
- `examples/ControlCatalog`：上图的应用，按章节组织的交互式组件与能力指南；`examples/Reply` 是用本库改编的 Compose Reply 桌面示例。
- `modules/MaterialShapes`：形状库、Gallery、测试和文档。
- `modules/ComposeAnimation`：Runtime、Avalonia、TestSupport、Catalog、测试和文档。
- `modules/MaterialSkiaShadow`、`modules/MaterialTypography.Roboto`：阴影与字体模块。
- `modules/SmoothScroll.Avalonia`：固定来源的物理滚动模块与异步释放协议。
- `tests`：控件测试与 VisualParity。

以上模块均由本仓库直接管理。MaterialColorUtilities、MaterialSymbols
保留独立仓库，本项目只消费 NuGet 包；具体版本见 `Directory.Packages.props`。

## 本地开发

目标框架为 .NET 10。`global.json` 优先选用 .NET 10 SDK，也允许已安装的更高主版本。
VisualParity 脚本另需 PowerShell。NuGet 依赖统一从 nuget.org 恢复，
环境准备见[接入指南](docs/GETTING_STARTED.md#源码与依赖)。不需要初始化 Git 子模块。

```powershell
dotnet build Material3Expressive.slnx -c Release
dotnet restore Material3Expressive.slnx
dotnet build Material3Expressive.slnx --no-restore
dotnet test Material3Expressive.slnx --no-restore
dotnet run --project src/Material3Expressive.Catalog --no-restore
# ControlCatalog（上图的指南应用）：
dotnet run --project examples/ControlCatalog --no-restore
```

示例应用仅在 Debug 中使用开发者工具。切换配置时需按目标配置重新还原依赖，
避免 `--no-restore` 复用另一配置的资源清单。

PR 和 `main` 的 Windows CI 用 .NET 10 构建 Debug、Release，检查 Release 产物不含诊断工具，并运行解决方案内全部测试。
构建将告警视为错误。控件测试通过固定 Avalonia 平台接口投递带时间戳的原始触摸事件，
仅该测试项目保留 SDK 的 `AVA3001` 提示。CI 还使用 Node.js 24 检查 VisualParity 报告的格式、测试和构建，
用 .NET 测试输出验证报告的 PNG 比较。双端捕获的独立运行方式见[测试文档](tests/VisualParity/README.md)。

## 许可证

本项目以 Apache License 2.0 发布，见 [LICENSE.txt](LICENSE.txt)。
