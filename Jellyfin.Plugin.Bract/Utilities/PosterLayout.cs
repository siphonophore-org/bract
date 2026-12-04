using System;
using System.Collections.Generic;
using System.Linq;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Utilities;

/// <summary>
/// What the layers of one poster have already claimed, so a later one can keep out of the way.
/// </summary>
/// <remarks>
/// The canvas and the overlay cover the whole frame and claim nothing, apart from a panel of
/// artwork a design sets into its canvas. Everything drawn on top of them, such as text, a logo, a
/// graphic, or the shape a design cuts out of its overlay, competes for the same space. The text is
/// measured before anything is drawn and claims its area first, because it is the one element a
/// poster cannot afford to lose. The logo comes next, then the graphic.
/// </remarks>
public sealed class PosterLayout
{
    private readonly List<SKRect> _claimed = new();

    /// <summary>Gets the areas already spoken for, in the order they were claimed.</summary>
    public IReadOnlyList<SKRect> Claimed => _claimed;

    /// <summary>Gets a value indicating whether anything has been claimed.</summary>
    public bool IsEmpty => _claimed.Count == 0;

    /// <summary>
    /// Claims an area. An empty rectangle claims nothing, so a caller can hand over whatever it
    /// measured without checking first.
    /// </summary>
    public void Claim(SKRect area)
    {
        if (area.Width > 0 && area.Height > 0)
        {
            _claimed.Add(area);
        }
    }

    /// <summary>Whether an area runs into anything already claimed.</summary>
    public bool Collides(SKRect area)
    {
        foreach (var claim in _claimed)
        {
            if (area.IntersectsWith(claim))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Moves an area vertically until it clears what is already claimed, keeping it inside the
    /// bounds. Tries above the obstruction first, then below, and gives the original back when
    /// neither fits, since a poster with something slightly overlapped beats one with it missing.
    /// </summary>
    public SKRect Avoid(SKRect area, SKRect bounds)
    {
        if (!Collides(area))
        {
            return area;
        }

        foreach (var claim in _claimed)
        {
            if (!area.IntersectsWith(claim))
            {
                continue;
            }

            var above = SKRect.Create(area.Left, claim.Top - area.Height, area.Width, area.Height);
            if (above.Top >= bounds.Top && !Collides(above))
            {
                return above;
            }

            var below = SKRect.Create(area.Left, claim.Bottom, area.Width, area.Height);
            if (below.Bottom <= bounds.Bottom && !Collides(below))
            {
                return below;
            }
        }

        return area;
    }

    /// <summary>
    /// The clear part of the bounds that holds the largest box of the given aspect, width over
    /// height, with nothing claimed inside it. Of two areas that hold the same box, the larger is
    /// kept, so the box has room to move. Empty when every part of the bounds is claimed.
    /// </summary>
    public SKRect LargestClearArea(SKRect bounds, float aspect)
    {
        var blocking = _claimed.Where(claim => claim.IntersectsWith(bounds)).ToList();
        var xs = Edges(bounds.Left, bounds.Right, blocking.SelectMany(claim => new[] { claim.Left, claim.Right }));
        var ys = Edges(bounds.Top, bounds.Bottom, blocking.SelectMany(claim => new[] { claim.Top, claim.Bottom }));
        var safeAspect = aspect > 0f ? aspect : 1f;

        var best = SKRect.Empty;
        var bestFit = 0f;
        for (var left = 0; left < xs.Count; left++)
        {
            for (var right = left + 1; right < xs.Count; right++)
            {
                for (var top = 0; top < ys.Count; top++)
                {
                    for (var bottom = top + 1; bottom < ys.Count; bottom++)
                    {
                        var area = new SKRect(xs[left], ys[top], xs[right], ys[bottom]);
                        if (blocking.Any(claim => claim.IntersectsWith(area)))
                        {
                            break;
                        }

                        var fit = Math.Min(area.Height, area.Width / safeAspect);
                        if (fit > bestFit + 0.5f || (fit > bestFit - 0.5f && Size(area) > Size(best)))
                        {
                            best = area;
                            bestFit = Math.Max(fit, bestFit);
                        }
                    }
                }
            }
        }

        return best;
    }

    // Edges
    // The bounds' own edges and every claimed edge inside them, in order.
    private static List<float> Edges(float start, float end, IEnumerable<float> claimed) =>
        claimed.Where(edge => edge > start && edge < end).Append(start).Append(end).Distinct().OrderBy(edge => edge).ToList();

    private static float Size(SKRect area) => area.Width * area.Height;
}
