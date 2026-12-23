using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Bract.Configuration;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Services.Fonts;
using Jellyfin.Plugin.Bract.Utilities;
using Siphonophore.Stolon;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Model.Plugins;
using MediaBrowser.Model.Serialization;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Bract
{
    public class Plugin : PluginBase<Plugin, PluginConfiguration>
    {
        public override string Name => "Bract";
        public override Guid Id => Guid.Parse("b6b83f06-4eb5-406f-ad05-492abd7deb6e");

        public override string Description => "Generates posters, thumbs, logos, and backdrops for series, seasons, episodes, films, other videos, collections, folders, and playlists.";

        private readonly PosterConfigurationService _posterConfigService;
        private readonly FramePoolService _framePool;

        // Plugin
        // Loads the designs and profiles, and hands the fonts to the text helpers. The services come from
        // PluginServiceRegistrator, which the server runs before it builds the plugin.
        public Plugin(
            IApplicationPaths applicationPaths,
            IXmlSerializer xmlSerializer,
            ILogger<Plugin> logger,
            PosterConfigurationService posterConfigService,
            FramePoolService framePool,
            UploadedFontStore fontStore)
            : base(applicationPaths, xmlSerializer)
        {
            _posterConfigService = posterConfigService;
            _framePool = framePool;

            FontUtils.SetCatalog(new FontCatalog(fontStore));

            // Container images ship almost none of the common desktop fonts, so a configured
            // family often silently falls back to Skia's default. Surface it once per family.
            FontUtils.SetMissingFamilyReporter(family =>
                logger.LogWarning(
                    "Font family {Family} is not uploaded, bundled, or installed on this server, so the default font is used",
                    family));

            _posterConfigService.Initialize(Configuration);

            logger.LogInformation("Bract plugin initialized");
        }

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
