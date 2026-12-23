using System;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Utilities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// What a film, a series, and a group say in their subtitle, and that a design which picks nothing
/// draws what it always has.
/// </summary>
public class SubtitleTextTests
{
    [Theory]
    [InlineData(0, "")]
    [InlineData(45, "45 min")]
    [InlineData(60, "1h")]
    [InlineData(125, "2h 5m")]
    public void ARuntimeReadsInHoursAndMinutes(int minutes, string expected)
        => Assert.Equal(expected, SubtitleText.Runtime(TimeSpan.FromMinutes(minutes).Ticks, null));

    [Fact]
    public void AnUnknownRuntimeSaysNothing() => Assert.Empty(SubtitleText.Runtime(null, null));

    [Theory]
    [InlineData(2008, 2013, false, "2008–2013")]
    [InlineData(2008, 2008, false, "2008")]
    [InlineData(2008, null, false, "2008")]
    [InlineData(null, 2013, false, "2013")]
    [InlineData(null, null, false, "")]
    [InlineData(2019, 2023, true, "2019–")]
    [InlineData(2013, 2008, false, "2013")]
    public void YearsReadAsARangeOnlyWhenTheyAreOne(int? first, int? last, bool continuing, string expected)
        => Assert.Equal(expected, SubtitleText.Years(first, last, continuing));

    [Theory]
    [InlineData(BaseItemKind.Movie, 12, "12 MOVIES")]
    [InlineData(BaseItemKind.Movie, 1, "1 MOVIE")]
    [InlineData(BaseItemKind.Series, 3, "3 SERIES")]
    [InlineData(BaseItemKind.Season, 1, "1 SEASON")]
    [InlineData(BaseItemKind.Episode, 7, "7 EPISODES")]
    [InlineData(BaseItemKind.MusicVideo, 2, "2 MUSIC VIDEOS")]
    [InlineData(null, 5, "5 ITEMS")]
    [InlineData(null, 1, "1 ITEM")]
    [InlineData(BaseItemKind.Movie, 0, "")]
    public void ACountNamesWhatTheGroupHolds(BaseItemKind? content, int count, string expected)
        => Assert.Equal(expected, SubtitleText.Items(new GroupSummary(content, count, null, null, null), null));

    [Fact]
    public void ACountIsWordedInTheItemsLanguage()
    {
        var german = SubtitleText.Items(new GroupSummary(BaseItemKind.Movie, 12, null, null, null), "de");

        Assert.StartsWith("12 ", german, StringComparison.Ordinal);
        Assert.NotEqual("12 MOVIES", german);
    }

    private static ArtworkSubject Subject(ArtworkItemKind kind) => new()
    {
        Kind = kind,
        SeriesName = "Name",
        ProductionYear = 2008,
        EndYear = 2013,
        SeasonCount = 5,
        Genre = "Drama",
        RuntimeTicks = TimeSpan.FromMinutes(125).Ticks,
        Summary = kind.IsGroup() ? new GroupSummary(BaseItemKind.Movie, 12, 1977, 2019, "Science Fiction") : null
    };

    [Theory]
    [InlineData(ArtworkItemKind.Movie, "2008")]
    [InlineData(ArtworkItemKind.Video, "2008")]
    [InlineData(ArtworkItemKind.Series, "")]
    [InlineData(ArtworkItemKind.Collection, "")]
    [InlineData(ArtworkItemKind.Folder, "")]
    [InlineData(ArtworkItemKind.Playlist, "")]
    public void ANewDesignDrawsTheSubtitlesDesignsAlwaysHave(ArtworkItemKind kind, string expected)
    {
        var subject = Subject(kind);

        ArtworkService.ApplySubjectRules(subject, new PosterSettings());

        Assert.Equal(expected, subject.Secondary);
        Assert.Equal(expected, subject.SecondaryShort);
        Assert.Equal("Name", subject.Primary);
    }

    [Theory]
    [InlineData(MovieSubtitle.Year, "2008")]
    [InlineData(MovieSubtitle.Runtime, "2h 5m")]
    [InlineData(MovieSubtitle.Genre, "DRAMA")]
    [InlineData(MovieSubtitle.None, "")]
    public void AFilmShowsWhatTheDesignPicks(MovieSubtitle choice, string expected)
    {
        var subject = Subject(ArtworkItemKind.Movie);

        ArtworkService.ApplySubjectRules(subject, new PosterSettings { MovieSubtitle = choice });

        Assert.Equal(expected, subject.Secondary);
    }

    [Theory]
    [InlineData(SeriesSubtitle.None, "")]
    [InlineData(SeriesSubtitle.Year, "2008")]
    [InlineData(SeriesSubtitle.Years, "2008–2013")]
    [InlineData(SeriesSubtitle.SeasonCount, "5 SEASONS")]
    [InlineData(SeriesSubtitle.Genre, "DRAMA")]
    public void ASeriesShowsWhatTheDesignPicks(SeriesSubtitle choice, string expected)
    {
        var subject = Subject(ArtworkItemKind.Series);

        ArtworkService.ApplySubjectRules(subject, new PosterSettings { SeriesSubtitle = choice });

        Assert.Equal(expected, subject.Secondary);
    }

    [Theory]
    [InlineData(GroupSubtitle.None, "")]
    [InlineData(GroupSubtitle.ItemCount, "12 MOVIES")]
    [InlineData(GroupSubtitle.Years, "1977–2019")]
    [InlineData(GroupSubtitle.Genre, "SCIENCE FICTION")]
    public void AGroupShowsWhatTheDesignPicks(GroupSubtitle choice, string expected)
    {
        foreach (var kind in new[] { ArtworkItemKind.Collection, ArtworkItemKind.Folder, ArtworkItemKind.Playlist })
        {
            var subject = Subject(kind);

            ArtworkService.ApplySubjectRules(subject, new PosterSettings { GroupSubtitle = choice });

            Assert.Equal(expected, subject.Secondary);
        }
    }

    /// <summary>An episode and a season keep their numbers, whatever a design picks for other kinds.</summary>
    [Fact]
    public void AnEpisodeKeepsItsNumbers()
    {
        var subject = new ArtworkSubject { Kind = ArtworkItemKind.Episode, EpisodeName = "Pilot", SeasonNumber = 1, EpisodeNumberStart = 5 };
        var settings = new PosterSettings { MovieSubtitle = MovieSubtitle.Genre, SeriesSubtitle = SeriesSubtitle.Genre, GroupSubtitle = GroupSubtitle.Genre };

        ArtworkService.ApplySubjectRules(subject, settings);

        Assert.Equal("S01E05", subject.SecondaryShort);
    }

    [Fact]
    public void AGroupIsSummedUpFromWhatItHolds()
    {
        BaseItem[] members =
        [
            new Movie { ProductionYear = 1980, Genres = ["Action", "Adventure"] },
            new Movie { ProductionYear = 1977, Genres = ["Adventure"] },
            new Movie { Genres = null! }
        ];

        var summary = GroupSummary.From(new BoxSet(), members);

        Assert.Equal(new GroupSummary(BaseItemKind.Movie, 3, 1977, 1980, "Adventure"), summary);
        Assert.Equal("Family", GroupSummary.From(new BoxSet { Genres = ["Family"] }, members).Genre);
    }

    [Fact]
    public void AMixedGroupSpansItsSeriesToTheirLastYear()
    {
        BaseItem[] members =
        [
            new Movie { ProductionYear = 2010 },
            new Series { ProductionYear = 2008, EndDate = new DateTime(2013, 9, 29, 0, 0, 0, DateTimeKind.Utc) }
        ];

        var summary = GroupSummary.From(new Folder(), members);

        Assert.Null(summary.Content);
        Assert.Equal((2008, 2013), (summary.FirstYear, summary.LastYear));
    }

    [Fact]
    public void AnEmptyGroupSaysNothing()
    {
        var summary = GroupSummary.From(new Folder(), []);

        Assert.Equal(new GroupSummary(null, 0, null, null, null), summary);
        Assert.Empty(SubtitleText.Items(summary, null));
    }
}
