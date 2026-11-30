using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using ControlCatalog.Services;
using Material3Expressive.Foundation.Tokens;

namespace ControlCatalog;

public partial class App : Application
{
    public CatalogEnvironment Environment { get; } = new();

    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Resources.MergedDictionaries.OfType<MaterialResource>().FirstOrDefault() is { } envResource)
            Environment.Attach(this, envResource);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var initialRoute = ResolveInitialRoute(desktop.Args);
            desktop.MainWindow = new MainWindow(Environment, initialRoute);
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static string? ResolveInitialRoute(string[]? args)
    {
        if (args is null)
            return null;

        for (var i = 0; i < args.Length; i++)
        {
            if (args[i] is "--page" or "--entry" && i + 1 < args.Length)
                return args[i + 1];
        }

        return null;
    }
}
