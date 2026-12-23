using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    /// <summary>
    /// What a film or a standalone video shows as its subtitle.
    /// </summary>
    public enum MovieSubtitle
    {
        /// <summary>The year it came out, such as 2008.</summary>
        [Description(TranslationKeys.LabelYear)]
        Year,

        /// <summary>How long it runs, such as 2h 5m.</summary>
        [Description(TranslationKeys.Runtime)]
        Runtime,

        /// <summary>Its first genre.</summary>
        [Description(TranslationKeys.Genre)]
        Genre,

        /// <summary>No subtitle.</summary>
        [Description(TranslationKeys.None)]
        None
    }

    /// <summary>
    /// What a series shows as its subtitle.
    /// </summary>
    public enum SeriesSubtitle
    {
        /// <summary>No subtitle.</summary>
        [Description(TranslationKeys.None)]
        None,

        /// <summary>The year it began.</summary>
        [Description(TranslationKeys.LabelYear)]
        Year,

        /// <summary>The years it ran, such as 2008–2013.</summary>
        [Description(TranslationKeys.HeaderYears)]
        Years,

        /// <summary>How many seasons it has, without the specials.</summary>
        [Description(TranslationKeys.OptionSeasonCount)]
        SeasonCount,

        /// <summary>Its first genre.</summary>
        [Description(TranslationKeys.Genre)]
        Genre
    }

    /// <summary>
    /// What a collection, a folder, or a playlist shows as its subtitle.
    /// </summary>
    public enum GroupSubtitle
    {
        /// <summary>No subtitle.</summary>
        [Description(TranslationKeys.None)]
        None,

        /// <summary>How many items it holds, such as 12 movies.</summary>
        [Description(TranslationKeys.OptionItemCount)]
        ItemCount,

        /// <summary>The years its items span, such as 2008–2013.</summary>
        [Description(TranslationKeys.HeaderYears)]
        Years,

        /// <summary>Its own first genre, or the one most of its items share.</summary>
        [Description(TranslationKeys.Genre)]
        Genre
    }
}
