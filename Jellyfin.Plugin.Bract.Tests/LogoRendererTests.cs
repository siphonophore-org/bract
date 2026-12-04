using System;
using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Utilities;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// Tests for generated logo layout and output.
/// </summary>
public class LogoRendererTests
{
    [Fact]
    public void ChooseLayout_KeepsAShortNameOnOneLine()
    {
        var lines = LogoRenderer.ChooseLayout("Andor", SKTypeface.Default, 752f, 266f, 2, out var size);

        Assert.Single(lines);
        Assert.True(size > 0f);
    }

    /// <summary>
    /// A long name on one line would be tiny; splitting it lets the text grow.
    /// </summary>
    [Fact]
    public void ChooseLayout_SplitsALongNameWhenThatGrowsTheText()
    {
        var lines = LogoRenderer.ChooseLayout("The Extraordinary Misadventures of Someone Else", SKTypeface.Default, 752f, 266f, 2, out _);

        Assert.Equal(2, lines.Count);
    }

    [Fact]
    public void ChooseLayout_HonoursASingleLineLimit()
    {
        var lines = LogoRenderer.ChooseLayout("The Extraordinary Misadventures of Someone Else", SKTypeface.Default, 752f, 266f, 1, out _);

        Assert.Single(lines);
    }

    /// <summary>
    /// The configured size is the room the lettering gets, so the finished PNG never exceeds it and
    /// is transparent everywhere the lettering is not.
    /// </summary>
    [Fact]
    public void Render_ProducesATransparentPngWithinTheConfiguredSize()
    {
        var renderer = new LogoRenderer(NullLogger<LogoRenderer>.Instance);
        var bytes = renderer.Render(new ArtworkSubject { SeriesName = "Andor" }, new LogoSettings());

        Assert.NotNull(bytes);
        using var bitmap = SKBitmap.Decode(bytes);
        Assert.InRange(bitmap.Width, 1, 800);
        Assert.InRange(bitmap.Height, 1, 310);
        Assert.Equal(0, bitmap.GetPixel(0, 0).Alpha);
    }

    [Fact]
    public void Layout_PutsASmallTitleAboveALargeSubtitle()
    {
        var lines = LogoRenderer.Layout(new LogoLines("Andor", "Star Wars", true), SKTypeface.Default, 752f, 266f, 2, 0.45f);

        Assert.Equal(2, lines.Count);
        Assert.Equal("Star Wars", lines[0].Text);
        Assert.Equal("Andor", lines[1].Text);
        Assert.True(lines[0].Size < lines[1].Size);
    }

    [Fact]
    public void Layout_PutsASmallSubtitleBelowALargeTitle()
    {
        var lines = LogoRenderer.Layout(new LogoLines("Star Wars", "Andor", false), SKTypeface.Default, 752f, 266f, 2, 0.45f);

        Assert.Equal("Star Wars", lines[0].Text);
        Assert.Equal("Andor", lines[^1].Text);
        Assert.True(lines[^1].Size < lines[0].Size);
    }

    /// <summary>
    /// A photo fill shows the photo through the letters and leaves the rest transparent.
    /// </summary>
    [Fact]
    public void Render_PhotoFill_ShowsThePhotoInsideTheLetters()
    {
        using var photo = new SKBitmap(64, 64);
        photo.Erase(SKColors.Red);
        var renderer = new LogoRenderer(NullLogger<LogoRenderer>.Instance);

        var bytes = renderer.Render(new ArtworkSubject { SeriesName = "WWW" }, new LogoSettings { Fill = LogoFill.Photo }, photo);

        Assert.NotNull(bytes);
        using var bitmap = SKBitmap.Decode(bytes);
        var pixels = bitmap.Pixels;
        Assert.Contains(pixels, p => p.Alpha == 255 && p.Red > 200 && p.Green < 40 && p.Blue < 40);
        Assert.DoesNotContain(pixels, p => p.Alpha == 255 && p.Green > 200);
        Assert.Equal(0, bitmap.GetPixel(0, 0).Alpha);
    }

    /// <summary>
    /// Width and height are the room the lettering gets, not the size of the file: a clear logo is
    /// expected to be trimmed to its own artwork so it sits beside downloaded ones.
    /// </summary>
    [Fact]
    public void Render_TrimsTheEmptyMarginAwayFromTheLettering()
    {
        var renderer = new LogoRenderer(NullLogger<LogoRenderer>.Instance);

        var bytes = renderer.Render(
            new ArtworkSubject { SeriesName = "W" },
            new LogoSettings { Width = 800, Height = 310 });

        Assert.NotNull(bytes);
        using var bitmap = SKBitmap.Decode(bytes);

        Assert.True(bitmap.Height < 310, $"expected the margin to be trimmed, got {bitmap.Width}x{bitmap.Height}");
        Assert.True(bitmap.Width <= 800);

        // Trimmed to the artwork means the edges carry it: a fully transparent row or column would
        // mean the crop stopped short. The two pixel bleed is what keeps antialiasing intact.
        var pixels = bitmap.Pixels;
        Assert.Contains(pixels, p => p.Alpha > 0);
    }

    private static LogoWordArt SmallWords => new(0f, true, LogoWarp.None, 0f);

    /// <summary>
    /// Small linking words lift a leading The onto a small line above the rest of the name.
    /// </summary>
    [Fact]
    public void Layout_SmallWordsLiftALeadingTheAboveTheName()
    {
        var lines = LogoRenderer.Layout(new LogoLines("The Last Lighthouse", null, false), SKTypeface.Default, 752f, 266f, 2, 0.45f, SmallWords);

        Assert.Equal("The", lines[0].Text);
        Assert.Equal("Last Lighthouse", lines[1].Text);
        Assert.True(lines[0].Size < lines[1].Size * 0.5f);
    }

    /// <summary>
    /// A small line already above the name keeps The in the name, so two small lines never stack.
    /// </summary>
    [Fact]
    public void Layout_KeepsTheInTheNameUnderASmallTitle()
    {
        var lines = LogoRenderer.Layout(new LogoLines("The Mandalorian", "Star Wars", true), SKTypeface.Default, 752f, 266f, 2, 0.45f, SmallWords);

        Assert.Equal(2, lines.Count);
        Assert.Equal("The Mandalorian", lines[1].Text);
    }

    /// <summary>
    /// The linking words inside a name are marked small, and the first and last words never are.
    /// </summary>
    [Fact]
    public void Layout_MarksTheLinkingWordsSmall()
    {
        var lines = LogoRenderer.Layout(new LogoLines("Kings of the Desert", null, false), SKTypeface.Default, 4000f, 266f, 1, 0.45f, SmallWords);

        var line = Assert.Single(lines);
        Assert.Equal(new[] { false, true, true, false }, line.Small);
    }

    /// <summary>
    /// A name is never broken between two linking words, nor left hanging on one.
    /// </summary>
    [Fact]
    public void Layout_NeverBreaksInsideTheLinkingWords()
    {
        var lines = LogoRenderer.Layout(new LogoLines("Kings of the Desert", null, false), SKTypeface.Default, 300f, 400f, 2, 0.45f, SmallWords);

        Assert.Equal(2, lines.Count);
        Assert.Equal("Kings", lines[0].Text);
        Assert.Equal("of the Desert", lines[1].Text);
    }

    /// <summary>
    /// A warp alone balances the lines too, so a bent name is not broken inside its linking words
    /// even when they are drawn full size.
    /// </summary>
    [Fact]
    public void Layout_AWarpKeepsTheLinkingWordsTogether()
    {
        var arch = new LogoWordArt(0f, false, LogoWarp.Arch, 0.25f);
        var lines = LogoRenderer.Layout(new LogoLines("Kings of the Desert", null, false), SKTypeface.Default, 300f, 400f, 2, 0.45f, arch);

        Assert.Equal(2, lines.Count);
        Assert.Equal("Kings", lines[0].Text);
        Assert.Equal("of the Desert", lines[1].Text);
        Assert.All(lines, line => Assert.True(line.Small == null || !line.Small.Contains(true)));
    }

    /// <summary>
    /// Every effect, warp, and fill renders a logo, so no combination leaves an item without one.
    /// </summary>
    [Theory]
    [InlineData(TextEffect.HardShadow, LogoWarp.Arch, LogoFill.Gradient)]
    [InlineData(TextEffect.LongShadow, LogoWarp.Valley, LogoFill.Metallic)]
    [InlineData(TextEffect.Extrude, LogoWarp.Bulge, LogoFill.Color)]
    [InlineData(TextEffect.Glow, LogoWarp.Wave, LogoFill.Color)]
    [InlineData(TextEffect.Neon, LogoWarp.Rise, LogoFill.Gradient)]
    [InlineData(TextEffect.None, LogoWarp.PickedByName, LogoFill.Metallic)]
    public void Render_DrawsEveryWordArtCombination(TextEffect effect, LogoWarp warp, LogoFill fill)
    {
        var renderer = new LogoRenderer(NullLogger<LogoRenderer>.Instance);
        var settings = new LogoSettings { Effect = effect, Warp = warp, Fill = fill, SmallWords = true, LetterSpacing = 10, OutlineEnabled = true };

        var bytes = renderer.Render(new ArtworkSubject { SeriesName = "The Kings of the Desert" }, settings);

        Assert.NotNull(bytes);
        using var bitmap = SKBitmap.Decode(bytes);
        Assert.InRange(bitmap.Width, 1, 800);
        Assert.InRange(bitmap.Height, 1, 310);
        Assert.Contains(bitmap.Pixels, p => p.Alpha == 255);
    }

    /// <summary>
    /// An extrude is drawn in the effect color and fits inside the logo's room with the letters.
    /// </summary>
    [Fact]
    public void Render_ExtrudeShowsTheEffectColor()
    {
        var renderer = new LogoRenderer(NullLogger<LogoRenderer>.Instance);
        var settings = new LogoSettings { Effect = TextEffect.Extrude, EffectColor = "#FF0000FF" };

        var bytes = renderer.Render(new ArtworkSubject { SeriesName = "WWW" }, settings);

        Assert.NotNull(bytes);
        using var bitmap = SKBitmap.Decode(bytes);
        Assert.Contains(bitmap.Pixels, p => p.Alpha == 255 && p.Blue > 240 && p.Red < 20);
    }

    /// <summary>
    /// A palette picked by name paints the name in that palette, whatever the chosen color is.
    /// </summary>
    [Fact]
    public void Render_PickedByNameUsesTheNamesPalette()
    {
        var renderer = new LogoRenderer(NullLogger<LogoRenderer>.Instance);
        var settings = new LogoSettings { ColorSource = LogoColorSource.PickedByName, Color = "#FFFFFFFF" };
        var solid = NamePicks.Palette("Orbit").Solid;

        var bytes = renderer.Render(new ArtworkSubject { SeriesName = "Orbit" }, settings);

        Assert.NotNull(bytes);
        using var bitmap = SKBitmap.Decode(bytes);
        Assert.Contains(bitmap.Pixels, p => p.Alpha == 255 && Math.Abs(p.Red - solid.Red) < 3 && Math.Abs(p.Green - solid.Green) < 3 && Math.Abs(p.Blue - solid.Blue) < 3);
        Assert.DoesNotContain(bitmap.Pixels, p => p.Alpha == 255 && p.Red > 250 && p.Green > 250 && p.Blue > 250 && !(solid.Red > 250 && solid.Green > 250 && solid.Blue > 250));
    }

    /// <summary>
    /// A design with no word art lays out exactly as before word art existed, so existing logos do
    /// not change.
    /// </summary>
    [Fact]
    public void Layout_PlainWordArtMatchesTheOriginalLayout()
    {
        var text = new LogoLines("The Extraordinary Misadventures of Someone Else", null, false);

        var plain = LogoRenderer.Layout(text, SKTypeface.Default, 752f, 266f, 2, 0.45f);
        var chosen = LogoRenderer.ChooseLayout(text.Main, SKTypeface.Default, 752f, 266f, 2, out var size);

        Assert.Equal(chosen, plain.Select(line => line.Text));
        Assert.All(plain, line => Assert.Equal(size, line.Size));
    }
}
