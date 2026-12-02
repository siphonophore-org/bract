using System;
using System.Collections.Generic;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Utilities;

/// <summary>
/// Tiles several frames into one canvas, the way a wall of photographs is hung.
/// </summary>
public static class GridComposer
{
    /// <summary>
    /// Lays the frames out in as square a grid as their number allows, every cell the same size,
    /// with a gap between them. Each frame is cropped to fill its cell rather than squashed, and a
    /// short last row is centered so it reads as a choice rather than a gap.
    /// </summary>
    public static SKBitmap Compose(IReadOnlyList<SKBitmap> frames, int width, int height, float gap)
    {
        ArgumentNullException.ThrowIfNull(frames);

        var grid = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var canvas = new SKCanvas(grid);
        // Black rather than transparent, so the gap is a matte the design chose rather than
        // whatever the encoder happens to make of an empty pixel.
        canvas.Clear(SKColors.Black);

        if (frames.Count == 0)
        {
            return grid;
        }

        var columns = Columns(frames.Count);
        gap = Math.Clamp(gap, 0, Math.Min(width, height) / 4f);

        var cell = CellSize(frames.Count, width, height, gap);
        var cellWidth = cell.Width;
        var cellHeight = cell.Height;

        using var paint = new SKPaint { IsAntialias = true };

        for (var i = 0; i < frames.Count; i++)
        {
            var row = i / columns;
            var column = i % columns;

            // The last row may hold fewer than a full row, so it is centered under the rest.
            var inRow = Math.Min(columns, frames.Count - (row * columns));
            var indent = (columns - inRow) * (cellWidth + gap) / 2f;

            var box = SKRect.Create(
                indent + (column * (cellWidth + gap)),
                row * (cellHeight + gap),
                cellWidth,
                cellHeight);

            PaintFactory.DrawBitmapCover(canvas, frames[i], box, paint);
        }

        return grid;
    }

    /// <summary>
    /// The size of one cell in a grid of this many frames, so a frame can be decoded no larger
    /// than the cell it will fill.
    /// </summary>
    public static SKSize CellSize(int count, int width, int height, float gap)
    {
        if (count <= 0)
        {
            return new SKSize(width, height);
        }

        var columns = Columns(count);
        var rows = (int)Math.Ceiling(count / (double)columns);
        gap = Math.Clamp(gap, 0, Math.Min(width, height) / 4f);

        return new SKSize(
            (width - (gap * (columns - 1))) / columns,
            (height - (gap * (rows - 1))) / rows);
    }

    // Columns
    // As square a grid as the number of frames allows.
    private static int Columns(int count) => (int)Math.Ceiling(Math.Sqrt(count));

    /// <summary>
    /// How many frames a grid of this many cells should ask for, bounded so a design cannot ask for
    /// more extractions than a poster could ever show.
    /// </summary>
    public static int Clamp(int count) => Math.Clamp(count, 2, 16);
}
