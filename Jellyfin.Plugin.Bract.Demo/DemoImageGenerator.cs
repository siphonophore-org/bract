using System;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services;
using Jellyfin.Plugin.Bract.Services.Posters;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.DemoGenerator
{
    /// <summary>
    /// Generates demo poster images for all configuration templates using a public domain base image.
    /// </summary>
    public class DemoImageGenerator
    {
        private const string ExamplesDirectory = "../docs/examples";

        private const string ShowName = "TV Show";
        private const string EpisodeName = "Episode Name";
        private const int SeasonNumber = 12;

        private const string MovieName = "Feature Film";
        private const int MovieYear = 2024;

        // What a group of films is named and holds, for the examples drawn from posters.
        private const string GroupName = "Film Collection";
        private const int GroupFirstYear = 2008;
        private const int GroupCount = 12;

        // The made-up show names every logo example is drawn for. They differ in length and in
        // their small linking words, and each is picked by name a different palette and warp, so
        // every design shows how it handles a range of names.
        private static readonly string[] LogoNames =
        {
            "Kings of the Desert",
            "The Long Night",
            "Salt & Steel",
            "Static"
        };

        private readonly ILoggerFactory _loggerFactory;
        private readonly ILogger<DemoImageGenerator> _logger;
        private readonly PreviewService _previewService;
        private readonly PosterGeneratorFactory _generators;

        // Demo artwork is sourced from the plugin's embedded assets (extracted by PreviewService),
        // so there is a single copy of the art shared with the live preview.
        private readonly string _baseImagePath;
        private readonly string _logoImagePath;
        private readonly string _graphicImagePath;
        private readonly string _seriesPosterPath;

        // Templates and logo examples that failed to render. Any failure fails the whole run, so a
        // render that drew nothing can never pass as one that drew everything.
        private int _failures;

        public DemoImageGenerator()
        {
            _loggerFactory = LoggerFactory.Create(builder => builder.AddConsole().SetMinimumLevel(LogLevel.Information));
            _logger = _loggerFactory.CreateLogger<DemoImageGenerator>();

            // Offline tool: no Jellyfin application paths available, so the demo art is
            // materialized under the local temp directory instead of the plugin data folder.
            _generators = new PosterGeneratorFactory(_loggerFactory);
            _previewService = new PreviewService(
                _loggerFactory,
                Path.Combine(Path.GetTempPath(), "bract-demo-assets"),
                _generators);

            var assetDir = _previewService.GetDemoAssetDirectory();
            _baseImagePath = Path.Combine(assetDir, "demo-base.png");
            _logoImagePath = Path.Combine(assetDir, "demo-logo.png");
            _graphicImagePath = Path.Combine(assetDir, "demo-graphic.png");
            _seriesPosterPath = Path.Combine(assetDir, "demo-poster.jpg");
        }

        public async Task GenerateAllDemosAsync()
        {
            _logger.LogInformation("Starting demo image generation");

            // Find all template files
            var templateFiles = Directory.GetFiles(ExamplesDirectory, "Template.json", SearchOption.AllDirectories);
            _logger.LogInformation("Found {Count} template(s) to process", templateFiles.Length);

            foreach (var templateFile in templateFiles)
            {
                try
                {
                    var templateDir = Path.GetDirectoryName(templateFile);
                    var exampleName = Path.GetFileName(templateDir);
                    _logger.LogInformation("Processing template {Template}", exampleName);

                    // Only a group holds posters, so a design made of them is drawn for a
                    // collection, a playlist, and a folder, one in each shape.
                    if (await UsesPostersAsync(templateFile))
                    {
                        foreach (var kind in new[] { ArtworkItemKind.Collection, ArtworkItemKind.Playlist, ArtworkItemKind.Folder })
                        {
                            await GenerateDemoForTemplateAsync(templateFile, templateDir!, kind, null);
                        }

                        _logger.LogInformation("✓ Generated all demos for {Template}", exampleName);
                        continue;
                    }

                    // Ten landscape episodes, then the same design as the portrait posters a
                    // profile asks it for, since every design draws every kind.
                    for (int episodeNumber = 1; episodeNumber <= 10; episodeNumber++)
                    {
                        await GenerateDemoForTemplateAsync(templateFile, templateDir!, ArtworkItemKind.Episode, episodeNumber);
                        _logger.LogInformation("  ✓ Generated Example{Number}.png", episodeNumber);
                    }

                    await GenerateDemoForTemplateAsync(templateFile, templateDir!, ArtworkItemKind.Season, null);
                    _logger.LogInformation("  ✓ Generated Season.png");

                    await GenerateDemoForTemplateAsync(templateFile, templateDir!, ArtworkItemKind.Series, null);
                    _logger.LogInformation("  ✓ Generated Series.png");

                    await GenerateDemoForTemplateAsync(templateFile, templateDir!, ArtworkItemKind.Movie, null);
                    _logger.LogInformation("  ✓ Generated Movie.png");

                    _logger.LogInformation("✓ Generated all demos for {Template}", exampleName);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to generate demo for template {Template}", templateFile);
                    _failures++;
                }
            }

            await GenerateAllLogosAsync();

            if (_failures > 0)
            {
                throw new InvalidOperationException($"{_failures} template(s) or logo example(s) failed to render.");
            }

            _logger.LogInformation("Demo generation complete");
        }

        // UsesPostersAsync
        // Whether a template's canvas is made of posters.
        private static async Task<bool> UsesPostersAsync(string templatePath)
        {
            using var template = JsonDocument.Parse(await File.ReadAllTextAsync(templatePath));
            return template.RootElement.GetProperty("settings").TryGetProperty("CanvasSource", out var source)
                && string.Equals(source.GetString(), nameof(CanvasSource.Posters), StringComparison.OrdinalIgnoreCase);
        }

        // GenerateDemoForTemplateAsync
        // Renders one demo: a landscape episode, or the portrait poster a profile would ask this
        // design for on a season or a series.
        private async Task GenerateDemoForTemplateAsync(string templatePath, string templateDir, ArtworkItemKind kind, int? episodeNumber)
        {
            // Load template with case-insensitive property matching and enum converter
            var templateJson = await File.ReadAllTextAsync(templatePath);
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
            };
            var template = JsonSerializer.Deserialize<PosterTemplate>(templateJson, options);

            if (template?.Settings == null)
            {
                throw new InvalidOperationException($"Invalid template file: {templatePath}");
            }

            var settings = template.Settings;

            // Load and prepare base image
            using var baseImage = SKBitmap.Decode(_baseImagePath);
            if (baseImage == null)
            {
                throw new FileNotFoundException($"Base image not found: {_baseImagePath}");
            }

            // Create mock video metadata for the CroppingService
            var videoMetadata = new VideoMetadata
            {
                VideoWidth = baseImage.Width,
                VideoHeight = baseImage.Height
            };

            // The series art every style may reach for: a design showing the logo draws it, Split
            // the poster, and any style can fall back to the backdrop. A template can show a show with
            // no logo of its own, so its text logo is drawn instead with a logo example it names.
            if (!template.WithoutLogo && File.Exists(_logoImagePath))
            {
                videoMetadata.LogoFilePath = _logoImagePath;
            }

            var textLogo = string.IsNullOrEmpty(template.TextLogo)
                ? null
                : await LoadLogoExampleAsync(template.TextLogo).ConfigureAwait(false);
            _generators.LogoDesigns = textLogo == null ? null : _ => textLogo;

            if (File.Exists(_seriesPosterPath))
            {
                videoMetadata.SeriesPosterFilePath = _seriesPosterPath;
            }

            // For example generation WE supply the static graphic: if the template enables a
            // graphic, point it at the demo asset so the rendered examples show it. (The live
            // preview, by contrast, uses the user's own GraphicPath untouched.)
            if (!string.IsNullOrEmpty(settings.GraphicPath))
            {
                if (File.Exists(_graphicImagePath))
                {
                    settings.GraphicPath = _graphicImagePath;
                }
            }

            var metadata = kind switch
            {
                ArtworkItemKind.Episode => new ArtworkSubject
                {
                    Kind = ArtworkItemKind.Episode,
                    EpisodeName = EpisodeName,
                    SeriesName = ShowName,
                    SeasonNumber = SeasonNumber,
                    EpisodeNumberStart = episodeNumber ?? 1,
                    SeasonEpisodeCount = 10,
                    VideoMetadata = videoMetadata
                },

                // A plainly numbered season, the common case: its number carries it and the title
                // line stays empty rather than saying the same thing twice.
                ArtworkItemKind.Season => new ArtworkSubject
                {
                    Kind = ArtworkItemKind.Season,
                    SeriesName = ShowName,
                    SeasonNumber = SeasonNumber,
                    SeasonName = $"Season {SeasonNumber}",
                    SeasonCount = SeasonNumber,
                    SeasonEpisodeCount = 10,
                    VideoMetadata = videoMetadata
                },

                // A film's title is its primary line and its year the secondary one; SeriesName is
                // the field every style reads as "the name of the work".
                ArtworkItemKind.Movie => new ArtworkSubject
                {
                    Kind = ArtworkItemKind.Movie,
                    SeriesName = MovieName,
                    ProductionYear = MovieYear,
                    VideoMetadata = videoMetadata
                },

                { } group when group.IsGroup() => new ArtworkSubject
                {
                    Kind = group,
                    SeriesName = GroupName,
                    Summary = new GroupSummary(BaseItemKind.Movie, GroupCount, GroupFirstYear, MovieYear, null),
                    VideoMetadata = videoMetadata
                },

                _ => new ArtworkSubject
                {
                    Kind = ArtworkItemKind.Series,
                    SeriesName = ShowName,
                    VideoMetadata = videoMetadata
                }
            };

            settings.Shape = kind switch
            {
                ArtworkItemKind.Episode or ArtworkItemKind.Folder => ArtworkShape.Landscape,
                ArtworkItemKind.Playlist => ArtworkShape.Square,
                _ => ArtworkShape.Portrait
            };

            // Render using the shared crop + generate pipeline (the same code path the live
            // preview and runtime use), so demos and previews can never drift apart.
            var imageBytes = _previewService.RenderPoster(baseImage, metadata, settings);

            if (imageBytes == null)
            {
                throw new InvalidOperationException($"Failed to generate the {kind} poster{(episodeNumber.HasValue ? " for episode " + episodeNumber.Value.ToString(CultureInfo.InvariantCulture) : string.Empty)}");
            }

            // The generator encodes JPEG; the .png extension is kept because every README and
            // docs page already links these filenames.
            var outputPath = Path.Combine(templateDir, kind switch
            {
                ArtworkItemKind.Episode => $"Example{episodeNumber ?? 1}.png",
                ArtworkItemKind.Season => "Season.png",
                ArtworkItemKind.Series => "Series.png",
                _ => $"{kind}.png"
            });
            await File.WriteAllBytesAsync(outputPath, imageBytes).ConfigureAwait(false);
        }

        // LoadLogoExampleAsync
        // The settings of one logo example, by its folder name under docs/examples/Logos.
        private static async Task<LogoSettings> LoadLogoExampleAsync(string name)
        {
            var path = Path.Combine(ExamplesDirectory, "Logos", name, "Logo.json");
            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter() }
            };

            var template = JsonSerializer.Deserialize<LogoTemplate>(await File.ReadAllTextAsync(path).ConfigureAwait(false), options);
            return template?.Settings ?? throw new InvalidOperationException($"Invalid logo example: {path}");
        }

        // GenerateAllLogosAsync
        // Draws every logo example, docs/examples/Logos/*/Logo.json, once for each made-up show
        // name, as Example1.png onward beside its design.
        private async Task GenerateAllLogosAsync()
        {
            var logoFiles = Directory.GetFiles(ExamplesDirectory, "Logo.json", SearchOption.AllDirectories);
            _logger.LogInformation("Found {Count} logo example(s) to process", logoFiles.Length);

            var options = new JsonSerializerOptions
            {
                PropertyNameCaseInsensitive = true,
                Converters = { new JsonStringEnumConverter() }
            };

            foreach (var logoFile in logoFiles)
            {
                var logoDir = Path.GetDirectoryName(logoFile)!;
                var exampleName = Path.GetFileName(logoDir);
                try
                {
                    var template = JsonSerializer.Deserialize<LogoTemplate>(await File.ReadAllTextAsync(logoFile), options);
                    if (template?.Settings == null)
                    {
                        throw new InvalidOperationException($"Invalid logo example: {logoFile}");
                    }

                    for (int i = 0; i < LogoNames.Length; i++)
                    {
                        var bytes = _previewService.GenerateLogoPreview(template.Settings, LogoNames[i])
                            ?? throw new InvalidOperationException($"Failed to draw the logo for {LogoNames[i]}");
                        await File.WriteAllBytesAsync(Path.Combine(logoDir, $"Example{i + 1}.png"), bytes).ConfigureAwait(false);
                    }

                    _logger.LogInformation("✓ Generated all logos for {Logo}", exampleName);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to generate logos for {Logo}", logoFile);
                    _failures++;
                }
            }
        }

        /// <summary>
        /// Shape of the docs/examples/Logos/*/Logo.json files: one logo design with a name and a
        /// description, like a design template.
        /// </summary>
        private sealed class LogoTemplate
        {
            public string? Name { get; set; }

            public string? Description { get; set; }

            public LogoSettings? Settings { get; set; }
        }

        /// <summary>
        /// Shape of the docs/examples/*/Template.json files. Local to this tool: the plugin
        /// itself does template import/export in the configuration page, not on the server.
        /// </summary>
        private sealed class PosterTemplate
        {
            public string? Name { get; set; }

            public string? Description { get; set; }

            public string? Author { get; set; }

            public string? Version { get; set; }

            public PosterSettings? Settings { get; set; }

            /// <summary>Gets or sets a value indicating whether the demo show has no logo of its own.</summary>
            public bool WithoutLogo { get; set; }

            /// <summary>Gets or sets the logo example, by folder name, that draws the text logo.</summary>
            public string? TextLogo { get; set; }
        }
    }
}
