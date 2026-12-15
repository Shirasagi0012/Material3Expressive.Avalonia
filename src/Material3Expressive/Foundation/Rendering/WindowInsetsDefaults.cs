using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Data.Converters;
using Avalonia.Markup.Xaml;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Markup.Xaml.MarkupExtensions.CompiledBindings;
using Avalonia.Media;
using Material3Expressive.Foundation.Tokens;

namespace Material3Expressive.Foundation.Rendering;

// Insets are physical. Only a Start edge depends on the consuming control's
// direction. Inheriting the readings keeps inline controls off window events.
internal sealed class WindowInsetsDefaults : AvaloniaObject
{
    public static readonly AttachedProperty<bool> ObserveProperty =
        AvaloniaProperty.RegisterAttached<WindowInsetsDefaults, TopLevel, bool>("Observe");
    public static bool GetObserve(TopLevel window) => window.GetValue(ObserveProperty);
    public static void SetObserve(TopLevel window, bool value) => window.SetValue(ObserveProperty, value);

    private static readonly AttachedProperty<PlatformWindowInsets?> ObserverProperty =
        AvaloniaProperty.RegisterAttached<WindowInsetsDefaults, TopLevel, PlatformWindowInsets?>("Observer");
    internal static readonly AttachedProperty<Thickness> SystemBarsProperty =
        AvaloniaProperty.RegisterAttached<WindowInsetsDefaults, Control, Thickness>("SystemBars", inherits: true);
    internal static readonly AttachedProperty<Thickness> KeyboardProperty =
        AvaloniaProperty.RegisterAttached<WindowInsetsDefaults, Control, Thickness>("Keyboard", inherits: true);

    static WindowInsetsDefaults() => ObserveProperty.Changed.AddClassHandler<TopLevel>((window, _) =>
    {
        if (!GetObserve(window)) { Stop(window); return; }
        var observer = new PlatformWindowInsets(window, Publish, observeKeyboard: true);
        window.SetValue(ObserverProperty, observer);
        window.Closed += Closed;
        Publish();

        void Publish()
        {
            if (window.GetValue(ObserverProperty) is not { } current) return;
            window.SetValue(SystemBarsProperty, current.Read(true));
            window.SetValue(KeyboardProperty, current.Read(false, true));
        }
    });

    private static void Closed(object? sender, EventArgs e) => Stop((TopLevel)sender!);

    private static void Stop(TopLevel window)
    {
        window.Closed -= Closed;
        window.GetValue(ObserverProperty)?.Dispose();
        window.ClearValue(ObserverProperty);
        window.ClearValue(SystemBarsProperty);
        window.ClearValue(KeyboardProperty);
    }
}

internal enum WindowInsetEdges { All, HorizontalTop, HorizontalBottom, VerticalStart, SafeVertical, SafeBottom }

// Only Material theme setters use this fallback. Local values (including
// explicit zero), application styles and nonzero tokens remain authoritative.
internal sealed class WindowInsetsExtension(MaterialTokenKey<Thickness> key, WindowInsetEdges edges)
    : MarkupExtension, IMultiValueConverter
{
    public override BindingBase ProvideValue(IServiceProvider serviceProvider)
    {
        var binding = new MultiBinding { Priority = BindingPriority.Style, Converter = this };
        binding.Bindings.Add(new TokenExtension(key).ProvideValue(serviceProvider));
        binding.Bindings.Add(Self(WindowInsetsDefaults.SystemBarsProperty));
        if (edges == WindowInsetEdges.VerticalStart) binding.Bindings.Add(Self(Visual.FlowDirectionProperty));
        if (edges is WindowInsetEdges.SafeBottom or WindowInsetEdges.SafeVertical)
            binding.Bindings.Add(Self(WindowInsetsDefaults.KeyboardProperty));
        return binding;

        static CompiledBinding Self(AvaloniaProperty property) => new(new CompiledBindingPathBuilder()
            .Self().Property(property, PropertyInfoAccessorFactory.CreateAvaloniaPropertyAccessor).Build());
    }

    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values[0] is not Thickness configured) return AvaloniaProperty.UnsetValue;
        if (configured != default) return configured;
        if (values[1] is not Thickness bars) return default(Thickness);
        var keyboard = values.Count == 3 && values[2] is Thickness ime ? ime : default;
        return edges switch
        {
            WindowInsetEdges.HorizontalTop => new Thickness(bars.Left, bars.Top, bars.Right, 0),
            WindowInsetEdges.HorizontalBottom => new Thickness(bars.Left, 0, bars.Right, bars.Bottom),
            WindowInsetEdges.VerticalStart => values[2] is FlowDirection.RightToLeft
                ? new Thickness(0, bars.Top, bars.Right, bars.Bottom)
                : new Thickness(bars.Left, bars.Top, 0, bars.Bottom),
            WindowInsetEdges.SafeVertical => new Thickness(0, Math.Max(bars.Top, keyboard.Top), 0, Math.Max(bars.Bottom, keyboard.Bottom)),
            WindowInsetEdges.SafeBottom => new Thickness(0, 0, 0, Math.Max(bars.Bottom, keyboard.Bottom)),
            _ => bars
        };
    }
}
