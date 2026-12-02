using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Material3Expressive.Components;

internal sealed class RefreshVisualizerHost : Grid
{
    internal static readonly AttachedProperty<bool> IsDefaultIconProperty =
        AvaloniaProperty.RegisterAttached<RefreshVisualizerHost, AvaloniaObject, bool>("IsDefaultIcon");

    public static bool GetIsDefaultIcon(AvaloniaObject obj) => obj.GetValue(IsDefaultIconProperty);
    public static void SetIsDefaultIcon(AvaloniaObject obj, bool value) => obj.SetValue(IsDefaultIconProperty, value);

    public static readonly StyledProperty<double> ElevationProperty =
        AvaloniaProperty.Register<RefreshVisualizerHost, double>(nameof(Elevation));

    public double Elevation
    {
        get => GetValue(ElevationProperty);
        set => SetValue(ElevationProperty, value);
    }

    private RefreshVisualizer? _owner;
    private MaterialSurface? _surface;
    private Grid? _root;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _owner = TemplatedParent as RefreshVisualizer;
        _surface = Children.OfType<MaterialSurface>().FirstOrDefault(child => child.Name == "PART_Surface");
        _root = Children.OfType<Grid>().FirstOrDefault(child => child.Name == "PART_Root");
        if (_owner is not null) _owner.PropertyChanged += OnOwnerPropertyChanged;
        Update();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_owner is not null) _owner.PropertyChanged -= OnOwnerPropertyChanged;
        _owner = null;
        if (_surface is not null) _surface.Child = null;
        _surface = null;
        _root = null;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ElevationProperty) Update();
    }

    private void OnOwnerPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == RefreshVisualizer.RefreshVisualizerStateProperty ||
            e.Property == ContentControl.ContentProperty ||
            e.Property == Avalonia.Controls.Primitives.TemplatedControl.ForegroundProperty)
        {
            Update();
        }
    }

    private void Update()
    {
        if (_owner is not { } owner || _surface is not { } surface || _root is not { } root) return;

        var isDefault = owner.Content is AvaloniaObject content && GetIsDefaultIcon(content);
        var state = owner.GetValue(RefreshVisualizer.RefreshVisualizerStateProperty);
        var isRefreshing = isDefault && state == RefreshVisualizerState.Refreshing;

        surface.IsVisible = isDefault;
        surface.ShadowElevation = isDefault && state != RefreshVisualizerState.Idle ? Elevation : 0;

        // Keep PART_Root's layout bounds intact for RefreshVisualizer.CalculateAndSetOffsets
        // while hiding the native spinning icon during Refreshing.
        root.Opacity = isRefreshing ? 0 : 1;

        if (!isRefreshing)
        {
            if (surface.Child is not null) surface.Child = null;
            return;
        }

        if (surface.Child is not CircularProgressIndicator progress)
        {
            progress = new CircularProgressIndicator
            {
                IsIndeterminate = true,
                Width = 16,
                Height = 16,
                StrokeWidth = 2.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            surface.Child = progress;
        }

        if (owner.Foreground is ISolidColorBrush solid)
        {
            var alpha = (byte)Math.Clamp(Math.Floor(solid.Color.A * solid.Opacity + 0.5), 0, 255);
            progress.Color = Color.FromArgb(alpha, solid.Color.R, solid.Color.G, solid.Color.B);
        }
        else if (owner.Foreground is null)
        {
            progress.Color = Colors.Transparent;
        }
        else
        {
            progress.ClearValue(ProgressIndicator.ColorProperty);
        }
    }
}
