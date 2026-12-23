using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Bract.Configuration;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services;
using Jellyfin.Plugin.Bract.Services.Artwork;
using MediaBrowser.Controller.Entities.TV;
using Microsoft.Extensions.Logging.Abstractions;
using SkiaSharp;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// The canvas service hands each canvas to its visitor and disposes it after, and never holds more
/// canvases at once than its render limit, however many items are drawn together.
/// </summary>
public sealed class CanvasServiceTests : IDisposable
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(10);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "bract-canvas-" + Guid.NewGuid().ToString("N"));
    private readonly FramePoolService _pools;

    public CanvasServiceTests()
    {
        // A design with no background never reaches the frame pool, so nothing here extracts.
        var extractor = new FrameExtractionService(NullLogger<FrameExtractionService>.Instance, null!, null!, null!, null!);
        _pools = new FramePoolService(NullLogger<FramePoolService>.Instance, extractor, _root, () => 7);
    }

    public void Dispose()
    {
        _pools.Dispose();
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private CanvasService Canvases(int limit)
        => new(
            NullLogger<CanvasService>.Instance,
            _pools,
            new CroppingService(NullLogger<CroppingService>.Instance),
            new BrightnessService(NullLogger<BrightnessService>.Instance),
            new PluginConfigurationAccess(),
            limit);

    private static Task Visit(CanvasService canvases, Action<SKBitmap> visit)
        => canvases.VisitCanvasesAsync(
            new Series { Name = "Andor" },
            new ArtworkSubject { Kind = ArtworkItemKind.Series, SeriesName = "Andor" },
            new PosterSettings { CanvasSource = CanvasSource.None },
            ArtworkShape.Landscape,
            0,
            1,
            visit);

    /// <summary>
    /// A second render waits while the first holds the only place, so a refresh drawing many
    /// items at once holds no more full size canvases than the limit.
    /// </summary>
    [Fact]
    public async Task ASecondRenderWaitsWhileTheLimitIsTaken()
    {
        var canvases = Canvases(1);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var first = Task.Run(() => Visit(canvases, _ =>
        {
            entered.Set();
            release.Wait(Patience);
        }));
        Assert.True(entered.Wait(Patience));

        var secondVisits = 0;
        var second = Visit(canvases, _ => secondVisits++);
        var waitedWhileHeld = !second.IsCompleted && secondVisits == 0;
        release.Set();
        await first.WaitAsync(Patience);
        await second.WaitAsync(Patience);

        Assert.True(waitedWhileHeld);
        Assert.Equal(1, secondVisits);
    }

    /// <summary>
    /// A visitor that fails gives its place back, so one bad render cannot stall every render after it.
    /// </summary>
    [Fact]
    public async Task AFailedRenderGivesItsPlaceBack()
    {
        var canvases = Canvases(1);
        await Visit(canvases, _ => throw new InvalidOperationException("Drawing failed"));

        var visits = 0;
        await Visit(canvases, _ => visits++).WaitAsync(Patience);

        Assert.Equal(1, visits);
    }

    /// <summary>
    /// A render cancelled while it waits for a place stops waiting rather than drawing.
    /// </summary>
    [Fact]
    public async Task ARenderCancelledWhileWaitingDrawsNothing()
    {
        var canvases = Canvases(1);
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        var first = Task.Run(() => Visit(canvases, _ =>
        {
            entered.Set();
            release.Wait(Patience);
        }));
        Assert.True(entered.Wait(Patience));

        using var cancel = new CancellationTokenSource();
        var visits = 0;
        var waiting = canvases.VisitCanvasesAsync(
            new Series { Name = "Andor" },
            new ArtworkSubject { Kind = ArtworkItemKind.Series, SeriesName = "Andor" },
            new PosterSettings { CanvasSource = CanvasSource.None },
            ArtworkShape.Landscape,
            0,
            1,
            _ => visits++,
            cancel.Token);
        await cancel.CancelAsync();
        release.Set();
        await first.WaitAsync(Patience);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiting);
        Assert.Equal(0, visits);
    }

    /// <summary>
    /// The default limit is at least one and at most four, so a server with many cores still holds
    /// only a few full size canvases at once.
    /// </summary>
    [Fact]
    public void TheDefaultLimitIsBetweenOneAndFour()
    {
        Assert.InRange(CanvasService.DefaultConcurrentRenders, 1, 4);
    }
}
