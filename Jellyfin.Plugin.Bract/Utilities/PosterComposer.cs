using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Utilities;

/// <summary>One poster's place on a canvas made of them.</summary>
/// <param name="Box">Where it sits before it is turned.</param>
/// <param name="Degrees">How far it is turned about its own center.</param>
public readonly record struct PosterPlacement(SKRect Box, float Degrees);

/// <summary>
/// Lays the posters of a group's items out as one canvas: a wall, a fan, or a row.
/// </summary>
public static class PosterComposer
{
    /// <summary>The fewest posters a design can ask for.</summary>
    public const int MinPosters = 2;

    /// <summary>The most posters a design can ask for.</summary>
    public const int MaxPosters = 24;

    // The short side of every canvas, the height of a landscape video frame.
    private const int ShortSide = 1080;

    // The shape of a standard poster, two wide by three tall.
    private const float PosterRatio = 2f / 3f;

    // A fan opens by this much a card, up to this much either side of upright.
    private const float FanStepDegrees = 11f;
    private const float FanMaxDegrees = 26f;

    // How much of the canvas' width a fan may span. A little past the edges reads as a spread
    // rather than a crop, and keeps the cards a useful size in portrait.
    private const float FanWidth = 1.08f;

    // The room a row keeps from the canvas' sides, and the least height its posters are drawn at
    // before they overlap instead of shrinking further.
    private const float RowWidth = 0.9f;
    private const float RowMinHeight = 0.42f;
    private const float RowMaxHeight = 0.78f;

    // How dark the blurred picture behind a fan or a row is, out of 255.
    private const byte BackgroundShade = 120;

    /// <summary>
    /// Keeps a number of posters within what a canvas can show.
    /// </summary>
    /// <param name="count">The number a design asks for.</param>
    /// <returns>The number to use.</returns>
    public static int Clamp(int count) => Math.Clamp(count, MinPosters, MaxPosters);

    /// <summary>
    /// The size of a canvas in a ratio, its short side always the same.
    /// </summary>
    /// <param name="ratio">The width over the height.</param>
    /// <returns>The size in pixels.</returns>
    public static SKSizeI CanvasSize(float ratio)
    {
        ratio = float.IsFinite(ratio) && ratio > 0f ? Math.Clamp(ratio, 0.25f, 4f) : 16f / 9f;
        return ratio >= 1f
            ? new SKSizeI((int)Math.Round(ShortSide * ratio), ShortSide)
            : new SKSizeI(ShortSide, (int)Math.Round(ShortSide / ratio));
    }

    /// <summary>
    /// Works out where each poster goes. The first poster is the most prominent: first on a wall
    /// or in a row, and in front at the middle of a fan.
    /// </summary>
    /// <param name="arrangement">The layout.</param>
    /// <param name="count">How many posters there are.</param>
    /// <param name="width">The canvas' width.</param>
    /// <param name="height">The canvas' height.</param>
    /// <param name="gap">The space between posters, in pixels. A fan has none.</param>
    /// <returns>One place per poster, in the posters' order.</returns>
    public static IReadOnlyList<PosterPlacement> Place(PosterArrangement arrangement, int count, int width, int height, float gap)
    {
        if (count <= 0)
        {
            return [];
        }

        gap = Math.Clamp(gap, 0, Math.Min(width, height) / 4f);
        return arrangement switch
        {
            PosterArrangement.Fan => PlaceFan(count, width, height),
            PosterArrangement.Row => PlaceRow(count, width, height, gap),
            _ => PlaceWall(count, width, height, gap)
        };
    }

    /// <summary>
    /// Draws the posters into one canvas. A wall fills it. A fan and a row sit on a dark, blurred
    /// enlargement of the first poster.
    /// </summary>
    /// <param name="posters">The posters, the most prominent first.</param>
    /// <param name="arrangement">The layout.</param>
    /// <param name="width">The canvas' width.</param>
    /// <param name="height">The canvas' height.</param>
    /// <param name="gap">The space between posters, in pixels.</param>
    /// <param name="tint">A color filter for each poster by its index, or <c>null</c> to draw them as they are.</param>
    /// <returns>The canvas, which the caller disposes.</returns>
    public static SKBitmap Compose(IReadOnlyList<SKBitmap> posters, PosterArrangement arrangement, int width, int height, float gap, Func<int, SKColorFilter?>? tint = null)
    {
        ArgumentNullException.ThrowIfNull(posters);

        var composed = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(composed);
        canvas.Clear(SKColors.Black);

        var places = Place(arrangement, posters.Count, width, height, gap);
        if (places.Count == 0)
        {
            return composed;
        }

        var loose = arrangement != PosterArrangement.Wall;
        if (loose)
        {
            using var filter = tint?.Invoke(0);
            DrawBackground(canvas, posters[0], width, height, filter);
        }

        // From the last to the first, so where posters overlap the first is in front.
        for (var i = places.Count - 1; i >= 0; i--)
        {
            using var filter = tint?.Invoke(i);
            DrawPoster(canvas, posters[i], places[i], loose, filter);
        }

        return composed;
    }

    // PlaceWall
    // Rows of equal height that each fill the width. The number of rows is the one that leaves
    // the cells closest to a poster's own shape, so the crop takes as little as it can.
    private static List<PosterPlacement> PlaceWall(int count, int width, int height, float gap)
    {
        var rows = Enumerable.Range(1, count).MinBy(candidate => WallMismatch(count, candidate, width, height, gap));
        var cellHeight = (height - (gap * (rows - 1))) / rows;

        var places = new List<PosterPlacement>(count);
        for (var row = 0; row < rows; row++)
        {
            var inRow = InRow(count, rows, row);
            var cellWidth = (width - (gap * (inRow - 1))) / inRow;
            for (var column = 0; column < inRow; column++)
            {
                places.Add(new PosterPlacement(SKRect.Create(column * (cellWidth + gap), row * (cellHeight + gap), cellWidth, cellHeight), 0f));
            }
        }

        return places;
    }

    // InRow
    // How many posters a row holds: an even share, with the ones left over in the first rows.
    private static int InRow(int count, int rows, int row) => (count / rows) + (row < count % rows ? 1 : 0);

    // WallMismatch
    // How far a wall's worst cell is from a poster's shape, as a ratio, infinite when nothing fits.
    private static float WallMismatch(int count, int rows, int width, int height, float gap)
    {
        var cellHeight = (height - (gap * (rows - 1))) / rows;
        return new[] { InRow(count, rows, 0), InRow(count, rows, rows - 1) }.Max(inRow =>
        {
            var cellWidth = (width - (gap * (inRow - 1))) / inRow;
            return cellWidth <= 0 || cellHeight <= 0
                ? float.PositiveInfinity
                : Math.Abs(MathF.Log(cellWidth / cellHeight / PosterRatio));
        });
    }

    // PlaceFan
    // Cards turned about a point below them. The first is nearest upright, the next to its right,
    // then its left, and so on outward.
    private static List<PosterPlacement> PlaceFan(int count, int width, int height)
    {
        var cardHeight = Math.Min(height * 0.72f, width * 0.5f / PosterRatio);
        var cardWidth = cardHeight * PosterRatio;
        var radius = cardHeight * 1.25f;
        var step = count == 1 ? 0f : Math.Min(FanStepDegrees, 2f * FanMaxDegrees / (count - 1));

        var turns = Enumerable.Range(0, count)
            .Select(i => (i - ((count - 1) / 2f)) * step)
            .OrderBy(Math.Abs)
            .ThenByDescending(turn => turn)
            .ToList();

        // Where the outermost card reaches, sideways and down, decides how large the fan can be.
        var (sin, cos) = MathF.SinCos(turns.Max(Math.Abs) * MathF.PI / 180f);
        var reach = 2f * ((radius * sin) + (((cardWidth * cos) + (cardHeight * sin)) / 2f));
        var scale = Math.Min(1f, width * FanWidth / reach);
        cardWidth *= scale;
        cardHeight *= scale;
        radius *= scale;

        // The outer cards drop as they turn, so the whole spread is centered rather than its middle.
        var drop = radius * (1f - cos);
        var middle = (height - drop) / 2f;

        return turns.ConvertAll(turn =>
        {
            var (turnSin, turnCos) = MathF.SinCos(turn * MathF.PI / 180f);
            var x = (width / 2f) + (radius * turnSin);
            var y = middle + (radius * (1f - turnCos));
            return new PosterPlacement(SKRect.Create(x - (cardWidth / 2f), y - (cardHeight / 2f), cardWidth, cardHeight), turn);
        });
    }

    // PlaceRow
    // One row, centered. Posters shrink to fit side by side until they would be too small to
    // read, and overlap from there.
    private static List<PosterPlacement> PlaceRow(int count, int width, int height, float gap)
    {
        var room = width * RowWidth;
        var cardWidth = (room - (gap * (count - 1))) / count;
        var cardHeight = Math.Clamp(cardWidth / PosterRatio, height * RowMinHeight, height * RowMaxHeight);
        cardWidth = Math.Min(cardHeight * PosterRatio, room);
        cardHeight = cardWidth / PosterRatio;

        var step = count == 1 ? 0f : Math.Min(cardWidth + gap, (room - cardWidth) / (count - 1));
        var left = (width - (cardWidth + (step * (count - 1)))) / 2f;
        var top = (height - cardHeight) / 2f;

        return Enumerable.Range(0, count)
            .Select(i => new PosterPlacement(SKRect.Create(left + (i * step), top, cardWidth, cardHeight), 0f))
            .ToList();
    }

    // DrawBackground
    // The first poster blown up, blurred, and darkened. It is blurred at a fraction of the size
    // and enlarged after, which looks the same and costs next to nothing. The small picture has a
    // margin the blur can fade into, which is cut off again so the edges stay as bright as the rest.
    private static void DrawBackground(SKCanvas canvas, SKBitmap poster, int width, int height, SKColorFilter? filter)
    {
        const int Shrink = 20;
        const int Margin = 8;
        var inner = SKRect.Create(Margin, Margin, Math.Max(1, width / Shrink), Math.Max(1, height / Shrink));
        using var small = new SKBitmap((int)inner.Width + (Margin * 2), (int)inner.Height + (Margin * 2), SKColorType.Rgba8888, SKAlphaType.Premul);
        using (var smallCanvas = new SKCanvas(small))
        {
            smallCanvas.Clear(SKColors.Black);
            using var blur = SKImageFilter.CreateBlur(2.5f, 2.5f, SKShaderTileMode.Clamp);
            using var layer = new SKPaint { ImageFilter = blur };
            using var paint = new SKPaint { ColorFilter = filter };
            smallCanvas.SaveLayer(layer);
            PaintFactory.DrawBitmapCover(smallCanvas, poster, SKRect.Create(small.Width, small.Height), paint);
            smallCanvas.Restore();
        }

        var scaleX = width / inner.Width;
        var scaleY = height / inner.Height;
        PaintFactory.DrawBitmap(canvas, small, SKRect.Create(-Margin * scaleX, -Margin * scaleY, small.Width * scaleX, small.Height * scaleY));
        canvas.DrawColor(SKColors.Black.WithAlpha(BackgroundShade), SKBlendMode.SrcOver);
    }

    // DrawPoster
    // One poster in its place, turned about its center. A loose one has rounded corners and
    // casts a shadow, so it reads as a card lying on the picture.
    private static void DrawPoster(SKCanvas canvas, SKBitmap poster, PosterPlacement place, bool loose, SKColorFilter? filter)
    {
        var box = place.Box;
        using var paint = new SKPaint { IsAntialias = true, ColorFilter = filter };
        if (!loose)
        {
            PaintFactory.DrawBitmapCover(canvas, poster, box, paint);
            return;
        }

        canvas.Save();
        canvas.RotateDegrees(place.Degrees, box.MidX, box.MidY);

        var corner = box.Width * 0.03f;
        using (var blur = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, box.Width * 0.035f))
        using (var shadow = new SKPaint { Color = SKColors.Black.WithAlpha(190), IsAntialias = true, MaskFilter = blur })
        {
            var under = box;
            under.Offset(0, box.Height * 0.012f);
            canvas.DrawRoundRect(under, corner, corner, shadow);
        }

        using (var shape = new SKRoundRect(box, corner))
        {
            canvas.ClipRoundRect(shape, SKClipOperation.Intersect, antialias: true);
        }

        PaintFactory.DrawBitmapCover(canvas, poster, box, paint);
        canvas.Restore();
    }
}
