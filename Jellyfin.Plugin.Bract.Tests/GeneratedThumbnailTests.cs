using Jellyfin.Plugin.Bract.Services.Posters;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// The small copy of a rendered image that the Edit Images picker shows on its tile.
/// </summary>
public class GeneratedThumbnailTests
{
    private static byte[] Encode(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        bitmap.Erase(new SKColor(40, 90, 160));
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    [Theory]
    [InlineData(3840, 2160, 640, 360)]
    [InlineData(2160, 3240, 427, 640)]
    [InlineData(2000, 2000, 640, 640)]
    public void ALargeImageIsFittedToTheLongSide(int width, int height, int expectedWidth, int expectedHeight)
    {
        Assert.Equal((expectedWidth, expectedHeight), GeneratedThumbnail.Fit(width, height));
    }

    [Theory]
    [InlineData(800, 310)]
    [InlineData(960, 540)]
    [InlineData(0, 0)]
    public void AnImageAlreadySmallIsShownAsItIs(int width, int height)
    {
        Assert.Null(GeneratedThumbnail.Fit(width, height));
    }

    [Theory]
    [InlineData(SKEncodedImageFormat.Jpeg, "image/jpeg")]
    [InlineData(SKEncodedImageFormat.Png, "image/png")]
    public void TheCopyKeepsTheShapeAndTheFormat(SKEncodedImageFormat format, string contentType)
    {
        var full = Encode(1920, 1080, format);

        var thumbnail = GeneratedThumbnail.Create(full, contentType);

        Assert.NotNull(thumbnail);
        Assert.True(thumbnail!.Length < full.Length || format == SKEncodedImageFormat.Png);

        using var data = SKData.CreateCopy(thumbnail);
        using var codec = SKCodec.Create(data);
        Assert.Equal(format, codec.EncodedFormat);
        Assert.Equal(640, codec.Info.Width);
        Assert.Equal(360, codec.Info.Height);
    }

    [Fact]
    public void BytesThatAreNotAnImageGiveNoCopy()
    {
        Assert.Null(GeneratedThumbnail.Create(new byte[] { 1, 2, 3, 4 }, "image/jpeg"));
    }
}
