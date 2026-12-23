using System;
using System.IO;
using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// Tests for the logo designs' own file, which keeps them out of the plugin configuration.
/// </summary>
public class LogoDesignStoreTests
{
    [Fact]
    public void MissingFile_LoadsEmpty()
    {
        var path = Path.Combine(Path.GetTempPath(), "bract-logos-" + Guid.NewGuid().ToString("N") + ".json");

        Assert.Empty(new LogoDesignStore(path).Load());
    }

    [Fact]
    public void SaveThenLoad_RoundTripsTheDesigns()
    {
        var path = Path.Combine(Path.GetTempPath(), "bract-logos-" + Guid.NewGuid().ToString("N") + ".json");

        try
        {
            var design = new LogoConfiguration
            {
                Name = "Outlined",
                Settings = new LogoSettings { OutlineEnabled = true, SubtitleMode = LogoSubtitleMode.SubtitleLarge, Fill = LogoFill.Photo }
            };

            new LogoDesignStore(path).Save(new[] { design });
            var loaded = new LogoDesignStore(path).Load();

            var reloaded = Assert.Single(loaded);
            Assert.Equal(design.Id, reloaded.Id);
            Assert.Equal("Outlined", reloaded.Name);
            Assert.True(reloaded.Settings.OutlineEnabled);
            Assert.Equal(LogoSubtitleMode.SubtitleLarge, reloaded.Settings.SubtitleMode);
            Assert.Equal(LogoFill.Photo, reloaded.Settings.Fill);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void CorruptFile_LoadsEmpty()
    {
        var path = Path.Combine(Path.GetTempPath(), "bract-logos-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, "{ not json at all");

        try
        {
            Assert.Empty(new LogoDesignStore(path).Load());
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>
    /// A damaged file must be told apart from a missing one, since only a missing one may be seeded.
    /// </summary>
    [Theory]
    [InlineData("{ not json at all")]
    [InlineData("[]")]
    public void TryLoad_ReportsAFileThatCannotBeRead(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), "bract-logos-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, content);

        try
        {
            Assert.False(new LogoDesignStore(path).TryLoad(out var logos));
            Assert.Empty(logos);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>A file that holds no designs has nothing to lose, so it is a first run like a missing one.</summary>
    [Theory]
    [InlineData("   ")]
    [InlineData("null")]
    [InlineData("{ \"Logos\": null }")]
    public void TryLoad_TreatsAFileHoldingNothingAsEmpty(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), "bract-logos-" + Guid.NewGuid().ToString("N") + ".json");
        File.WriteAllText(path, content);

        try
        {
            Assert.True(new LogoDesignStore(path).TryLoad(out var logos));
            Assert.Empty(logos);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryLoad_TreatsAMissingFileAsReadableAndEmpty()
    {
        var path = Path.Combine(Path.GetTempPath(), "bract-logos-" + Guid.NewGuid().ToString("N") + ".json");

        Assert.True(new LogoDesignStore(path).TryLoad(out var logos));
        Assert.Empty(logos);
    }

    /// <summary>The next save keeps the damaged file under another name, so the designs in it can be repaired by hand.</summary>
    [Fact]
    public void Save_MovesAFileItCouldNotReadAside()
    {
        var folder = Directory.CreateTempSubdirectory("bract-logos-").FullName;
        var path = Path.Combine(folder, "logos.json");
        File.WriteAllText(path, "{ damaged");

        try
        {
            var store = new LogoDesignStore(path);
            Assert.False(store.TryLoad(out _));

            store.Save(new[] { new LogoConfiguration { Name = "New" } });

            Assert.Equal("New", Assert.Single(store.Load()).Name);
            var aside = Assert.Single(Directory.GetFiles(folder, "logos.json.unreadable-*"));
            Assert.Equal("{ damaged", File.ReadAllText(aside));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void MemoryStore_KeepsDesignsWithoutAFile()
    {
        var store = new LogoDesignStore();
        store.Save(new[] { new LogoConfiguration { Name = "Kept" } });

        Assert.Equal("Kept", store.Load().Single().Name);
    }
}
