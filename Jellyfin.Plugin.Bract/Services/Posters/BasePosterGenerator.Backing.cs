using System;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Utilities;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Services.Posters
{
    /// <summary>
    /// The drop shadow or bloom a design can draw behind its logo or static graphic, so it stands
    /// out from a busy picture. Both are sized from the shorter side of what they sit behind, so
    /// a wide logo and a square graphic get the same weight.
    /// </summary>
    public abstract partial class BasePosterGenerator
    {
        // How far the drop shadow falls, down and to the right.
        private const float ShadowOffsetRatio = 0.05f;

        // How soft the drop shadow's edge is.
        private const float ShadowBlurRatio = 0.03f;

        // How far the bloom's solid part reaches past each edge.
        private const float BloomPadRatio = 0.15f;

        // How soft the bloom's edge is. A blur this wide turns the solid part into a pool of light
        // that fades out a little way past the logo, with no edge of its own.
        private const float BloomBlurRatio = 0.15f;

        // A blur's visible reach is about three times its sigma.
        private const float BlurReach = 3f;

        // BackingReach
        // How far past its rect a backing can paint, so a claim can include it.
        private static float BackingReach(Backing backing, SKRect rect)
        {
            var side = Math.Min(rect.Width, rect.Height);
            return backing switch
            {
                Backing.Shadow => side * (ShadowOffsetRatio + (ShadowBlurRatio * BlurReach)),
                Backing.Bloom => side * (BloomPadRatio + (BloomBlurRatio * BlurReach)),
                _ => 0f
            };
        }

        // Claimed
        // The rect a logo or graphic claims, grown by what its backing paints past it, so a later
        // layer keeps clear of the shadow or bloom too.
        private static SKRect Claimed(SKRect rect, Backing backing)
        {
            var reach = BackingReach(backing, rect);
            return reach > 0f ? SKRect.Inflate(rect, reach, reach) : rect;
        }

        // DrawWithBacking
        // Draws the backing, then the logo or graphic over it. A drop shadow is cast from the
        // image's own shape, so it follows the letters of a logo. A bloom is a soft rounded pool
        // just larger than the image's box.
        private static void DrawWithBacking(SKCanvas canvas, SKRect rect, Backing backing, string color, Action<SKPaint> draw)
        {
            var side = Math.Min(rect.Width, rect.Height);
            if (backing != Backing.None && side > 0f)
            {
                var tint = ColorUtils.ParseHexColor(color);
                if (backing == Backing.Shadow)
                {
                    var offset = side * ShadowOffsetRatio;
                    var sigma = side * ShadowBlurRatio;
                    using var shadow = new SKPaint
                    {
                        IsAntialias = true,
                        ImageFilter = SKImageFilter.CreateDropShadowOnly(offset, offset, sigma, sigma, tint)
                    };
                    draw(shadow);
                }
                else
                {
                    var pad = side * BloomPadRatio;
                    var pool = SKRect.Inflate(rect, pad, pad);
                    var corner = Math.Min(pool.Width, pool.Height) / 2f;
                    using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, side * BloomBlurRatio);
                    using var bloom = new SKPaint
                    {
                        IsAntialias = true,
                        Color = tint,
                        MaskFilter = blur,
                        IsDither = true
                    };
                    canvas.DrawRoundRect(pool, corner, corner, bloom);
                }
            }

            using var paint = new SKPaint { IsAntialias = true };
            draw(paint);
        }
    }
}
