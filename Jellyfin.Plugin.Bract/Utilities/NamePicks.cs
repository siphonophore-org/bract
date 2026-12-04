using System;
using System.Collections.Generic;
using System.Globalization;
using Jellyfin.Plugin.Bract.Models;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Utilities;

/// <summary>
/// A palette a logo can be drawn in: a light top and a deep bottom for a gradient, and a solid
/// color between them for a plain, metallic, or glowing fill.
/// </summary>
/// <param name="Solid">The single color.</param>
/// <param name="Top">The gradient's top.</param>
/// <param name="Bottom">The gradient's bottom.</param>
public readonly record struct NamePalette(SKColor Solid, SKColor Top, SKColor Bottom);

/// <summary>
/// Picks a logo's warp and colors from its name, so each show gets a look of its own that stays
/// the same every time it is drawn.
/// </summary>
public static class NamePicks
{
    // Every warp a name can be given. None is left out, since picking by name asks for word art.
    private static readonly LogoWarp[] Warps =
    {
        LogoWarp.Arch,
        LogoWarp.Valley,
        LogoWarp.Bulge,
        LogoWarp.Wave,
        LogoWarp.Rise
    };

    // Light to deep pairs that each read over a dark backdrop. The solid color is drawn from the
    // deep end, lifted until it is bright enough.
    private static readonly (string Top, string Bottom)[] Pairs =
    {
        ("#FFFFE082", "#FFFF6F00"),
        ("#FFB2EBF2", "#FF0288D1"),
        ("#FFF0F4C3", "#FF558B2F"),
        ("#FFF8BBD0", "#FFC2185B"),
        ("#FFE1BEE7", "#FF6A3FC1"),
        ("#FFFFCCBC", "#FFD84315"),
        ("#FFFFFFFF", "#FF64B5F6"),
        ("#FFFFF8E1", "#FFF9A825"),
        ("#FFE0F2F1", "#FF00897B"),
        ("#FFFFCDD2", "#FFC62828")
    };

    // The brightness floor for the solid color, as an HSV value from 0 to 100.
    private const float SolidFloor = 80f;

    /// <summary>
    /// Gets how many palettes a name can be given.
    /// </summary>
    public static int PaletteCount => Pairs.Length;

    /// <summary>
    /// Gets every warp a name can be given.
    /// </summary>
    public static IReadOnlyList<LogoWarp> WarpChoices => Warps;

    /// <summary>
    /// A number fixed by the name. Case and surrounding space are ignored, so "the office" and
    /// "The Office" pick the same look. It is computed here rather than with string.GetHashCode,
    /// which changes every time the server starts.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The number.</returns>
    public static uint Seed(string? name)
    {
        var text = (name ?? string.Empty).Trim().ToLower(CultureInfo.InvariantCulture);

        // FNV-1a, 32 bit.
        uint hash = 2166136261;
        foreach (char c in text)
        {
            hash ^= c;
            hash *= 16777619;
        }

        return hash;
    }

    /// <summary>
    /// The warp a name is drawn in.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>One of <see cref="WarpChoices"/>.</returns>
    public static LogoWarp Warp(string? name)
    {
        return Warps[(int)(Seed(name) % (uint)Warps.Length)];
    }

    /// <summary>
    /// The palette a name is drawn in. It is taken from a different part of the number than the
    /// warp, so two names with the same warp do not always share colors.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The palette.</returns>
    public static NamePalette Palette(string? name)
    {
        uint mixed = Seed(name);
        mixed ^= mixed >> 13;
        mixed *= 0x5bd1e995;
        mixed ^= mixed >> 15;

        var pair = Pairs[(int)(mixed % (uint)Pairs.Length)];
        var top = ColorUtils.ParseHexColor(pair.Top);
        var bottom = ColorUtils.ParseHexColor(pair.Bottom);
        return new NamePalette(ColorUtils.EnsureMinimumBrightness(bottom, SolidFloor), top, bottom);
    }
}
