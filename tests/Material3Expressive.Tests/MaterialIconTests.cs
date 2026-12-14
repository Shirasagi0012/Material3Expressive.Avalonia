using System.ComponentModel;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Material3Expressive.Components;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialIconTests
{
    [AvaloniaTheory]
    [InlineData(32, 16, 100, 100, 32, 16)]
    [InlineData(32, 16, 20, 100, 20, 10)]
    [InlineData(32, 16, 100, 8, 16, 8)]
    [InlineData(double.NaN, double.NaN, 100, 100, 24, 24)]
    [InlineData(double.PositiveInfinity, double.PositiveInfinity, 18, 30, 18, 24)]
    [InlineData(0, 0, 100, 100, 0, 0)]
    public void IntrinsicSizing_UsesFitAndFallback(double width, double height, double maxWidth, double maxHeight, double expectedWidth, double expectedHeight)
    {
        var icon = new MaterialIcon { Source = new TestImage(new Size(width, height)) };
        var root = new Panel { Width = maxWidth, Height = maxHeight, Children = { icon } };
        var window = DialogTests.Show(root);
        try { Assert.Equal(new Size(expectedWidth, expectedHeight), icon.Bounds.Size); }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitDimensions_InheritedTint_AndMutableDrawingRemainLive()
    {
        var image = new DrawingImage(new GeometryDrawing { Brush = Brushes.Blue, Geometry = new RectangleGeometry(new Rect(0, 0, 32, 16)) });
        var icon = new MaterialIcon { Source = image };
        var root = new StackPanel { Children = { icon } };
        TextElement.SetForeground(root, Brushes.Red);
        var window = DialogTests.Show(root);
        try
        {
            Assert.Equal(Brushes.Red, icon.Foreground);
            Assert.Equal(new Size(32, 16), icon.Bounds.Size);
            image.Drawing = new GeometryDrawing { Brush = Brushes.Green, Geometry = new RectangleGeometry(new Rect(0, 0, 40, 20)) };
            window.UpdateLayout(); Assert.Equal(new Size(40, 20), icon.Bounds.Size);
            icon.Width = 80; window.UpdateLayout(); Assert.Equal(new Size(80, 20), icon.Bounds.Size);
            icon.MinHeight = 60; window.UpdateLayout(); Assert.Equal(new Size(80, 60), icon.Bounds.Size);
            icon.Foreground = Brushes.Gold; TextElement.SetForeground(root, Brushes.Blue);
            Assert.Equal(Brushes.Gold, icon.Foreground);
            icon.ClearValue(MaterialIcon.ForegroundProperty); Assert.Equal(Brushes.Blue, icon.Foreground);
            root.Children.Clear();
            image.Drawing = new GeometryDrawing { Geometry = new RectangleGeometry(new Rect(0, 0, 20, 10)) };
            icon.ClearValue(Control.WidthProperty); icon.ClearValue(Control.MinHeightProperty);
            root.Children.Add(icon); window.UpdateLayout(); Assert.Equal(new Size(20, 10), icon.Bounds.Size);
            icon.Source = null; window.UpdateLayout(); Assert.Equal(new Size(24, 24), icon.Bounds.Size);
            window.Resources[MaterialTokens.Comp.IconButtonSmall.IconSize] = 28d; window.UpdateLayout();
            Assert.Equal(new Size(28, 28), icon.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void HighDpiCropUsesSourcePixelsBeforeFittingAndTinting(bool tint)
    {
        var bitmap = new WriteableBitmap(new PixelSize(64, 32), new Vector(192, 192), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using (var pixels = bitmap.Lock())
        {
            var data = new byte[pixels.RowBytes * pixels.Size.Height];
            for (var y = 16; y < 32; y++)
            for (var x = 32; x < 48; x++)
            {
                var offset = y * pixels.RowBytes + x * 4;
                data[offset + 2] = data[offset + 3] = 255;
            }
            Marshal.Copy(data, 0, pixels.Address, data.Length);
        }
        using var crop = new CroppedBitmap(bitmap, new PixelRect(32, 16, 32, 16));
        var icon = new MaterialIcon { Source = crop, Foreground = Brushes.Blue, IsTintEnabled = tint };
        var window = DialogTests.Show(new Border { Child = icon, Background = Brushes.White });
        try
        {
            Assert.Equal(new Size(16, 8), icon.Bounds.Size);
            using var frame = window.CaptureRenderedFrame()!;
            Assert.Equal(tint ? (0, 0, 255) : (255, 0, 0), Read(frame, 4, 4));
            Assert.Equal((255, 255, 255), Read(frame, 12, 4));

            crop.SourceRect = default;
            window.UpdateLayout();
            Assert.Equal(new Size(32, 16), icon.Bounds.Size);
            using var all = window.CaptureRenderedFrame()!;
            Assert.Equal(tint ? (0, 0, 255) : (255, 0, 0), Read(all, 20, 12));
            Assert.Equal((255, 255, 255), Read(all, 4, 4));
        }
        finally { window.Close(); }

        (int, int, int) Read(WriteableBitmap frame, double x, double y)
        {
            var point = icon.TranslatePoint(new Point(x, y), window)!.Value;
            return RenderedPixels.PixelAt(frame, (int)(point.X * window.RenderScaling), (int)(point.Y * window.RenderScaling));
        }
    }

    [AvaloniaFact]
    public void CroppedBitmapRemeasuresWhenTheCropOrBackingImageChanges()
    {
        using var bitmap = new WriteableBitmap(new PixelSize(40, 20), new Vector(96, 96), PixelFormat.Bgra8888, AlphaFormat.Premul);
        using var crop = new CroppedBitmap(bitmap, new PixelRect(0, 0, 20, 10));
        var icon = new MaterialIcon { Source = crop };
        var window = DialogTests.Show(new Panel { Children = { icon } });
        try
        {
            Assert.Equal(new Size(20, 10), icon.Bounds.Size);
            crop.SourceRect = new PixelRect(2, 2, 8, 12);
            window.UpdateLayout();
            Assert.Equal(new Size(8, 12), icon.Bounds.Size);
            crop.Source = null;
            window.UpdateLayout();
            Assert.Equal(default, icon.Bounds.Size);
            crop.Source = bitmap;
            window.UpdateLayout();
            Assert.Equal(new Size(8, 12), icon.Bounds.Size);
        }
        finally { window.Close(); crop.Source = null; }
    }

    [AvaloniaFact]
    public void MutableImageOnlyUpdatesItsAttachedConsumer()
    {
        var image = new MutableImage();
        var icon = new MaterialIcon { Source = image, IsTintEnabled = false };
        var root = new Panel { Children = { icon } };
        var window = DialogTests.Show(root);
        try
        {
            Assert.Equal(1, image.Observers);
            Assert.Equal(new Size(20, 10), icon.Bounds.Size);
            image.Update(new Size(30, 16), Brushes.Blue);
            window.UpdateLayout();
            Assert.Equal(new Size(30, 16), icon.Bounds.Size);
            var center = icon.TranslatePoint(new Point(15, 8), window)!.Value;
            using var blue = window.CaptureRenderedFrame()!;
            Assert.Equal((0, 0, 255), RenderedPixels.PixelAt(blue, (int)center.X, (int)center.Y));

            image.Update(image.Size, Brushes.Red);
            Assert.True(icon.IsMeasureValid);
            using var red = window.CaptureRenderedFrame()!;
            Assert.Equal((255, 0, 0), RenderedPixels.PixelAt(red, (int)center.X, (int)center.Y));
            root.Children.Clear();
            Assert.Equal(0, image.Observers);
            image.Update(new Size(14, 22), Brushes.Green);
            root.Children.Add(icon);
            window.UpdateLayout();
            Assert.Equal(new Size(14, 22), icon.Bounds.Size);
            Assert.Equal(1, image.Observers);
            icon.Source = new TestImage(new Size(20, 10));
            Assert.Equal(0, image.Observers);
        }
        finally { window.Close(); }
    }

    private sealed class MutableImage : IImage, INotifyPropertyChanged
    {
        private IBrush _fill = Brushes.Red;
        public int Observers => PropertyChanged?.GetInvocationList().Length ?? 0;
        public Size Size { get; private set; } = new(20, 10);
        public event PropertyChangedEventHandler? PropertyChanged;

        public void Update(Size size, IBrush fill)
        {
            var previous = Size;
            Size = size;
            _fill = fill;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(previous == size ? "Fill" : nameof(Size)));
        }

        public void Draw(DrawingContext context, Rect sourceRect, Rect destRect) => context.FillRectangle(_fill, destRect);
    }

    [AvaloniaFact]
    public void Description_ControlsImageSemanticsWithoutMakingItInteractive()
    {
        var icon = new MaterialIcon();
        var peer = ControlAutomationPeer.CreatePeerForElement(icon)!;
        Assert.Equal(AutomationControlType.Image, peer.GetAutomationControlType());
        Assert.False(peer.IsControlElement()); Assert.False(peer.IsContentElement());
        icon.ContentDescription = "Download";
        Assert.Equal("Download", peer.GetName()); Assert.True(peer.IsContentElement());
        AutomationProperties.SetName(icon, "Save file"); Assert.Equal("Save file", peer.GetName());
        Assert.False(icon.Focusable);
        Assert.Null(peer.GetProvider<Avalonia.Automation.Provider.IInvokeProvider>());
    }

    private sealed class TestImage(Size size) : IImage
    {
        public Size Size => size;
        public void Draw(DrawingContext context, Rect sourceRect, Rect destRect) => context.FillRectangle(Brushes.Red, destRect);
    }
}
