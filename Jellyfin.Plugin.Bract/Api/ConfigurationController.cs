using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Bract.Configuration;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services;
using Jellyfin.Plugin.Bract.Services.Fonts;
using Jellyfin.Plugin.Bract.Services.Posters;
using Jellyfin.Plugin.Bract.Utilities;
using Siphonophore.Stolon;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.Bract.Api
{
    [ApiController]
    [Authorize(Policy = "RequiresElevation")]
    [Route("Bract")]
    public class ConfigurationController : ControllerBase
    {
        // The largest font, with room for the form around it.
        private const int MaxFontRequestBytes = UploadedFontStore.MaxFontBytes + (1024 * 1024);

        // A generated image never changes under its token, so a browser may keep it for a day,
        // the longest the server itself keeps one.
        internal const string GeneratedImageCacheControl = "private, max-age=86400, immutable";

        private readonly ILogger<ConfigurationController> _logger;
        private readonly PluginConfigurationAccess _configuration;
        private readonly PosterConfigurationService _designs;
        private readonly UploadedFontStore _fonts;
        private readonly PreviewService _previews;
        private readonly GeneratedImageCache _images;

        public ConfigurationController(
            ILogger<ConfigurationController> logger,
            PluginConfigurationAccess configuration,
            PosterConfigurationService designs,
            UploadedFontStore fonts,
            PreviewService previews,
            GeneratedImageCache images)
        {
            _logger = logger;
            _configuration = configuration;
            _designs = designs;
            _fonts = fonts;
            _previews = previews;
            _images = images;
        }

        // MARK: GET
        [HttpGet("Configuration")]
        public IActionResult GetConfiguration()
        {
            return Ok(_configuration.Current);
        }

        // MARK: Logos
        // Logo designs live in their own file beside the configuration, so they are read and written
        // through their own endpoints rather than as part of the configuration payload.
        [HttpGet("Logos")]
        public IActionResult GetLogos()
        {
            return Ok(_designs.GetLogoDesigns());
        }

        // MARK: POST
        // MARK: Logos
        [HttpPost("Logos")]
        public IActionResult SaveLogos([FromBody] LogoConfiguration[] logos)
        {
            if (logos == null || logos.Length == 0)
            {
                return Refused(TranslationKeys.ErrorLogoDesignRequired);
            }

            try
            {
                _configuration.SaveLogoDesigns(logos);
                return Ok(new { success = true });
            }
            catch (ArgumentException ex)
            {
                _logger.LogWarning(ex, "Refused logo designs that cannot be stored");
                return Refused(TranslationKeys.ErrorLogoDesignRequired);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to save logo designs");
                return Failed(TranslationKeys.ErrorSaveLogoDesigns);
            }
        }

        // MARK: PosterStyles
        // Returns each poster style, its description, and the shapes it can lay out, read from the
        // generators themselves so the UI never hardcodes them. The words are in the viewer's language.
        [HttpGet("PosterStyles")]
        public IActionResult GetPosterStyles()
        {
            return Ok(SettingOptions.Styles(Language));
        }

        // MARK: SettingOptions
        // Returns the choices and the starting value for every setting, read from the settings
        // themselves, so the configuration page never keeps its own copy of an enum or a default.
        // The labels and help text are in the viewer's language.
        [HttpGet("SettingOptions")]
        public IActionResult GetSettingOptions()
        {
            return Ok(new
            {
                options = SettingOptions.All(Language),
                defaults = SettingOptions.Defaults(),
                text = SettingOptions.Text(Language),
                backdropText = SettingOptions.BackdropText(Language),
                frameText = SettingOptions.FrameExtractionText(Language),
                frameOptions = SettingOptions.FrameExtractionOptions(Language),
                logoDefaults = SettingOptions.LogoDefaults()
            });
        }

        // MARK: Translations
        /// <summary>
        /// Returns the pages' strings in a language: the Jellyfin strings the plugin declares and its own. Anonymous,
        /// since the strings are not secret.
        /// </summary>
        /// <param name="language">The language, such as de or pt-BR, as the web client's display settings keep it.</param>
        /// <returns>The strings by key, or 304 when the page already has them.</returns>
        [HttpGet("Translations")]
        [AllowAnonymous]
        [ProducesResponseType(StatusCodes.Status200OK)]
        [ProducesResponseType(StatusCodes.Status304NotModified)]
        public IActionResult Translations([FromQuery] string? language) => StolonTranslations.Serve(language, Request, Response);

        // MARK: Fonts
        // Returns every font family a design can use, each once, uploaded first, then bundled,
        // then the ones installed on the server. The family names come from the font files.
        [HttpGet("Fonts")]
        public IActionResult GetFonts()
        {
            return Ok(FontUtils.GetFontFamilies().Select(entry => new
            {
                family = entry.Family,
                source = entry.Source.ToString()
            }));
        }

        // MARK: Fonts/Uploaded
        // Lists the fonts in the plugin's fonts folder, with the family and style each file gives.
        [HttpGet("Fonts/Uploaded")]
        public IActionResult GetUploadedFonts()
        {
            return Ok(_fonts.List().Select(DescribeUploadedFont));
        }

        // MARK: Fonts/Uploaded POST
        // Stores one .ttf or .otf font, sent as a form file so its name stays out of the URL. A refused
        // font returns one sentence in the viewer's language saying why.
        [HttpPost("Fonts/Uploaded")]
        [Consumes("multipart/form-data")]
        [RequestSizeLimit(MaxFontRequestBytes)]
        public async Task<IActionResult> UploadFont(IFormFile? file, CancellationToken cancellationToken)
        {
            try
            {
                var data = Array.Empty<byte>();
                if (file is { Length: > 0 })
                {
                    using var copy = new MemoryStream((int)Math.Min(file.Length, MaxFontRequestBytes));
                    await file.CopyToAsync(copy, cancellationToken).ConfigureAwait(false);
                    data = copy.ToArray();
                }

                var result = _fonts.Upload(file?.FileName, data);
                if (result.Face == null)
                {
                    return Refused(result.Error ?? TranslationKeys.ErrorFontUnreadable);
                }

                _logger.LogInformation("Font {FileName} uploaded", FormatUtilities.SanitizeForLog(result.Face.FileName));
                return Ok(DescribeUploadedFont(result.Face));
            }
            catch (IOException ex)
            {
                _logger.LogError(ex, "Failed to store an uploaded font");
                return Failed(TranslationKeys.ErrorFontNotSaved);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogError(ex, "Failed to store an uploaded font");
                return Failed(TranslationKeys.ErrorFontNotSaved);
            }
        }

        // MARK: Fonts/Uploaded DELETE
        // Deletes one font from the plugin's fonts folder. The name travels in the body.
        [HttpDelete("Fonts/Uploaded")]
        public IActionResult DeleteFont([FromBody] FontDeleteRequest request)
        {
            try
            {
                if (!_fonts.Delete(request?.FileName))
                {
                    return Refused(TranslationKeys.ErrorFontMissing, StatusCodes.Status404NotFound);
                }

                _logger.LogInformation("Font {FileName} deleted", FormatUtilities.SanitizeForLog(request?.FileName));
                return Ok(new { success = true });
            }
            catch (IOException ex)
            {
                _logger.LogError(ex, "Failed to delete a font");
                return Failed(TranslationKeys.ErrorFontNotDeleted);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogError(ex, "Failed to delete a font");
                return Failed(TranslationKeys.ErrorFontNotDeleted);
            }
        }

        // Language
        // The page's language, from the language query value, the header Base's apiRequest sends, or Accept-Language.
        private string Language => StolonTranslations.RequestLanguage(Request);

        // Refused
        // Answers a request that cannot be done as sent, with one sentence in the page's language.
        private ObjectResult Refused(string key, int status = StatusCodes.Status400BadRequest)
            => StatusCode(status, new { success = false, error = StolonTranslations.Get(key, Language) });

        // Failed
        // Answers a request the server could not finish, in the same shape.
        private ObjectResult Failed(string key) => Refused(key, StatusCodes.Status500InternalServerError);

        // DescribeUploadedFont
        // Shapes one uploaded font for the Settings tab's list.
        private static object DescribeUploadedFont(FontFace face) => new
        {
            fileName = face.FileName,
            family = face.Family,
            style = face.Style
        };

        // MARK: POST
        [HttpPost("Configuration")]
        public IActionResult UpdateConfiguration([FromBody] PluginConfiguration newConfig)
        {
            if (newConfig == null)
            {
                return Refused(TranslationKeys.ErrorConfigurationRequired);
            }

            try
            {
                // Debug rather than Information: this fires on every save and expands the whole
                // configuration into the server log.
                _logger.LogDebug("Received config: {@NewConfig}", newConfig);

                // A whole save rather than copying into the live configuration and saving: it
                // swaps the whole object in one step, so a reader never sees half the new values, and
                // it runs the plugin's override that rebuilds the design lookups and the frame pool.
                _configuration.Save(newConfig);

                _logger.LogInformation("Configuration saved");
                return Ok(new { success = true });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to update configuration");
                return Failed(TranslationKeys.ErrorSaveConfiguration);
            }
        }

        // MARK: Preview
        // Renders a design against the sample artwork at one shape. Every design renders both
        // shapes, so the Designs page asks for each. The item kind decides which text is shown.
        [HttpPost("Preview")]
        public IActionResult GeneratePreview(
            [FromBody] PosterSettings settings,
            [FromQuery] ArtworkItemKind kind = ArtworkItemKind.Series,
            [FromQuery] ArtworkShape shape = ArtworkShape.Landscape)
        {
            if (settings == null)
            {
                return Refused(TranslationKeys.ErrorPosterSettingsRequired);
            }

            try
            {
                var imageBytes = _previews.GeneratePreview(settings, kind, shape);
                if (imageBytes == null)
                {
                    return Failed(TranslationKeys.ErrorPreview);
                }

                return File(imageBytes, "image/jpeg");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate poster preview");
                return Failed(TranslationKeys.ErrorPreview);
            }
        }

        // MARK: Preview/Logo
        // Renders a logo design as a transparent PNG, for the sample series or a sample name.
        [HttpPost("Preview/Logo")]
        public IActionResult GenerateLogoPreview([FromBody] LogoSettings settings, [FromQuery] string? name = null)
        {
            if (settings == null)
            {
                return Refused(TranslationKeys.ErrorLogoSettingsRequired);
            }

            try
            {
                var imageBytes = _previews.GenerateLogoPreview(settings, name?.Length > 200 ? name[..200] : name);
                if (imageBytes == null)
                {
                    return Failed(TranslationKeys.ErrorLogoPreview);
                }

                return File(imageBytes, "image/png");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to generate logo preview");
                return Failed(TranslationKeys.ErrorLogoPreview);
            }
        }

        // MARK: PreviewComponent
        [HttpGet("Preview/Component/{component}")]
        public IActionResult GetPreviewComponent([FromRoute] string component)
        {
            var result = _previews.GetComponentImage(component);
            if (result == null)
            {
                return NotFound();
            }

            return File(result.Value.Bytes, result.Value.ContentType);
        }

        // MARK: Generated
        // Serves an image already rendered for the Edit Images picker.
        //
        // Anonymous by necessity: Jellyfin fetches picker thumbnails and downloads the chosen
        // image using the server's own HTTP client, which sends no user credentials. Nothing is
        // generated here — the handler only resolves an unguessable, expiring token minted during
        // an authenticated provider call — so an unauthenticated caller has no work to trigger and
        // nothing to enumerate.
        //
        // A token only ever names one image, so the response is marked immutable. The picker loads
        // each preview once ahead of time and again to paint it, and without this a browser can
        // fetch the full image a second time, leaving the card empty while it fades in.
        [HttpGet("Generated/{token}")]
        [AllowAnonymous]
        public IActionResult GetGeneratedImage([FromRoute] string token)
        {
            if (!_images.TryGet(token, out var imageBytes, out var contentType))
            {
                return NotFound();
            }

            Response.Headers.CacheControl = GeneratedImageCacheControl;
            return File(imageBytes, contentType);
        }
    }
}
