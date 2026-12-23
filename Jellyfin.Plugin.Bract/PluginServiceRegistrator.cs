using System;
using System.IO;
using Jellyfin.Plugin.Bract.Configuration;
using Jellyfin.Plugin.Bract.Services;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Services.Fonts;
using Jellyfin.Plugin.Bract.Services.Posters;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Controller;
using MediaBrowser.Controller.Library;
using MediaBrowser.Controller.MediaEncoding;
using MediaBrowser.Controller.MediaSegments;
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Bract
{
    /// <summary>
    /// Registers the plugin's services with the server, which builds each once and disposes it on shutdown.
    /// </summary>
    public class PluginServiceRegistrator : IPluginServiceRegistrator
    {
        /// <inheritdoc />
        public void RegisterServices(IServiceCollection serviceCollection, IServerApplicationHost applicationHost)
        {
            ArgumentNullException.ThrowIfNull(serviceCollection);

            serviceCollection.AddSingleton<PluginConfigurationAccess>();
            serviceCollection.AddSingleton(services => new UploadedFontStore(DataPath(services, "fonts")));
            serviceCollection.AddSingleton(services => new LogoDesignStore(DataPath(services, "logos.json"), services.GetRequiredService<ILogger<LogoDesignStore>>()));
            serviceCollection.AddSingleton<PosterConfigurationService>();
            serviceCollection.AddSingleton<PosterGeneratorFactory>();

            serviceCollection.AddSingleton<BrightnessService>();
            serviceCollection.AddSingleton<CroppingService>();
            serviceCollection.AddSingleton<LogoRenderer>();
            serviceCollection.AddSingleton(services =>
            {
                var configuration = services.GetRequiredService<PluginConfigurationAccess>();
                return new FrameExtractionService(
                    services.GetRequiredService<ILogger<FrameExtractionService>>(),
                    services.GetRequiredService<IMediaEncoder>(),
                    services.GetRequiredService<IMediaSegmentManager>(),
                    services.GetRequiredService<ILibraryManager>(),
                    () => configuration.FrameExtraction);
            });
            serviceCollection.AddSingleton(services =>
            {
                var configuration = services.GetRequiredService<PluginConfigurationAccess>();
                return new FramePoolService(
                    services.GetRequiredService<ILogger<FramePoolService>>(),
                    services.GetRequiredService<FrameExtractionService>(),
                    DataPath(services, "frame-pool"),
                    () => configuration.Current.FixedExtractionSeed,
                    () => configuration.FrameExtraction.ParallelExtractions);
            });
            serviceCollection.AddSingleton<CanvasService>();
            serviceCollection.AddSingleton<ArtworkService>();

            serviceCollection.AddSingleton(services => new PreviewService(
                services.GetRequiredService<ILoggerFactory>(),
                DataPath(services, "preview-assets"),
                services.GetRequiredService<PosterGeneratorFactory>(),
                services.GetRequiredService<PluginConfigurationAccess>()));
            serviceCollection.AddSingleton(services =>
            {
                var configuration = services.GetRequiredService<PluginConfigurationAccess>();
                return new GeneratedImageCache(
                    services.GetRequiredService<ILogger<GeneratedImageCache>>(),
                    () => configuration.Current.ImageCacheMinutes);
            });
            serviceCollection.AddSingleton<GeneratedCandidateMemo>();
        }

        // DataPath
        // A file or folder in the plugin's data folder.
        private static string DataPath(IServiceProvider services, string name)
            => Path.Combine(services.GetRequiredService<IApplicationPaths>().DataPath, "bract", name);
    }
}
