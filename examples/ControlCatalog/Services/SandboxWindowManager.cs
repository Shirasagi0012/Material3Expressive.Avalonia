using Avalonia.Controls;
using ControlCatalog.Controls;

namespace ControlCatalog.Services;

public sealed class SandboxWindowManager
{
    private readonly Dictionary<string, SandboxWindow> _openWindows = new(StringComparer.OrdinalIgnoreCase);

    public SandboxWindow OpenOrActivate(
        string sandboxId,
        Func<SandboxWindow> factory,
        double? width = null,
        double? height = null)
    {
        if (_openWindows.TryGetValue(sandboxId, out var existing))
        {
            if (width is > 0)
                existing.Width = width.Value;
            if (height is > 0)
                existing.Height = height.Value;

            if (existing.WindowState == WindowState.Minimized)
                existing.WindowState = WindowState.Normal;

            existing.Activate();
            return existing;
        }

        var window = factory();
        if (width is > 0)
            window.Width = width.Value;
        if (height is > 0)
            window.Height = height.Value;

        _openWindows[sandboxId] = window;
        window.Closed += (_, _) => _openWindows.Remove(sandboxId);
        window.Show();
        return window;
    }

    public void CloseAll()
    {
        foreach (var window in _openWindows.Values.ToArray())
            window.Close();
    }
}
