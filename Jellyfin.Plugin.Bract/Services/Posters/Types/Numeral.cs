using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Utilities;
using Siphonophore.Stolon;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Services.Posters
{
    public class NumeralPosterGenerator : BasePosterGenerator
    {
        // Style
        // The poster style this generator produces.
        public override PosterStyle Style => PosterStyle.Numeral;

        // Description
        // The translation key of a short description of this style, shown in the configuration UI.
        public override string Description => TranslationKeys.StyleNumeralDescription;

        // PrimaryDescription
        // One sentence on what the title is and where this style puts it.
        public override string PrimaryDescription
            => TranslationKeys.StyleNumeralTitleHelp;

        // SecondaryDescription
        // One sentence on what the subtitle is and where this style puts it.
        public override string SecondaryDescription
            => TranslationKeys.StyleNumeralSubtitleHelp;

        // The numeral is the poster and is sized to fill it, so it is always drawn and its size
        // setting would do nothing.
        public override IReadOnlyDictionary<string, PosterSettingState> SettingRules => PosterSettingRules.Build(
            (PosterSettingRules.ShowSecondary, PosterSettingState.Required),
            (PosterSettingRules.SecondaryFontSize, PosterSettingState.Hidden));

        // NumeralPosterGenerator
        // Initializes a new instance of the numeral poster generator with logging support.
        public NumeralPosterGenerator(ILogger<NumeralPosterGenerator> logger)
            : base(logger)
        {
        }

        // MeasureTypography
        // The title's slot and the ink of the numeral, or of a series' name, which fills the rest.
        protected override IEnumerable<SKRect> MeasureTypography(ArtworkSubject subject, PosterSettings settings, int width, int height)
            => SetTypography(null, subject, settings, width, height);

        // RenderTypography
        // Renders the Roman numeral filling the safe area, with the optional title centered over it.
        // A series has no number, so its name becomes the focal element instead.
        protected override void RenderTypography(SKCanvas skCanvas, ArtworkSubject subject, PosterSettings settings, int width, int height)
        {
            ArgumentNullException.ThrowIfNull(skCanvas);
            SetTypography(skCanvas, subject, settings, width, height);
        }

        // SetTypography
        // Lays out the numeral and the title, drawing them when given a canvas, and returns where
        // each one lands.
        private List<SKRect> SetTypography(SKCanvas? skCanvas, ArtworkSubject subject, PosterSettings settings, int width, int height)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(settings);

            var areas = new List<SKRect>();
            var unit = SizeUnit(width, height);
            var safeArea = GetSafeAreaBounds(width, height, settings);

            // A series has no number, so its name is the focal element and is not drawn twice.
            if (!subject.FeaturedNumber.HasValue)
            {
                if (!string.IsNullOrEmpty(subject.Primary))
                {
                    areas.Add(DrawFocalText(skCanvas, subject.Primary, settings, safeArea, unit));
                }

                return areas;
            }

            var align = ResolveTextAlign(settings);
            using var primaryStyle = CreatePrimaryStyle(settings, unit, align);
            var showPrimary = ShowsPrimary(settings, subject);

            // The title's zone is reserved before the numeral is sized, so the numeral fills what is
            // left rather than being drawn across the title.
            var column = new LayoutColumn(safeArea, GetElementSpacing(settings, unit), ResolveTextAnchor(settings))
                .Add(PrimaryBlock, showPrimary ? primaryStyle.BlockHeight(2) : 0f);

            areas.Add(DrawFocalText(skCanvas, NumberUtils.NumberToRomanNumeral(subject.FeaturedNumber.Value), settings, column.Remaining, unit));

            if (column.TryGetSlot(PrimaryBlock, out var primarySlot))
            {
                areas.Add(primarySlot);
                if (skCanvas != null)
                {
                    DrawPrimaryInSlot(skCanvas, subject.Primary!, primaryStyle, primarySlot, AlignedX(primarySlot, align), primarySlot.Width * RenderConstants.TextWidthMultiplier, settings.LongTextHandling);
                }
            }

            return areas;
        }

        // DrawFocalText
        // Draws the focal text, a Roman numeral or a series name, sized to fill the area and
        // centered on its ink, when given a canvas. Returns the ink it covers.
        private static SKRect DrawFocalText(SKCanvas? canvas, string text, PosterSettings config, SKRect area, int unit)
        {
            var typeface = ResolveSecondaryTypeface(config);

            float fontSize = FontUtils.CalculateOptimalFontSize(text, typeface, area.Width, area.Height);

            using var style = PaintFactory.CreateTextStyle(ColorUtils.ParseHexColor(config.SecondaryFontColor), fontSize, typeface, unit, look: SecondaryLook(config));

            var bounds = style.MeasureBounds(text);
            var baseline = area.MidY - bounds.MidY;
            if (canvas != null)
            {
                style.Draw(canvas, text, area.MidX, baseline);
            }

            // The style centers the text on its advance, which the ink sits within.
            var left = area.MidX - (style.MeasureWidth(text) / 2f);
            return new SKRect(left + bounds.Left, baseline + bounds.Top, left + bounds.Right, baseline + bounds.Bottom);
        }
    }
}
