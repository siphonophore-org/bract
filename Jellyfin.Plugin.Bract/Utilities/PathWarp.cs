using System;
using Jellyfin.Plugin.Bract.Models;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Utilities;

/// <summary>
/// Bends lettering into a word art warp by moving every point of its outline.
/// </summary>
public static class PathWarp
{
    // Straight edges are cut into short pieces first, so a long bar bends with the letters around
    // it rather than staying a straight chord across the curve.
    private const int PiecesAcross = 64;

    /// <summary>
    /// Returns a bent copy of a path. The caller owns and disposes it.
    /// </summary>
    /// <param name="path">The lettering's outline.</param>
    /// <param name="bounds">The box the warp is measured across, usually every line's ink.</param>
    /// <param name="warp">The warp. None returns an unbent copy.</param>
    /// <param name="strength">How strongly to bend, from 0 to 1.</param>
    /// <returns>The bent path.</returns>
    public static SKPath Apply(SKPath path, SKRect bounds, LogoWarp warp, float strength)
    {
        ArgumentNullException.ThrowIfNull(path);

        var result = new SKPath { FillType = path.FillType };
        if (warp == LogoWarp.None || bounds.Width <= 0f || bounds.Height <= 0f)
        {
            result.AddPath(path);
            return result;
        }

        float maxPiece = Math.Max(1f, bounds.Width / PiecesAcross);
        using var iterator = path.CreateRawIterator();
        var points = new SKPoint[4];
        var last = SKPoint.Empty;
        SKPathVerb verb;

        while ((verb = iterator.Next(points)) != SKPathVerb.Done)
        {
            switch (verb)
            {
                case SKPathVerb.Move:
                    result.MoveTo(Map(points[0], bounds, warp, strength));
                    last = points[0];
                    break;
                case SKPathVerb.Line:
                    LineTo(result, last, points[1], bounds, warp, strength, maxPiece);
                    last = points[1];
                    break;
                case SKPathVerb.Quad:
                    result.QuadTo(Map(points[1], bounds, warp, strength), Map(points[2], bounds, warp, strength));
                    last = points[2];
                    break;
                case SKPathVerb.Conic:
                    result.ConicTo(Map(points[1], bounds, warp, strength), Map(points[2], bounds, warp, strength), iterator.ConicWeight());
                    last = points[2];
                    break;
                case SKPathVerb.Cubic:
                    result.CubicTo(Map(points[1], bounds, warp, strength), Map(points[2], bounds, warp, strength), Map(points[3], bounds, warp, strength));
                    last = points[3];
                    break;
                case SKPathVerb.Close:
                    result.Close();
                    break;
            }
        }

        return result;
    }

    /// <summary>
    /// Moves one point for a warp. Points are placed by how far across the box they sit, so the
    /// left edge, the middle, and the right edge each bend by a known amount.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="bounds">The box the warp is measured across.</param>
    /// <param name="warp">The warp.</param>
    /// <param name="strength">How strongly to bend, from 0 to 1.</param>
    /// <returns>The moved point.</returns>
    public static SKPoint Map(SKPoint point, SKRect bounds, LogoWarp warp, float strength)
    {
        float across = Math.Clamp((point.X - bounds.Left) / bounds.Width, 0f, 1f);
        float height = bounds.Height;
        float hump = MathF.Sin(MathF.PI * across);

        float y = warp switch
        {
            LogoWarp.Arch => point.Y - (strength * height * hump),
            LogoWarp.Valley => point.Y + (strength * height * hump),
            LogoWarp.Wave => point.Y - (strength * 0.5f * height * MathF.Sin(2f * MathF.PI * across)),
            LogoWarp.Bulge => bounds.MidY + ((point.Y - bounds.MidY) * (1f + (strength * hump))),
            LogoWarp.Rise => bounds.MidY + ((point.Y - bounds.MidY) * (1f - (strength * 0.5f) + (strength * across))),
            _ => point.Y
        };

        return new SKPoint(point.X, y);
    }

    // LineTo
    // A straight edge as several short ones, each end moved, so the edge follows the bend.
    private static void LineTo(SKPath result, SKPoint from, SKPoint to, SKRect bounds, LogoWarp warp, float strength, float maxPiece)
    {
        float length = SKPoint.Distance(from, to);
        int pieces = Math.Max(1, (int)MathF.Ceiling(length / maxPiece));

        for (int i = 1; i <= pieces; i++)
        {
            float t = (float)i / pieces;
            var point = new SKPoint(from.X + ((to.X - from.X) * t), from.Y + ((to.Y - from.Y) * t));
            result.LineTo(Map(point, bounds, warp, strength));
        }
    }
}
