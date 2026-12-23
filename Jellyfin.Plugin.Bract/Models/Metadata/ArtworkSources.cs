using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Controller.Playlists;
using MediaBrowser.Model.Entities;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    /// <summary>
    /// Finds the episodes whose video can supply frames for an item's artwork.
    /// </summary>
    public static class ArtworkSources
    {
        /// <summary>The default for <see cref="FrameExtractionSettings.VideosPerParent"/>: 0, every video.</summary>
        public const int DefaultVideosPerParent = 0;

        /// <summary>The highest <see cref="FrameExtractionSettings.VideosPerParent"/> accepted.</summary>
        public const int MaxVideosPerParent = 2000;

        // Files checked on disk for each video kept, so a partly offline parent still fills its sample.
        internal const int ChecksPerVideo = 10;
        private const int MaxCachedContentTypes = 5000;

        // The most posters read from one group, far above what a canvas holds, so a very long
        // playlist does not check thousands of files on disk.
        internal const int MaxMemberPosters = 200;

        private static readonly ConcurrentDictionary<Guid, CollectionType?> ContentTypes = new();

        // The videos last found for each parent. The lifetime is short, so a file that arrives or goes is only missed
        // until the answer lapses, and a video that has gone simply yields no frames.
        private static readonly ExpiringMap<(Guid Id, int VideosPerParent), IReadOnlyList<Video>> Recent = new(64, TimeSpan.FromSeconds(60));

        // GetPlayableSources
        // The videos with a readable media file that belong to an item: the video itself, a
        // season's episodes, a series' episodes, or the videos a collection, folder, or playlist
        // holds. Specials are left out of a series' or group's pool whenever regular episodes exist,
        // since they are often recaps or extras. With Videos per parent above 0, a parent keeps at most
        // that many, spread across all of it, and checks at most ChecksPerVideo files on disk for
        // each one kept. A season or series keeps its sample in broadcast order. At 0 every video is used.
        //
        // A parent's answer is remembered for a short while. Jellyfin asks for each image type on
        // its own, and each of those builds the item afresh, so a series filling four types would
        // otherwise walk its episodes and check their files on disk four times over.
        public static IReadOnlyList<Video> GetPlayableSources(BaseItem item, int videosPerParent = DefaultVideosPerParent)
        {
            ArgumentNullException.ThrowIfNull(item);

            if (item is not Folder || item.Id == Guid.Empty)
            {
                return FindPlayableSources(item, videosPerParent);
            }

            if (Recent.TryGet((item.Id, videosPerParent), out var remembered))
            {
                return remembered;
            }

            // A parent with none is not remembered, so one whose files have only just appeared is looked at again.
            var sources = FindPlayableSources(item, videosPerParent);
            if (sources.Count > 0)
            {
                Recent.Set((item.Id, videosPerParent), sources);
            }

            return sources;
        }

        // FindPlayableSources
        // The same, found afresh.
        internal static IReadOnlyList<Video> FindPlayableSources(BaseItem item, int videosPerParent)
        {
            ArgumentNullException.ThrowIfNull(item);

            var kind = KindOf(item);
            IEnumerable<Video> videos = kind switch
            {
                ArtworkItemKind.Season => SeasonEpisodes((Season)item),
                ArtworkItemKind.Series => SafeRecursiveChildren((Series)item),
                ArtworkItemKind.Collection => LinkedVideos((BoxSet)item),
                ArtworkItemKind.Playlist => LinkedVideos((Playlist)item).DistinctBy(video => video.Id == Guid.Empty ? (object)video : video.Id),
                ArtworkItemKind.Folder => GroupVideos((Folder)item),
                null => Array.Empty<Video>(),
                _ => new[] { (Video)item }
            };

            return Choose(kind, videos, videosPerParent);
        }

        // Choose
        // Picks the readable videos an item of this kind keeps from its candidates.
        internal static IReadOnlyList<Video> Choose(ArtworkItemKind? kind, IEnumerable<Video> videos, int videosPerParent)
        {
            var present = videos.Where(v => !v.IsVirtualItem && !string.IsNullOrEmpty(v.Path));

            // A playlist is in the order someone put it in, and every video in it was chosen, so it
            // is neither sorted nor cleared of specials.
            var ordered = kind is ArtworkItemKind.Playlist;
            var candidates = ordered
                ? present.ToList()
                : present.OrderBy(v => v.ParentIndexNumber ?? 0).ThenBy(v => v.IndexNumber ?? 0).ToList();

            var limit = Math.Min(videosPerParent, MaxVideosPerParent);
            List<Video> playable;
            if (limit <= 0 || (kind?.IsGroup() != true && kind is not (ArtworkItemKind.Season or ArtworkItemKind.Series)))
            {
                playable = candidates.Where(v => File.Exists(v.Path)).ToList();
            }
            else if (kind?.IsGroup() == true)
            {
                playable = Sample(candidates, limit).ToList();
            }
            else
            {
                var kept = new HashSet<Video>(Sample(candidates, limit), ReferenceEqualityComparer.Instance);
                playable = candidates.Where(kept.Contains).ToList();
            }

            if (!ordered
                && (kind is ArtworkItemKind.Series || kind?.IsGroup() == true)
                && playable.Any(v => (v.ParentIndexNumber ?? 1) > 0))
            {
                playable = playable.Where(v => (v.ParentIndexNumber ?? 1) > 0).ToList();
            }

            return playable;
        }

        // Sample
        // Up to limit readable videos, spread evenly across the candidates.
        private static IEnumerable<Video> Sample(IReadOnlyList<Video> candidates, int limit)
            => SpreadOrder(candidates, limit).Take(limit * ChecksPerVideo).Where(v => File.Exists(v.Path)).Take(limit);

        // MARK: KindOf
        public static ArtworkItemKind? KindOf(BaseItem item) => item switch
        {
            Episode => ArtworkItemKind.Episode,
            Season => ArtworkItemKind.Season,
            Series => ArtworkItemKind.Series,
            Movie => ArtworkItemKind.Movie,
            Video => ArtworkItemKind.Video,
            BoxSet => ArtworkItemKind.Collection,
            Playlist playlist => playlist.MediaType == MediaType.Audio ? null : ArtworkItemKind.Playlist,
            Folder folder when IsPlainFolder(folder) && CanHoldVideo(ContentTypeOf(folder)) => ArtworkItemKind.Folder,
            _ => null
        };

        // MARK: CanHoldVideo
        internal static bool CanHoldVideo(CollectionType? type) => type is not (
            CollectionType.music
            or CollectionType.books
            or CollectionType.photos
            or CollectionType.livetv
            or CollectionType.playlists);

        // MARK: ContentTypeOf
        private static CollectionType? ContentTypeOf(Folder folder)
        {
            if (folder.Id != Guid.Empty && ContentTypes.TryGetValue(folder.Id, out var cached))
            {
                return cached;
            }

            CollectionType? type;
            try
            {
                type = BaseItem.LibraryManager?.GetContentType(folder);
            }
            catch (Exception)
            {
                return null;
            }

            if (folder.Id != Guid.Empty)
            {
                if (ContentTypes.Count >= MaxCachedContentTypes)
                {
                    ContentTypes.Clear();
                }

                ContentTypes[folder.Id] = type;
            }

            return type;
        }

        // MARK: SpreadOrder
        internal static IEnumerable<T> SpreadOrder<T>(IReadOnlyList<T> items, int perPass)
        {
            var stride = Math.Max(1, (int)Math.Ceiling(items.Count / (double)Math.Max(1, perPass)));
            for (var offset = 0; offset < stride; offset++)
            {
                for (var i = offset; i < items.Count; i += stride)
                {
                    yield return items[i];
                }
            }
        }

        // MARK: GroupVideos
        private static IEnumerable<Video> GroupVideos(Folder folder)
        {
            try
            {
                return folder.GetRecursiveChildren()
                    .SelectMany(child => child switch
                    {
                        Video video => new[] { video },
                        BoxSet boxSet => LinkedVideos(boxSet),
                        _ => Array.Empty<Video>()
                    })
                    .ToList();
            }
            catch (InvalidOperationException)
            {
                return Array.Empty<Video>();
            }
        }

        // MARK: IsPlainFolder
        public static bool IsPlainFolder(Folder folder) => folder?.GetType() == typeof(Folder);

        // LinkedVideos
        // The videos a collection or a playlist links to, in its own order.
        private static IEnumerable<Video> LinkedVideos(Folder group)
        {
            try
            {
                return group.GetLinkedChildren()
                    .SelectMany(child => child switch
                    {
                        Video video => new[] { video },
                        Folder folder => SafeRecursiveChildren(folder),
                        _ => Array.Empty<Video>()
                    })
                    .ToList();
            }
            catch (InvalidOperationException)
            {
                return Array.Empty<Video>();
            }
        }

        /// <summary>
        /// Finds the items a group holds that can carry artwork of their own: what a collection or a
        /// playlist links to, or the films, series, and videos beneath a folder.
        /// </summary>
        /// <param name="group">The collection, folder, or playlist.</param>
        /// <returns>The items, in the group's own order, each once.</returns>
        public static IReadOnlyList<BaseItem> MembersOf(Folder group)
        {
            ArgumentNullException.ThrowIfNull(group);

            try
            {
                var members = group is BoxSet or Playlist ? group.GetLinkedChildren() : FolderMembers(group);
                return members
                    .Where(member => !member.IsVirtualItem && member is Video or Series or Season or BoxSet)
                    .DistinctBy(member => member.Id == Guid.Empty ? (object)member : member.Id)
                    .ToList();
            }
            catch (InvalidOperationException)
            {
                return [];
            }
        }

        // FolderMembers
        // The items beneath a plain folder, looking through the plain folders inside it but not
        // into a series or a collection, which count as one item each.
        private static IEnumerable<BaseItem> FolderMembers(Folder folder)
            => (folder.Children ?? []).SelectMany(child => child is Folder inner && IsPlainFolder(inner) ? FolderMembers(inner) : [child]);

        /// <summary>
        /// Finds the posters of the items a group holds. An episode gives its series' poster, since
        /// its own primary image is a landscape still, so a playlist of one show has one poster.
        /// </summary>
        /// <param name="item">The collection, folder, or playlist.</param>
        /// <returns>The posters on disk, in the group's own order, each once. Empty for any other kind.</returns>
        public static IReadOnlyList<ItemImageInfo> GetMemberPosters(BaseItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            if (item is not Folder group || KindOf(item)?.IsGroup() != true)
            {
                return [];
            }

            return MembersOf(group)
                .Select(PosterOf)
                .OfType<ItemImageInfo>()
                .DistinctBy(image => image.Path, StringComparer.Ordinal)
                .Take(MaxMemberPosters)
                .ToList();
        }

        // PosterOf
        // The poster standing for one item, or null when none is on disk.
        private static ItemImageInfo? PosterOf(BaseItem member)
        {
            var owners = member switch
            {
                Episode episode => new BaseItem?[] { episode.Series, episode.Season },
                Season season => new BaseItem?[] { season, season.Series },
                _ => new BaseItem?[] { member }
            };

            return owners
                .OfType<BaseItem>()
                .SelectMany(owner => owner.GetImages(ImageType.Primary))
                .FirstOrDefault(image => image.IsLocalFile && File.Exists(image.Path));
        }

        // SeasonEpisodes
        // A season's own children come back empty in some libraries even when its episodes are on
        // disk and extract perfectly well on their own, which left every season poster falling back
        // to the series backdrop. So the season asks its series for the episodes and keeps the ones
        // that are its own, and only uses its own children when they are actually there.
        private static IEnumerable<Video> SeasonEpisodes(Season season)
        {
            var own = SafeChildren(season).ToList();
            if (own.Count > 0)
            {
                return own;
            }

            var series = season.Series;
            if (series == null)
            {
                return Array.Empty<Video>();
            }

            return SafeRecursiveChildren(series).Where(video => BelongsTo(video, season));
        }

        // BelongsTo
        // Matches on the season's identity where the episode carries it, and on the season number
        // otherwise, so an episode that was never linked to a season row is still placed.
        internal static bool BelongsTo(Video video, Season season)
        {
            if (video is not Episode episode)
            {
                return false;
            }

            if (episode.SeasonId != Guid.Empty)
            {
                return episode.SeasonId == season.Id;
            }

            return season.IndexNumber.HasValue && episode.ParentIndexNumber == season.IndexNumber;
        }

        private static IEnumerable<Video> SafeChildren(Folder folder)
        {
            try
            {
                return folder.Children?.OfType<Video>().ToList() ?? new List<Video>();
            }
            catch (InvalidOperationException)
            {
                return Array.Empty<Video>();
            }
        }

        private static IEnumerable<Video> SafeRecursiveChildren(Folder folder)
        {
            try
            {
                return folder.GetRecursiveChildren()?.OfType<Video>().ToList() ?? new List<Video>();
            }
            catch (InvalidOperationException)
            {
                return Array.Empty<Episode>();
            }
        }
    }
}
