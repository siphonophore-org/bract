using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Bract.Configuration;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Utilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Services.Posters
{
    /// <summary>
    /// Renders artwork against bundled demo art so the configuration UI can show a live preview of
    /// the current settings. Runs the same crop and generator pipeline the image providers use, but
    /// sourced from embedded sample images, so it needs no media, no IMediaEncoder, and no library.
    /// </summary>
    public class PreviewService
    {
        // Fixed sample metadata so previews read like a real item regardless of library state.
        private const string ShowName = "TV Show";
        private const string EpisodeName = "Episode Name";
        private const int SeasonNumber = 12;
        private const int EpisodeNumber = 7;
        private const int SeasonEpisodeCount = 10;
        private const int SeasonCount = 12;
        private const int ProductionYear = 2024;
        private const int SeriesFirstYear = 2008;
        private const string GenreName = "Drama";
        private const int MemberCount = 12;
        private static readonly long RuntimeTicks = new TimeSpan(2, 5, 0).Ticks;

        // How many colors the one demo poster is shown in, so a canvas of them reads as several films.
        private const int DemoPosterColors = 8;

        private readonly PosterGeneratorFactory _generators;
        private readonly PluginConfigurationAccess? _configuration;
        private readonly ILogger<PreviewService> _logger;
        private readonly CroppingService _croppingService;
        private readonly LogoRenderer _logoRenderer;
        private readonly string _assetRoot;
        private readonly object _assetLock = new object();
        private volatile string? _assetDir;

        // The demo pictures, decoded. A design page asks for three previews on every change, and
        // decoding a picture this size from disk costs more than drawing over it, so they are held
        // while previews keep coming and let go once the page has sat idle.
        private static readonly TimeSpan DemoImageIdle = TimeSpan.FromMinutes(5);
        private readonly ConcurrentDictionary<string, SKBitmap> _demoImages = new(StringComparer.Ordinal);
        private long _demoImagesUsed;
        private int _demoImagesWatched;

        /// <summary>
        /// Materializes the demo assets under the given directory. The plugin passes a directory
        /// of its own rather than the shared system temp directory: on a multi-user host /tmp is
        /// world-writable, so a fixed path there could be pre-created by another local user and
        /// have its files replaced with symlinks that this process would then follow.
        /// </summary>
        public PreviewService(ILoggerFactory loggerFactory, string assetRoot, PosterGeneratorFactory? generators = null, PluginConfigurationAccess? configuration = null)
        {
            ArgumentNullException.ThrowIfNull(loggerFactory);

            _generators = generators ?? new PosterGeneratorFactory(loggerFactory);
            _configuration = configuration;
            _logger = loggerFactory.CreateLogger<PreviewService>();
            _croppingService = new CroppingService(loggerFactory.CreateLogger<CroppingService>());
            _logoRenderer = new LogoRenderer(loggerFactory.CreateLogger<LogoRenderer>());
            _assetRoot = assetRoot;
        }

        // GeneratePreview
        // Renders a design against the demo artwork at one shape and returns JPEG bytes, or null on
        // failure. The shape decides the crop; the item kind decides the text.
        public byte[]? GeneratePreview(PosterSettings settings, ArtworkItemKind kind = ArtworkItemKind.Series, ArtworkShape shape = ArtworkShape.Landscape)
        {
            ArgumentNullException.ThrowIfNull(settings);

            var shaped = settings.Clone();
            shaped.Shape = shape;
            BasePosterGenerator.WithFrameExtraction(shaped, _configuration?.FrameExtraction);

            var assetDir = EnsureAssetsExtracted();
            var baseImage = DemoImage("demo-base.png");
            if (baseImage == null)
            {
                _logger.LogError("Failed to decode preview base image at {Path}", Path.Combine(assetDir, "demo-base.png"));
                return null;
            }

            var subject = CreateDemoSubject(kind, assetDir, baseImage.Width, baseImage.Height);

            var bytes = shaped.CanvasSource == CanvasSource.None
                ? RenderTransparentPoster(baseImage.Width, baseImage.Height, subject, shaped)
                : RenderPoster(baseImage, subject, shaped);

            if (bytes == null)
            {
                _logger.LogDebug("Preview generation returned no output for style {Style}", settings.PosterStyle);
            }

            return bytes;
        }

        // GenerateLogoPreview
        // Renders a logo design as PNG bytes, for the demo series or a sample name typed on the
        // Logos page so subtitle layouts can be tried. A photo fill uses the demo frame.
        public byte[]? GenerateLogoPreview(LogoSettings settings, string? sampleName = null)
        {
            ArgumentNullException.ThrowIfNull(settings);

            var assetDir = EnsureAssetsExtracted();
            var subject = CreateDemoSubject(ArtworkItemKind.Series, assetDir, 1920, 1080);

            if (!string.IsNullOrWhiteSpace(sampleName))
            {
                var name = sampleName.Trim();
                subject.SeriesName = name;
                subject.OriginalTitle = name;
                subject.SortTitle = name;
                subject.FolderName = name + " (2024) [tvdbid-000000]";
            }

            if (settings.Fill != LogoFill.Photo)
            {
                return _logoRenderer.Render(subject, settings);
            }

            return _logoRenderer.Render(subject, settings, DemoImage("demo-base.png"));
        }

        // DemoImage
        // A demo picture, decoded once and shared by every preview drawn while it is held. It is
        // marked immutable, so a render can only read it. Null when it cannot be decoded.
        private SKBitmap? DemoImage(string fileName)
        {
            Volatile.Write(ref _demoImagesUsed, Environment.TickCount64);

            if (_demoImages.TryGetValue(fileName, out var held))
            {
                return held;
            }

            var decoded = SKBitmap.Decode(Path.Combine(EnsureAssetsExtracted(), fileName));
            if (decoded == null)
            {
                return null;
            }

            decoded.SetImmutable();
            if (!_demoImages.TryAdd(fileName, decoded))
            {
                // Another preview decoded it first; this copy is nobody else's, so it can go now.
                decoded.Dispose();
                return _demoImages.TryGetValue(fileName, out held) ? held : null;
            }

            if (Interlocked.Exchange(ref _demoImagesWatched, 1) == 0)
            {
                _ = ReleaseDemoImagesWhenIdleAsync();
            }

            return decoded;
        }

        // ReleaseDemoImagesWhenIdleAsync
        // Lets the demo pictures go once no preview has asked for one for a while. They are dropped
        // rather than disposed, since a preview still drawing may hold one; the bitmap frees its
        // pixels when the last holder is done with it.
        private async Task ReleaseDemoImagesWhenIdleAsync()
        {
            try
            {
                while (true)
                {
                    await Task.Delay(DemoImageIdle).ConfigureAwait(false);

                    if (Environment.TickCount64 - Volatile.Read(ref _demoImagesUsed) >= DemoImageIdle.TotalMilliseconds)
                    {
                        // The watch ends before the pictures go, so one decoded in between starts
                        // a watch of its own rather than being held with nothing to release it.
                        Volatile.Write(ref _demoImagesWatched, 0);
                        _demoImages.Clear();
                        return;
                    }
                }
            }
            catch
            {
                Volatile.Write(ref _demoImagesWatched, 0);
                throw;
            }
        }

        // ComposeDemoGrid
        // The preview's stand-in for a grid of frames, alternating the two demo pictures so the
        // cells and the gap between them are visible.
        private SKBitmap? ComposeDemoGrid(SKBitmap baseImage, PosterSettings settings)
        {
            var alternate = DemoImage("demo-base-alt.png");
            if (alternate == null)
            {
                return null;
            }

            var cells = GridComposer.Clamp(settings.GridFrames);
            var frames = new List<SKBitmap>(cells);
            for (var i = 0; i < cells; i++)
            {
                frames.Add(i % 2 == 0 ? baseImage : alternate);
            }

            var gap = Math.Min(baseImage.Width, baseImage.Height) * (Math.Clamp(settings.GridGap, 0f, 25f) / 100f);
            return GridComposer.Compose(frames, baseImage.Width, baseImage.Height, gap);
        }

        // ComposeDemoPosters
        // The preview's stand-in for the posters of a group's items: the demo poster in several
        // colors, laid out as the design asks.
        private SKBitmap? ComposeDemoPosters(PosterSettings settings)
        {
            var poster = DemoImage("demo-poster.jpg");
            if (poster == null)
            {
                return null;
            }

            var size = CanvasService.PosterCanvasSize(settings, settings.Shape);
            var posters = Enumerable.Repeat(poster, Math.Min(MemberCount, PosterComposer.Clamp(settings.PosterCount))).ToList();
            return PosterComposer.Compose(
                posters,
                settings.PosterArrangement,
                size.Width,
                size.Height,
                CanvasService.PosterGap(settings, size),
                index => ColorUtils.CreateHueFilter(index % DemoPosterColors * (360f / DemoPosterColors)));
        }

        // RenderPoster
        // Shared render path: adjusts the design for its shape, crops the base image, selects the
        // style's generator, and returns the encoded poster. Both the live preview and the offline
        // demo image generator call it.
        public byte[]? RenderPoster(SKBitmap baseImage, ArtworkSubject subject, PosterSettings settings)
        {
            ArgumentNullException.ThrowIfNull(baseImage);
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(settings);

            var adjusted = ArtworkService.ShapeAdjust(settings, settings.Shape);
            ArtworkService.ApplySubjectRules(subject, adjusted);

            // A grid needs more than one picture to look like anything, so the sample alternates the
            // two demo frames the way a real poster alternates frames from the video.
            using var grid = adjusted.CanvasSource == CanvasSource.Grid
                ? ComposeDemoGrid(baseImage, adjusted)
                : null;

            var posters = adjusted.CanvasSource == CanvasSource.Posters && subject.Kind.IsGroup()
                ? ComposeDemoPosters(adjusted)
                : null;

            var canvas = posters ?? _croppingService.CropPoster(grid ?? baseImage, adjusted);
            try
            {
                subject.VideoMetadata.VideoWidth = canvas.Width;
                subject.VideoMetadata.VideoHeight = canvas.Height;

                return _generators.Create(adjusted.PosterStyle, adjusted.Shape).Generate(canvas, subject, adjusted);
            }
            finally
            {
                if (!ReferenceEquals(canvas, baseImage))
                {
                    canvas.Dispose();
                }
            }
        }

        // RenderTransparentPoster
        // Mirrors the runtime CanvasSource.None path: renders the style over a blank transparent
        // canvas in the design's shape (no crop, since cropping a transparent bitmap would trip
        // letterbox detection).
        private byte[]? RenderTransparentPoster(int width, int height, ArtworkSubject subject, PosterSettings settings)
        {
            var adjusted = ArtworkService.ShapeAdjust(settings, settings.Shape);
            ArtworkService.ApplySubjectRules(subject, adjusted);

            if (adjusted.Shape == ArtworkShape.Portrait)
            {
                var ratio = CroppingService.ParseAspectRatio(adjusted.PosterDimensionRatio);
                width = (int)Math.Round(height * (ratio > 0f && ratio < 1f ? ratio : 2f / 3f));
            }
            else if (adjusted.Shape == ArtworkShape.Square)
            {
                width = height;
            }

            using var canvas = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using (var skCanvas = new SKCanvas(canvas))
            {
                skCanvas.Clear(SKColors.Transparent);
            }

            return _generators.Create(adjusted.PosterStyle, adjusted.Shape).Generate(canvas, subject, adjusted);
        }

        // GetComponentImage
        // Returns the raw bytes (and content type) of a single demo input component so the config
        // UI can show the user what feeds the preview. Returns null for an unknown component.
        public (byte[] Bytes, string ContentType)? GetComponentImage(string component)
        {
            var fileName = component switch
            {
                "canvas" => "demo-base.png",
                "poster" => "demo-poster.jpg",
                "logo" => "demo-logo.png",
                "graphic" => "demo-graphic.png",
                _ => null
            };

            if (fileName == null)
            {
                return null;
            }

            var resource = $"{typeof(Plugin).Namespace}.Assets.Demo.{fileName}";
            using var stream = typeof(PreviewService).Assembly.GetManifestResourceStream(resource);
            if (stream == null)
            {
                _logger.LogWarning("Embedded preview component not found: {Resource}", resource);
                return null;
            }

            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            var contentType = fileName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ? "image/jpeg" : "image/png";
            return (ms.ToArray(), contentType);
        }

        // GetDemoAssetDirectory
        // Extracts (once) and returns the directory holding the bundled demo artwork. This is the
        // single source of the demo art; the offline example generator reads from here too.
        public string GetDemoAssetDirectory()
        {
            return EnsureAssetsExtracted();
        }

        // CreateDemoSubject
        // A sample item of the given kind, pointing at the bundled art.
        private static ArtworkSubject CreateDemoSubject(ArtworkItemKind kind, string assetDir, int width, int height)
        {
            var videoMetadata = new VideoMetadata
            {
                VideoWidth = width,
                VideoHeight = height,
                LogoFilePath = Path.Combine(assetDir, "demo-logo.png"),
                SeriesPosterFilePath = Path.Combine(assetDir, "demo-poster.jpg"),
                SeriesBackdropFilePath = Path.Combine(assetDir, "demo-base.png")
            };

            return new ArtworkSubject(videoMetadata)
            {
                Kind = kind,
                SeriesName = ShowName,
                RuntimeTicks = RuntimeTicks,
                Genre = GenreName,
                EndYear = ProductionYear,
                Summary = new GroupSummary(BaseItemKind.Movie, MemberCount, SeriesFirstYear, ProductionYear, GenreName),
                OriginalTitle = "Série Télé",
                SortTitle = ShowName,
                FolderName = "TV Show (2024) [tvdbid-000000]",
                ProductionYear = kind == ArtworkItemKind.Series ? SeriesFirstYear : ProductionYear,
                SeasonNumber = SeasonNumber,
                SeasonName = "Season 12",
                SeasonCount = SeasonCount,
                EpisodeName = EpisodeName,
                EpisodeNumberStart = EpisodeNumber,
                EpisodeNumberEnd = EpisodeNumber,
                SeasonEpisodeCount = SeasonEpisodeCount
            };
        }

        // EnsureAssetsExtracted
        // Materializes the embedded demo artwork to disk once, since the crop and generator
        // pipeline reads logo/poster/graphic art from file paths rather than streams.
        private string EnsureAssetsExtracted()
        {
            var cached = _assetDir;
            if (cached != null)
            {
                return cached;
            }

            lock (_assetLock)
            {
                if (_assetDir != null)
                {
                    return _assetDir;
                }

                Directory.CreateDirectory(_assetRoot);

                ExtractAsset("demo-base.png", _assetRoot);
                ExtractAsset("demo-base-alt.png", _assetRoot);
                ExtractAsset("demo-logo.png", _assetRoot);
                ExtractAsset("demo-graphic.png", _assetRoot);
                ExtractAsset("demo-poster.jpg", _assetRoot);

                _assetDir = _assetRoot;
                return _assetRoot;
            }
        }

        // ExtractAsset
        // Copies a single embedded demo asset to disk, overwriting any stale copy from a prior version.
        private void ExtractAsset(string fileName, string dir)
        {
            var resource = $"{typeof(Plugin).Namespace}.Assets.Demo.{fileName}";
            using var stream = typeof(PreviewService).Assembly.GetManifestResourceStream(resource);
            if (stream == null)
            {
                _logger.LogWarning("Embedded preview asset not found: {Resource}", resource);
                return;
            }

            var dest = Path.Combine(dir, fileName);
            using var file = File.Create(dest);
            stream.CopyTo(file);
        }
    }
}
