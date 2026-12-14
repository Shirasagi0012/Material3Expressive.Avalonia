using Avalonia;
using Avalonia.Headless;
using MaterialSymbols.Avalonia;
using MaterialTypography.Roboto;
using Xunit;

[assembly: AvaloniaTestApplication(typeof(Reply.Tests.ReplyTestApp))]
[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace Reply.Tests;

public static class ReplyTestApp
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<Reply.App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false, ShouldRenderOnUIThread = true })
            .WithRobotoFont()
            .UseRoundedSymbols();
}
