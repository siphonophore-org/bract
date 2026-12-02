using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Jellyfin.Plugin.Bract.Models;
using Jellyfin.Plugin.Bract.Services.Artwork;
using Jellyfin.Plugin.Bract.Services.Posters;
using Jellyfin.Plugin.Bract.Utilities;
using MediaBrowser.Controller.Entities;
using Microsoft.Extensions.Logging;
using SkiaSharp;

namespace Jellyfin.Plugin.Bract.Services
{
    /// <summary>
    /// Produces the bitmaps artwork is drawn on: extracted frames from the item's shared frame pool,
    /// the series backdrop, or a blank canvas, each cropped and brightened for the render.
    /// </summary>
    public class CanvasService
    {
        private const int DefaultHeight = 1080;
        private const int DefaultWidth = 1920;

        private readonly ILogger<CanvasService> _logger;
        private readonly FramePoolService _framePool;
        private readonly CroppingService _croppingService;
        private readonly BrightnessService _brightnessService;

        public CanvasService(
            ILogger<CanvasService> logger,
            FramePoolService framePool,
            CroppingService croppingService,
            BrightnessService brightnessService)
        {
            _logger = logger;
            _framePool = framePool;
            _croppingService = croppingService;
            _brightnessService = brightnessService;
        }

        /// <summary>
        /// Draws up to <paramref name="count"/> poster canvases, starting at rank
        /// <paramref name="rankOffset"/> of the item's frame pool, handing each to
        /// <paramref name="visit"/> in turn. The settings must already be adjusted for
        /// <paramref name="shape"/>. Only extracted frames can produce more than one. When nothing
        /// can be extracted, the series backdrop and then a blank canvas stand in, so a series or
        /// season without local episodes still gets artwork. A collection, folder, or library gets
        /// nothing instead, so one holding no video keeps the artwork Jellyfin gives it.
        /// </summary>
        /// <remarks>
        /// One canvas is held at a time: each is decoded, visited, and released before the next. A
        /// decoded 4K frame is over thirty megabytes, so holding every choice the picker asked for
        /// at once cost hundreds. The visitor must not keep the bitmap.
        /// </remarks>
        public async Task VisitCanvasesAsync(
            BaseItem item,
            ArtworkSubject subject,
            PosterSettings settings,
            ArtworkShape shape,
            int rankOffset,
            int count,
            Action<SKBitmap> visit,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(settings);
            ArgumentNullException.ThrowIfNull(visit);

            try
            {
                if (settings.CanvasSource == CanvasSource.Grid)
                {
                    if (await VisitGridsAsync(item, subject, settings, rankOffset, count, visit, cancellationToken).ConfigureAwait(false) > 0)
                    {
                        return;
                    }

                    _logger.LogDebug("No frames could be extracted for {Name}; falling back to the series backdrop", item.Name);
                }

                if (settings.CanvasSource == CanvasSource.Extract)
                {
                    if (await VisitFramesAsync(item, subject, settings, rankOffset, count, visit, cancellationToken).ConfigureAwait(false) > 0)
                    {
                        return;
                    }

                    _logger.LogDebug("No frames could be extracted for {Name}; falling back to the series backdrop", item.Name);
                }

                if (subject.Kind.IsGroup())
                {
                    _logger.LogDebug("No frames could be extracted for {Name}; a collection or folder is left with the artwork it has", item.Name);
                    return;
                }

                if (settings.CanvasSource != CanvasSource.None)
                {
                    using var backdrop = LoadSeriesBackdropCanvas(subject.VideoMetadata, settings);
                    if (backdrop != null)
                    {
                        visit(backdrop);
                        return;
                    }
                }

                using var blank = CreateFallbackCanvas(subject.VideoMetadata, shape);
                visit(blank);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating canvas for {Name}", item.Name);
            }
        }

        /// <summary>
        /// Takes a hold on the item's frame pool without growing it, so the pool is not discarded
        /// while several renders draw from it in turn. Dispose the hold once the renders are done.
        /// </summary>
        public async Task<IDisposable?> HoldFramePoolAsync(BaseItem item, ArtworkSubject subject, PosterSettings settings, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(settings);

            var key = FramePoolService.KeyFor(item.Id, settings.ExtractWindowStart, settings.ExtractWindowEnd);
            return await _framePool.AcquireAsync(key, () => subject.GetPlayableSources(item), settings.ExtractWindowStart, settings.ExtractWindowEnd, 0, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>
        /// Draws up to <paramref name="count"/> backdrop bitmaps from the item's frame pool, handing
        /// each to <paramref name="visit"/> in turn: the frame cropped to the backdrop ratio with no
        /// design applied. Visits nothing when the item has no extractable video. One bitmap is held
        /// at a time, and the visitor must not keep it.
        /// </summary>
        public async Task VisitBackdropCanvasesAsync(
            BaseItem item,
            ArtworkSubject subject,
            BackdropSettings backdrop,
            int rankOffset,
            int count,
            Action<SKBitmap> visit,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(item);
            ArgumentNullException.ThrowIfNull(subject);
            ArgumentNullException.ThrowIfNull(backdrop);
            ArgumentNullException.ThrowIfNull(visit);

            // A backdrop is a frame with no design on it, so the only thing it needs beyond the
            // server's extraction settings is the shape it is cropped to.
            var settings = BasePosterGenerator.WithFrameExtraction(
                new PosterSettings
                {
                    CanvasSource = CanvasSource.Extract,
                    PosterFill = PosterFill.Fit,
                    PosterDimensionRatio = string.IsNullOrWhiteSpace(backdrop.AspectRatio) ? "16:9" : backdrop.AspectRatio
                },
                Plugin.Instance?.Configuration?.FrameExtraction);

            try
            {
                await VisitFramesAsync(item, subject, settings, rankOffset, count, visit, cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating backdrop for {Name}", item.Name);
            }
        }

        // VisitFramesAsync
        // Leases the item's frame pool and turns the requested ranks into prepared canvases, one at
        // a time. Returns how many were visited. The lease is held until the last one is done, so
        // the pool's files cannot be discarded part way through.
        private async Task<int> VisitFramesAsync(
            BaseItem item,
            ArtworkSubject subject,
            PosterSettings settings,
            int rankOffset,
            int count,
            Action<SKBitmap> visit,
            CancellationToken cancellationToken)
        {
            var key = FramePoolService.KeyFor(item.Id, settings.ExtractWindowStart, settings.ExtractWindowEnd);

            using var lease = await _framePool.AcquireAsync(
                key,
                () => subject.GetPlayableSources(item),
                settings.ExtractWindowStart,
                settings.ExtractWindowEnd,
                rankOffset + count,
                cancellationToken).ConfigureAwait(false);

            if (lease.Paths.Count == 0)
            {
                return 0;
            }

            var visited = 0;
            var used = new HashSet<int>();

            for (int i = 0; i < count; i++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // A pool smaller than the request wraps around rather than failing, but a
                // single request never returns the same frame twice.
                var index = (rankOffset + i) % lease.Paths.Count;
                if (!used.Add(index))
                {
                    break;
                }

                using var canvas = PrepareFrame(lease.Paths[index], settings);
                if (canvas == null)
                {
                    continue;
                }

                if (visited == 0)
                {
                    subject.VideoMetadata.VideoWidth = canvas.Width;
                    subject.VideoMetadata.VideoHeight = canvas.Height;
                }

                visit(canvas);
                visited++;
            }

            return visited;
        }

        // VisitGridsAsync
        // One canvas per requested candidate, each a grid of frames rather than a single one. The
        // pool is asked for enough frames to fill every grid, so no two candidates are the same.
        // Returns how many were visited.
        private async Task<int> VisitGridsAsync(
            BaseItem item,
            ArtworkSubject subject,
            PosterSettings settings,
            int rankOffset,
            int count,
            Action<SKBitmap> visit,
            CancellationToken cancellationToken)
        {
            var cells = GridComposer.Clamp(settings.GridFrames);
            var key = FramePoolService.KeyFor(item.Id, settings.ExtractWindowStart, settings.ExtractWindowEnd);

            using var lease = await _framePool.AcquireAsync(
                key,
                () => subject.GetPlayableSources(item),
                settings.ExtractWindowStart,
                settings.ExtractWindowEnd,
                (rankOffset + count) * cells,
                cancellationToken).ConfigureAwait(false);

            if (lease.Paths.Count == 0)
            {
                return 0;
            }

            var visited = 0;
            for (var candidate = 0; candidate < count; candidate++)
            {
                cancellationToken.ThrowIfCancellationRequested();

                using var grid = ComposeGrid(lease.Paths, (rankOffset + candidate) * cells, cells, settings);
                if (grid == null)
                {
                    continue;
                }

                visit(grid);
                visited++;
            }

            return visited;
        }

        // ComposeGrid
        // The first frame is prepared the usual way to settle the canvas size, and every frame is
        // then tiled into it. A pool smaller than the grid wraps around rather than leaving holes.
        // Each frame is decoded only as large as the cell it fills, since a cell is a fraction of
        // the canvas and a whole 4K frame per cell is mostly thrown away.
        private SKBitmap? ComposeGrid(IReadOnlyList<string> paths, int offset, int cells, PosterSettings settings)
        {
            int width;
            int height;
            using (var shaped = PrepareFrame(paths[offset % paths.Count], settings))
            {
                if (shaped == null)
                {
                    return null;
                }

                width = shaped.Width;
                height = shaped.Height;
            }

            var gap = Math.Min(width, height) * (Math.Clamp(settings.GridGap, 0f, 25f) / 100f);
            var cell = GridComposer.CellSize(cells, width, height, gap);
            var frames = new List<SKBitmap>(cells);

            try
            {
                for (var i = 0; i < cells; i++)
                {
                    var frame = FrameDecoder.DecodeToCover(paths[(offset + i) % paths.Count], cell.Width, cell.Height);
                    if (frame != null)
                    {
                        frames.Add(frame);
                    }
                }

                return GridComposer.Compose(frames, width, height, gap);
            }
            finally
            {
                foreach (var frame in frames)
                {
                    frame.Dispose();
                }
            }
        }

        // PrepareFrame
        // Decodes a pooled frame, crops it, and brightens it. Pooled frames are kept raw so each
        // consumer can apply its own crop; the pool file itself is never modified.
        private SKBitmap? PrepareFrame(string path, PosterSettings settings)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            using var bitmap = SKBitmap.Decode(path);
            if (bitmap == null)
            {
                _logger.LogWarning("Failed to decode pooled frame {Path}", path);
                return null;
            }

            var canvas = _croppingService.CropPoster(bitmap, settings);

            // CropPoster hands back the source untouched when nothing needed cropping; the source
            // is disposed with the using above, so take a copy in that case.
            if (ReferenceEquals(canvas, bitmap))
            {
                canvas = bitmap.Copy();
            }

            if (settings.BrightenHDR > 0)
            {
                _brightnessService.BrightenBitmap(canvas, settings.BrightenHDR);
            }

            return canvas;
        }

        // LoadSeriesBackdropCanvas
        // Loads the series backdrop image and crops it to the render's settings. Returns null when no
        // backdrop is available or it cannot be decoded.
        private SKBitmap? LoadSeriesBackdropCanvas(VideoMetadata videoMeta, PosterSettings settings)
        {
            var backdropPath = videoMeta.SeriesBackdropFilePath;
            if (string.IsNullOrEmpty(backdropPath) || !File.Exists(backdropPath))
            {
                return null;
            }

            using var bitmap = SKBitmap.Decode(backdropPath);
            if (bitmap == null)
            {
                _logger.LogWarning("Failed to decode series backdrop: {BackdropPath}", backdropPath);
                return null;
            }

            var cropped = _croppingService.CropPoster(bitmap, settings);
            var canvas = ReferenceEquals(cropped, bitmap) ? bitmap.Copy() : cropped;

            videoMeta.VideoWidth = canvas.Width;
            videoMeta.VideoHeight = canvas.Height;

            return canvas;
        }

        // CreateFallbackCanvas
        // A transparent canvas in the render's shape: the video's size for landscape, a 2:3
        // portrait of the same height for portrait, and a square of that height for square.
        private SKBitmap CreateFallbackCanvas(VideoMetadata videoMeta, ArtworkShape shape)
        {
            var height = videoMeta.VideoHeight > 0 ? videoMeta.VideoHeight : DefaultHeight;
            var width = shape switch
            {
                ArtworkShape.Portrait => height * 2 / 3,
                ArtworkShape.Square => height,
                _ => videoMeta.VideoWidth > 0 ? videoMeta.VideoWidth : DefaultWidth
            };

            _logger.LogDebug("Creating fallback canvas {Width}x{Height}", width, height);
            var bitmap = new SKBitmap(width, height, SKColorType.Rgba8888, SKAlphaType.Premul);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.Transparent);
            return bitmap;
        }
    }
}
