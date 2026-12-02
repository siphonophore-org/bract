using System;
using System.IO;
using Jellyfin.Plugin.Bract.Utilities;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// A picture is decoded only as large as the place it is going, and never smaller.
/// </summary>
public class FrameDecoderTests
{
    [Theory]
    [InlineData(3840, 2160, 960, 540, 0.25f)]
    [InlineData(3840, 2160, 961, 540, 0.375f)]
    [InlineData(3840, 2160, 1280, 1080, 0.5f)]
    [InlineData(3840, 2160, 100, 100, 0.125f)]
    [InlineData(1920, 1080, 1920, 1080, 1f)]
    [InlineData(1280, 720, 1920, 1080, 1f)]
    [InlineData(0, 0, 100, 100, 1f)]
    public void TheScaleIsTheSmallestEighthThatCoversTheBox(int sourceWidth, int sourceHeight, float width, float height, float expected)
    {
        Assert.Equal(expected, FrameDecoder.CoverScale(sourceWidth, sourceHeight, width, height));
    }

    [Fact]
    public void AFrameIsDecodedSmallerButStillCoversItsBox()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jpg");
        try
        {
            using (var bitmap = new SKBitmap(1920, 1080, SKColorType.Rgba8888, SKAlphaType.Premul))
            {
                bitmap.Erase(new SKColor(40, 90, 160));
                using var image = SKImage.FromBitmap(bitmap);
                using var data = image.Encode(SKEncodedImageFormat.Jpeg, 90);
                File.WriteAllBytes(path, data.ToArray());
            }

            using var decoded = FrameDecoder.DecodeToCover(path, 400, 300);

            Assert.NotNull(decoded);
            Assert.InRange(decoded!.Width, 400, 1919);
            Assert.InRange(decoded.Height, 300, 1079);
            Assert.Equal(1920f / 1080f, decoded.Width / (float)decoded.Height, 2);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void AFileThatCannotBeReadGivesNothing()
    {
        Assert.Null(FrameDecoder.DecodeToCover(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".jpg"), 100, 100));
    }
}
