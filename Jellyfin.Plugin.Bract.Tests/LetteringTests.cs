using System;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Utilities;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// The lettering painter must draw each fill, outline, and effect where it belongs, so a look reads
/// the same on a logo and on a poster's title.
/// </summary>
public class LetteringTests
{
    // A block of "letters" 100 wide and 100 tall in the middle of a 300 square canvas.
    private static readonly SKRect Block = new(100f, 100f, 200f, 200f);

    private static SKBitmap Paint(LetteringStyle style, float size = 100f)
    {
        var bitmap = new SKBitmap(new SKImageInfo(300, 300, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var path = new SKPath();
        path.AddRect(Block);
        Lettering.Paint(canvas, new[] { new LetterPath(path, size) }, style);
        return bitmap;
    }

    /// <summary>
    /// A solid color with nothing around it is plain, which lets text draw it the fast way.
    /// </summary>
    [Fact]
    public void ASolidColorWithNothingElseIsPlain()
    {
        Assert.True(new LetteringStyle().IsPlain);
        Assert.False(new LetteringStyle { Fill = TextFill.Gradient }.IsPlain);
        Assert.False(new LetteringStyle { Outline = true }.IsPlain);
        Assert.False(new LetteringStyle { Effect = TextEffect.Glow }.IsPlain);
    }

    /// <summary>
    /// A gradient runs from the text color at the top of the letters to the end color at the bottom.
    /// </summary>
    [Fact]
    public void AGradientRunsFromTheTextColorToTheEndColor()
    {
        using var bitmap = Paint(new LetteringStyle { Fill = TextFill.Gradient, Color = SKColors.Red, GradientColor = SKColors.Blue });

        var top = bitmap.GetPixel(150, 101);
        var bottom = bitmap.GetPixel(150, 198);
        Assert.True(top.Red > 230 && top.Blue < 30, $"top was {top}");
        Assert.True(bottom.Blue > 230 && bottom.Red < 30, $"bottom was {bottom}");
    }

    /// <summary>
    /// A metallic fill has a dark horizon just below the middle and bright metal above and below
    /// it, which is what reads as polish.
    /// </summary>
    [Fact]
    public void AMetallicFillHasADarkBandBelowTheMiddle()
    {
        using var bitmap = Paint(new LetteringStyle { Fill = TextFill.Metallic, Color = SKColors.White });

        static int Brightness(SKColor c) => c.Red + c.Green + c.Blue;
        var sky = bitmap.GetPixel(150, 105);
        var horizon = bitmap.GetPixel(150, 150);
        var ground = bitmap.GetPixel(150, 196);
        Assert.True(Brightness(horizon) < Brightness(sky) / 2, $"horizon {horizon} sky {sky}");
        Assert.True(Brightness(horizon) < Brightness(ground) / 2, $"horizon {horizon} ground {ground}");
    }

    /// <summary>
    /// An outline sits half outside the letters, in its own color.
    /// </summary>
    [Fact]
    public void AnOutlineIsDrawnJustOutsideTheLetters()
    {
        using var bitmap = Paint(new LetteringStyle { Color = SKColors.White, Outline = true, OutlineColor = SKColors.Red, OutlineWidth = 0.1f });

        var outside = bitmap.GetPixel(97, 150);
        var inside = bitmap.GetPixel(150, 150);
        Assert.Equal(SKColors.Red, outside);
        Assert.Equal(SKColors.White, inside);
    }

    /// <summary>
    /// A hard shadow, a long shadow, and an extrude all reach down and to the right in the effect
    /// color, and the long shadow reaches furthest.
    /// </summary>
    [Theory]
    [InlineData(TextEffect.HardShadow, 202)]
    [InlineData(TextEffect.Extrude, 208)]
    [InlineData(TextEffect.LongShadow, 240)]
    public void DepthEffectsReachDownAndRightInTheEffectColor(TextEffect effect, int reach)
    {
        using var bitmap = Paint(new LetteringStyle { Color = SKColors.White, Effect = effect, EffectColor = SKColors.Blue });

        var trail = bitmap.GetPixel(reach, reach);
        var above = bitmap.GetPixel(150, 95);
        Assert.Equal(SKColors.Blue, trail);
        Assert.Equal(0, above.Alpha);
    }

    /// <summary>
    /// A depth effect takes the effect color's opacity as a whole, rather than darkening where its
    /// stacked copies overlap.
    /// </summary>
    [Fact]
    public void ALongShadowHasOneEvenOpacity()
    {
        using var bitmap = Paint(new LetteringStyle { Color = SKColors.White, Effect = TextEffect.LongShadow, EffectColor = SKColors.Black.WithAlpha(128) });

        Assert.InRange(bitmap.GetPixel(205, 205).Alpha, 120, 136);
        Assert.InRange(bitmap.GetPixel(235, 235).Alpha, 120, 136);
    }

    /// <summary>
    /// A glow spills the text color past the letters on every side, and draws no dark shadow.
    /// </summary>
    [Fact]
    public void AGlowSpillsTheTextColorOnEverySide()
    {
        using var bitmap = Paint(new LetteringStyle { Color = SKColors.Lime, Effect = TextEffect.Glow, SoftShadow = true });

        foreach (var point in new[] { new SKPointI(150, 90), new SKPointI(90, 150), new SKPointI(210, 150), new SKPointI(150, 210) })
        {
            var halo = bitmap.GetPixel(point.X, point.Y);
            Assert.True(halo.Alpha > 0 && halo.Green > halo.Red, $"halo at {point} was {halo}");
        }
    }

    /// <summary>
    /// Neon draws the letters as tubes along their edges, so the inside of a wide letter stays open.
    /// </summary>
    [Fact]
    public void NeonLeavesTheInsideOfTheLettersOpen()
    {
        using var bitmap = Paint(new LetteringStyle { Color = SKColors.Magenta, Effect = TextEffect.Neon }, size: 40f);

        var edge = bitmap.GetPixel(100, 150);
        var middle = bitmap.GetPixel(150, 150);
        Assert.Equal(255, edge.Alpha);
        Assert.True(middle.Alpha < 200, $"middle was {middle}");
    }

    /// <summary>
    /// A photo fills the letters in place of the color.
    /// </summary>
    [Fact]
    public void APhotoFillsTheLetters()
    {
        using var photo = new SKBitmap(10, 10);
        photo.Erase(SKColors.Red);

        using var bitmap = Paint(new LetteringStyle { Color = SKColors.Blue, Photo = photo });

        var inside = bitmap.GetPixel(150, 150);
        Assert.True(inside.Red > 200 && inside.Blue < 40, $"inside was {inside}");
    }

    /// <summary>
    /// Mixing keeps the first color's opacity, so a tint built from a translucent color stays as
    /// translucent.
    /// </summary>
    [Fact]
    public void MixKeepsTheFirstColorsOpacity()
    {
        var mixed = Lettering.Mix(new SKColor(0, 0, 0, 100), SKColors.White, 0.5f);

        Assert.Equal(100, mixed.Alpha);
        Assert.InRange(mixed.Red, 127, 128);
    }

    /// <summary>
    /// Every metallic color has a stop to sit at.
    /// </summary>
    [Fact]
    public void EveryMetallicColorHasAStop()
    {
        Assert.Equal(Lettering.MetallicStops.Count, Lettering.MetallicColors(SKColors.Gold).Length);
    }
}
