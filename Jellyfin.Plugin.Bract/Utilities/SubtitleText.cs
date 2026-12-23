using System;
using System.Globalization;
using Jellyfin.Data.Enums;
using Jellyfin.Plugin.Bract.Models;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Utilities
{
    /// <summary>
    /// Words the facts a subtitle can show, in the language of the item's metadata.
    /// </summary>
    public static class SubtitleText
    {
        // Joins the two ends of a range of years.
        private const string YearDash = "\u2013";

        // Stolon's own string for a single item, since Jellyfin only words several.
        private const string OneItem = "Stolon.ItemsOne";

        /// <summary>
        /// A running time in hours and minutes, or an empty string when it is not known.
        /// </summary>
        /// <param name="ticks">The running time.</param>
        /// <param name="language">The language, or <c>null</c> for US English.</param>
        /// <returns>The text, such as 2h 5m.</returns>
        public static string Runtime(long? ticks, string? language)
        {
            var minutes = (int)Math.Round(TimeSpan.FromTicks(Math.Max(0, ticks ?? 0)).TotalMinutes);
            if (minutes == 0)
            {
                return string.Empty;
            }

            var (hours, rest) = Math.DivRem(minutes, 60);
            if (hours == 0)
            {
                return StolonTranslations.Format(TranslationKeys.ValueMinutes, language, rest);
            }

            return rest == 0
                ? StolonTranslations.Format(TranslationKeys.RuntimeHours, language, hours)
                : StolonTranslations.Format(TranslationKeys.RuntimeHoursMinutes, language, hours, rest);
        }

        /// <summary>
        /// One year.
        /// </summary>
        /// <param name="year">The year, when known.</param>
        /// <returns>The year, or an empty string.</returns>
        public static string Year(int? year) => year?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

        /// <summary>
        /// A range of years, or one year when both ends are the same or only one is known.
        /// </summary>
        /// <param name="first">The first year.</param>
        /// <param name="last">The last year.</param>
        /// <param name="continuing">Whether the range is still open, which leaves its end blank.</param>
        /// <returns>The text, such as 2008–2013, or 2019– while it continues.</returns>
        public static string Years(int? first, int? last, bool continuing = false)
        {
            if (first == null)
            {
                return Year(last);
            }

            if (continuing)
            {
                return Year(first) + YearDash;
            }

            return last == null || last <= first ? Year(first) : Year(first) + YearDash + Year(last);
        }

        /// <summary>
        /// A genre in capitals, the way every worded subtitle is drawn.
        /// </summary>
        /// <param name="genre">The genre, when known.</param>
        /// <param name="language">The language, or <c>null</c> for US English.</param>
        /// <returns>The text, or an empty string.</returns>
        public static string Genre(string? genre, string? language)
            => string.IsNullOrWhiteSpace(genre) ? string.Empty : Capitals(genre.Trim(), language);

        /// <summary>
        /// A number of seasons.
        /// </summary>
        /// <param name="count">How many, when known.</param>
        /// <param name="language">The language, or <c>null</c> for US English.</param>
        /// <returns>The text, such as 3 SEASONS, or an empty string.</returns>
        public static string Seasons(int? count, string? language)
            => Counted(count ?? 0, TranslationKeys.ValueOneSeason, TranslationKeys.ValueSeasonCount, language);

        /// <summary>
        /// How many items a group holds, named by their kind when they share one.
        /// </summary>
        /// <param name="summary">What the group holds.</param>
        /// <param name="language">The language, or <c>null</c> for US English.</param>
        /// <returns>The text, such as 12 MOVIES, or an empty string for an empty group.</returns>
        public static string Items(GroupSummary summary, string? language)
        {
            ArgumentNullException.ThrowIfNull(summary);

            var (one, many) = summary.Content switch
            {
                BaseItemKind.Movie => (TranslationKeys.ValueOneMovie, TranslationKeys.ValueMovieCount),
                BaseItemKind.Series => (TranslationKeys.ValueOneSeries, TranslationKeys.ValueSeriesCount),
                BaseItemKind.Season => (TranslationKeys.ValueOneSeason, TranslationKeys.ValueSeasonCount),
                BaseItemKind.Episode => (TranslationKeys.ValueOneEpisode, TranslationKeys.ValueEpisodeCount),
                BaseItemKind.MusicVideo => (TranslationKeys.ValueOneMusicVideo, TranslationKeys.ValueMusicVideoCount),
                _ => (OneItem, TranslationKeys.ItemCount)
            };

            return Counted(summary.Count, one, many, language);
        }

        // Counted
        // A count in capitals, worded for one or for many, or nothing at zero.
        private static string Counted(int count, string one, string many, string? language)
            => count <= 0 ? string.Empty : Capitals(StolonTranslations.Format(count == 1 ? one : many, language, count), language);

        // Capitals
        // The text in capitals by the rules of its language.
        private static string Capitals(string text, string? language)
        {
            try
            {
                var code = StolonTranslations.NormalizeLanguage(language);
                return text.ToUpper(code.Length == 0 ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(code));
            }
            catch (CultureNotFoundException)
            {
                return text.ToUpperInvariant();
            }
        }
    }
}
