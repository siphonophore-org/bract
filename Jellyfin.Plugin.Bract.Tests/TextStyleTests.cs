using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Utilities;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// A poster's title and subtitle draw through a text style. A plain look must draw exactly as text
/// always has, and any word art must draw where the text would have been.
/// </summary>
public class TextStyleTests
{
    private static SKBitmap Draw(LetteringStyle? look, SKTextAlign align = SKTextAlign.Center, bool withShadow = true)
    {
        var bitmap = new SKBitmap(new SKImageInfo(400, 120, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        using var style = PaintFactory.CreateTextStyle(SKColors.White, 60f, SKTypeface.Default, 1080f, align, withShadow, look);
        float x = align switch { SKTextAlign.Left => 20f, SKTextAlign.Right => 380f, _ => 200f };
        style.Draw(canvas, "Harbor", x, 80f);
        return bitmap;
    }

    /// <summary>
    /// A plain look is drawn as text, pixel for pixel the same as no look at all.
    /// </summary>
    [Fact]
    public void APlainLookDrawsLikeNoLook()
    {
        using var none = Draw(null);
        using var plain = Draw(new LetteringStyle());

        Assert.Equal(none.Bytes, plain.Bytes);
    }

    /// <summary>
    /// Word art lands where the text would have been for each alignment, so a design's layout does
    /// not move when a look is added.
    /// </summary>
    [Theory]
    [InlineData(SKTextAlign.Left)]
    [InlineData(SKTextAlign.Center)]
    [InlineData(SKTextAlign.Right)]
    public void WordArtSitsWhereTheTextWas(SKTextAlign align)
    {
        using var text = Draw(null, align, withShadow: false);
        using var gradient = Draw(new LetteringStyle { Fill = TextFill.Gradient, GradientColor = SKColors.White }, align, withShadow: false);

        // Text and an outline are antialiased a little differently, so a pixel either way is the same place.
        var expected = Ink(text);
        var actual = Ink(gradient);
        Assert.InRange(actual.Left, expected.Left - 1, expected.Left + 1);
        Assert.InRange(actual.Top, expected.Top - 1, expected.Top + 1);
        Assert.InRange(actual.Right, expected.Right - 1, expected.Right + 1);
        Assert.InRange(actual.Bottom, expected.Bottom - 1, expected.Bottom + 1);
    }

    /// <summary>
    /// An outline paints its color around the title.
    /// </summary>
    [Fact]
    public void AnOutlineIsDrawnAroundTheText()
    {
        using var bitmap = Draw(new LetteringStyle { Outline = true, OutlineColor = SKColors.Red, OutlineWidth = 0.1f }, withShadow: false);

        Assert.Contains(bitmap.Pixels, p => p.Alpha == 255 && p.Red > 240 && p.Green < 20);
    }

    // Ink
    // The columns and rows that hold any drawn pixel.
    private static SKRectI Ink(SKBitmap bitmap)
    {
        int left = bitmap.Width, top = bitmap.Height, right = -1, bottom = -1;
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                if (bitmap.GetPixel(x, y).Alpha < 128)
                {
                    continue;
                }

                left = System.Math.Min(left, x);
                right = System.Math.Max(right, x);
                top = System.Math.Min(top, y);
                bottom = System.Math.Max(bottom, y);
            }
        }

        return new SKRectI(left, top, right, bottom);
    }
}
