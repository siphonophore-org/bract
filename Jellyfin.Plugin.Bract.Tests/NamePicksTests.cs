using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Utilities;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// A look picked by name must be the same every time a name is drawn, on every server start, and
/// must still differ from show to show.
/// </summary>
public class NamePicksTests
{
    private static readonly string[] Names =
    {
        "The Last Lighthouse", "Kings of the Desert", "Fear the Night Shift", "Orbit", "Salt & Steel",
        "Echoes in the Static", "Midnight Harbor", "A Quiet Village", "Paper Moons", "Glass Garden"
    };

    /// <summary>
    /// The seed is fixed for a name, so it cannot change when the server restarts, and ignores
    /// case and surrounding space.
    /// </summary>
    [Fact]
    public void TheSeedIsFixedAndIgnoresCase()
    {
        Assert.Equal(2166136261u, NamePicks.Seed(string.Empty));
        Assert.Equal(NamePicks.Seed("The Office"), NamePicks.Seed("  the office "));
        Assert.NotEqual(NamePicks.Seed("Orbit"), NamePicks.Seed("Orbits"));
    }

    /// <summary>
    /// A name always gets a real warp, never None or a second round of picking.
    /// </summary>
    [Fact]
    public void ANameAlwaysGetsARealWarp()
    {
        foreach (var name in Names)
        {
            var warp = NamePicks.Warp(name);
            Assert.NotEqual(LogoWarp.None, warp);
            Assert.NotEqual(LogoWarp.PickedByName, warp);
            Assert.Equal(warp, NamePicks.Warp(name));
        }
    }

    /// <summary>
    /// A library of shows gets a mix of looks rather than one each.
    /// </summary>
    [Fact]
    public void ALibraryGetsAMixOfLooks()
    {
        Assert.True(Names.Select(NamePicks.Warp).Distinct().Count() >= 3);
        Assert.True(Names.Select(name => NamePicks.Palette(name).Bottom).Distinct().Count() >= 4);
    }

    /// <summary>
    /// The solid color is bright enough to read over a dark backdrop.
    /// </summary>
    [Fact]
    public void TheSolidColorIsBright()
    {
        foreach (var name in Names)
        {
            NamePicks.Palette(name).Solid.ToHsv(out _, out _, out var value);
            Assert.True(value >= 79f, $"{name} gave value {value}");
        }
    }
}
