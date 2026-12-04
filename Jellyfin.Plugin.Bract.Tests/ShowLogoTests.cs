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

    private static byte[] Draw(bool showLogo, LogoFallback fallback)
    {
        var generator = new StandardPosterGenerator(NullLogger<StandardPosterGenerator>.Instance)
        {
            LogoDesigns = _ => new LogoSettings { Color = "#FFFFFFFF" }
        };
        var settings = new PosterSettings
        {
            ShowPrimary = false,
            ShowSecondary = false,
            ShowLogo = showLogo,
            LogoFallback = fallback
        };

        using var canvas = new SKBitmap(600, 900);
        canvas.Erase(SKColors.DarkSlateBlue);
        var bytes = generator.Generate(canvas, new ArtworkSubject { SeriesName = "Andor" }, settings);

        Assert.NotNull(bytes);
        return bytes;
    }
}
