using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using Jellyfin.Plugin.Bract.Configuration;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Services.Fonts;
using Jellyfin.Plugin.Bract.Services.Posters;
using Jellyfin.Plugin.Bract.Utilities;
using Siphonophore.Stolon;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.MediaSegments;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Bract
{
    [SuppressMessage("Design", "CA1001:Types that own disposable fields should be disposable", Justification = "The plugin lives for the whole server process; the frame pool clears its own directory on the next start, and the image cache sweep timer ends with the process.")]
    public class Plugin : PluginBase<Plugin, PluginConfiguration>
    {
        public override string Name => "Bract";
        public override Guid Id => Guid.Parse("b6b83f06-4eb5-406f-ad05-492abd7deb6e");

        public override string Description => "Generates posters, thumbs, logos, and backdrops for series, seasons, episodes, films, and other videos from their video.";

        private readonly ILogger<Plugin> _logger;
        private readonly PosterConfigurationService _posterConfigService;
        private readonly FramePoolService _framePool;
        private readonly ArtworkService _artworkService;
        private readonly PreviewService _previewService;
        private readonly GeneratedImageCache _generatedImageCache;
        private readonly GeneratedCandidateMemo _candidateMemo = new();
        private readonly UploadedFontStore _fontStore;

        // Plugin
        // Initializes the plugin with all required services and dependencies.
        public Plugin(
            IApplicationPaths applicationPaths,
            IXmlSerializer xmlSerializer,
            ILogger<Plugin> logger,
            ILoggerFactory loggerFactory,
            IMediaEncoder mediaEncoder,
            IMediaSegmentManager mediaSegmentManager,
            ILibraryManager libraryManager)
            : base(applicationPaths, xmlSerializer)
        {
            _logger = logger;

            var dataRoot = Path.Combine(applicationPaths.DataPath, "bract");
            _fontStore = new UploadedFontStore(Path.Combine(dataRoot, "fonts"));
            FontUtils.SetCatalog(new FontCatalog(_fontStore));
            _posterConfigService = new PosterConfigurationService(
                loggerFactory.CreateLogger<PosterConfigurationService>(),
                new LogoDesignStore(Path.Combine(dataRoot, "logos.json")));
            _posterConfigService.Initialize(Configuration);

            var brightnessService = new BrightnessService(
                loggerFactory.CreateLogger<BrightnessService>());
            var frameExtractionService = new FrameExtractionService(
                loggerFactory.CreateLogger<FrameExtractionService>(),
                mediaEncoder,
                mediaSegmentManager,
                libraryManager,
                () => Configuration?.FrameExtraction);
            var croppingService = new CroppingService(
                loggerFactory.CreateLogger<CroppingService>());

            _framePool = new FramePoolService(
                loggerFactory.CreateLogger<FramePoolService>(),
                frameExtractionService,
                Path.Combine(dataRoot, "frame-pool"),
                () => Configuration?.FixedExtractionSeed,
                () => Configuration?.FrameExtraction?.ParallelExtractions ?? FrameExtractionSettings.DefaultParallelExtractions);

            var canvasService = new CanvasService(
                loggerFactory.CreateLogger<CanvasService>(),
                _framePool,
                croppingService,
                brightnessService);

            _artworkService = new ArtworkService(
                loggerFactory.CreateLogger<ArtworkService>(),
                loggerFactory,
                canvasService,
                new LogoRenderer(loggerFactory.CreateLogger<LogoRenderer>()),
                _posterConfigService);

            _previewService = new PreviewService(loggerFactory, Path.Combine(dataRoot, "preview-assets"));
            _generatedImageCache = new GeneratedImageCache(
                loggerFactory.CreateLogger<GeneratedImageCache>(),
                () => Configuration?.ImageCacheMinutes ?? GeneratedImageCache.DefaultLifetimeMinutes);

            // Container images ship almost none of the common desktop fonts, so a configured
            // family often silently falls back to Skia's default. Surface it once per family.
            FontUtils.SetMissingFamilyReporter(family =>
                _logger.LogWarning(
                    "Font family {Family} is not uploaded, bundled, or installed on this server, so the default font is used",
                    family));

            _logger.LogInformation("Bract plugin initialized");
        }

        public ArtworkService ArtworkService => _artworkService;

        public PosterConfigurationService PosterConfigService => _posterConfigService;

        public PreviewService PreviewService => _previewService;

        /// <summary>
        /// Gets the fonts folder in the plugin's data folder, which the Settings tool uploads to.
        /// </summary>
        public UploadedFontStore FontStore => _fontStore;

        /// <summary>
        /// Gets the short-lived store backing the generated image URLs handed to Jellyfin's remote
        /// image picker.
        /// </summary>
        public GeneratedImageCache GeneratedImageCache => _generatedImageCache;

        /// <summary>
        /// Gets the choices last offered for each item in Edit Images, reused while they are still
        /// current so switching image type or page does not render everything again.
        /// </summary>
        public GeneratedCandidateMemo CandidateMemo => _candidateMemo;

        // GetPages
        // Returns the plugin's pages. The menu opens bract, which holds every tool below in a sidebar and swaps them in place.
        public override IEnumerable<PluginPageInfo> GetPages()
        {
            var ns = typeof(Plugin).Namespace;

            yield return new PluginPageInfo
            {
                Name = "bract",
                EmbeddedResourcePath = $"{ns}.Web.bract.html",
                MenuSection = "server",
                DisplayName = "Bract",
                EnableInMainMenu = true,
                MenuIcon = "image"
            };

            foreach (var name in new[] { "bract.js", "bract_dashboard", "bract_dashboard.js", "bract_posters", "bract_posters.js", "bract_logos", "bract_logos.js", "bract_profiles", "bract_profiles.js", "bract_settings", "bract_settings.js", "bract_shared.css", "bract_shared.js" })
            {
                var file = name.Contains('.', StringComparison.Ordinal) ? name : name + ".html";
                yield return new PluginPageInfo
                {
                    Name = name,
                    EmbeddedResourcePath = $"{ns}.Web.{file}"
                };
            }

            foreach (var page in GetSharedPages("bract"))
            {
                yield return page;
            }
        }

        /// <summary>
        /// Saves the logo designs and rebuilds the lookups against the configuration in effect. It
        /// takes the same lock as a configuration save, so the lookups are never rebuilt from a
        /// configuration that a save running at the same moment has just replaced.
        /// </summary>
        /// <param name="logos">The designs to store. At least one is required.</param>
        public void SaveLogoDesigns(IReadOnlyList<LogoConfiguration> logos)
        {
            MutateConfiguration(config =>
            {
                _posterConfigService.SaveLogoDesigns(config, logos);
                return false;
            });
        }

        // UpdateConfiguration
        // Updates the configuration. The lookups are rebuilt from it before it is written, in
        // OnConfigurationSaving.
        public override void UpdateConfiguration(BasePluginConfiguration configuration)
        {
            var avoidedBefore = FrameExtractionService.AvoidedSegmentTypes(Configuration.FrameExtraction);
            var samplingBefore = Configuration.FrameExtraction?.Sampling();
            var videosBefore = Configuration.FrameExtraction?.VideosPerParent;

            try
            {
                base.UpdateConfiguration(configuration);
            }
            catch
            {
                // The lookups were built from the incoming configuration before it was written.
                // When the save fails they are rebuilt from whichever configuration is in effect,
                // so they never describe one that did not take.
                _posterConfigService?.Initialize(Configuration);
                throw;
            }

            // A pool holds frames chosen under the old segment choices, sampling numbers, and videos per
            // parent, and would go on handing them out until it went idle.
            var avoidedAfter = FrameExtractionService.AvoidedSegmentTypes(Configuration.FrameExtraction);
            if (!avoidedBefore.SequenceEqual(avoidedAfter)
                || samplingBefore != Configuration.FrameExtraction?.Sampling()
                || videosBefore != Configuration.FrameExtraction?.VideosPerParent)
            {
                _framePool?.DiscardIdle();
            }
        }

        // OnConfigurationSaving
        // Fills in anything the incoming configuration lacks and builds the lookups from it before
        // it is written. A configuration that cannot be loaded is rejected here, leaving the one in
        // effect and the file on disk untouched, instead of being saved and failing on every start.
        protected override void OnConfigurationSaving(PluginConfiguration incoming, PluginConfiguration stored)
        {
            ArgumentNullException.ThrowIfNull(incoming);

            _posterConfigService?.Initialize(incoming);
        }
    }
}
