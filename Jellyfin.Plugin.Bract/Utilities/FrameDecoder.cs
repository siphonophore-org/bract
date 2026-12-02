using System;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Utilities;

/// <summary>
/// Decodes a picture only as large as the place it is going.
/// </summary>
/// <remarks>
/// A JPEG can be decoded straight at any eighth of its size, which costs a fraction of decoding it
/// whole and shrinking it afterwards. A format that cannot is decoded at its own size, so the
/// result is always at least as large as asked for and never has to be enlarged.
/// </remarks>
public static class FrameDecoder
{
    // The steps a JPEG can be decoded at: one eighth to eight eighths.
    private const int Steps = 8;

    /// <summary>
    /// Decodes the file at the smallest size that still covers a box of the given size, keeping
    /// its shape. Returns null when the file cannot be read.
    /// </summary>
    public static SKBitmap? DecodeToCover(string path, float width, float height)
    {
        using var codec = SKCodec.Create(path);
        if (codec == null)
        {
            return null;
        }

        var size = codec.GetScaledDimensions(CoverScale(codec.Info.Width, codec.Info.Height, width, height));
        return SKBitmap.Decode(codec, new SKImageInfo(size.Width, size.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
    }

    /// <summary>
    /// The smallest eighth of the source that still covers the box on both sides. One when the
    /// source is no larger than the box, or when either has no size.
    /// </summary>
    internal static float CoverScale(int sourceWidth, int sourceHeight, float width, float height)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0 || width <= 0 || height <= 0)
        {
            return 1f;
        }

        var needed = Math.Max(width / sourceWidth, height / sourceHeight);
        var step = Math.Clamp((int)Math.Ceiling(needed * Steps), 1, Steps);
        return step / (float)Steps;
    }
}
