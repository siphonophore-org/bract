using System;
using System.IO;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Utilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Services.Posters
{
    /// <summary>
    /// The logo every design can show: the item's own logo, or its name drawn with a logo design
    /// when it has none.
    /// </summary>
    public abstract partial class BasePosterGenerator
    {
        // The logo is never squeezed below this share of the safe height, however much text is configured.
        private const float MinimumLogoAreaRatio = 0.2f;

        // Draws a design's text logo. It logs nothing of its own, since a failed text logo is
        // reported here with the design it belongs to.
        private static readonly LogoRenderer TextLogos = new(NullLogger<LogoRenderer>.Instance);

        /// <summary>
        /// Gets or sets where a text logo's design is looked up by id. Unset, it is the server's
        /// logo designs. The demo images set it, since they are drawn with no server running.
        /// </summary>
        public Func<Guid, LogoSettings>? LogoDesigns { get; set; }

        // RenderLogo
        // Draws the logo in the largest space the text leaves clear for its shape, placed by the
        // logo's position and alignment and no taller than its height setting, over its shadow or
        // bloom when it has one, then claims it so later layers keep clear. With no logo, the fallback decides between the name as a text
        // logo and nothing.
        protected void RenderLogo(SKCanvas canvas, ArtworkSubject subject, PosterSettings settings, int width, int height)
        {
            ArgumentNullException.ThrowIfNull(canvas);
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(settings);

            var loaded = LoadLogo(subject);
            var textDesign = loaded == null && settings.LogoFallback == LogoFallback.Text ? TextLogoDesign(settings) : null;
            if (loaded == null && textDesign == null)
            {
                return;
            }

            // A text logo is laid out in the room it is given, so its design's own size stands in
            // for its shape until it is drawn.
            var aspect = loaded != null
                ? (float)loaded.Width / Math.Max(1, loaded.Height)
                : (float)textDesign!.Width / Math.Max(1, textDesign.Height);
            var area = LogoArea(settings, width, height, aspect);
            var unit = SizeUnit(width, height);
            var tallest = Math.Min(unit * (Math.Clamp(settings.LogoHeight, 1f, 100f) / 100f), area.Height);

            using var logo = loaded ?? (area.Width > 0f && tallest > 0f ? DrawTextLogo(subject, textDesign!, settings, area.Width, tallest) : null);
            if (logo == null || area.Width <= 0f || tallest <= 0f)
            {
                return;
            }

            var logoAspect = (float)logo.Width / logo.Height;
            var logoHeight = tallest;
            var logoWidth = logoHeight * logoAspect;
            if (logoWidth > area.Width)
            {
                logoWidth = area.Width;
                logoHeight = logoWidth / logoAspect;
            }

            var x = settings.LogoAlignment switch
            {
                Alignment.Left => area.Left,
                Alignment.Right => area.Right - logoWidth,
                _ => area.MidX - (logoWidth / 2f)
            };
            var y = settings.LogoPosition switch
            {
                Position.Top => area.Top,
                Position.Bottom => area.Bottom - logoHeight,
                _ => area.MidY - (logoHeight / 2f)
            };

            var rect = SKRect.Create(x, y, logoWidth, logoHeight);
            Layout.Claim(Claimed(rect, settings.LogoBacking));

            var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
            DrawWithBacking(canvas, rect, settings.LogoBacking, settings.LogoBackingColor, paint => canvas.DrawImage(logo, rect, sampling, paint));
        }

        // LogoArea
        // The largest part of the safe area the text leaves clear for a logo of this shape. When
        // even that is too thin, a band is grown to the floor from the safe edge it touches, so
        // the logo is never lost.
        private SKRect LogoArea(PosterSettings settings, int width, int height, float aspect)
        {
            var safeArea = GetSafeAreaBounds(width, height, settings);
            var area = Layout.LargestClearArea(safeArea, aspect);
            var floor = safeArea.Height * MinimumLogoAreaRatio;
            if (area.Height >= floor)
            {
                return area;
            }

            var fromTop = area.IsEmpty || area.Top <= safeArea.Top + 0.5f;
            return fromTop
                ? SKRect.Create(safeArea.Left, safeArea.Top, safeArea.Width, floor)
                : SKRect.Create(safeArea.Left, safeArea.Bottom - floor, safeArea.Width, floor);
        }

        // LoadLogo
        // The logo selected for the item, its season, or its series, or null when there is none
        // or it cannot be read.
        private SKImage? LoadLogo(ArtworkSubject subject)
        {
            var path = subject.VideoMetadata?.LogoFilePath;
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return null;
            }

            try
            {
                return SKImage.FromEncodedData(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Logger.LogWarning(ex, "Could not read logo {Path}, so the fallback is drawn instead", path);
                return null;
            }
        }

        // TextLogoDesign
        // The logo design this design draws its text logo with.
        private LogoSettings TextLogoDesign(PosterSettings settings) =>
            LogoDesigns?.Invoke(settings.LogoTextDesign)
            ?? Plugin.Instance?.PosterConfigService?.GetLogoDesign(settings.LogoTextDesign)
            ?? new LogoSettings();

        // DrawTextLogo
        // The item's name drawn with the text logo design, laid out in the room the logo has, so
        // its word art matches the logos the Logos tool makes. A frame fill uses this poster's own
        // canvas, and its color when the canvas holds no picture.
        private SKImage? DrawTextLogo(ArtworkSubject subject, LogoSettings design, PosterSettings settings, float width, float height)
        {
            var sized = design.Clone();
            sized.Width = (int)MathF.Round(width);
            sized.Height = (int)MathF.Round(height);

            var photo = sized.Fill == LogoFill.Photo && settings.CanvasSource != CanvasSource.None && HasPicture(Source) ? Source : null;
            var image = TextLogos.RenderImage(subject, sized, photo);
            if (image == null)
            {
                Logger.LogDebug("No text logo could be drawn for {Name}", subject.SeriesName);
            }

            return image;
        }

        // HasPicture
        // Whether a canvas holds anything to see, sampled on a coarse grid. A blank canvas, drawn
        // when an item has no frames or art, is clear everywhere.
        private static bool HasPicture(SKBitmap? canvas)
        {
            if (canvas == null || canvas.Width == 0 || canvas.Height == 0)
            {
                return false;
            }

            const int Steps = 8;
            for (var row = 0; row < Steps; row++)
            {
                for (var column = 0; column < Steps; column++)
                {
                    var x = (int)((column + 0.5f) * canvas.Width / Steps);
                    var y = (int)((row + 0.5f) * canvas.Height / Steps);
                    if (canvas.GetPixel(x, y).Alpha > 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }
}
