using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Bract.Models;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Utilities;

/// <summary>
/// One line of lettering as an outline, with the font size it was built at. The size scales every
/// stroke, offset, and blur the lettering is drawn with.
/// </summary>
/// <param name="Path">The letters' outline, already placed on the canvas.</param>
/// <param name="Size">The font size the outline was built at.</param>
public readonly record struct LetterPath(SKPath Path, float Size);

/// <summary>
/// How lettering is painted: what fills it, an optional outline, an optional word art effect, and
/// an optional soft shadow. Logos and poster text share it, so a look reads the same on both.
/// </summary>
public sealed record LetteringStyle
{
    /// <summary>Gets what fills the letters.</summary>
    public TextFill Fill { get; init; } = TextFill.Color;

    /// <summary>Gets the text color: the solid fill, a gradient's top, or a metal's tint.</summary>
    public SKColor Color { get; init; } = SKColors.White;

    /// <summary>Gets the gradient's bottom color.</summary>
    public SKColor GradientColor { get; init; } = SKColors.White;

    /// <summary>Gets a picture that fills the letters in place of the fill, or null.</summary>
    public SKBitmap? Photo { get; init; }

    /// <summary>Gets a value indicating whether the letters have an outline.</summary>
    public bool Outline { get; init; }

    /// <summary>Gets the outline's color.</summary>
    public SKColor OutlineColor { get; init; } = SKColors.Black;

    /// <summary>Gets the outline's width as a share of the font size.</summary>
    public float OutlineWidth { get; init; } = 0.04f;

    /// <summary>Gets the word art effect.</summary>
    public TextEffect Effect { get; init; } = TextEffect.None;

    /// <summary>Gets the color of a shadow, long shadow, or extrude. A glow and neon take the text color.</summary>
    public SKColor EffectColor { get; init; } = SKColors.Black;

    /// <summary>Gets a value indicating whether a soft shadow sits under the letters.</summary>
    public bool SoftShadow { get; init; }

    /// <summary>Gets the soft shadow's offset in pixels, or null to scale it with the font size.</summary>
    public float? ShadowOffset { get; init; }

    /// <summary>Gets the soft shadow's blur in pixels, or null to scale it with the font size.</summary>
    public float? ShadowBlur { get; init; }

    /// <summary>
    /// Gets a value indicating whether the style is a solid color with nothing around it, which
    /// text can draw directly rather than as an outline.
    /// </summary>
    public bool IsPlain => Fill == TextFill.Color && Photo == null && !Outline && Effect == TextEffect.None;
}

/// <summary>
/// Paints lettering from its outlines: shadow and effect behind, then outline, then fill.
/// </summary>
public static class Lettering
{
    // Each effect's reach as a share of the font size.
    private const float HardShadowReach = 0.07f;
    private const float LongShadowReach = 0.6f;
    private const float ExtrudeReach = 0.14f;
    private const float GlowBlur = 0.16f;
    private const float NeonTube = 0.07f;
    private const float NeonCore = 0.025f;

    // How far a glow spreads past its letters, in blur widths.
    private const float GlowSpread = 3f;

    /// <summary>
    /// How far an effect paints past the letters, as shares of the font size: a halo on every
    /// side, and a trail down and to the right.
    /// </summary>
    /// <param name="effect">The effect.</param>
    /// <returns>The halo and the trail.</returns>
    public static (float Halo, float Trail) Reach(TextEffect effect)
    {
        var diagonal = 1f / MathF.Sqrt(2f);
        return effect switch
        {
            TextEffect.HardShadow => (0f, HardShadowReach * diagonal),
            TextEffect.LongShadow => (0f, LongShadowReach * diagonal),
            TextEffect.Extrude => (0f, ExtrudeReach * diagonal),
            TextEffect.Glow or TextEffect.Neon => (GlowBlur * GlowSpread, 0f),
            _ => (0f, 0f)
        };
    }

    // A soft shadow sized from the font when the caller gives no poster-scaled one.
    private const float SoftShadowOffset = 0.04f;
    private const float SoftShadowBlur = 0.03f;

    // The most copies a long shadow or extrude stacks, so a huge font cannot stall a render.
    private const int MaxDepthSteps = 400;

    // A picture behind lettering has to read over dark backdrops, and a frame straight from an
    // episode is usually too dark once it is cut down to the inside of the letters. The lift is a
    // color matrix offset, which Skia measures from 0 to 1, not 0 to 255.
    private const float PhotoBrightness = 1.25f;
    private const float PhotoLift = 0.06f;

    /// <summary>
    /// Paints the given lines of lettering onto the canvas.
    /// </summary>
    /// <param name="canvas">The canvas to draw on.</param>
    /// <param name="letters">The lines, as outlines already in place.</param>
    /// <param name="style">How to paint them.</param>
    public static void Paint(SKCanvas canvas, IReadOnlyList<LetterPath> letters, LetteringStyle style)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(letters);
        ArgumentNullException.ThrowIfNull(style);

        var bounds = InkBounds(letters);
        if (bounds.IsEmpty)
        {
            return;
        }

        // A dark shadow under light defeats a glow, so a glowing look draws none.
        bool glows = style.Effect is TextEffect.Glow or TextEffect.Neon;
        if (style.SoftShadow && !glows)
        {
            DrawSoftShadow(canvas, letters, style);
        }

        switch (style.Effect)
        {
            case TextEffect.HardShadow:
                DrawDepth(canvas, letters, style, HardShadowReach, singleCopy: true);
                break;
            case TextEffect.LongShadow:
                DrawDepth(canvas, letters, style, LongShadowReach, singleCopy: false);
                break;
            case TextEffect.Extrude:
                DrawDepth(canvas, letters, style, ExtrudeReach, singleCopy: false);
                break;
            case TextEffect.Glow:
                DrawGlow(canvas, letters, style.Color, SKPaintStyle.StrokeAndFill);
                break;
            case TextEffect.Neon:
                DrawGlow(canvas, letters, style.Color, SKPaintStyle.Stroke);
                break;
        }

        if (style.Outline)
        {
            foreach (var letter in letters)
            {
                using var outline = OutlinePaint(style, letter.Size);
                canvas.DrawPath(letter.Path, outline);
            }
        }

        if (style.Effect == TextEffect.Neon)
        {
            DrawNeonTubes(canvas, letters, style, bounds);
            return;
        }

        if (style.Photo != null && FillWithPhoto(canvas, letters, style.Photo, bounds))
        {
            return;
        }

        using var fill = new SKPaint { Color = style.Color, IsAntialias = true, Style = SKPaintStyle.Fill };
        using var shader = CreateFillShader(style, bounds);
        if (shader != null)
        {
            fill.Color = SKColors.White.WithAlpha(style.Color.Alpha);
            fill.Shader = shader;
        }

        foreach (var letter in letters)
        {
            canvas.DrawPath(letter.Path, fill);
        }
    }

    /// <summary>
    /// The colors of a metallic fill from top to bottom, built from the text color: a bright sky,
    /// a dark horizon just below the middle, and the ground brightening again to the bottom.
    /// </summary>
    /// <param name="tint">The text color.</param>
    /// <returns>The colors, matched to <see cref="MetallicStops"/>.</returns>
    public static SKColor[] MetallicColors(SKColor tint)
    {
        return new[]
        {
            Mix(tint, SKColors.White, 0.6f),
            Mix(tint, SKColors.Black, 0.2f),
            Mix(tint, SKColors.Black, 0.7f),
            Mix(tint, SKColors.Black, 0.35f),
            Mix(tint, SKColors.White, 0.5f)
        };
    }

    /// <summary>Gets where each metallic color sits, from 0 at the top to 1 at the bottom.</summary>
    public static IReadOnlyList<float> MetallicStops { get; } = new[] { 0f, 0.48f, 0.5f, 0.64f, 1f };

    /// <summary>
    /// Blends two colors in RGB, keeping the first color's alpha.
    /// </summary>
    /// <param name="from">The starting color.</param>
    /// <param name="to">The color blended toward.</param>
    /// <param name="amount">How far toward it, from 0 to 1.</param>
    /// <returns>The blended color.</returns>
    public static SKColor Mix(SKColor from, SKColor to, float amount)
    {
        amount = Math.Clamp(amount, 0f, 1f);
        byte Channel(byte a, byte b) => (byte)Math.Round(a + ((b - a) * amount));
        return new SKColor(Channel(from.Red, to.Red), Channel(from.Green, to.Green), Channel(from.Blue, to.Blue), from.Alpha);
    }

    // InkBounds
    // The box around every line's letters, which a gradient spans and a photo covers.
    private static SKRect InkBounds(IReadOnlyList<LetterPath> letters)
    {
        var bounds = SKRect.Empty;
        foreach (var letter in letters)
        {
            var ink = letter.Path.Bounds;
            if (ink.IsEmpty)
            {
                continue;
            }

            bounds = bounds.IsEmpty ? ink : SKRect.Union(bounds, ink);
        }

        return bounds;
    }

    // CreateFillShader
    // The gradient or metal a fill paints through, spanning the whole run so stacked lines share
    // one blend. Null for a solid color.
    private static SKShader? CreateFillShader(LetteringStyle style, SKRect bounds)
    {
        var top = new SKPoint(0f, bounds.Top);
        var bottom = new SKPoint(0f, bounds.Bottom);

        return style.Fill switch
        {
            TextFill.Gradient => SKShader.CreateLinearGradient(
                top,
                bottom,
                new[] { style.Color.WithAlpha(255), style.GradientColor.WithAlpha(255) },
                null,
                SKShaderTileMode.Clamp),
            TextFill.Metallic => SKShader.CreateLinearGradient(
                top,
                bottom,
                MetallicColors(style.Color.WithAlpha(255)),
                [.. MetallicStops],
                SKShaderTileMode.Clamp),
            _ => null
        };
    }

    // OutlinePaint
    // The stroke around the letters. It is centered on the letter edge, and the fill covers its
    // inner half, which leaves a clean border outside the letters.
    private static SKPaint OutlinePaint(LetteringStyle style, float size)
    {
        return new SKPaint
        {
            Color = style.OutlineColor,
            Style = SKPaintStyle.Stroke,
            StrokeWidth = Math.Max(1f, size * Math.Max(0f, style.OutlineWidth)),
            StrokeJoin = SKStrokeJoin.Round,
            IsAntialias = true
        };
    }

    // DrawSoftShadow
    // A blurred dark copy of the letters, down and to the right.
    private static void DrawSoftShadow(SKCanvas canvas, IReadOnlyList<LetterPath> letters, LetteringStyle style)
    {
        foreach (var letter in letters)
        {
            float blurSize = style.ShadowBlur ?? Math.Max(1f, letter.Size * SoftShadowBlur);
            float offset = style.ShadowOffset ?? Math.Max(1f, letter.Size * SoftShadowOffset);

            using var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, Math.Max(0.5f, blurSize));
            using var shadow = new SKPaint { Color = RenderConstants.ShadowColor, IsAntialias = true, Style = SKPaintStyle.Fill, MaskFilter = blur };

            canvas.Save();
            canvas.Translate(offset, offset);
            canvas.DrawPath(letter.Path, shadow);
            canvas.Restore();
        }
    }

    // DrawDepth
    // Copies of the letters stacked down and to the right in the effect color: one for a hard
    // shadow, and a solid run for a long shadow or an extrude. The run is drawn opaque into a layer
    // that takes the color's alpha, so overlapping copies do not darken where they pile up. An
    // outlined look outlines its depth too, which gives the block a clean silhouette.
    private static void DrawDepth(SKCanvas canvas, IReadOnlyList<LetterPath> letters, LetteringStyle style, float reach, bool singleCopy)
    {
        using var layer = new SKPaint { Color = SKColors.White.WithAlpha(style.EffectColor.Alpha) };
        using var body = new SKPaint { Color = style.EffectColor.WithAlpha(255), IsAntialias = true, Style = SKPaintStyle.Fill };

        canvas.SaveLayer(layer);

        foreach (var letter in letters)
        {
            float distance = Math.Max(1f, letter.Size * reach);
            float step = distance / MathF.Sqrt(2f);
            int copies = singleCopy ? 1 : Math.Clamp((int)MathF.Ceiling(distance), 1, MaxDepthSteps);

            using var outline = style.Outline ? OutlinePaint(style, letter.Size) : null;
            if (outline != null)
            {
                outline.Color = style.OutlineColor.WithAlpha(255);
            }

            // Farthest first, so each nearer copy covers the inner edges of the one behind it.
            for (int i = copies; i >= 1; i--)
            {
                float offset = step * i / copies;
                canvas.Save();
                canvas.Translate(offset, offset);
                if (outline != null)
                {
                    canvas.DrawPath(letter.Path, outline);
                }

                canvas.DrawPath(letter.Path, body);
                canvas.Restore();
            }
        }

        canvas.Restore();
    }

    // DrawGlow
    // A wide faint halo and a tighter bright one in the given color, as light spilling off the
    // letters. A glow shines from the whole letter, and neon only from its tubes, so a wide neon
    // letter stays dark inside.
    private static void DrawGlow(SKCanvas canvas, IReadOnlyList<LetterPath> letters, SKColor color, SKPaintStyle source)
    {
        foreach (var letter in letters)
        {
            float sigma = Math.Max(1f, letter.Size * GlowBlur);

            using var wide = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma);
            using var tight = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, sigma * 0.35f);
            using var paint = new SKPaint
            {
                Color = color.WithAlpha((byte)(color.Alpha * 0.85f)),
                IsAntialias = true,
                Style = source,
                StrokeWidth = Math.Max(1f, letter.Size * (source == SKPaintStyle.Stroke ? NeonTube * 1.5f : 0.04f)),
                StrokeJoin = SKStrokeJoin.Round,
                MaskFilter = wide
            };

            canvas.DrawPath(letter.Path, paint);
            paint.MaskFilter = tight;
            canvas.DrawPath(letter.Path, paint);
        }
    }

    // DrawNeonTubes
    // The letters traced as glass tubes: a stroke in the fill, and a near white core down its
    // middle where the light is brightest. The glow behind them was drawn with the effect.
    private static void DrawNeonTubes(SKCanvas canvas, IReadOnlyList<LetterPath> letters, LetteringStyle style, SKRect bounds)
    {
        using var shader = CreateFillShader(style, bounds);

        foreach (var letter in letters)
        {
            using var tube = new SKPaint
            {
                Color = style.Color,
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(1f, letter.Size * NeonTube),
                StrokeJoin = SKStrokeJoin.Round,
                StrokeCap = SKStrokeCap.Round
            };

            if (shader != null)
            {
                tube.Color = SKColors.White.WithAlpha(style.Color.Alpha);
                tube.Shader = shader;
            }

            canvas.DrawPath(letter.Path, tube);

            using var core = new SKPaint
            {
                Color = Mix(style.Color, SKColors.White, 0.8f),
                IsAntialias = true,
                Style = SKPaintStyle.Stroke,
                StrokeWidth = Math.Max(0.5f, letter.Size * NeonCore),
                StrokeJoin = SKStrokeJoin.Round,
                StrokeCap = SKStrokeCap.Round
            };

            canvas.DrawPath(letter.Path, core);
        }
    }

    // FillWithPhoto
    // Clips to the letters and draws the photo through them. The photo covers the letters' bounds
    // rather than the whole canvas, so the picture fills the letters instead of mostly falling
    // outside them.
    private static bool FillWithPhoto(SKCanvas canvas, IReadOnlyList<LetterPath> letters, SKBitmap photo, SKRect bounds)
    {
        if (photo.Width <= 0 || photo.Height <= 0)
        {
            return false;
        }

        using var image = SKImage.FromBitmap(photo);
        if (image == null)
        {
            return false;
        }

        using var clip = new SKPath();
        foreach (var letter in letters)
        {
            clip.AddPath(letter.Path);
        }

        float scale = Math.Max(bounds.Width / photo.Width, bounds.Height / photo.Height);
        float drawWidth = photo.Width * scale;
        float drawHeight = photo.Height * scale;
        var dest = SKRect.Create(bounds.MidX - (drawWidth / 2f), bounds.MidY - (drawHeight / 2f), drawWidth, drawHeight);

        using var brighten = SKColorFilter.CreateColorMatrix(new[]
        {
            PhotoBrightness, 0f, 0f, 0f, PhotoLift,
            0f, PhotoBrightness, 0f, 0f, PhotoLift,
            0f, 0f, PhotoBrightness, 0f, PhotoLift,
            0f, 0f, 0f, 1f, 0f
        });
        using var paint = new SKPaint { ColorFilter = brighten, IsAntialias = true };

        canvas.Save();
        canvas.ClipPath(clip, SKClipOperation.Intersect, true);
        canvas.DrawImage(image, dest, new SKSamplingOptions(SKCubicResampler.Mitchell), paint);
        canvas.Restore();
        return true;
    }
}
