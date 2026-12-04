using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Utilities;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Services.Artwork
{
    /// <summary>
    /// Draws a transparent text logo from a series name, filled with a color or with a photo.
    /// </summary>
    public class LogoRenderer
    {
        // Share of the canvas the text may fill, leaving a little air around it.
        private const float WidthFill = 0.94f;
        private const float HeightFill = 0.86f;

        // Two lines are only worth it when they let the text grow noticeably. A short name kept on
        // one line reads as a wordmark; splitting it just to gain a few percent looks accidental.
        private const float TwoLinePreference = 1.3f;

        // Probe size for measuring. Text metrics scale linearly, so one measurement sizes any layout.
        private const float ProbeSize = 100f;

        // Gap between stacked lines, as a share of the larger line's size. Measured between the
        // letters themselves, so it is the gap the eye actually sees.
        private const float LineGap = 0.18f;

        // A small linking word's size, and a lifted leading article's, as shares of the large line.
        private const float SmallWordScale = 0.5f;
        private const float LeadScale = 0.4f;

        // How much wider a line ending on a linking word counts when choosing where to break, so
        // the linking word starts the next line instead.
        private const float TrailingSmallWordPenalty = 1.4f;

        // Brightness floor for sampled colors, as an HSV value from 0 to 100, so a logo sampled
        // from a dark poster is still legible over dark backdrops.
        private const float MinimumSampledValue = 60f;

        private readonly ILogger<LogoRenderer> _logger;

        public LogoRenderer(ILogger<LogoRenderer> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Renders the logo for a subject as PNG bytes, or null when there is no text to draw. A
        /// photo fill uses <paramref name="photo"/>, and falls back to the color when it is null.
        /// </summary>
        public byte[]? Render(ArtworkSubject subject, LogoSettings settings, SKBitmap? photo = null)
        {
            using var image = RenderImage(subject, settings, photo);
            using var data = image?.Encode(SKEncodedImageFormat.Png, 100);
            return data?.ToArray();
        }

        /// <summary>
        /// Renders the logo for a subject as an image trimmed to its artwork, or null when there is
        /// no text to draw. The caller owns and disposes it. A poster draws a text logo this way,
        /// in place of a logo the item does not have.
        /// </summary>
        public SKImage? RenderImage(ArtworkSubject subject, LogoSettings settings, SKBitmap? photo = null)
        {
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(settings);

            var text = LogoText.Compose(subject, settings);
            if (string.IsNullOrWhiteSpace(text.Main))
            {
                return null;
            }

            try
            {
                int width = Math.Clamp(settings.Width, 100, 4000);
                int height = Math.Clamp(settings.Height, 40, 2000);
                float secondaryScale = Math.Clamp(settings.SecondarySize, 20f, 90f) / 100f;
                var name = LogoText.Resolve(subject, settings);
                var art = LogoWordArt.From(settings, name);

                var typeface = FontUtils.ResolveTypeface(settings.EffectiveFontPath, settings.FontFamily, FontUtils.GetFontStyle(settings.FontStyle));
                var lines = Layout(text, typeface, width * WidthFill, height * HeightFill, settings.MaxLines, secondaryScale, art);

                using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
                var canvas = surface.Canvas;
                canvas.Clear(SKColors.Transparent);

                var glyphs = BuildGlyphs(lines, typeface, width, height, art.Tracking);
                try
                {
                    if (art.Reshapes || settings.Effect != TextEffect.None)
                    {
                        glyphs = Reshape(glyphs, art, EffectReach.Of(settings), width, height);
                    }

                    var letters = glyphs.Select(glyph => new LetterPath(glyph.Path, glyph.Size)).ToList();
                    Lettering.Paint(canvas, letters, CreateStyle(subject, settings, photo, name));
                }
                finally
                {
                    foreach (var glyph in glyphs)
                    {
                        glyph.Path.Dispose();
                    }
                }

                var image = surface.Snapshot();

                // Width and height are the room the lettering is laid out in, not the size of the
                // image: a clear logo is expected to be trimmed to its artwork, so the empty margin
                // the layout left over is cut away.
                var trimmed = TrimToContent(image);
                if (trimmed == null)
                {
                    return image;
                }

                image.Dispose();
                return trimmed;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogError(ex, "Failed to render logo for {SeriesName}", subject.SeriesName);
                return null;
            }
        }

        // CreateStyle
        // How the letters are painted, from the design. A palette picked by name replaces the
        // chosen colors but keeps their opacity.
        private LetteringStyle CreateStyle(ArtworkSubject subject, LogoSettings settings, SKBitmap? photo, string name)
        {
            var fill = settings.Fill switch
            {
                LogoFill.Gradient => TextFill.Gradient,
                LogoFill.Metallic => TextFill.Metallic,
                _ => TextFill.Color
            };

            var color = ResolveColor(subject, settings);
            var gradientEnd = ColorUtils.ParseHexColor(settings.GradientColor);

            if (settings.ColorSource == LogoColorSource.PickedByName)
            {
                var palette = NamePicks.Palette(name);
                color = (fill == TextFill.Gradient ? palette.Top : palette.Solid).WithAlpha(color.Alpha);
                gradientEnd = palette.Bottom.WithAlpha(gradientEnd.Alpha);
            }

            return new LetteringStyle
            {
                Fill = fill,
                Color = color,
                GradientColor = gradientEnd,
                Photo = settings.Fill == LogoFill.Photo ? photo : null,
                Outline = settings.OutlineEnabled,
                OutlineColor = ColorUtils.ParseHexColor(settings.OutlineColor),
                OutlineWidth = Math.Max(0f, settings.OutlineWidth) / 100f,
                Effect = settings.Effect,
                EffectColor = ColorUtils.ParseHexColor(settings.EffectColor),
                SoftShadow = settings.ShadowEnabled
            };
        }

        // TrimToContent
        // Crops away fully transparent edges, leaving a couple of pixels so an antialiased stroke
        // is not shaved. Returns null when there is nothing to trim, or nothing drawn at all.
        private static SKImage? TrimToContent(SKImage image)
        {
            using var pixmap = image.PeekPixels();
            if (pixmap == null)
            {
                return null;
            }

            var pixels = pixmap.GetPixelSpan();
            int rowBytes = pixmap.RowBytes;
            int left = image.Width, right = -1, top = image.Height, bottom = -1;

            for (int y = 0; y < image.Height; y++)
            {
                int row = y * rowBytes;
                for (int x = 0; x < image.Width; x++)
                {
                    // RGBA8888: alpha is the fourth byte of each pixel.
                    if (pixels[row + (x * 4) + 3] == 0)
                    {
                        continue;
                    }

                    if (x < left) left = x;
                    if (x > right) right = x;
                    if (y < top) top = y;
                    bottom = y;
                }
            }

            if (right < 0 || bottom < 0)
            {
                return null;
            }

            const int Bleed = 2;
            var crop = new SKRectI(
                Math.Max(0, left - Bleed),
                Math.Max(0, top - Bleed),
                Math.Min(image.Width, right + 1 + Bleed),
                Math.Min(image.Height, bottom + 1 + Bleed));

            if (crop.Width >= image.Width && crop.Height >= image.Height)
            {
                return null;
            }

            return image.Subset(crop);
        }

        // Layout
        // Sizes the logo's lines and puts them in drawing order. The large line takes one line or a
        // balanced split; the small line, when there is one, is a fixed share of the large line's
        // size and shrinks on its own when it is too wide, rather than shrinking the large line
        // with it.
        internal static IReadOnlyList<LogoLine> Layout(LogoLines text, SKTypeface typeface, float maxWidth, float maxHeight, int maxLines, float secondaryScale)
        {
            return Layout(text, typeface, maxWidth, maxHeight, maxLines, secondaryScale, LogoWordArt.Plain);
        }

        // Layout
        // As above, with word art. Small linking words lift a leading "The" onto a small line of
        // its own above the name, unless a small line already sits there, and set the others small
        // inside the name.
        internal static IReadOnlyList<LogoLine> Layout(LogoLines text, SKTypeface typeface, float maxWidth, float maxHeight, int maxLines, float secondaryScale, LogoWordArt art)
        {
            using var probe = PaintFactory.CreateFont(typeface, ProbeSize);
            var metrics = probe.Metrics;
            float lineBox = (-metrics.Ascent + metrics.Descent) / ProbeSize;

            var secondary = string.IsNullOrWhiteSpace(text.Secondary) ? null : text.Secondary;
            var main = text.Main;
            string? lead = null;

            if (art.SmallWords
                && !(secondary != null && text.SecondaryFirst)
                && LogoText.TrySplitLeadingArticle(main, out var article, out var rest))
            {
                lead = article;
                main = rest;
            }

            // The height the small lines and their gaps add, measured at the probe size.
            float extra = 0f;
            if (secondary != null)
            {
                extra += (LineGap + (lineBox * secondaryScale)) * ProbeSize;
            }

            if (lead != null)
            {
                extra += (LineGap + (lineBox * LeadScale)) * ProbeSize;
            }

            var mainLines = ChooseMainLines(main, probe, maxWidth, maxHeight, maxLines, extra, art, out float size);

            // Only the order and the sizes are decided here. The lines are stacked when they are
            // drawn, from the letters' own outlines.
            var lines = new List<LogoLine>(mainLines.Length + 2);

            if (secondary != null && text.SecondaryFirst)
            {
                lines.Add(new LogoLine(secondary, SmallLineSize(secondary, probe, size * secondaryScale, maxWidth, art.Tracking)));
            }

            if (lead != null)
            {
                lines.Add(new LogoLine(lead, SmallLineSize(lead, probe, size * LeadScale, maxWidth, art.Tracking)));
            }

            foreach (var line in mainLines)
            {
                lines.Add(new LogoLine(line.Text, size, line.Small));
            }

            if (secondary != null && !text.SecondaryFirst)
            {
                lines.Add(new LogoLine(secondary, SmallLineSize(secondary, probe, size * secondaryScale, maxWidth, art.Tracking)));
            }

            return lines;
        }

        // SmallLineSize
        // A small line's size: its share of the large line, made smaller still when it would not
        // otherwise fit the width.
        private static float SmallLineSize(string text, SKFont probe, float wanted, float maxWidth, float tracking)
        {
            var words = Words(text);
            float width = MeasureWords(words, null, 0, words.Length, probe, tracking);
            return width > 0f ? Math.Min(wanted, maxWidth / width * ProbeSize) : wanted;
        }

        // ChooseLayout
        // Returns the lines to draw and the largest font size at which they fit, choosing between
        // one line and a balanced two-line split.
        internal static IReadOnlyList<string> ChooseLayout(string text, SKTypeface typeface, float maxWidth, float maxHeight, int maxLines, out float fontSize)
        {
            using var probe = PaintFactory.CreateFont(typeface, ProbeSize);
            return ChooseMainLines(text, probe, maxWidth, maxHeight, maxLines, 0f, LogoWordArt.Plain, out fontSize)
                .Select(line => line.Text)
                .ToArray();
        }

        // ChooseMainLines
        // One line or a balanced split of the large text, whichever lets it be larger by a clear
        // margin. extraHeight is room reserved for the small lines, at the probe size.
        private static MainLine[] ChooseMainLines(string text, SKFont probe, float maxWidth, float maxHeight, int maxLines, float extraHeight, LogoWordArt art, out float fontSize)
        {
            var words = Words(text);
            var small = SmallFlags(words, art.SmallWords);
            var linking = SmallFlags(words, true);

            var best = new[] { new Range(0, words.Length) };
            float bestSize = FitSize(best, words, small, probe, art.Tracking, maxWidth, maxHeight, extraHeight);
            fontSize = bestSize;

            if (maxLines >= 2 && words.Length >= 2)
            {
                // Each extra line only earns its place when it lets the lettering grow noticeably,
                // so a name is not broken up for the sake of using the allowance.
                for (var count = 2; count <= maxLines; count++)
                {
                    var candidate = art.Reshapes
                        ? BalancedSplit(words, small, linking, probe, art.Tracking, count)
                        : PlainSplit(text, words, probe, count);

                    if (candidate.Length < count)
                    {
                        break;
                    }

                    var size = FitSize(candidate, words, small, probe, art.Tracking, maxWidth, maxHeight, extraHeight);
                    if (size <= bestSize * TwoLinePreference)
                    {
                        continue;
                    }

                    best = candidate;
                    bestSize = size;
                    fontSize = size;
                }
            }

            return best
                .Select(range => new MainLine(
                    string.Join(' ', words, range.Start, range.Count),
                    small.Skip(range.Start).Take(range.Count).ToArray()))
                .ToArray();
        }

        // PlainSplit
        // The shared balanced split, as word ranges, for a name drawn with no word art.
        private static Range[] PlainSplit(string text, string[] words, SKFont probe, int count)
        {
            var lines = TextUtils.SplitIntoLines(text, probe, count);
            var ranges = new Range[lines.Count];
            int start = 0;

            for (int i = 0; i < lines.Count; i++)
            {
                int length = Words(lines[i]).Length;
                ranges[i] = new Range(start, Math.Min(length, words.Length - start));
                start += length;
            }

            return ranges;
        }

        // BalancedSplit
        // Tries every way to break the words into the given number of lines and keeps the one
        // whose widest line is narrowest. A run of linking words is never broken, and a line that
        // ends on one is counted wider, so "KINGS / of the DESERT" wins over "KINGS of / the DESERT"
        // and "KINGS of the / DESERT". Linking words are found whether or not they are drawn small,
        // which only changes how wide they measure.
        private static Range[] BalancedSplit(string[] words, bool[] small, bool[] linking, SKFont probe, float tracking, int count)
        {
            if (words.Length < count)
            {
                return Array.Empty<Range>();
            }

            Range[]? best = null;
            float bestWidth = float.MaxValue;
            var current = new Range[count];

            void Place(int line, int start)
            {
                if (line == count - 1)
                {
                    current[line] = new Range(start, words.Length - start);
                    float widest = 0f;
                    foreach (var range in current)
                    {
                        float width = MeasureWords(words, small, range.Start, range.Count, probe, tracking);
                        bool endsSmall = range.Start + range.Count < words.Length && linking[range.Start + range.Count - 1];
                        widest = Math.Max(widest, endsSmall ? width * TrailingSmallWordPenalty : width);
                    }

                    if (widest < bestWidth)
                    {
                        bestWidth = widest;
                        best = (Range[])current.Clone();
                    }

                    return;
                }

                // Leave at least one word for each line still to come.
                for (int end = start + 1; end <= words.Length - (count - line - 1); end++)
                {
                    if (linking[end - 1] && linking[end])
                    {
                        continue;
                    }

                    current[line] = new Range(start, end - start);
                    Place(line + 1, end);
                }
            }

            Place(0, 0);
            return best ?? Array.Empty<Range>();
        }

        // FitSize
        // The largest font size at which every line fits the width and the run, plus any reserved
        // height, fits the height. Everything scales linearly with size, so this is a division.
        private static float FitSize(Range[] lines, string[] words, bool[] small, SKFont probe, float tracking, float maxWidth, float maxHeight, float extraHeight)
        {
            var metrics = probe.Metrics;
            float lineBox = -metrics.Ascent + metrics.Descent;
            float blockAtProbe = lineBox + ((lines.Length - 1) * ProbeSize * RenderConstants.LineHeightMultiplier) + extraHeight;
            float widestAtProbe = lines.Max(range => MeasureWords(words, small, range.Start, range.Count, probe, tracking));

            if (widestAtProbe <= 0f || blockAtProbe <= 0f)
            {
                return ProbeSize;
            }

            float byWidth = maxWidth / widestAtProbe * ProbeSize;
            float byHeight = maxHeight / blockAtProbe * ProbeSize;
            return Math.Max(4f, Math.Min(byWidth, byHeight));
        }

        // Words
        // A line's words, split on spaces.
        private static string[] Words(string text)
        {
            return text.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        // SmallFlags
        // Which words are linking words, or none when the flag is off. Never the first or the last
        // word, so a name cannot open or close on a whisper.
        private static bool[] SmallFlags(string[] words, bool smallWords)
        {
            var flags = new bool[words.Length];
            if (!smallWords)
            {
                return flags;
            }

            for (int i = 1; i < words.Length - 1; i++)
            {
                flags[i] = LogoText.IsSmallWord(words[i]);
            }

            return flags;
        }

        // MeasureWords
        // The width of a run of words at the probe size. With no word art it is the plain measured
        // text, so a design without word art lays out exactly as the text itself would.
        private static float MeasureWords(string[] words, bool[]? small, int start, int count, SKFont probe, float tracking)
        {
            bool anySmall = small != null && small.Skip(start).Take(count).Any(flag => flag);
            if (tracking == 0f && !anySmall)
            {
                return probe.MeasureText(string.Join(' ', words, start, count));
            }

            float total = 0f;
            float previousScale = 0f;
            for (int i = start; i < start + count; i++)
            {
                float scale = small != null && small[i] ? SmallWordScale : 1f;
                if (i > start)
                {
                    total += WordGap(probe, previousScale, scale, tracking);
                }

                total += WordWidth(words[i], probe, tracking) * scale;
                previousScale = scale;
            }

            return total;
        }

        // WordWidth
        // A word's width at the font's size, with the tracking added between its letters.
        private static float WordWidth(string word, SKFont font, float tracking)
        {
            float width = font.MeasureText(word);
            if (tracking != 0f)
            {
                width += tracking * font.Size * Math.Max(0, font.GetGlyphs(word).Length - 1);
            }

            return width;
        }

        // WordGap
        // The space between two words, sized between theirs, with tracking on either side of it.
        private static float WordGap(SKFont font, float leftScale, float rightScale, float tracking)
        {
            float scale = (leftScale + rightScale) / 2f;
            return (font.MeasureText(" ") + (2f * tracking * font.Size)) * scale;
        }

        // BuildGlyphs
        // Turns each line into an outline path, then stacks and centers the run by the letters' ink
        // rather than their em boxes. A line of capitals leaves a lot of empty space above its
        // baseline, which as an em box opens a gap that grows with the font size and sits the whole
        // run low on the canvas.
        private static List<LogoGlyphs> BuildGlyphs(IReadOnlyList<LogoLine> lines, SKTypeface typeface, int width, int height, float tracking)
        {
            var glyphs = new List<LogoGlyphs>(lines.Count);

            foreach (var line in lines)
            {
                glyphs.Add(new LogoGlyphs(BuildLinePath(line, typeface, tracking), line.Size));
            }

            var bounds = SKRect.Empty;
            float inkBottom = 0f;

            for (int i = 0; i < glyphs.Count; i++)
            {
                var path = glyphs[i].Path;
                var ink = path.Bounds;
                if (ink.IsEmpty)
                {
                    continue;
                }

                if (!bounds.IsEmpty)
                {
                    path.Offset(0f, inkBottom + (LineGap * Math.Max(glyphs[i - 1].Size, glyphs[i].Size)) - ink.Top);
                    ink = path.Bounds;
                }

                inkBottom = ink.Bottom;
                bounds = bounds.IsEmpty ? ink : SKRect.Union(bounds, ink);
            }

            float dx = (width / 2f) - bounds.MidX;
            float dy = (height / 2f) - bounds.MidY;
            foreach (var glyph in glyphs)
            {
                glyph.Path.Offset(dx, dy);
            }

            return glyphs;
        }

        // BuildLinePath
        // One line as an outline, centered on x = 0 with its baseline on y = 0. A line with no word
        // art is the font's own text path. With word art, each word is placed in turn, spaced out
        // by the tracking, and a small word is set at the small size and lifted to sit on the
        // middle of the large letters.
        private static SKPath BuildLinePath(LogoLine line, SKTypeface typeface, float tracking)
        {
            using var font = PaintFactory.CreateFont(typeface, line.Size);
            bool anySmall = line.Small != null && line.Small.Any(flag => flag);

            if (tracking == 0f && !anySmall)
            {
                float advance = font.MeasureText(line.Text);
                return font.GetTextPath(line.Text, new SKPoint(-advance / 2f, 0f));
            }

            var words = Words(line.Text);
            var small = line.Small != null && line.Small.Count == words.Length ? line.Small.ToArray() : new bool[words.Length];
            using var smallFont = PaintFactory.CreateFont(typeface, line.Size * SmallWordScale);

            float capMiddle = -CapHeight(font) / 2f;
            float x = -MeasureWords(words, small, 0, words.Length, font, tracking) / 2f;
            var path = new SKPath();
            float previousScale = 0f;

            for (int i = 0; i < words.Length; i++)
            {
                float scale = small[i] ? SmallWordScale : 1f;
                if (i > 0)
                {
                    x += WordGap(font, previousScale, scale, tracking);
                }

                var wordFont = small[i] ? smallFont : font;
                using var word = WordPath(words[i], wordFont, tracking, x);
                if (small[i] && !word.Bounds.IsEmpty)
                {
                    word.Offset(0f, capMiddle - word.Bounds.MidY);
                }

                path.AddPath(word);
                x += WordWidth(words[i], wordFont, tracking);
                previousScale = scale;
            }

            return path;
        }

        // WordPath
        // A word's outline from x on the baseline, each letter moved right by the tracking.
        private static SKPath WordPath(string word, SKFont font, float tracking, float x)
        {
            if (tracking == 0f)
            {
                return font.GetTextPath(word, new SKPoint(x, 0f));
            }

            var glyphs = font.GetGlyphs(word);
            var positions = font.GetGlyphPositions(word, new SKPoint(x, 0f));
            var path = new SKPath();

            for (int i = 0; i < glyphs.Length && i < positions.Length; i++)
            {
                using var glyph = font.GetGlyphPath(glyphs[i]);
                if (glyph == null)
                {
                    continue;
                }

                glyph.Offset(positions[i].X + (i * tracking * font.Size), positions[i].Y);
                path.AddPath(glyph);
            }

            return path;
        }

        // CapHeight
        // The height of the font's capitals, or a share of its ascent when the font does not say.
        private static float CapHeight(SKFont font)
        {
            var metrics = font.Metrics;
            return metrics.CapHeight > 0f ? metrics.CapHeight : -metrics.Ascent * 0.7f;
        }

        // Reshape
        // Bends the stacked lines into the warp, then scales and centers the result so it fills
        // the room again. An effect that reaches past the letters, such as a long shadow, is given
        // room inside the canvas so it is not cut off at the edge.
        private static List<LogoGlyphs> Reshape(List<LogoGlyphs> glyphs, LogoWordArt art, EffectReach reach, int width, int height)
        {
            var bounds = InkBounds(glyphs);
            if (bounds.IsEmpty)
            {
                return glyphs;
            }

            var shaped = new List<LogoGlyphs>(glyphs.Count);
            foreach (var glyph in glyphs)
            {
                if (art.Warp == LogoWarp.None)
                {
                    shaped.Add(glyph);
                    continue;
                }

                shaped.Add(new LogoGlyphs(PathWarp.Apply(glyph.Path, bounds, art.Warp, art.WarpStrength), glyph.Size));
                glyph.Path.Dispose();
            }

            var ink = InkBounds(shaped);
            float size = shaped.Max(glyph => glyph.Size);

            // The room the effect takes on each side, at the current size.
            float left = reach.Halo * size;
            float top = reach.Halo * size;
            float right = (reach.Halo + reach.Trail) * size;
            float bottom = (reach.Halo + reach.Trail) * size;

            float fullWidth = ink.Width + left + right;
            float fullHeight = ink.Height + top + bottom;
            if (fullWidth <= 0f || fullHeight <= 0f)
            {
                return shaped;
            }

            float scale = Math.Min(width * WidthFill / fullWidth, height * HeightFill / fullHeight);
            float centerX = ink.Left - left + (fullWidth / 2f);
            float centerY = ink.Top - top + (fullHeight / 2f);

            var matrix = SKMatrix.CreateTranslation(-centerX, -centerY)
                .PostConcat(SKMatrix.CreateScale(scale, scale))
                .PostConcat(SKMatrix.CreateTranslation(width / 2f, height / 2f));

            var fitted = new List<LogoGlyphs>(shaped.Count);
            foreach (var glyph in shaped)
            {
                glyph.Path.Transform(matrix);
                fitted.Add(new LogoGlyphs(glyph.Path, glyph.Size * scale));
            }

            return fitted;
        }

        // InkBounds
        // The box around every line's letters.
        private static SKRect InkBounds(List<LogoGlyphs> glyphs)
        {
            var bounds = SKRect.Empty;
            foreach (var glyph in glyphs)
            {
                var ink = glyph.Path.Bounds;
                if (!ink.IsEmpty)
                {
                    bounds = bounds.IsEmpty ? ink : SKRect.Union(bounds, ink);
                }
            }

            return bounds;
        }

        // ResolveColor
        // The configured color, or the dominant color of the chosen series artwork lifted to a
        // legible brightness. The configured alpha applies either way.
        private SKColor ResolveColor(ArtworkSubject subject, LogoSettings settings)
        {
            var configured = ColorUtils.ParseHexColor(settings.Color);
            if (settings.ColorSource is LogoColorSource.Fixed or LogoColorSource.PickedByName)
            {
                return configured;
            }

            var path = settings.ColorSource == LogoColorSource.SeriesPoster
                ? subject.VideoMetadata.SeriesPosterFilePath
                : subject.VideoMetadata.SeriesBackdropFilePath;

            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                return configured;
            }

            try
            {
                using var bitmap = SKBitmap.Decode(path);
                if (bitmap == null)
                {
                    return configured;
                }

                var dominant = ColorUtils.GetDominantColor(bitmap);
                if (dominant == SKColor.Empty)
                {
                    return configured;
                }

                return ColorUtils.EnsureMinimumBrightness(dominant, MinimumSampledValue).WithAlpha(configured.Alpha);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.LogDebug(ex, "Could not sample logo color from {Path}", path);
                return configured;
            }
        }

        /// <summary>
        /// One line of a logo layout: its text and font size, in drawing order, and which of its
        /// words are set small.
        /// </summary>
        internal readonly record struct LogoLine(string Text, float Size, IReadOnlyList<bool>? Small = null);

        // One line's outline path and the font size it was built at, which sizes its stroke and shadow.
        private readonly record struct LogoGlyphs(SKPath Path, float Size);

        // A run of words, by the index of its first word and how many it holds.
        private readonly record struct Range(int Start, int Count);

        // One of the large lines, with which of its words are set small.
        private readonly record struct MainLine(string Text, bool[] Small);

        // How far an effect reaches past the letters, as shares of the font size: a halo on every
        // side, and a trail down and to the right.
        private readonly record struct EffectReach(float Halo, float Trail)
        {
            public static EffectReach Of(LogoSettings settings)
            {
                float outline = settings.OutlineEnabled ? Math.Max(0f, settings.OutlineWidth) / 200f : 0f;
                return settings.Effect switch
                {
                    TextEffect.HardShadow => new EffectReach(outline, 0.05f),
                    TextEffect.LongShadow => new EffectReach(outline, 0.43f),
                    TextEffect.Extrude => new EffectReach(outline, 0.1f),
                    TextEffect.Glow or TextEffect.Neon => new EffectReach(outline + 0.3f, 0f),
                    _ => new EffectReach(outline, 0f)
                };
            }
        }
    }

    /// <summary>
    /// A logo design's word art, read once per render: the tracking and small words that change
    /// the layout, and the warp that bends it, with a warp picked by name already resolved.
    /// </summary>
    /// <param name="Tracking">Space added between letters, as a share of the font size.</param>
    /// <param name="SmallWords">Whether linking words are set small.</param>
    /// <param name="Warp">How the lettering bends.</param>
    /// <param name="WarpStrength">How far it bends, from 0 to 1.</param>
    internal readonly record struct LogoWordArt(float Tracking, bool SmallWords, LogoWarp Warp, float WarpStrength)
    {
        /// <summary>Gets no word art at all.</summary>
        public static LogoWordArt Plain => new(0f, false, LogoWarp.None, 0f);

        /// <summary>Gets a value indicating whether the word art changes how the lines are laid out.</summary>
        public bool Active => Tracking != 0f || SmallWords;

        /// <summary>Gets a value indicating whether the lettering is refitted after it is built.</summary>
        public bool Reshapes => Active || Warp != LogoWarp.None;

        /// <summary>Reads the word art from a design, picking a warp from the name when asked to.</summary>
        /// <param name="settings">The logo design.</param>
        /// <param name="name">The cleaned name the logo shows.</param>
        /// <returns>The word art.</returns>
        public static LogoWordArt From(LogoSettings settings, string name)
        {
            ArgumentNullException.ThrowIfNull(settings);

            var warp = settings.Warp == LogoWarp.PickedByName ? NamePicks.Warp(name) : settings.Warp;
            return new LogoWordArt(
                Math.Clamp(settings.LetterSpacing, -10f, 50f) / 100f,
                settings.SmallWords,
                warp,
                Math.Clamp(settings.WarpStrength, 0f, 100f) / 100f);
        }
    }
}
