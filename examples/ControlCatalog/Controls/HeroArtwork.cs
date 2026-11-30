using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;
using ControlCatalog.Models;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using MaterialShapes;

namespace ControlCatalog.Controls;

/// <summary>
/// Expressive geometric hero panel inspired by m3.material.io, built directly with
/// MaterialSurface + MaterialShapeCatalog polygons and reactive M3 color tokens.
/// </summary>
public sealed class HeroArtwork : Border
{
    public static readonly StyledProperty<HeroArtworkKind> KindProperty =
        AvaloniaProperty.Register<HeroArtwork, HeroArtworkKind>(nameof(Kind), HeroArtworkKind.Overview);

    public HeroArtworkKind Kind
    {
        get => GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public HeroArtwork()
    {
        CornerRadius = new CornerRadius(28);
        ClipToBounds = true;
        MinHeight = 200;
        BuildArtwork();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == KindProperty)
            BuildArtwork();
    }

    private void BuildArtwork()
    {
        var canvas = new Grid();
        BindBackground(this, Kind switch
        {
            HeroArtworkKind.Overview => MaterialTokens.Sys.Color.PrimaryContainer,
            HeroArtworkKind.Native => MaterialTokens.Sys.Color.SecondaryContainer,
            HeroArtworkKind.Expressive => MaterialTokens.Sys.Color.TertiaryContainer,
            HeroArtworkKind.Scaffold => MaterialTokens.Sys.Color.SurfaceContainerHigh,
            HeroArtworkKind.Foundation => MaterialTokens.Sys.Color.PrimaryContainer,
            _ => MaterialTokens.Sys.Color.PrimaryContainer
        });

        switch (Kind)
        {
            case HeroArtworkKind.Overview:
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.SoftBurst, MaterialTokens.Sys.Color.Tertiary, 190, 190, -24, -40, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Top, 0.92));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Clover4Leaf, MaterialTokens.Sys.Color.Primary, 175, 175, 22, 16, Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Center, 0.9));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Triangle, MaterialTokens.Sys.Color.Secondary, 118, 118, 0, -14, Avalonia.Layout.HorizontalAlignment.Center, Avalonia.Layout.VerticalAlignment.Bottom, 0.95));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Cookie7Sided, MaterialTokens.Sys.Color.SurfaceContainerLowest, 82, 82, -32, -22, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Bottom, 0.85));
                break;

            case HeroArtworkKind.Native:
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Pill, MaterialTokens.Sys.Color.Primary, 180, 96, 18, 22, Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Top, 0.88));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Arch, MaterialTokens.Sys.Color.Tertiary, 150, 150, -18, -16, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Bottom, 0.92));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Cookie4Sided, MaterialTokens.Sys.Color.Secondary, 110, 110, 26, -18, Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Bottom, 0.88));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Circle, MaterialTokens.Sys.Color.SurfaceContainerLowest, 70, 70, -24, 24, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Top, 0.85));
                break;

            case HeroArtworkKind.Expressive:
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Flower, MaterialTokens.Sys.Color.Primary, 185, 185, -18, -28, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Top, 0.92));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Cookie9Sided, MaterialTokens.Sys.Color.Tertiary, 150, 150, 16, -16, Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Bottom, 0.9));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Gem, MaterialTokens.Sys.Color.Secondary, 108, 108, 0, 18, Avalonia.Layout.HorizontalAlignment.Center, Avalonia.Layout.VerticalAlignment.Top, 0.92));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Sunny, MaterialTokens.Sys.Color.PrimaryContainer, 92, 92, -26, -16, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Bottom, 0.95));
                break;

            case HeroArtworkKind.Scaffold:
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Slanted, MaterialTokens.Sys.Color.Primary, 170, 130, 18, 18, Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Top, 0.88));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.ClamShell, MaterialTokens.Sys.Color.TertiaryContainer, 175, 150, -18, -20, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Bottom, 0.95));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Diamond, MaterialTokens.Sys.Color.Secondary, 104, 104, 34, -18, Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Bottom, 0.9));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Cookie6Sided, MaterialTokens.Sys.Color.Tertiary, 96, 96, -24, 18, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Top, 0.9));
                break;

            case HeroArtworkKind.Foundation:
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.VerySunny, MaterialTokens.Sys.Color.Tertiary, 195, 195, -24, 0, Avalonia.Layout.HorizontalAlignment.Right, Avalonia.Layout.VerticalAlignment.Center, 0.9));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Clover8Leaf, MaterialTokens.Sys.Color.Primary, 155, 155, 18, 18, Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Top, 0.92));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Heart, MaterialTokens.Sys.Color.Secondary, 108, 108, 28, -14, Avalonia.Layout.HorizontalAlignment.Left, Avalonia.Layout.VerticalAlignment.Bottom, 0.92));
                canvas.Children.Add(MakeShape(MaterialShapeCatalog.Circle, MaterialTokens.Sys.Color.SurfaceContainerLowest, 76, 76, 0, 0, Avalonia.Layout.HorizontalAlignment.Center, Avalonia.Layout.VerticalAlignment.Center, 0.82));
                break;
        }

        Child = canvas;
    }

    private static MaterialSurface MakeShape(
        RoundedPolygon polygon,
        MaterialTokenKey<Color> token,
        double width,
        double height,
        double offsetX,
        double offsetY,
        Avalonia.Layout.HorizontalAlignment hAlign,
        Avalonia.Layout.VerticalAlignment vAlign,
        double opacity)
    {
        var surface = new MaterialSurface
        {
            Width = width,
            Height = height,
            Opacity = opacity,
            HorizontalAlignment = hAlign,
            VerticalAlignment = vAlign,
            Margin = new Thickness(
                hAlign == Avalonia.Layout.HorizontalAlignment.Left ? offsetX : 0,
                vAlign == Avalonia.Layout.VerticalAlignment.Top ? offsetY : 0,
                hAlign == Avalonia.Layout.HorizontalAlignment.Right ? -offsetX : 0,
                vAlign == Avalonia.Layout.VerticalAlignment.Bottom ? -offsetY : 0),
            Shape = new RoundedPolygonShape { Polygon = polygon }
        };

        BindBackground(surface, token);
        return surface;
    }

    private static void BindBackground(Control target, MaterialTokenKey<Color> token)
    {
        var property = target is Border ? Border.BackgroundProperty : MaterialSurface.BackgroundProperty;
        target.BindTokenBrush(property, token);
    }
}
