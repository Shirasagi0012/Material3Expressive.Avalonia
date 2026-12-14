using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace Catalog.Demos.Player;

public sealed class ArtworkConverter : IValueConverter
{
    private static readonly CroppedBitmap[] Covers = LoadCovers();

    private static CroppedBitmap[] LoadCovers()
    {
        using var stream = AssetLoader.Open(new Uri("avares://Catalog/Demos/Player/Assets/Covers.jpg"));
        var source = new Bitmap(stream);
        var side = source.PixelSize.Width / 3;
        return Enumerable.Range(0, 9)
            .Select(i => new CroppedBitmap(source, new PixelRect(
                i % 3 * side + 3, i / 3 * side + 3, side - 6, side - 6)))
            .ToArray();
    }

    public object? Convert(object? value, Type type, object? parameter, CultureInfo culture) =>
        value is int id ? Covers[id] : null;

    public object ConvertBack(object? value, Type type, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
