using System;
using System.IO;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services.Posters;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// A design can draw a drop shadow or a bloom behind its logo and its static graphic. Neither is
/// drawn until it is chosen.
/// </summary>
public class BackingTests
{
    [Fact]
    public void Backing_IsOffByDefault()
    {
        var settings = new PosterSettings();

        Assert.Equal(Backing.None, settings.LogoBacking);
        Assert.Equal(Backing.None, settings.GraphicBacking);
    }

    [Theory]
    [InlineData(Backing.Shadow)]
    [InlineData(Backing.Bloom)]
    public void Logo_DrawsItsBackingBehindIt(Backing backing)
    {
        var plain = Draw(new PosterSettings { ShowLogo = true });
        var backed = Draw(new PosterSettings { ShowLogo = true, LogoBacking = backing });

        Assert.NotEqual(plain, backed);
    }

    [Theory]
    [InlineData(Backing.Shadow)]
    [InlineData(Backing.Bloom)]
    public void Graphic_DrawsItsBackingBehindIt(Backing backing)
    {
        var path = Path.Combine(Path.GetTempPath(), "bract-graphic-" + Guid.NewGuid().ToString("N") + ".png");
        using (var graphic = new SKBitmap(200, 200))
        {
            graphic.Erase(SKColors.Transparent);
            using (var canvas = new SKCanvas(graphic))
            using (var paint = new SKPaint { Color = SKColors.White, IsAntialias = true })
            {
                canvas.DrawCircle(100, 100, 80, paint);
            }

            using var data = graphic.Encode(SKEncodedImageFormat.Png, 100);
            File.WriteAllBytes(path, data.ToArray());
        }

        try
        {
            var plain = Draw(new PosterSettings { GraphicPath = path });
            var backed = Draw(new PosterSettings { GraphicPath = path, GraphicBacking = backing });

            Assert.NotEqual(plain, backed);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A shadow's or bloom's color with no alpha draws nothing, so the poster is unchanged.</summary>
    [Fact]
    public void Backing_WithAClearColorDrawsNothing()
    {
        var plain = Draw(new PosterSettings { ShowLogo = true });
        var clear = Draw(new PosterSettings { ShowLogo = true, LogoBacking = Backing.Bloom, LogoBackingColor = "#00000000" });

        Assert.Equal(plain, clear);
    }

    private static byte[] Draw(PosterSettings settings)
    {
        settings.ShowPrimary = false;
        settings.ShowSecondary = false;
        settings.LogoFallback = LogoFallback.Text;
        var generator = new StandardPosterGenerator(NullLogger<StandardPosterGenerator>.Instance)
        {
            LogoDesigns = _ => new LogoSettings { Color = "#FFFFFFFF" }
        };

        using var canvas = new SKBitmap(600, 900);
        canvas.Erase(SKColors.DarkSlateBlue);
        var bytes = generator.Generate(canvas, new ArtworkSubject { SeriesName = "Andor" }, settings);

        Assert.NotNull(bytes);
        return bytes;
    }
}
