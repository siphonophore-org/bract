using System;
using System.Collections.Generic;
using Jellyfin.Plugin.Bract.Models;
using MediaBrowser.Controller.Entities;
using Xunit;
using static Jellyfin.Plugin.Bract.Tests.GeneratedImageCacheTests;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// A parent's videos are found once for all the image types one refresh asks for, and found again
/// once that refresh is over.
/// </summary>
public class RecentSourcesTests
{
    private static readonly Guid Series = Guid.Parse("5d1a4a6bd5d84d5cb54b7c1e2d1f0a11");

    private static IReadOnlyList<Video> Videos(int count)
    {
        var videos = new List<Video>();
        for (var i = 0; i < count; i++)
        {
            videos.Add(new Video { Path = "/media/show/" + i + ".mkv" });
        }

        return videos;
    }

    [Fact]
    public void AnAnswerIsReusedWhileItIsRecent()
    {
        var time = new ManualTime();
        var recent = new RecentSources(time);
        var videos = Videos(3);

        recent.Set(Series, 0, videos);
        time.Advance(RecentSources.Lifetime);

        Assert.True(recent.TryGet(Series, 0, out var remembered));
        Assert.Same(videos, remembered);
    }

    [Fact]
    public void AnAnswerLapses()
    {
        var time = new ManualTime();
        var recent = new RecentSources(time);

        recent.Set(Series, 0, Videos(3));
        time.Advance(RecentSources.Lifetime + TimeSpan.FromSeconds(1));

        Assert.False(recent.TryGet(Series, 0, out var remembered));
        Assert.Empty(remembered);
    }

    /// <summary>
    /// Videos per parent decides which videos are kept, so an answer found under one value says
    /// nothing about another.
    /// </summary>
    [Fact]
    public void AnAnswerBelongsToTheSettingItWasFoundUnder()
    {
        var recent = new RecentSources(new ManualTime());

        recent.Set(Series, 5, Videos(3));

        Assert.False(recent.TryGet(Series, 0, out _));
        Assert.True(recent.TryGet(Series, 5, out _));
    }

    /// <summary>
    /// A parent whose files have not appeared yet is looked at again on the next request rather
    /// than being held empty.
    /// </summary>
    [Fact]
    public void AParentWithNoVideosIsNotRemembered()
    {
        var recent = new RecentSources(new ManualTime());

        recent.Set(Series, 0, Array.Empty<Video>());

        Assert.False(recent.TryGet(Series, 0, out _));
    }

    [Fact]
    public void TheOldestAnswersGoOnceThereAreTooMany()
    {
        var time = new ManualTime();
        var recent = new RecentSources(time);

        recent.Set(Series, 0, Videos(1));
        for (var i = 0; i < RecentSources.MaxItems; i++)
        {
            time.Advance(TimeSpan.FromMilliseconds(1));
            recent.Set(Guid.NewGuid(), 0, Videos(1));
        }

        Assert.False(recent.TryGet(Series, 0, out _));
    }
}
