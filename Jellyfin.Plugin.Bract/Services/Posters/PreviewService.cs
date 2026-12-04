using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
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

        private readonly ILoggerFactory _loggerFactory;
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
        public PreviewService(ILoggerFactory loggerFactory, string assetRoot)
        {
            ArgumentNullException.ThrowIfNull(loggerFactory);

            _loggerFactory = loggerFactory;
            _logger = loggerFactory.CreateLogger<PreviewService>();
            _croppingService = new CroppingService(_loggerFactory.CreateLogger<CroppingService>());
            _logoRenderer = new LogoRenderer(_loggerFactory.CreateLogger<LogoRenderer>());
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
            BasePosterGenerator.WithFrameExtraction(shaped, Plugin.Instance?.Configuration?.FrameExtraction);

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

        /// <summary>
        /// Gets or sets where the posters drawn here look up a text logo's design. Unset, they use
        /// the server's logo designs. The demo images set it, since they draw with no server.
        /// </summary>
        public Func<Guid, LogoSettings>? LogoDesigns { get; set; }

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

            var canvas = _croppingService.CropPoster(grid ?? baseImage, adjusted);
            try
            {
                subject.VideoMetadata.VideoWidth = canvas.Width;
                subject.VideoMetadata.VideoHeight = canvas.Height;

                var generator = CreateGeneratorFor(adjusted);
                if (LogoDesigns != null && generator is BasePosterGenerator drawn)
                {
                    drawn.LogoDesigns = LogoDesigns;
                }

                return generator.Generate(canvas, subject, adjusted);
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

            return CreateGeneratorFor(adjusted).Generate(canvas, subject, adjusted);
        }

        // CreateGeneratorFor
        // The design's style, or Standard when the style cannot lay out the design's shape.
        private IPosterGenerator CreateGeneratorFor(PosterSettings settings)
        {
            var generator = CreateGenerator(settings.PosterStyle, _loggerFactory);
            return generator.Supports(settings.Shape)
                ? generator
                : CreateGenerator(PosterStyle.Standard, _loggerFactory);
        }

        // CreateGenerator
        // Maps a poster style to its generator implementation. Single source of truth for style
        // selection, shared by the preview, the demos, and the runtime artwork service.
        public static IPosterGenerator CreateGenerator(PosterStyle style, ILoggerFactory loggerFactory)
        {
            ArgumentNullException.ThrowIfNull(loggerFactory);

            // Found rather than listed: a new design is a class and an enum value, with nothing to
            // remember to register here. A style with no generator falls back to Standard, which is
            // what an unknown value stored by a newer version should draw.
            var type = GeneratorTypes.TryGetValue(style, out var found)
                ? found
                : GeneratorTypes[PosterStyle.Standard];

            var logger = LoggerFor(type, loggerFactory);
            return (IPosterGenerator)Activator.CreateInstance(type, logger)!;
        }

        // The generic CreateLogger<T>(ILoggerFactory), looked up once and shared by every generator. Declared
        // before GeneratorTypes, whose initializer uses it.
        private static readonly MethodInfo CreateLoggerMethod = typeof(LoggerFactoryExtensions)
            .GetMethod(nameof(LoggerFactoryExtensions.CreateLogger), new[] { typeof(ILoggerFactory) })!;

        // GeneratorTypes
        // Every concrete generator in the assembly, keyed by the style it says it draws. Built once:
        // the reflection happens on first use rather than per poster.
        private static readonly Dictionary<PosterStyle, Type> GeneratorTypes = DiscoverGenerators();

        private static Dictionary<PosterStyle, Type> DiscoverGenerators()
        {
            var generators = new Dictionary<PosterStyle, Type>();

            foreach (var type in typeof(BasePosterGenerator).Assembly.GetTypes())
            {
                if (type.IsAbstract || !typeof(BasePosterGenerator).IsAssignableFrom(type))
                {
                    continue;
                }

                // The style is an instance property, so a throwaway instance is the only way to ask
                // a generator which style it draws. NullLogger keeps that free of side effects.
                var probe = (IPosterGenerator)Activator.CreateInstance(type, LoggerFor(type, NullLoggerFactory.Instance))!;
                generators[probe.Style] = type;
            }

            return generators;
        }

        // LoggerFor
        // A generator takes ILogger<itself>, so the logger is made for the type being built.
        private static object LoggerFor(Type generator, ILoggerFactory loggerFactory)
        {
            return CreateLoggerMethod
                .MakeGenericMethod(generator)
                .Invoke(null, new object[] { loggerFactory })!;
        }

        // GetStyleCatalog
        // Returns one generator per poster style so the configuration UI can read each style's own
        // description and shapes instead of keeping a duplicate copy.
        public static IReadOnlyList<IPosterGenerator> GetStyleCatalog()
        {
            return PosterStyles.Offered
                .Select(style => CreateGenerator(style, NullLoggerFactory.Instance))
                .ToList();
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
                OriginalTitle = "Série Télé",
                SortTitle = ShowName,
                FolderName = "TV Show (2024) [tvdbid-000000]",
                ProductionYear = ProductionYear,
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
