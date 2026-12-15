# 接入与运行

本文面向使用当前源码的 Avalonia 应用。组件示例共用这里的主题、字体和动画初始化，
不需要在每个组件处重复配置。先运行 ControlCatalog 是检查本机依赖是否齐备的最短路径。

## 源码与依赖

需要 .NET 10 SDK；VisualParity 脚本另需 PowerShell。
Avalonia、SkiaSharp 与外部依赖的版本见根目录 [Directory.Packages.props](../Directory.Packages.props)，
包源配置见 [nuget.config](../nuget.config)。仓内项目共用根目录的中央包版本。升级时同步核对
`AvaloniaPackageVersion`、`SkiaSharpPackageVersion`、原生渲染资产和 VisualParity 锁文件。
ComposeAnimation 和 MaterialShapes 仍可在仓库中单独构建各自的解决方案，
其测试项目通过 `VersionOverride` 保留独立的测试工具版本。

```powershell
git clone https://github.com/Shirasagi0012/Material3Expressive.Avalonia.git
cd Material3Expressive.Avalonia
```

当前仓库不使用 Git 子模块。ComposeAnimation、MaterialShapes、MaterialSkiaShadow、
MaterialTypography.Roboto 和 SmoothScroll.Avalonia 直接随仓库提供，主库通过仓内 ProjectReference 消费它们。
SmoothScroll 的固定来源、仓内扩展和迁移边界见[模块说明](../modules/SmoothScroll.Avalonia/README.md)。
MaterialColorUtilities、MaterialSymbols Rounded 使用 `Shirasagi0012.*` NuGet 包；
不需要相邻依赖仓库、旧 submodule 目录或预先执行本地打包脚本。

NuGet 依赖统一从 nuget.org 获取，无需配置包源身份验证。
若恢复时找不到指定版本，先确认该版本已上传并可从 nuget.org 下载；刚发布的包可能尚未完成索引。

```powershell
dotnet restore examples/ControlCatalog/ControlCatalog.csproj
dotnet build examples/ControlCatalog/ControlCatalog.csproj --no-restore
dotnet run --project examples/ControlCatalog --no-build
# 直接打开 TextField 示例
dotnet run --project examples/ControlCatalog --no-build -- --entry native.textbox
# 运行 Reply 示例
dotnet run --project examples/Reply
```

### 源码接入与发布包

本指南通过项目引用使用当前源码 API。主库包 ID 为 `Shirasagi0012.Material3Expressive.Avalonia`，
发布目标包源为 nuget.org；Roboto 字体模块使用独立包 `Shirasagi0012.MaterialTypography.Roboto`。
安装发布包时，以包源实际可用版本及对应版本文档为准，不把项目文件中的默认 Version 当作已经发布的证明。

仓库的 [发布工作流](../.github/workflows/publish-nuget.yml)通过手动运行选择 ref，
使用各项目 csproj 声明的版本，打包 ComposeAnimation Runtime/Avalonia/TestSupport、
MaterialShapes、Shadow、Roboto、SmoothScroll Interaction/Controls 与主库，再按依赖顺序推送至 nuget.org，并上传打包生成的符号包。
工作流不会从 tag 名推导版本。

发布使用 [NuGet Trusted Publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing)
及 `NuGet/login@v1` 获取临时 API key。首次运行前，在拥有这些包发布权限的 nuget.org 账户中，
为本 GitHub 仓库配置 Trusted Publishing，工作流文件名填写 `publish-nuget.yml`。
首次发布[仓内 SmoothScroll 的两个包](../modules/SmoothScroll.Avalonia/README.md)时，
策略需允许创建这两个包 ID。
手动运行时的 `nuget_user` 默认为 `Shirasagi0012`，应与配置 Trusted Publishing 的账户一致；
不需要配置长期 NuGet API key secret。

新增工作流、源码构建成功或[已有 Release](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/releases)
都不单独证明某次包发布已完成。不要从配套模块的历史版本推断主库可用版本；旧版包不保证包含当前源码的 API。

## 从 1d9bdc0c 升级（本轮授权）

以下按旧应用的使用方式列出需要优先检查的变化。请用同一次检出的控件库与配套模块重新编译，尤其是跨程序集派生的编辑器。旧二进制只验证了部分调用。要回退整批变更，请将这些项目一起恢复到起点，并先移除本轮新增的属性及事件订阅。各项独立回退与验证见对应链接。

| 应用中已有的做法 | 升级时检查 |
| --- | --- |
| 原生 TextBox 上使用安全主题和显示密码开关 | 旧主题仍加载，开关会保持关闭。需显示时改用 [SecureTextField 的显示策略](../src/Material3Expressive/Components/SecureTextField/README.md#旧安全主题迁移本轮授权)。退回旧版前保持隐藏。 |
| 自定义状态输入框的自动化或输入法客户端 | 派生的 `StateFieldPeer` 不再继承 `TextBoxAutomationPeer`。通过 [IValueProvider 读写](../src/Material3Expressive/Components/TextField/README.md#敏感输入与客户端迁移本轮授权)，切换草稿后重新请求客户端。 |
| 为控件补偿过高度、文字起点或行距 | 用同字体、同密度检查[文本行框](../src/Material3Expressive/Components/Text/README.md#行距迁移本轮授权)、[单行输入](../src/Material3Expressive/Components/TextField/README.md#单行高度迁移本轮授权)和[月历标题](../src/Material3Expressive/Components/DatePicker/README.md#月历宽度与标题迁移)。独立文本可设 `UseNativeLineMetrics="True"`。 |
| 手动分发滚动、处理抽屉拖动或补偿系统栏 | 为[手动视口](../src/Material3Expressive/Foundation/Input/README.md#嵌套滚动)关闭自动分发，避免重复消费。仅允许原有点击开关时设置 [IsSwipeEnabled](../src/Material3Expressive/Components/NavigationDrawer/README.md#使用边界) 为 false。已自行留白的[应用栏](../src/Material3Expressive/Components/AppBar/README.md)可显式设 `WindowInsets="0"`。 |
| 创建自定义动画时钟或反射创建共享过渡 | 自定义时钟在[根环境](../modules/ComposeAnimation/docs/usage/animation-scope.md#建立根环境)首次解析前注入。低层 [SharedTransitionScope](../modules/ComposeAnimation/docs/usage/components/shared-transition.md#sharedtransitionscope低层) 继续用 Create 工厂。检查[共享内容的缩放](../modules/ComposeAnimation/docs/usage/components/shared-transition.md#共享内容的缩放迁移)。 |
| 依靠弹窗限制敏感内容的显示与捕获 | [窗口捕获保护](../src/Material3Expressive/Foundation/Overlays/README.md#窗口捕获保护本轮授权)需显式启用。宿主无法确认结果时应保留拒绝路径。退回不带此能力的版本时由宿主提供保护，无法保证时不打开相关内容。 |

其他变化按组件查[用法和维护说明](COMPONENTS.md)，定位依据、实测场景和平台限制可从[原问题索引](OPEN_ITEMS.md#从原清单查找结论)进入。

### ComposeAnimation 0.5.0 迁移（本轮授权）

本轮整合远端 `601e60c1`，三个动画项目的源码版本同步至 0.5.0。原来的隐式局部预测要求框架在普通面板中
推断下一次布局，父级何时给出最终槽位也会影响坐标。现在由生成目标的面板或显式根统一提供几何。
使用实验性预测接口的项目需要重新编译。先检查 XAML、样式选择器、反射加载和自定义面板，再更新依赖。

| 原用法 | 当前入口 |
| --- | --- |
| 在普通容器直接使用 `AnimatedBounds` | 只需跟随槽位时改用 [MotionSlot](../modules/ComposeAnimation/docs/usage/components/native-layout.md)。保留独立预测时，在需要共享目标的子树外加一个双轴有限的 [LookaheadRoot](../modules/ComposeAnimation/docs/usage/components/animated-bounds.md)。父级必须参与放置，普通子树放进 `LookaheadBoundary`。 |
| 在普通树使用 `LookaheadPosition`、`LookaheadSize` | 脱离显式根时立即布局。要继续播放，给它们共同的协作父级添加显式根。普通文字逐帧重排可用 `MotionSlot`，按目标尺寸保持分行可用 `AnimatedContentSize`。 |
| `LookaheadBox`、`LookaheadMeasure`、`LookaheadConstraints` | 迁到 [ConstraintBox、ConstrainedMeasure 和 LayoutConstraints](../modules/ComposeAnimation/docs/usage/components/native-layout.md#pass-minimum-constraints)。上限用 `LayoutConstraints.AtMost(size)`。切回原生测量用 `ConstrainedMeasure.Measure(child, size)`。 |
| `ILookaheadConstrainedLayoutNode` 或只实现旧 `MeasureLookahead(builder, Size)` | 只需要传最小值时实现 `IConstrainedLayout.MeasureConstrained`。参与预测时实现 `ILookaheadLayoutNode` 并接收完整约束，或用[策略基类](../modules/ComposeAnimation/docs/usage/advanced/custom-lookahead-containers.md)。更新 `MeasureLayout`、`BoundsLayout.Measure` 和子项测量参数。 |
| `ReferenceScope`、快照的 `Entry` 和 `CoordinateReference` | 参考祖先用 `ReferenceElement`。显式快照用 `Root` 作为原点，`Slot` 表示父级分配，`Bounds` 表示对齐后的矩形。读取 `Constraints` 或 `Constraints.MaxSize` 替代旧的两组测量约束，构造和解构结果也改用完整约束。 |
| `LookaheadRoot.TargetFor`、`InvalidateApproachPlacement`、`TargetLayoutUpdated` | 改用 `Lookahead.TargetFor(control)`、`root.InvalidateApproachArrange()` 及 `EventHandler<LookaheadTargetLayoutEventArgs>`。只读取已提交且未失效的目标。 |
| 未指定 `TryGetTargetBounds` 或 `TryGetActualBounds` 的最后一个参数 | 两个固定版本的 `LookaheadScope.kt` 默认计入运动坐标系的偏移，现与位置查询一致。仅比较结构位置时传 `includeMotionFrameOfReference: false`。C# 可选参数写入调用方，升级后要重新编译才能应用新默认值。 |

**兼容入口（本轮授权）** 已有显式根的 XAML 可继续使用 `LookaheadBox` 和 `ReferenceScope`。
旧名称与新名称共用布局实现和注册属性。已有读取方可继续使用 `Entry`、`CoordinateReference`、
`MeasureConstraints` 的 getter、`LookaheadRoot.TargetFor` 和 `InvalidateApproachPlacement`。
根外使用旧盒子仍遵循原生布局，不会启动隐式预测。旧策略接口、旧结果构造器和非泛型事件订阅方需迁移。
这些兼容入口保留整个 0.5 系列，后续仅在宣布破坏性版本、检查已知调用和 XAML 消费者完成迁移后移除。

以同一版本升级 Runtime、Avalonia 和测试支持，验证首次布局、滚动中重定向、换父及模板回收。
若仍依赖隐式局部树，回退调用方与三项动画依赖至原来配套的版本。仓内可从合并前的 `1012633e`
取得配套实现，不能单独替换一个 DLL。此迁移不修改用户持久化数据。设计依据见[决定 83](DECISIONS.md#83-原生布局动效与显式预测本轮授权整合-050)。

## 最小桌面应用

以下为最小桌面应用的工程文件结构示例。
复制到独立项目时，需要按实际位置调整项目路径，并为应用配置同一组中央版本与 NuGet 包源；
不要把省略 `Version` 的 PackageReference 单独复制到没有中央版本管理的项目。

### HelloMaterial.csproj

```xml
<Project Sdk="Microsoft.NET.Sdk">
    <PropertyGroup>
        <OutputType>WinExe</OutputType>
        <TargetFramework>net10.0</TargetFramework>
        <Nullable>enable</Nullable>
    </PropertyGroup>
    <ItemGroup>
        <PackageReference Include="Avalonia" />
        <PackageReference Include="Avalonia.Desktop" />
        <ProjectReference Include="../../src/Material3Expressive/Material3Expressive.csproj" />
        <ProjectReference Include="../../modules/MaterialTypography.Roboto/MaterialTypography.Roboto.csproj" />
    </ItemGroup>
</Project>
```

### App.axaml

与 ControlCatalog、Reply 一样，在应用级只加载 `MaterialTheme` 即可。它提供 Avalonia 12.1.5
默认 Fluent 主题所覆盖的原生类型主题，无需引用 `Avalonia.Themes.Fluent`。独立控件包和应用自定义控件
按各自的文档加载所需样式。

系统文件选择器由平台绘制。应用启用 Avalonia 的[托管文件选择器](../src/Material3Expressive/Components/Primitives/README.md#托管文件选择器)
时，选择器和覆写确认会使用 `MaterialTheme`。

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

若宿主只给单个窗口加载主题，请先执行 `window.Styles.Add(new MaterialTheme())`，再设置
`window.Content`。Avalonia 12.1.5 的 `StyledElement` 在进入逻辑树时查找隐式主题，
后加样式不保证重新解析已挂载控件的 `ControlTheme`。切换亮暗仍使用 `RequestedThemeVariant`。

### App.axaml.cs

```csharp
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace HelloMaterial;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new MainWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
```

### Program.cs

`WithRobotoFont()` 注册随仓库提供的 Roboto；`UseRoundedSymbols()` 注册 Material Symbols
Rounded 图标。两者与 [ControlCatalog 启动代码](../examples/ControlCatalog/Program.cs)一致。
使用自己的字体时，可不引用 Roboto 模块，但应配置相应排版资源，而不是依赖每台机器拥有同名字体。

```csharp
using System;
using Avalonia;
using MaterialSymbols.Avalonia;
using MaterialTypography.Roboto;

namespace HelloMaterial;

internal static class Program
{
    [STAThread]
    public static void Main(string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UsePlatformDetect()
        .WithRobotoFont()
        .UseRoundedSymbols()
        .LogToTrace();
}
```

### MainWindow.axaml

`m3` 是主题库的 XAML 命名空间；普通 Button / TextBox 仍使用 Avalonia 类型。
这里无需 ViewModel，即可检查主题资源与输入效果。

```xml
<Window xmlns="https://github.com/avaloniaui"
        xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
        xmlns:m3="https://github.com/Shirasagi0012/Material3Expressive.Avalonia"
        x:Class="HelloMaterial.MainWindow"
        Title="Hello Material" Width="420" Height="300">
    <StackPanel Margin="24" Spacing="16">
        <TextBox m3:MaterialTextField.Label="姓名" PlaceholderText="请输入姓名" />
        <Button Content="保存" />
    </StackPanel>
</Window>
```

### MainWindow.axaml.cs

普通窗口首次使用动效时自动建立共享时钟。已在加载内容前调用 `AnimationScope.Initialize(this)` 的应用可以保留原调用。
需要自定义帧源或延时调度器时，在加载 XAML 或设置内容前调用一次 `AnimationScope.Initialize(this, source, timeProvider)`。
首次使用后无法换钟。需要订阅错误或配置策略时使用 `AnimationScope.GetRoot(this)`，
它也会按需初始化，不能再用异常探测是否已有时钟。

```csharp
using Avalonia.Controls;

namespace HelloMaterial;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
    }
}
```

保存这六个文件后，从仓库根目录运行：

```powershell
dotnet run --project examples/HelloMaterial/HelloMaterial.csproj
```

## 主题与定制

**选择标准动效（本轮授权）** 主题默认使用 Expressive。某个窗口或面板需要匹配 Compose 的普通
`MaterialTheme` 时，在该控件的资源中加入标准动效。下面的代码可放在窗口构造函数的
`InitializeComponent()` 后，`MaterialResource` 和 `MotionTokenSource` 分别来自
`Material3Expressive.Foundation.Tokens` 和 `Material3Expressive.Baseline`。

```csharp
var motion = new MaterialResource { Children = { MotionTokenSource.Standard } };
Resources.MergedDictionaries.Add(motion);
```

应用若曾手写标准弹簧的阻尼和刚度，可用上面的资源替换整组设置。仍需定制的项可以继续在局部覆盖。
移除这项资源即可恢复外层动效。显式传入的动画规格和独立的手势参数不受影响。

普通图标可用 markup extension 构建，组件会提供合适的默认尺寸：

```xml
<Button Content="保存" m3:MaterialButton.Icon="{m3:Symbol Save}" />
<TextBox m3:MaterialTextField.LeadingIcon="{m3:Symbol Search}" />
<m3:NavigationRailItem Icon="{m3:Symbol Home, Fill=1}" Label="首页" />
```

需要显式大小时用 `{m3:Symbol Home, Size=32}`，或给 MaterialSymbol 设置 Width / Height。
自定义图标仍可直接传 Control；数据图标使用对应的 IconTemplate：

```xml
<m3:NavigationRailItem Icon="{Binding Destination}" Label="{Binding Title}" x:CompileBindings="False">
    <m3:NavigationRailItem.IconTemplate>
        <DataTemplate>
            <m3:MaterialSymbol Symbol="{Binding Symbol}" />
        </DataTemplate>
    </m3:NavigationRailItem.IconTemplate>
</m3:NavigationRailItem>
```

模板内的 DataContext 是 Icon 数据；Icon 为 null 时显式模板仍会创建内容。
模板可以共享，创建出来的图标控件实例不能同时用于多个槽。
IconButton 保留 `Symbol="Save"` 的专用入口。默认尺寸的继承与布局边界见[架构说明](ARCHITECTURE.md#颜色图标与阴影)。

- `RequestedThemeVariant="Default"` 跟随系统；`Light` / `Dark` 可固定外观，明暗资源变化无需替换组件 Theme
- 单个控件优先使用其原生属性、附加属性或命名主题；需要统一应用外观时，再使用系统/组件 Token 覆盖
- 排版及普通 TextBlock 的用法见 [Typography](../src/Material3Expressive/Foundation/Typography/README.md)
- Token 解析、颜色、资源作用域及动画职责见 [架构说明](ARCHITECTURE.md)；组件专属默认值见各组件 README
- 外观依赖真实字体与平台渲染，构建或 headless 测试通过不等于各平台文字、IME 和视觉一致性已验收

### Compact 布局密度

默认 Standard 跟随固定 Compose 基线。桌面应用可在应用、窗口或局部资源中合并下面的 `MaterialResource`，启用适合键盘和鼠标操作的 Compact。
单行无标签字段高 32 DIP，短菜单项和建议行高 28 DIP。交互布局、字号与行高、图标和圆角一起调整，字号缩放仍能独立配置。[组件行为和自定义示例](COMPACT_DENSITY.md)

```xml
<Grid.Resources>
    <ResourceDictionary>
        <ResourceDictionary.MergedDictionaries>
            <m3:MaterialResource>
                <m3:CompactDensityTokenSource />
            </m3:MaterialResource>
        </ResourceDictionary.MergedDictionaries>
    </ResourceDictionary>
</Grid.Resources>
```

运行 `dotnet run --project src/Material3Expressive.Catalog -- --density` 可并排操作两套表单并放大文字。ControlCatalog 的 **Color & Density** 页面还可以切换全局密度。
覆盖顺序见 [Token 与主题资源系统](ARCHITECTURE.md#token-与主题资源系统)。

继续阅读 [Button](../src/Material3Expressive/Components/Button/README.md) 或
[TextField](../src/Material3Expressive/Components/TextField/README.md)，或从[全部组件](COMPONENTS.md)查找其他入口。
