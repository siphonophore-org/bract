using System;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services.Posters;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// Any design can show the item's logo. When the item has none, the fallback draws nothing or the
/// name as a text logo.
/// </summary>
public class ShowLogoTests
{
    /// <summary>A design saved with the Logo style opens as Standard showing the logo.</summary>
    [Fact]
    public void UpgradeLogoStyle_TurnsTheLogoStyleIntoStandardShowingTheLogo()
    {
        var settings = new PosterSettings { PosterStyle = PosterStyle.Logo, LogoFallback = LogoFallback.Nothing };

        Assert.True(settings.UpgradeLogoStyle());
        Assert.Equal(PosterStyle.Standard, settings.PosterStyle);
        Assert.True(settings.ShowLogo);
        Assert.Equal(LogoFallback.Text, settings.LogoFallback);
    }

    [Fact]
    public void UpgradeLogoStyle_LeavesEveryOtherStyleAlone()
    {
        var settings = new PosterSettings { PosterStyle = PosterStyle.Frame };

        Assert.False(settings.UpgradeLogoStyle());
        Assert.Equal(PosterStyle.Frame, settings.PosterStyle);
        Assert.False(settings.ShowLogo);
    }

    /// <summary>With no logo, Nothing leaves the poster as it is without the logo, and Text draws the name.</summary>
    [Fact]
    public void Fallback_DrawsNothingOrTheNameAsATextLogo()
    {
        var withoutLogo = Draw(showLogo: false, LogoFallback.Text);
        var nothing = Draw(showLogo: true, LogoFallback.Nothing);
        var text = Draw(showLogo: true, LogoFallback.Text);

        Assert.Equal(withoutLogo, nothing);
        Assert.NotEqual(withoutLogo, text);
    }

    /// <summary>
    /// A text logo filled with a frame, on a design with no canvas, takes its color instead, since
    /// the clear canvas has nothing to fill the letters with.
    /// </summary>
    [Fact]
    public void Fallback_AFrameFillOnAClearCanvasTakesItsColor()
    {
        var design = new LogoSettings { Fill = LogoFill.Photo, Color = "#FFFFFFFF" };
        var withoutLogo = Draw(showLogo: false, LogoFallback.Text, design, CanvasSource.None);
        var text = Draw(showLogo: true, LogoFallback.Text, design, CanvasSource.None);

        Assert.NotEqual(withoutLogo, text);
    }

    private static byte[] Draw(bool showLogo, LogoFallback fallback, LogoSettings? design = null, CanvasSource source = CanvasSource.Extract)
    {
        var generator = new StandardPosterGenerator(NullLogger<StandardPosterGenerator>.Instance)
        {
            LogoDesigns = _ => design ?? new LogoSettings { Color = "#FFFFFFFF" }
        };
        var settings = new PosterSettings
        {
            ShowPrimary = false,
            ShowSecondary = false,
            ShowLogo = showLogo,
            LogoFallback = fallback,
            CanvasSource = source
        };

        using var canvas = new SKBitmap(600, 900);
        canvas.Erase(source == CanvasSource.None ? SKColors.Transparent : SKColors.DarkSlateBlue);
        var bytes = generator.Generate(canvas, new ArtworkSubject { SeriesName = "Andor" }, settings);

        Assert.NotNull(bytes);
        return bytes;
    }
}
