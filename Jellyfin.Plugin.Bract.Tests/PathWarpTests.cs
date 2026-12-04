using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Utilities;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// Each warp must bend the lettering the way its name says, and leave its ends where they were
/// when the warp is a curve across the name.
/// </summary>
public class PathWarpTests
{
    private static readonly SKRect Box = new(0f, 0f, 200f, 100f);

    /// <summary>
    /// An arch lifts the middle and leaves the ends, and a valley drops the middle.
    /// </summary>
    [Fact]
    public void AnArchLiftsTheMiddleAndAValleyDropsIt()
    {
        var middle = new SKPoint(100f, 50f);
        var end = new SKPoint(0f, 50f);

        Assert.Equal(25f, PathWarp.Map(middle, Box, LogoWarp.Arch, 0.25f).Y, 3);
        Assert.Equal(75f, PathWarp.Map(middle, Box, LogoWarp.Valley, 0.25f).Y, 3);
        Assert.Equal(50f, PathWarp.Map(end, Box, LogoWarp.Arch, 0.25f).Y, 3);
    }

    /// <summary>
    /// A bulge stretches the middle letters taller about the center line.
    /// </summary>
    [Fact]
    public void ABulgeMakesTheMiddleTaller()
    {
        var top = PathWarp.Map(new SKPoint(100f, 0f), Box, LogoWarp.Bulge, 0.5f);
        var bottom = PathWarp.Map(new SKPoint(100f, 100f), Box, LogoWarp.Bulge, 0.5f);

        Assert.Equal(-25f, top.Y, 3);
        Assert.Equal(125f, bottom.Y, 3);
    }

    /// <summary>
    /// Rise makes the letters on the right taller than those on the left.
    /// </summary>
    [Fact]
    public void RiseGrowsFromLeftToRight()
    {
        float left = PathWarp.Map(new SKPoint(0f, 0f), Box, LogoWarp.Rise, 0.4f).Y;
        float right = PathWarp.Map(new SKPoint(200f, 0f), Box, LogoWarp.Rise, 0.4f).Y;

        Assert.True(right < left, $"right top {right} should sit above left top {left}");
    }

    /// <summary>
    /// A wave rises over the first half and falls over the second.
    /// </summary>
    [Fact]
    public void AWaveRisesThenFalls()
    {
        float first = PathWarp.Map(new SKPoint(50f, 50f), Box, LogoWarp.Wave, 0.4f).Y;
        float second = PathWarp.Map(new SKPoint(150f, 50f), Box, LogoWarp.Wave, 0.4f).Y;

        Assert.True(first < 50f);
        Assert.True(second > 50f);
    }

    /// <summary>
    /// No warp copies the path point for point, and nothing moves horizontally under any warp.
    /// </summary>
    [Theory]
    [InlineData(LogoWarp.None)]
    [InlineData(LogoWarp.Arch)]
    [InlineData(LogoWarp.Bulge)]
    public void ThePathKeepsItsWidth(LogoWarp warp)
    {
        using var path = new SKPath();
        path.AddRect(Box);

        using var bent = PathWarp.Apply(path, Box, warp, 0.3f);

        Assert.Equal(Box.Left, bent.Bounds.Left, 3);
        Assert.Equal(Box.Right, bent.Bounds.Right, 3);
        if (warp == LogoWarp.None)
        {
            Assert.Equal(Box, bent.Bounds);
        }
    }

    /// <summary>
    /// A straight bar is cut into pieces before it is bent, so its middle follows the curve rather
    /// than cutting across it.
    /// </summary>
    [Fact]
    public void AStraightBarFollowsTheCurve()
    {
        using var path = new SKPath();
        path.AddRect(Box);

        using var bent = PathWarp.Apply(path, Box, LogoWarp.Arch, 0.25f);

        Assert.Equal(-25f, bent.Bounds.Top, 0);
    }
}
