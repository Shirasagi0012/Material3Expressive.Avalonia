using System.Runtime.InteropServices;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Material3Expressive.Tests;

internal static class RenderedPixels
{
    // Coordinates are in physical pixels. Preserve the stored channels, even for
    // premultiplied frames. Only opaque RGB is compared by these probes.
    internal static (int R, int G, int B) PixelAt(WriteableBitmap frame, int x, int y)
    {
        using var buffer = frame.Lock();
        if ((uint)x >= buffer.Size.Width) throw new ArgumentOutOfRangeException(nameof(x));
        if ((uint)y >= buffer.Size.Height) throw new ArgumentOutOfRangeException(nameof(y));
        if (buffer.Format != PixelFormat.Rgba8888 && buffer.Format != PixelFormat.Bgra8888)
            throw new NotSupportedException($"Expected 32-bit RGB capture, got {buffer.Format}.");

        var pixel = buffer.Address + y * buffer.RowBytes + x * 4;
        var first = Marshal.ReadByte(pixel);
        var green = Marshal.ReadByte(pixel, 1);
        var third = Marshal.ReadByte(pixel, 2);
        return buffer.Format == PixelFormat.Rgba8888 ? (first, green, third) : (third, green, first);
    }
}
