using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Utilities;
using Siphonophore.Stolon;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Services.Posters
{
    public class CutoutPosterGenerator : BasePosterGenerator
    {
        // Style
        // The poster style this generator produces.
        public override PosterStyle Style => PosterStyle.Cutout;

        // Description
        // The translation key of a short description of this style, shown in the configuration UI.
        public override string Description => TranslationKeys.StyleCutoutDescription;

        // PrimaryDescription
        // One sentence on what the title is and where this style puts it.
        public override string PrimaryDescription
            => TranslationKeys.StyleCutoutTitleHelp;

        // SecondaryDescription
        // One sentence on what the subtitle is and where this style puts it.
        public override string SecondaryDescription
            => TranslationKeys.StyleCutoutSubtitleHelp;

        // The cutout letters are the poster, so the code or number is always drawn, and its size and
        // color come from the cutout itself rather than the text settings.
        public override IReadOnlyDictionary<string, PosterSettingState> SettingRules => PosterSettingRules.Build(
            (PosterSettingRules.CutoutType, PosterSettingState.Optional),
            (PosterSettingRules.CutoutBorder, PosterSettingState.Optional),
            (PosterSettingRules.ShowSecondary, PosterSettingState.Required),
            (PosterSettingRules.SecondaryFontSize, PosterSettingState.Hidden),
            (PosterSettingRules.SecondaryFontColor, PosterSettingState.Hidden),
            // The letters are holes, so nothing fills them and the cutout's own outline edges them.
            // Only the effect is drawn, into the overlay around the holes.
            (PosterSettingRules.SecondaryFill, PosterSettingState.Hidden),
            (PosterSettingRules.SecondaryGradientColor, PosterSettingState.Hidden),
            (PosterSettingRules.SecondaryOutline, PosterSettingState.Hidden),
            (PosterSettingRules.SecondaryOutlineColor, PosterSettingState.Hidden),
            (PosterSettingRules.SecondaryOutlineWidth, PosterSettingState.Hidden),
            // Text position is hidden here: the lettering is cut centered into the image and stays
            // there. The title line beneath it is ordinary text, so it can still be pulled to a side.
            (PosterSettingRules.TextPosition, PosterSettingState.Hidden));

        // Baseline-to-baseline spacing between stacked cutout words, relative to the font size.
        private const float WordLineSpacing = 1.1f;

        // The cutout may shrink this far before the fit gives up. The old floor of 50 was taller
        // than a narrow portrait area allows, so the letters overflowed instead of shrinking.
        private const float MinimumCutoutFontSize = 12f;

        // The title never squeezes the cutout below this share of the safe height.
        private const float MinimumCutoutAreaRatio = 0.6f;

        private static readonly char[] WordSeparators = { ' ', '-' };

        // CutoutPosterGenerator
        // Initializes a new instance of the cutout poster generator with logging support.
        public CutoutPosterGenerator(ILogger<CutoutPosterGenerator> logger)
            : base(logger)
        {
        }

        // RenderOverlay
        // Draws the overlay into its own layer and punches the code out of it, so the canvas shows
        // through the letters.
        protected override void RenderOverlay(SKCanvas skCanvas, ArtworkSubject subject, PosterSettings settings, int width, int height)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(settings);

            DrawPunchedOverlay(
                skCanvas,
                settings,
                width,
                height,
                (canvas, overlayColor) => DrawCutoutText(canvas, subject, settings, width, height, overlayColor));
        }

        // RenderTypography
        // Renders the optional title in the zone reserved beneath the cutout.
        protected override void RenderTypography(SKCanvas skCanvas, ArtworkSubject subject, PosterSettings settings, int width, int height)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(settings);

            // A series' name is the cutout itself, so it is not drawn again beneath it.
            if (!settings.ShowPrimary || subject.CutoutIsPrimary || string.IsNullOrEmpty(subject.Primary))
            {
                return;
            }

            var unit = SizeUnit(width, height);
            var safeArea = GetSafeAreaBounds(width, height, settings);
            var align = ResolveTextAlign(settings);
            using var primaryStyle = CreatePrimaryStyle(settings, unit, align);

            var column = BuildColumn(safeArea, settings, unit, primaryStyle);
            if (column.TryGetSlot(PrimaryBlock, out var primarySlot))
            {
                DrawPrimaryInSlot(skCanvas, subject.Primary, primaryStyle, primarySlot, AlignedX(primarySlot, align), primarySlot.Width * RenderConstants.TextWidthMultiplier, settings.LongTextHandling);
            }
        }

        // BuildColumn
        // The one description of the vertical layout: a fixed two line title zone against the
        // bottom of the safe area. The cutout takes whatever the column leaves, so the title and
        // the letters are measured from the same numbers and cannot collide.
        private static LayoutColumn BuildColumn(SKRect safeArea, PosterSettings settings, int unit, TextStyle primaryStyle)
        {
            return new LayoutColumn(safeArea, GetElementSpacing(settings, unit), LayoutAnchor.Bottom)
                .Add(PrimaryBlock, settings.ShowPrimary ? primaryStyle.BlockHeight(2) : 0f);
        }

        // MeasureTypography
        // This design sets its title in a column of its own rather than the shared stack, so it
        // reports that column instead of letting the default guess at it.
        protected override IEnumerable<SKRect> MeasureTypography(ArtworkSubject subject, PosterSettings settings, int width, int height)
        {
            if (!settings.ShowPrimary || subject.CutoutIsPrimary || string.IsNullOrEmpty(subject.Primary))
            {
                yield break;
            }

            var unit = SizeUnit(width, height);
            var safeArea = GetSafeAreaBounds(width, height, settings);
            using var primaryStyle = CreatePrimaryStyle(settings, unit);

            yield return BuildColumn(safeArea, settings, unit, primaryStyle).Span;
        }

        // CalculateCutoutArea
        // How much room the lettering gets, centered in the frame. The title zone still decides the
        // size, so the letters never grow into the text, but it does not decide the placement: the
        // cut is the composition, and it stays put when the text moves.
        private SKRect CalculateCutoutArea(SKRect safeArea, PosterSettings config, int unit, bool reserveTitle)
        {
            if (!config.ShowPrimary || !reserveTitle)
            {
                return safeArea;
            }

            using var primaryStyle = CreatePrimaryStyle(config, unit);
            var remaining = BuildColumn(safeArea, config, unit, primaryStyle).Remaining;

            return CenterInSafeArea(safeArea, FocalBandHeight(safeArea, remaining.Height, MinimumCutoutAreaRatio));
        }

        // DrawCutoutText
        // Draws the code as transparent cutouts in the overlay, with an optional outline.
        private void DrawCutoutText(SKCanvas canvas, ArtworkSubject subject, PosterSettings config, int canvasWidth, int canvasHeight, SKColor overlayColor)
        {
            string cutoutText = subject.CutoutText(config.CutoutType);
            var words = cutoutText.Split(WordSeparators, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0)
            {
                return;
            }

            var safeArea = GetSafeAreaBounds(canvasWidth, canvasHeight, config);
            // Nothing is held back for a title the item does not have, such as a season named after
            // nothing but its number.
            var reserveTitle = !subject.CutoutIsPrimary && !string.IsNullOrWhiteSpace(subject.Primary);
            var cutoutArea = CalculateCutoutArea(safeArea, config, SizeUnit(canvasWidth, canvasHeight), reserveTitle);
            var typeface = ResolveSecondaryTypeface(config);
            float fontSize = CalculateOptimalCutoutFontSize(words, typeface, cutoutArea);

            using var font = PaintFactory.CreateFont(typeface, fontSize);

            // The subtitle's effect is drawn into the overlay as if the letters were solid, in the
            // effect color, and the punch below then empties the letters again. What is left is the
            // shadow, depth, or glow around each hole.
            if (config.SecondaryEffect != TextEffect.None)
            {
                DrawCutoutEffect(canvas, words, font, cutoutArea, config);
            }

            // The outline is drawn first, then the punch erases everything inside the glyphs,
            // leaving only the half of the stroke that lies outside the letter edge.
            if (config.CutoutBorder)
            {
                using var borderPaint = CreateOutlinePaint(overlayColor, fontSize * 0.015f);
                DrawCutoutTextCentered(canvas, words, font, borderPaint, cutoutArea);
            }

            using var cutoutPaint = CreatePunchPaint();
            DrawCutoutTextCentered(canvas, words, font, cutoutPaint, cutoutArea);
        }

        // DrawCutoutEffect
        // The effect around the cut letters, in the effect color, which a glow and neon use too
        // since the letters themselves have no color.
        private static void DrawCutoutEffect(SKCanvas canvas, string[] words, SKFont font, SKRect area, PosterSettings config)
        {
            using var letters = CutoutPath(words, font, area);
            var effectColor = ColorUtils.ParseHexColor(config.SecondaryEffectColor);
            var look = SecondaryLook(config) with
            {
                Fill = TextFill.Color,
                Color = effectColor,
                Outline = false,
                SoftShadow = false
            };

            Lettering.Paint(canvas, new[] { new LetterPath(letters, font.Size) }, look);
        }

        // CutoutPath
        // The words as one outline, placed exactly where DrawCutoutTextCentered draws them.
        private static SKPath CutoutPath(string[] words, SKFont font, SKRect area)
        {
            var path = new SKPath();
            foreach (var (word, baseline) in WordBaselines(words, font, area))
            {
                var left = area.MidX - (font.MeasureText(word) / 2f);
                using var wordPath = font.GetTextPath(word, new SKPoint(left, baseline));
                path.AddPath(wordPath);
            }

            return path;
        }

        // WordBaselines
        // Each word with the baseline it sits on, centered on the area: a single word on its ink,
        // stacked words as a block.
        private static (string Word, float Baseline)[] WordBaselines(string[] words, SKFont font, SKRect area)
        {
            if (words.Length == 1)
            {
                font.MeasureText(words[0], out SKRect bounds);
                return new[] { (words[0], area.MidY - bounds.MidY) };
            }

            float lineHeight = font.Size * WordLineSpacing;
            float totalHeight = (words.Length * lineHeight) - (lineHeight - font.Size);
            float baseline = area.MidY - (totalHeight / 2f) + font.Size;

            var placed = new (string Word, float Baseline)[words.Length];
            for (int i = 0; i < words.Length; i++)
            {
                placed[i] = (words[i], baseline);
                baseline += lineHeight;
            }

            return placed;
        }

        // CalculateOptimalCutoutFontSize
        // Calculates the largest font size that fits all words within the available area.
        private static float CalculateOptimalCutoutFontSize(string[] words, SKTypeface typeface, SKRect availableArea)
        {
            float maxWidth = availableArea.Width;
            float maxHeight = availableArea.Height;

            if (words.Length == 1)
            {
                return ClampToWidth(words, typeface, FontUtils.CalculateOptimalFontSize(words[0], typeface, maxWidth, maxHeight, MinimumCutoutFontSize), maxWidth);
            }

            float maxFont = maxHeight / (words.Length * WordLineSpacing);
            float minFont = MinimumCutoutFontSize;
            float low = minFont;
            float high = maxFont;
            float optimal = minFont;

            while (high - low > 1f)
            {
                float test = (low + high) / 2f;
                if (DoAllWordsFit(words, typeface, test, maxWidth, maxHeight))
                {
                    optimal = test;
                    low = test;
                }
                else
                {
                    high = test;
                }
            }

            return ClampToWidth(words, typeface, optimal, maxWidth);
        }

        // ClampToWidth
        // The fit above measures the glyphs' ink, while the canvas draws them by their advance
        // width, which is wider. A tall, narrow poster turns that difference into letters that run
        // past the safe edge, so the size is scaled back by whatever the text really measures.
        private static float ClampToWidth(string[] words, SKTypeface typeface, float fontSize, float maxWidth)
        {
            using var font = PaintFactory.CreateFont(typeface, fontSize);
            float widest = words.Max(word => font.MeasureText(word));

            return widest > maxWidth && widest > 0f ? fontSize * (maxWidth / widest) : fontSize;
        }

        // DoAllWordsFit
        // Checks if all words fit within the specified dimensions at the given font size.
        private static bool DoAllWordsFit(string[] words, SKTypeface typeface, float fontSize, float maxWidth, float maxHeight)
        {
            float maxWordWidth = 0;
            foreach (var word in words)
            {
                var bounds = FontUtils.MeasureTextDimensions(word, typeface, fontSize);
                if (bounds.Width > maxWordWidth)
                {
                    maxWordWidth = bounds.Width;
                }
            }

            float totalHeight = words.Length * fontSize * WordLineSpacing;
            return maxWordWidth <= maxWidth && totalHeight <= maxHeight;
        }

        // DrawCutoutTextCentered
        // Draws the words centered horizontally and vertically in the area, stacked when there
        // is more than one.
        private static void DrawCutoutTextCentered(SKCanvas canvas, string[] words, SKFont font, SKPaint paint, SKRect area)
        {
            // A single word is centered on its actual ink rather than the em box.
            foreach (var (word, baseline) in WordBaselines(words, font, area))
            {
                canvas.DrawText(word, area.MidX, baseline, SKTextAlign.Center, font, paint);
            }
        }
    }
}
