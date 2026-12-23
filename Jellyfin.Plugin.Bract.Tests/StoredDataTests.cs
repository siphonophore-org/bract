using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Serialization;
using Jellyfin.Plugin.Bract.Configuration;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Services.Posters;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// Files written by 12.4.0.0 still load. Its designs know nothing of the logo, word art, or text
/// fill settings, and a design may use the Logo style.
/// </summary>
public class StoredDataTests
{
    // The settings 12.4.1.3 never wrote.
    private static readonly string[] SettingsSince1241 =
    {
        "PosterArrangement", "PosterCount", "PosterGap", "MovieSubtitle", "SeriesSubtitle", "GroupSubtitle", "PlaylistPrimaryShape"
    };

    /// <summary>
    /// A configuration saved by 12.4.1.3 loads, draws the same subtitles it did, and gains playlist
    /// images switched off.
    /// </summary>
    [Fact]
    public void AConfigurationFrom12413DrawsAsItDid()
    {
        var saved = new PluginConfiguration();
        saved.PosterConfigurations.Add(new PosterConfiguration { Name = "Default", IsDefault = true });
        var before = new ArtworkProfile { Name = "Films" };
        before.CollectionIds.Add(Guid.NewGuid());
        before.Slots.Add(new SlotAssignment { Kind = ArtworkItemKind.Collection, Slot = ArtworkSlot.Primary, Enabled = true });
        saved.Profiles.Add(before);

        var serializer = new XmlSerializer(typeof(PluginConfiguration));
        using var writer = new StringWriter();
        serializer.Serialize(writer, saved);
        var xml = writer.ToString();
        foreach (var name in SettingsSince1241)
        {
            xml = Regex.Replace(xml, $"\\s*<{name}>[^<]*</{name}>", string.Empty);
        }

        xml = Regex.Replace(xml, "\\s*<PlaylistIds ?/>", string.Empty);
        Assert.DoesNotContain("Playlist", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("MovieSubtitle", xml, StringComparison.Ordinal);

        using var reader = new StringReader(xml);
        var loaded = (PluginConfiguration)serializer.Deserialize(reader)!;
        new PosterConfigurationService(NullLogger<PosterConfigurationService>.Instance).Initialize(loaded);

        var design = loaded.PosterConfigurations.Single().Settings;
        Assert.Equal(MovieSubtitle.Year, design.MovieSubtitle);
        Assert.Equal(SeriesSubtitle.None, design.SeriesSubtitle);
        Assert.Equal(GroupSubtitle.None, design.GroupSubtitle);

        var profile = loaded.Profiles.Single(p => p.Name == "Films");
        Assert.True(profile.GetSlot(ArtworkItemKind.Collection, ArtworkSlot.Primary)!.Enabled);
        Assert.Empty(profile.PlaylistIds);
        Assert.Equal(ArtworkShape.Square, profile.GetShape(ArtworkItemKind.Playlist, ArtworkSlot.Primary));
        Assert.All(profile.Slots.Where(s => s.Kind == ArtworkItemKind.Playlist), s => Assert.False(s.Enabled));
    }

    // The settings 12.4.0.0 never wrote.
    private static readonly string[] NewSettings =
    {
        "ShowLogo", "LogoFallback", "LogoTextDesign",
        "PrimaryFill", "PrimaryGradientColor", "PrimaryOutline", "PrimaryOutlineColor", "PrimaryOutlineWidth", "PrimaryEffect", "PrimaryEffectColor",
        "SecondaryFill", "SecondaryGradientColor", "SecondaryOutline", "SecondaryOutlineColor", "SecondaryOutlineWidth", "SecondaryEffect", "SecondaryEffectColor"
    };

    /// <summary>
    /// A design saved with the Logo style loads as Standard showing the logo, keeps where its logo
    /// sat, and draws a text logo when an item has none.
    /// </summary>
    [Fact]
    public void AConfigurationFrom1240LoadsAndItsLogoStyleShowsTheLogo()
    {
        var saved = new PluginConfiguration();
        saved.PosterConfigurations.Add(new PosterConfiguration { Name = "Default", IsDefault = true });
        saved.PosterConfigurations.Add(new PosterConfiguration
        {
            Name = "Branded",
            Settings = new PosterSettings { PosterStyle = PosterStyle.Logo, LogoPosition = Position.Top, LogoHeight = 40 }
        });

        var serializer = new XmlSerializer(typeof(PluginConfiguration));
        using var writer = new StringWriter();
        serializer.Serialize(writer, saved);
        var xml = writer.ToString();
        foreach (var name in NewSettings)
        {
            xml = Regex.Replace(xml, $"\\s*<{name}>[^<]*</{name}>|\\s*<{name} />", string.Empty);
        }

        Assert.Contains("<PosterStyle>Logo</PosterStyle>", xml, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowLogo", xml, StringComparison.Ordinal);

        using var reader = new StringReader(xml);
        var loaded = (PluginConfiguration)serializer.Deserialize(reader)!;
        new PosterConfigurationService(NullLogger<PosterConfigurationService>.Instance).Initialize(loaded);

        var branded = loaded.PosterConfigurations.Single(p => p.Name == "Branded").Settings;
        Assert.Equal(PosterStyle.Standard, branded.PosterStyle);
        Assert.True(branded.ShowLogo);
        Assert.Equal(LogoFallback.Text, branded.LogoFallback);
        Assert.Equal(Position.Top, branded.LogoPosition);
        Assert.Equal(40, branded.LogoHeight);

        var plain = loaded.PosterConfigurations.Single(p => p.Name == "Default").Settings;
        Assert.False(plain.ShowLogo);
        Assert.Equal(TextFill.Color, plain.PrimaryFill);
        Assert.Equal(TextEffect.None, plain.PrimaryEffect);
    }

    /// <summary>A logos.json from 12.4.0.0, with no word art, loads with none.</summary>
    [Fact]
    public void LogoDesignsFrom1240LoadWithoutWordArt()
    {
        var path = Path.Combine(Path.GetTempPath(), "bract-logos-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, """
            {
              "Logos": [
                {
                  "Id": "33333333-3333-3333-3333-333333333333",
                  "Name": "Default",
                  "Settings": { "FontFamily": "Oswald", "FontStyle": "Bold", "Color": "#FFFFFFFF", "Width": 800, "Height": 310 }
                }
              ]
            }
            """);

        try
        {
            var logo = Assert.Single(new LogoDesignStore(path).Load());

            Assert.Equal("Default", logo.Name);
            Assert.Equal("Oswald", logo.Settings.FontFamily);
            Assert.Equal(TextEffect.None, logo.Settings.Effect);
            Assert.Equal(LogoWarp.None, logo.Settings.Warp);
            Assert.False(logo.Settings.SmallWords);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
