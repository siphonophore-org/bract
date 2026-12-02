using System;
using Jellyfin.Plugin.Bract.Utilities;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Services.Posters
{
    /// <summary>
    /// Makes the small copy of a rendered image that the Edit Images picker shows on its tiles.
    /// </summary>
    /// <remarks>
    /// Images are rendered at the video's own size, so a tile showing the image itself pulls a
    /// whole 4K picture to draw a card a few hundred pixels wide. The small copy is made up front,
    /// alongside the image, and parked in the same cache as an image of its own, so the route that
    /// serves it only ever looks one up.
    /// </remarks>
    public static class GeneratedThumbnail
    {
        /// <summary>The long side of a thumbnail, in pixels: a picker tile at twice its size.</summary>
        public const int LongSide = 640;

        // An image not much larger than a thumbnail is shown as it is.
        private const float WorthShrinking = 1.5f;

        private const int JpegQuality = 82;

        /// <summary>
        /// Returns a smaller copy of an encoded image in the same format, or null when the image is
        /// already small or cannot be read, in which case the image itself is shown.
        /// </summary>
        public static byte[]? Create(byte[] imageBytes, string contentType)
        {
            ArgumentNullException.ThrowIfNull(imageBytes);

            try
            {
                using var data = SKData.CreateCopy(imageBytes);
                using var codec = SKCodec.Create(data);
                if (codec == null)
                {
                    return null;
                }

                var source = codec.Info;
                var size = Fit(source.Width, source.Height);
                if (size == null)
                {
                    return null;
                }

                var (width, height) = size.Value;
                var decodeSize = codec.GetScaledDimensions(FrameDecoder.CoverScale(source.Width, source.Height, width, height));
                using var decoded = SKBitmap.Decode(codec, new SKImageInfo(decodeSize.Width, decodeSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
                if (decoded == null)
                {
                    return null;
                }

                using var small = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
                using (var canvas = new SKCanvas(small))
                {
                    canvas.Clear(SKColors.Transparent);
                    PaintFactory.DrawBitmap(
                        canvas,
                        decoded,
                        SKRect.Create(decoded.Width, decoded.Height),
                        SKRect.Create(width, height),
                        null,
                        RenderConstants.FastSampling);
                }

                var png = string.Equals(contentType, "image/png", StringComparison.OrdinalIgnoreCase);
                using var image = SKImage.FromBitmap(small);
                using var encoded = png
                    ? image.Encode(SKEncodedImageFormat.Png, 100)
                    : image.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);

                return encoded?.ToArray();
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
            {
                return null;
            }
        }

        /// <summary>
        /// The size a thumbnail of an image this large is drawn at, keeping its shape, or null when
        /// the image is small enough to be shown as it is.
        /// </summary>
        internal static (int Width, int Height)? Fit(int width, int height)
        {
            var longSide = Math.Max(width, height);
            if (width <= 0 || height <= 0 || longSide <= LongSide * WorthShrinking)
            {
                return null;
            }

            var scale = LongSide / (float)longSide;
            return (Math.Max(1, (int)MathF.Round(width * scale)), Math.Max(1, (int)MathF.Round(height * scale)));
        }
    }
}
