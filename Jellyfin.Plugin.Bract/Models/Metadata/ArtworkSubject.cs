using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Jellyfin.Plugin.Bract.Utilities;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.Movies;
using MediaBrowser.Controller.Entities.TV;
using MediaBrowser.Model.Entities;

namespace Jellyfin.Plugin.Bract.Models
{
    /// <summary>
    /// Everything a poster style needs to know about the item it is drawing, whatever kind of item it is.
    /// </summary>
    /// <remarks>
    /// Styles never ask whether they are drawing an episode. They draw a <see cref="Primary"/> line, a
    /// <see cref="Secondary"/> one, a <see cref="SecondaryShort"/> code, and a <see cref="FeaturedNumber"/>,
    /// and this class decides what those mean for an episode, a season, a series, or a film.
    /// Supporting a new item kind means teaching this class, not every style.
    /// </remarks>
    public partial class ArtworkSubject
    {
        // "Season 2", "season 02", or a bare number: a name that only repeats the season number.
        [GeneratedRegex(@"^(season\s*)?0*\d+$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
        private static partial Regex GenericSeasonName();

        private readonly object _sourcesLock = new();

        // The videos frames can be taken from, found at most once per subject. A season or series
        // finds them while it is built, for its first episode; anything else only when a render
        // first has to extract. A parent's are shared between subjects built moments apart.
        private IReadOnlyList<Video>? _playableSources;
        private int _videosPerParent = ArtworkSources.DefaultVideosPerParent;

        // The posters of the items a group holds, and what it holds in all, each found only when a
        // design first asks for it.
        private IReadOnlyList<ItemImageInfo>? _memberPosters;
        private Lazy<GroupSummary>? _summary;

        public ArtworkSubject()
        {
            VideoMetadata = new VideoMetadata();
        }

        public ArtworkSubject(VideoMetadata videoMetadata)
        {
            VideoMetadata = videoMetadata;
        }

        public ArtworkItemKind Kind { get; set; } = ArtworkItemKind.Episode;

        public Guid ItemId { get; set; }

        public Guid SeriesId { get; set; }

        public string? SeriesName { get; set; }

        public string? OriginalTitle { get; set; }

        public string? SortTitle { get; set; }

        public string? FolderName { get; set; }

        public int? ProductionYear { get; set; }

        public string? SeasonName { get; set; }

        public int? SeasonNumber { get; set; }

        /// <summary>Gets or sets the number of numbered seasons in the series, when known.</summary>
        public int? SeasonCount { get; set; }

        public string? EpisodeName { get; set; }

        public int? EpisodeNumberStart { get; set; }

        public int? EpisodeNumberEnd { get; set; }

        /// <summary>Gets or sets the number of episodes in the season, when known.</summary>
        public int? SeasonEpisodeCount { get; set; }

        /// <summary>Gets or sets how long a film or a standalone video runs, when known.</summary>
        public long? RuntimeTicks { get; set; }

        /// <summary>Gets or sets the item's first genre, when it has one.</summary>
        public string? Genre { get; set; }

        /// <summary>Gets or sets the year a series ended, when known.</summary>
        public int? EndYear { get; set; }

        /// <summary>Gets or sets a value indicating whether a series is still running.</summary>
        public bool IsContinuing { get; set; }

        /// <summary>Gets or sets the language subtitles are worded in, or <c>null</c> for US English.</summary>
        public string? Language { get; set; }

        /// <summary>Gets or sets what a collection, a folder, or a playlist holds, or <c>null</c> for any other kind.</summary>
        [JsonIgnore]
        public GroupSummary? Summary
        {
            get => _summary?.Value;
            set => _summary = value == null ? null : new Lazy<GroupSummary>(value);
        }

        /// <summary>Gets or sets what a film shows as its subtitle, set from the design at render time.</summary>
        [JsonIgnore]
        public MovieSubtitle MovieSubtitle { get; set; } = MovieSubtitle.Year;

        /// <summary>Gets or sets what a series shows as its subtitle, set from the design at render time.</summary>
        [JsonIgnore]
        public SeriesSubtitle SeriesSubtitle { get; set; } = SeriesSubtitle.None;

        /// <summary>Gets or sets what a group shows as its subtitle, set from the design at render time.</summary>
        [JsonIgnore]
        public GroupSubtitle GroupSubtitle { get; set; } = GroupSubtitle.None;

        public VideoMetadata VideoMetadata { get; set; }

        /// <summary>
        /// Returns the videos the item's frames can be taken from, finding them the first time they
        /// are asked for and reusing them for the rest of the render.
        /// </summary>
        /// <param name="item">The item this subject was built from.</param>
        public IReadOnlyList<Video> GetPlayableSources(BaseItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            lock (_sourcesLock)
            {
                return _playableSources ??= ArtworkSources.GetPlayableSources(item, _videosPerParent);
            }
        }

        /// <summary>
        /// Returns the posters of the items a collection, a folder, or a playlist holds, finding them
        /// the first time they are asked for. Any other kind has none.
        /// </summary>
        /// <param name="item">The item this subject was built from.</param>
        /// <returns>The posters, in the group's own order.</returns>
        public IReadOnlyList<ItemImageInfo> GetMemberPosters(BaseItem item)
        {
            ArgumentNullException.ThrowIfNull(item);

            lock (_sourcesLock)
            {
                return _memberPosters ??= ArtworkSources.GetMemberPosters(item);
            }
        }

        /// <summary>
        /// Gets the primary line: an episode's name, a series' name, and a season's own name when
        /// it has one. An item with no name of its own is headlined by its subtitle instead, so the
        /// one thing it has to say is said once, in the larger type.
        /// </summary>
        public string? Primary => OwnName ?? (Promoted ? SecondaryText : null);

        /// <summary>
        /// Gets the secondary line: an episode's season and episode, a season's number, or what the
        /// design shows for a film, a series, or a group. Empty
        /// once it has been promoted to the primary line, so it is never drawn twice.
        /// </summary>
        public string Secondary => Promoted ? string.Empty : SecondaryText;

        /// <summary>
        /// Gets or sets a value indicating whether the design draws a primary line at all. Set at
        /// render time, since it depends on the design rather than the item: a design showing only
        /// the subtitle keeps it as the subtitle, with nothing to promote it to.
        /// </summary>
        [JsonIgnore]
        public bool PrimaryShown { get; set; } = true;

        // The item's own name, before anything is promoted into its place.
        private string? OwnName => Kind switch
        {
            ArtworkItemKind.Episode => EpisodeName,
            ArtworkItemKind.Season => HasCustomSeasonName ? SeasonName : null,
            _ => SeriesName
        };

        // The secondary text this item would carry.
        private string SecondaryText => Kind switch
        {
            ArtworkItemKind.Episode => EpisodeCodeUtils.FormatFullText(SeasonNumber ?? 0, EpisodeNumberStart ?? 0, true, true),
            ArtworkItemKind.Season => SeasonLabel,
            _ => ChosenText
        };

        // What the design picked for a film, a series, or a group. The text is short already, so it
        // has no shorter form.
        private string ChosenText => Kind switch
        {
            ArtworkItemKind.Movie or ArtworkItemKind.Video => MovieSubtitle switch
            {
                MovieSubtitle.Year => SubtitleText.Year(ProductionYear),
                MovieSubtitle.Runtime => SubtitleText.Runtime(RuntimeTicks, Language),
                MovieSubtitle.Genre => SubtitleText.Genre(Genre, Language),
                _ => string.Empty
            },
            ArtworkItemKind.Series => SeriesSubtitle switch
            {
                SeriesSubtitle.Year => SubtitleText.Year(ProductionYear),
                SeriesSubtitle.Years => SubtitleText.Years(ProductionYear, EndYear, IsContinuing),
                SeriesSubtitle.SeasonCount => SubtitleText.Seasons(SeasonCount, Language),
                SeriesSubtitle.Genre => SubtitleText.Genre(Genre, Language),
                _ => string.Empty
            },
            _ => GroupSubtitle switch
            {
                GroupSubtitle.ItemCount when Summary is { } summary => SubtitleText.Items(summary, Language),
                GroupSubtitle.Years => SubtitleText.Years(Summary?.FirstYear, Summary?.LastYear),
                GroupSubtitle.Genre => SubtitleText.Genre(Summary?.Genre, Language),
                _ => string.Empty
            }
        };

        // An item with nothing of its own promotes its subtitle, provided the design has a primary
        // line to promote it into.
        private bool Promoted => PrimaryShown && string.IsNullOrWhiteSpace(OwnName) && SecondaryText.Length > 0;

        /// <summary>
        /// Gets a value indicating whether the season carries a name of its own rather than a
        /// numbered one, such as "The Crown Jewels" instead of "Season 2".
        /// </summary>
        public bool HasCustomSeasonName
        {
            get
            {
                if (string.IsNullOrWhiteSpace(SeasonName))
                {
                    return false;
                }

                var name = SeasonName.Trim();
                return !GenericSeasonName().IsMatch(name);
            }
        }

        /// <summary>
        /// Gets the number a numeric style features: the episode number, or the season number.
        /// A series has none.
        /// </summary>
        public int? FeaturedNumber => Kind switch
        {
            ArtworkItemKind.Episode => EpisodeNumberStart,
            ArtworkItemKind.Season => SeasonNumber,
            _ => null
        };

        /// <summary>
        /// Gets the compact code: S01E05 for an episode, S01 for a season. Any other kind gives the
        /// same text as <see cref="Secondary"/>.
        /// </summary>
        public string SecondaryShort => Promoted ? string.Empty : Kind switch
        {
            ArtworkItemKind.Episode => EpisodeCodeUtils.FormatEpisodeCode(SeasonNumber ?? 0, EpisodeNumberStart ?? 0),
            ArtworkItemKind.Season => SeasonNumber.HasValue ? EpisodeCodeUtils.FormatSeasonCode(SeasonNumber.Value) : string.Empty,
            _ => ChosenText
        };

        /// <summary>
        /// Gets the numbers joined by a bullet in the compact number line, such as 12 • 7. Only an
        /// episode has more than one; other kinds draw <see cref="Secondary"/> instead.
        /// </summary>
        public IReadOnlyList<int> SecondaryParts => Kind == ArtworkItemKind.Episode
            ? new[] { SeasonNumber ?? 0, EpisodeNumberStart ?? 0 }
            : Array.Empty<int>();

        /// <summary>Gets the position along a progress bar: the episode within its season, or the season within its series.</summary>
        public int? ProgressPosition => FeaturedNumber;

        /// <summary>Gets the length of the progress bar, when known.</summary>
        public int? ProgressTotal => Kind switch
        {
            ArtworkItemKind.Episode => SeasonEpisodeCount,
            ArtworkItemKind.Season => SeasonCount,
            _ => null
        };

        /// <summary>Gets the text describing <see cref="ProgressPosition"/>, such as 7 OF 10.</summary>
        public string ProgressText
        {
            get
            {
                var position = ProgressPosition;
                var total = ProgressTotal;

                if (position.HasValue && total.HasValue)
                {
                    return string.Format(CultureInfo.InvariantCulture, "{0} OF {1}", position.Value, total.Value);
                }

                return Kind switch
                {
                    ArtworkItemKind.Episode when position.HasValue => string.Format(CultureInfo.InvariantCulture, "EPISODE {0}", position.Value),
                    ArtworkItemKind.Season when position.HasValue => string.Format(CultureInfo.InvariantCulture, "SEASON {0}", position.Value),
                    _ => Secondary
                };
            }
        }

        // A season's subtitle is always its number, so a named season shows its name as the
        // headline and its number beneath, rather than the name twice.
        private string SeasonLabel
        {
            get
            {
                if (SeasonNumber.HasValue)
                {
                    return string.Format(CultureInfo.InvariantCulture, "SEASON {0}", SeasonNumber.Value);
                }

                return string.IsNullOrWhiteSpace(SeasonName) ? string.Empty : SeasonName.ToUpperInvariant();
            }
        }

        /// <summary>
        /// Gets a value indicating whether a cutout style punches out the title itself. A series has
        /// no code or number, so its name becomes the cutout and is not drawn a second time.
        /// </summary>
        public bool CutoutIsPrimary => Kind is ArtworkItemKind.Series || Kind.IsStandalone() || Kind.IsGroup() || Promoted;

        /// <summary>
        /// Returns the text a cutout style punches out: the featured number spelled out when the
        /// design asks for that and the item has one, otherwise the item's own line, and otherwise
        /// the <see cref="SecondaryShort"/> code. The spelled-out number comes first, since an item named after
        /// nothing but its number is exactly where a numeral belongs.
        /// </summary>
        public string CutoutText(CutoutType type)
        {
            if (type == CutoutType.Text && FeaturedNumber.HasValue)
            {
                return EpisodeCodeUtils.FormatEpisodeText(CutoutType.Text, 0, FeaturedNumber.Value);
            }

            if (CutoutIsPrimary)
            {
                return (Primary ?? string.Empty).ToUpperInvariant();
            }

            return SecondaryShort;
        }

        // FromItem
        // Builds the subject for any supported library item, whose frames come from at most
        // videosPerParent of its videos, or from every one at 0.
        public static ArtworkSubject FromItem(BaseItem item, int videosPerParent = ArtworkSources.DefaultVideosPerParent)
        {
            ArgumentNullException.ThrowIfNull(item);

            var kind = ArtworkSources.KindOf(item);
            var subject = kind switch
            {
                ArtworkItemKind.Episode => FromEpisode((Episode)item),
                ArtworkItemKind.Season => FromSeason((Season)item, videosPerParent),
                ArtworkItemKind.Series => FromSeries((Series)item, videosPerParent),
                ArtworkItemKind.Movie => FromMovie((Movie)item),
                ArtworkItemKind.Video => FromStandalone((Video)item, ArtworkItemKind.Video),
                { } group when group.IsGroup() => FromGroup((Folder)item, group),
                _ => throw new ArgumentException("Artwork can only be generated for series, seasons, episodes, videos, and the collections, folders, and playlists that can hold video.", nameof(item))
            };

            subject._videosPerParent = videosPerParent;
            subject.Language = LanguageOf(item);
            return subject;
        }

        // LanguageOf
        // The language the item's metadata is in: its own, its library's, or the server's.
        private static string? LanguageOf(BaseItem item)
            => BaseItem.LibraryManager == null ? item.PreferredMetadataLanguage : item.GetPreferredMetadataLanguage();

        // FolderNameOf
        // The name of the folder a file sits in, which a logo can use as its text source.
        private static string? FolderNameOf(string? path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            var directory = Path.GetDirectoryName(path);
            return string.IsNullOrEmpty(directory)
                ? null
                : Path.GetFileName(directory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        }

        // FromMovie
        // Builds the subject for a film.
        public static ArtworkSubject FromMovie(Movie movie)
            => FromStandalone(movie, ArtworkItemKind.Movie);

        // FromStandalone
        // Builds the subject for a video that is its own work rather than part of a series: a film,
        // a music video, a home video. Its own file is the video source, and its title is carried in
        // SeriesName, the field every design and every logo already reads as "the name of the work",
        // so none of them needs a parallel one.
        public static ArtworkSubject FromStandalone(Video video, ArtworkItemKind kind)
        {
            ArgumentNullException.ThrowIfNull(video);

            return new ArtworkSubject(VideoMetadata.Create(video, null, video))
            {
                Kind = kind,
                ItemId = video.Id,
                SeriesName = video.Name,
                OriginalTitle = video.OriginalTitle,
                SortTitle = video.SortName,
                FolderName = FolderNameOf(video.Path),
                ProductionYear = video.ProductionYear,
                RuntimeTicks = video.RunTimeTicks,
                Genre = GroupSummary.FirstGenre(video)
            };
        }

        // MARK: FromGroup
        public static ArtworkSubject FromGroup(Folder folder, ArtworkItemKind kind)
        {
            ArgumentNullException.ThrowIfNull(folder);

            var path = folder.Path;

            return new ArtworkSubject(VideoMetadata.Create(folder, null, null))
            {
                Kind = kind,
                ItemId = folder.Id,
                SeriesName = folder.Name,
                OriginalTitle = folder.OriginalTitle,
                SortTitle = folder.SortName,
                FolderName = string.IsNullOrEmpty(path) ? null : Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)),
                ProductionYear = folder.ProductionYear,
                _summary = new Lazy<GroupSummary>(() => GroupSummary.From(folder, ArtworkSources.MembersOf(folder)))
            };
        }

        // FromEpisode
        // Builds the subject for an episode.
        public static ArtworkSubject FromEpisode(Episode episode)
        {
            ArgumentNullException.ThrowIfNull(episode);

            var series = episode.Series;
            var season = episode.Season;

            var subject = new ArtworkSubject(VideoMetadata.Create(episode, series, episode))
            {
                Kind = ArtworkItemKind.Episode,
                ItemId = episode.Id,
                EpisodeName = episode.Name,
                EpisodeNumberStart = episode.IndexNumber,
                EpisodeNumberEnd = episode.IndexNumberEnd ?? episode.IndexNumber,
                SeasonNumber = GetSeasonNumber(episode),
                SeasonName = season?.Name ?? episode.SeasonName,
                SeasonEpisodeCount = CountEpisodes(season)
            };

            ApplySeries(subject, series, episode.SeriesName, episode.SeriesId);
            return subject;
        }

        // FromSeason
        // Builds the subject for a season. The video source is its first playable episode.
        public static ArtworkSubject FromSeason(Season season, int videosPerParent = ArtworkSources.DefaultVideosPerParent)
        {
            ArgumentNullException.ThrowIfNull(season);

            var series = season.Series;
            var sources = ArtworkSources.GetPlayableSources(season, videosPerParent);
            var source = sources.Count > 0 ? sources[0] : null;

            var subject = new ArtworkSubject(VideoMetadata.Create(season, series, source))
            {
                Kind = ArtworkItemKind.Season,
                ItemId = season.Id,
                SeasonNumber = season.IndexNumber,
                SeasonName = season.Name,
                SeasonEpisodeCount = CountEpisodes(season),
                _playableSources = sources
            };

            ApplySeries(subject, series, season.SeriesName, season.SeriesId);
            return subject;
        }

        // FromSeries
        // Builds the subject for a series. The video source is its first playable episode.
        public static ArtworkSubject FromSeries(Series series, int videosPerParent = ArtworkSources.DefaultVideosPerParent)
        {
            ArgumentNullException.ThrowIfNull(series);

            var sources = ArtworkSources.GetPlayableSources(series, videosPerParent);
            var source = sources.Count > 0 ? sources[0] : null;

            var subject = new ArtworkSubject(VideoMetadata.Create(series, series, source))
            {
                Kind = ArtworkItemKind.Series,
                ItemId = series.Id,
                _playableSources = sources
            };

            ApplySeries(subject, series, series.Name, series.Id);
            return subject;
        }

        // ApplySeries
        // Fills the series-level fields shared by every kind of subject.
        private static void ApplySeries(ArtworkSubject subject, Series? series, string? fallbackName, Guid fallbackId)
        {
            subject.SeriesId = series?.Id ?? fallbackId;
            subject.SeriesName = series?.Name ?? fallbackName;
            subject.OriginalTitle = series?.OriginalTitle;
            subject.SortTitle = series?.SortName;
            subject.ProductionYear = series?.ProductionYear;
            subject.SeasonCount = CountSeasons(series);
            subject.Genre = series == null ? null : GroupSummary.FirstGenre(series);
            subject.EndYear = series?.EndDate?.Year;
            subject.IsContinuing = series?.Status == SeriesStatus.Continuing;

            var path = series?.Path;
            if (!string.IsNullOrEmpty(path))
            {
                subject.FolderName = Path.GetFileName(path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            }
        }

        // CountEpisodes
        // Counts the non-virtual episodes in a season, or null when unknown.
        private static int? CountEpisodes(Season? season)
        {
            try
            {
                var count = season?.Children?.OfType<Episode>().Count(e => !e.IsVirtualItem) ?? 0;
                return count > 0 ? count : null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        // CountSeasons
        // Counts the numbered, non-virtual seasons of a series, or null when unknown. Specials are
        // not a season in the sense a "3 seasons" label means.
        private static int? CountSeasons(Series? series)
        {
            try
            {
                var count = series?.Children?.OfType<Season>().Count(s => !s.IsVirtualItem && (s.IndexNumber ?? 0) > 0) ?? 0;
                return count > 0 ? count : null;
            }
            catch (InvalidOperationException)
            {
                return null;
            }
        }

        // GetSeasonNumber
        // Retrieves the season number from the episode or its parent season.
        private static int? GetSeasonNumber(Episode episode)
        {
            if (episode.ParentIndexNumber.HasValue)
            {
                return episode.ParentIndexNumber.Value;
            }

            var season = episode.Season;
            if (season?.IndexNumber.HasValue == true)
            {
                return season.IndexNumber.Value;
            }

            return episode.AiredSeasonNumber;
        }
    }
}
