using Avalonia;
using Avalonia.Headless;
using MaterialSymbols.Avalonia;
using MaterialTypography.Roboto;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(Catalog.Tests.CatalogTestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Catalog.Tests;

public static class CatalogTestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<ControlCatalog.App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false, ShouldRenderOnUIThread = true })
            .WithRobotoFont()
            .UseRoundedSymbols();
}
