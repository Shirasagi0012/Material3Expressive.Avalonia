using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

internal sealed class AdaptiveNavigationDemo : Window
{
    private readonly TextBlock _sizeClass = new() { FontSize = 20 };

    private readonly NavigationSuiteScaffoldLayout _layout = new();
    private readonly ShortNavigationBar _bar = new();
    private readonly WideNavigationRail _rail = new();
    private readonly TextBlock _destination = new() { FontSize = 26, Text = "Inbox" };

    public AdaptiveNavigationDemo()
    {
        Title = "Adaptive navigation";
        Width = 740;
        Height = 560;
        foreach (var (name, mark) in new[] { ("Inbox", "I"), ("Archive", "A"), ("Settings", "S") })
        {
            var index = _bar.Items.Count;
            var barItem = new ShortNavigationBarItem { Label = name, Icon = new TextBlock { Text = mark }, IsSelected = index == 0 };
            var railItem = new WideNavigationRailItem { Label = name, Icon = new TextBlock { Text = mark }, IsSelected = index == 0 };
            barItem.Click += (_, _) => Select(index, name);
            railItem.Click += (_, _) => Select(index, name);
            _bar.Items.Add(barItem);
            _rail.Items.Add(railItem);
        }
        var toggle = new Button { Content = "Show / hide navigation" };
        toggle.Click += async (_, _) => await _layout.State.ToggleAsync();
        _layout.PrimaryActionContent = new Button { Content = "New message" };
        ((Button)_layout.PrimaryActionContent).Click += (_, _) => _destination.Text = "New message";
        _layout.Content = new StackPanel
        {
            Margin = new Thickness(24), Spacing = 12,
            Children = { _destination, _sizeClass, toggle, new TextBlock { Text = "Resize the window to cross a Material width or height breakpoint." } }
        };
        Content = _layout;
        SizeChanged += (_, _) => UpdateSizeClass();
        Opened += (_, _) => UpdateSizeClass();
    }

    private void Select(int index, string name)
    {
        _destination.Text = name;
        for (var i = 0; i < _bar.Items.Count; i++)
        {
            ((ShortNavigationBarItem)_bar.Items[i]!).IsSelected = i == index;
            ((WideNavigationRailItem)_rail.Items[i]!).IsSelected = i == index;
        }
    }

    private void UpdateSizeClass()
    {
        var size = WindowSizeClass.Calculate(this);
        var type = NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(size);
        _layout.NavigationSuiteType = type;
        var bottom = type != NavigationSuiteType.WideNavigationRailCollapsed;
        foreach (var item in _bar.Items.OfType<ShortNavigationBarItem>())
            item.IconPosition = type == NavigationSuiteType.ShortNavigationBarCompact ? NavigationItemIconPosition.Top : NavigationItemIconPosition.Start;
        _layout.NavigationSuite = bottom ? _bar : _rail;
        _sizeClass.Text = $"{size.WidthSizeClass} width · {size.HeightSizeClass} height";
    }
}
