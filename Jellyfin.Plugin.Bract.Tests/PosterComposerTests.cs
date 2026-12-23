using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Plugin.Bract.Configuration;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Services.Posters;
using Jellyfin.Plugin.Bract.Utilities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// The canvas made of a group's posters: where each lands, which are picked, and what stands in
/// when there are none.
/// </summary>
public sealed class PosterComposerTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("bract-posters-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    public static TheoryData<PosterArrangement, int, int> Layouts()
    {
        var data = new TheoryData<PosterArrangement, int, int>();
        foreach (var arrangement in Enum.GetValues<PosterArrangement>())
        {
            data.Add(arrangement, 1920, 1080);
            data.Add(arrangement, 1080, 1620);
            data.Add(arrangement, 1080, 1080);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Layouts))]
    public void EveryPosterHasAPlaceOnTheCanvas(PosterArrangement arrangement, int width, int height)
    {
        for (var count = 1; count <= PosterComposer.MaxPosters; count++)
        {
            var places = PosterComposer.Place(arrangement, count, width, height, 10);

            Assert.Equal(count, places.Count);
            Assert.All(places, place =>
            {
                Assert.True(place.Box.Width > 0 && place.Box.Height > 0);
                Assert.InRange(place.Box.MidX, 0, width);
                Assert.InRange(place.Box.MidY, 0, height);
            });
        }
    }

    [Fact]
    public void AWallCoversTheCanvasWithNoPosterOverAnother()
    {
        for (var count = 1; count <= PosterComposer.MaxPosters; count++)
        {
            var places = PosterComposer.Place(PosterArrangement.Wall, count, 1920, 1080, 0);

            Assert.Equal(1920d * 1080, places.Sum(p => (double)p.Box.Width * p.Box.Height), 1000d);
            Assert.Equal((0f, 0f), (places[0].Box.Left, places[0].Box.Top));
        }
    }

    [Fact]
    public void AFanPutsTheFirstPosterNearestUpright()
    {
        var places = PosterComposer.Place(PosterArrangement.Fan, 5, 1920, 1080, 0);

        Assert.Equal(0f, places[0].Degrees);
        Assert.Equal(places.Max(p => Math.Abs(p.Degrees)), Math.Abs(places[^1].Degrees));
    }

    [Fact]
    public void ARowReadsLeftToRightAtAReadableSize()
    {
        var places = PosterComposer.Place(PosterArrangement.Row, 24, 1080, 1620, 10);

        Assert.Equal(places.OrderBy(p => p.Box.Left), places);
        Assert.All(places, p => Assert.True(p.Box.Height > 1620 * 0.4f));
        Assert.True(places[0].Box.Left >= 0 && places[^1].Box.Right <= 1080);
    }

    [Theory]
    [InlineData(16f / 9f, 1920, 1080)]
    [InlineData(2f / 3f, 1080, 1620)]
    [InlineData(1f, 1080, 1080)]
    [InlineData(0f, 1920, 1080)]
    public void ACanvasKeepsItsShortSide(float ratio, int width, int height)
        => Assert.Equal(new SKSizeI(width, height), PosterComposer.CanvasSize(ratio));

    [Fact]
    public void ALargeGroupShowsItsNextPostersOnEachChoice()
    {
        var sets = CanvasService.PosterSets(10, 4, 0, 3).ToList();

        Assert.Equal([0, 1, 2, 3], sets[0]);
        Assert.Equal([4, 5, 6, 7], sets[1]);
        Assert.Equal([8, 9, 0, 1], sets[2]);
    }

    [Fact]
    public void ASmallGroupPutsADifferentPosterFirstAndNeverRepeats()
    {
        var sets = CanvasService.PosterSets(3, 6, 0, 10).ToList();

        Assert.Equal(3, sets.Count);
        Assert.Equal([1, 2, 0], sets[1]);
        Assert.Empty(CanvasService.PosterSets(0, 6, 0, 10));
    }

    // Poster
    // Writes a poster of one color and gives an image pointing at it.
    private ItemImageInfo Poster(string name, SKColor color)
    {
        var path = Path.Combine(_root, name + ".png");
        using var bitmap = new SKBitmap(200, 300);
        bitmap.Erase(color);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return new ItemImageInfo { Path = path, Type = ImageType.Primary };
    }

    private Movie Film(string name, SKColor color)
        => new() { Id = Guid.NewGuid(), Name = name, ImageInfos = [Poster(name, color)] };

    [Fact]
    public void AFolderGivesThePostersOfWhatItHoldsEachOnce()
    {
        var film = Film("First", SKColors.Red);
        var nested = Film("Nested", SKColors.Blue);
        var bare = new Movie { Id = Guid.NewGuid(), Name = "Bare" };
        var gone = new Movie { Id = Guid.NewGuid(), ImageInfos = [new ItemImageInfo { Path = Path.Combine(_root, "gone.png"), Type = ImageType.Primary }] };
        var remote = new Movie { Id = Guid.NewGuid(), ImageInfos = [new ItemImageInfo { Path = "https://example.org/poster.jpg", Type = ImageType.Primary }] };
        var folder = new Folder { Name = "Films", Children = [film, new Folder { Children = [nested] }, bare, gone, remote, film] };

        var posters = ArtworkSources.GetMemberPosters(folder);

        Assert.Equal([film.ImageInfos[0].Path, nested.ImageInfos[0].Path], posters.Select(p => p.Path));
        Assert.Equal(5, ArtworkSources.MembersOf(folder).Count);
        Assert.Empty(ArtworkSources.GetMemberPosters(film));
    }

    [Fact]
    public async Task ACanvasIsDrawnFromThePostersWithoutReadingAnyVideo()
    {
        var folder = new Folder { Name = "Films", SortName = "Films", Children = [Film("Red", SKColors.Red), Film("Blue", SKColors.Blue)] };
        var subject = ArtworkSubject.FromItem(folder);

        // No encoder is there to extract with, so a canvas can only have come from the posters.
        var extractor = new FrameExtractionService(NullLogger<FrameExtractionService>.Instance, null!, null!, null!, null!);
        using var pools = new FramePoolService(NullLogger<FramePoolService>.Instance, extractor, Path.Combine(_root, "pool"), () => 7);
        var canvases = new CanvasService(
            NullLogger<CanvasService>.Instance,
            pools,
            new CroppingService(NullLogger<CroppingService>.Instance),
            new BrightnessService(NullLogger<BrightnessService>.Instance),
            new PluginConfigurationAccess());
        var settings = ArtworkService.ShapeAdjust(new PosterSettings { CanvasSource = CanvasSource.Posters, PosterGap = 0 }, ArtworkShape.Square);

        var seen = new List<(int Width, int Height, SKColor Left, SKColor Right)>();
        await canvases.VisitCanvasesAsync(folder, subject, settings, ArtworkShape.Square, 0, 5, c => seen.Add((c.Width, c.Height, c.GetPixel(100, 540), c.GetPixel(980, 540))));

        Assert.Equal(2, seen.Count);
        Assert.Equal((1080, 1080, SKColors.Red, SKColors.Blue), seen[0]);
        Assert.Equal((1080, 1080, SKColors.Blue, SKColors.Red), seen[1]);
    }

    [Fact]
    public void ARememberedChoiceIsStaleOnceAMemberGetsANewPoster()
    {
        var film = Film("Red", SKColors.Red);
        var folder = new Folder { Name = "Films", Children = [film] };
        var before = GeneratedCandidateMemo.StampFor(folder, 1);

        film.ImageInfos = [Poster("Green", SKColors.Green)];

        Assert.NotEqual(before, GeneratedCandidateMemo.StampFor(folder, 1));
    }

    [Theory]
    [InlineData(PosterArrangement.Wall)]
    [InlineData(PosterArrangement.Fan)]
    [InlineData(PosterArrangement.Row)]
    public void ThePreviewDrawsEveryArrangementInEveryShape(PosterArrangement arrangement)
    {
        var previews = new PreviewService(NullLoggerFactory.Instance, _root);
        var settings = new PosterSettings { CanvasSource = CanvasSource.Posters, PosterArrangement = arrangement };

        foreach (var shape in Enum.GetValues<ArtworkShape>())
        {
            var bytes = previews.GeneratePreview(settings, ArtworkItemKind.Playlist, shape);

            using var drawn = SKBitmap.Decode(bytes);
            Assert.Equal(PosterComposer.CanvasSize(shape switch { ArtworkShape.Portrait => 2f / 3f, ArtworkShape.Square => 1f, _ => 16f / 9f }), new SKSizeI(drawn.Width, drawn.Height));
        }
    }

    /// <summary>
    /// A playlist keeps the order it was given, with its specials, where a collection is put in
    /// broadcast order without them.
    /// </summary>
    [Fact]
    public void APlaylistKeepsItsOwnOrder()
    {
        var path = Path.Combine(_root, "video.mkv");
        File.WriteAllText(path, string.Empty);
        Episode[] episodes =
        [
            new() { Path = path, ParentIndexNumber = 2, IndexNumber = 1 },
            new() { Path = path, ParentIndexNumber = 0, IndexNumber = 1 },
            new() { Path = path, ParentIndexNumber = 1, IndexNumber = 1 }
        ];

        Assert.Equal(episodes, ArtworkSources.Choose(ArtworkItemKind.Playlist, episodes, 0));
        Assert.Equal([episodes[2], episodes[0]], ArtworkSources.Choose(ArtworkItemKind.Collection, episodes, 0));
    }
}
