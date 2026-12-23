using System;
using System.IO;
using System.Linq;
using Jellyfin.Plugin.Bract.Models;
using MediaBrowser.Controller.Entities.TV;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// A parent's videos are found once for all the image types one refresh asks for.
/// </summary>
public class RecentSourcesTests
{
    private sealed class CountedSeason : Season
    {
        private readonly Episode[] _episodes;

        public CountedSeason(params Episode[] episodes)
        {
            Id = Guid.NewGuid();
            _episodes = episodes;
        }

        public int Reads { get; private set; }

        public override System.Collections.Generic.IEnumerable<MediaBrowser.Controller.Entities.BaseItem> Children
        {
            get
            {
                Reads++;
                return _episodes;
            }
        }
    }

    [Fact]
    public void AParentIsWalkedOnceWhileItsAnswerIsRecent()
    {
        var file = Path.GetTempFileName();
        try
        {
            var season = new CountedSeason(new Episode { Path = file });

            var first = ArtworkSources.GetPlayableSources(season);
            var reads = season.Reads;
            var second = ArtworkSources.GetPlayableSources(season);

            Assert.Single(first);
            Assert.Same(first, second);
            Assert.Equal(reads, season.Reads);
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>
    /// Videos per parent decides which videos are kept, so an answer found under one value says
    /// nothing about another.
    /// </summary>
    [Fact]
    public void AnAnswerBelongsToTheSettingItWasFoundUnder()
    {
        var files = Enumerable.Range(0, 3).Select(_ => Path.GetTempFileName()).ToArray();
        try
        {
            var season = new CountedSeason(files.Select(file => new Episode { Path = file }).ToArray());

            Assert.Equal(3, ArtworkSources.GetPlayableSources(season).Count);
            Assert.Single(ArtworkSources.GetPlayableSources(season, 1));
        }
        finally
        {
            Array.ForEach(files, File.Delete);
        }
    }

    /// <summary>A parent whose files have not appeared yet is looked at again on the next request.</summary>
    [Fact]
    public void AParentWithNoVideosIsNotRemembered()
    {
        var season = new CountedSeason();

        Assert.Empty(ArtworkSources.GetPlayableSources(season));
        var reads = season.Reads;
        ArtworkSources.GetPlayableSources(season);

        Assert.True(season.Reads > reads);
    }
}
