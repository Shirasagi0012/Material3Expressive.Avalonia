using Avalonia;
using Avalonia.Headless;
using Avalonia.Themes.Fluent;
using SmoothScroll.Avalonia.Controls;

namespace SmoothScroll.Avalonia.Tests;

// UI test classes share the named xUnit collection because Headless owns one
// assembly session and dispatcher. PerTest still creates a fresh application for each case.
public sealed class TestApplication : Application
{
    public TestApplication()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new ScrollViewDefaultTheme());
        Styles.Add(new ScrollViewerSmoothTheme());
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<TestApplication>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false
            });
}
