using Avalonia.Controls;
using ControlCatalog.Controls;
using ControlCatalog.Services;

namespace ControlCatalog.Pages.Scaffolds;

internal sealed class ComponentSandboxWindow : SandboxWindow
{
    public ComponentSandboxWindow(CatalogEnvironment environment, string title, Control content)
        : base(environment, title)
    {
        SetSandboxContent(content);
    }
}
