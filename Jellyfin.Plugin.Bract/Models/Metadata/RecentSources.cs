using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using MediaBrowser.Controller.Entities;

namespace Jellyfin.Plugin.Bract.Models
{
    /// <summary>
    /// Remembers the videos last found for a parent item, for as long as one refresh or one Edit
    /// Images request takes to ask for all of its image types.
    /// </summary>
    /// <remarks>
    /// The lifetime is short on purpose. A file that arrives or goes while an answer is held is
    /// only missed until the answer lapses, and a video that has gone simply yields no frames.
    /// </remarks>
    internal sealed class RecentSources
    {
        /// <summary>How long an answer is reused.</summary>
        internal static readonly TimeSpan Lifetime = TimeSpan.FromSeconds(60);

        /// <summary>The most parents remembered at once.</summary>
        internal const int MaxItems = 64;

        private readonly ConcurrentDictionary<(Guid Id, int VideosPerParent), Entry> _entries = new();
        private readonly TimeProvider _time;

        public RecentSources(TimeProvider? timeProvider = null)
        {
            _time = timeProvider ?? TimeProvider.System;
        }

        /// <summary>
        /// Returns the videos remembered for a parent under the same Videos per parent setting,
        /// when they were found recently enough.
        /// </summary>
        public bool TryGet(Guid id, int videosPerParent, out IReadOnlyList<Video> sources)
        {
            if (_entries.TryGetValue((id, videosPerParent), out var entry)
                && _time.GetUtcNow() - entry.Found <= Lifetime)
            {
                sources = entry.Sources;
                return true;
            }

            sources = Array.Empty<Video>();
            return false;
        }

        /// <summary>
        /// Remembers the videos found for a parent. A parent with none is not remembered, so one
        /// whose files have only just appeared is looked at again on the next request.
        /// </summary>
        public void Set(Guid id, int videosPerParent, IReadOnlyList<Video> sources)
        {
            ArgumentNullException.ThrowIfNull(sources);

            if (sources.Count == 0)
            {
                return;
            }

            var now = _time.GetUtcNow();
            _entries[(id, videosPerParent)] = new Entry(sources, now);

            foreach (var pair in _entries)
            {
                if (now - pair.Value.Found > Lifetime)
                {
                    _entries.TryRemove(pair.Key, out _);
                }
            }

            var overflow = _entries.Count - MaxItems;
            if (overflow <= 0)
            {
                return;
            }

            foreach (var key in _entries.OrderBy(p => p.Value.Found).Take(overflow).Select(p => p.Key).ToArray())
            {
                _entries.TryRemove(key, out _);
            }
        }

        private sealed record Entry(IReadOnlyList<Video> Sources, DateTimeOffset Found);
    }
}
