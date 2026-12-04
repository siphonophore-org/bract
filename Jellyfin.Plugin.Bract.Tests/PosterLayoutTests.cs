using Jellyfin.Plugin.Bract.Utilities;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// The logo goes where the text leaves the most room for its shape.
/// </summary>
public class PosterLayoutTests
{
    private static readonly SKRect Bounds = new(0, 0, 1000, 1500);

    [Fact]
    public void LargestClearArea_IsTheWholeBoundsWhenNothingIsClaimed()
    {
        Assert.Equal(Bounds, new PosterLayout().LargestClearArea(Bounds, 2.5f));
    }

    /// <summary>Text along the foot leaves the full width above it.</summary>
    [Fact]
    public void LargestClearArea_SitsAboveTextAtTheFoot()
    {
        var layout = new PosterLayout();
        layout.Claim(new SKRect(100, 1300, 900, 1500));

        Assert.Equal(new SKRect(0, 0, 1000, 1300), layout.LargestClearArea(Bounds, 2.5f));
    }

    /// <summary>
    /// A column of text up one edge leaves the space beside it, which a band across the whole
    /// width could never reach.
    /// </summary>
    [Fact]
    public void LargestClearArea_StepsBesideAColumnOfText()
    {
        var layout = new PosterLayout();
        layout.Claim(new SKRect(0, 0, 200, 1500));

        Assert.Equal(new SKRect(200, 0, 1000, 1500), layout.LargestClearArea(Bounds, 2.5f));
    }

    /// <summary>Lines on both edges leave the space between them.</summary>
    [Fact]
    public void LargestClearArea_FitsBetweenTwoEdges()
    {
        var layout = new PosterLayout();
        layout.Claim(new SKRect(0, 0, 1000, 100));
        layout.Claim(new SKRect(0, 1400, 1000, 1500));

        Assert.Equal(new SKRect(0, 100, 1000, 1400), layout.LargestClearArea(Bounds, 2.5f));
    }

    [Fact]
    public void LargestClearArea_IsEmptyWhenEverythingIsClaimed()
    {
        var layout = new PosterLayout();
        layout.Claim(Bounds);

        Assert.True(layout.LargestClearArea(Bounds, 2.5f).IsEmpty);
    }
}
