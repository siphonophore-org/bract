using System;
using System.Collections.Generic;
using System.Linq;
using Jellyfin.Data.Enums;
using MediaBrowser.Controller.Entities;
using MediaBrowser.Controller.Entities.TV;

namespace Jellyfin.Plugin.Bract.Models
{
    /// <summary>
    /// What a collection, a folder, or a playlist holds, as far as a subtitle can say it.
    /// </summary>
    /// <param name="Content">The kind every item shares, or <c>null</c> when they are mixed.</param>
    /// <param name="Count">How many items it holds.</param>
    /// <param name="FirstYear">The earliest year among them, when known.</param>
    /// <param name="LastYear">The latest year among them, when known.</param>
    /// <param name="Genre">The group's own first genre, or the one most of its items share.</param>
    public sealed record GroupSummary(BaseItemKind? Content, int Count, int? FirstYear, int? LastYear, string? Genre)
    {
        /// <summary>
        /// Sums up a group from the items it holds.
        /// </summary>
        /// <param name="group">The collection, folder, or playlist.</param>
        /// <param name="members">The items it holds.</param>
        /// <returns>The summary.</returns>
        public static GroupSummary From(BaseItem group, IReadOnlyList<BaseItem> members)
        {
            ArgumentNullException.ThrowIfNull(group);
            ArgumentNullException.ThrowIfNull(members);

            var kinds = members.Select(member => member.GetBaseItemKind()).Distinct().Take(2).ToList();
            var years = members
                .SelectMany(member => new[] { member.ProductionYear, (member as Series)?.EndDate?.Year })
                .Where(year => year > 0)
                .ToList();

            return new GroupSummary(
                kinds.Count == 1 ? kinds[0] : null,
                members.Count,
                years.Min(),
                years.Max(),
                FirstGenre(group) ?? SharedGenre(members));
        }

        // FirstGenre
        // The first genre an item is tagged with, or null when it has none.
        internal static string? FirstGenre(BaseItem item)
            => item.Genres?.FirstOrDefault(genre => !string.IsNullOrWhiteSpace(genre));

        // SharedGenre
        // The genre the most items carry, the first met when several tie.
        private static string? SharedGenre(IReadOnlyList<BaseItem> members)
            => members
                .SelectMany(member => (member.Genres ?? []).Distinct(StringComparer.OrdinalIgnoreCase))
                .Where(genre => !string.IsNullOrWhiteSpace(genre))
                .GroupBy(genre => genre, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(shared => shared.Count())
                .FirstOrDefault()?.Key;
    }
}
