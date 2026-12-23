using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    /// <summary>
    /// How a canvas made of posters lays them out.
    /// </summary>
    public enum PosterArrangement
    {
        /// <summary>Posters side by side in rows that fill the whole canvas.</summary>
        [Description(TranslationKeys.OptionPosterWall)]
        Wall,

        /// <summary>Posters spread like a hand of cards, with the first in front.</summary>
        [Description(TranslationKeys.OptionPosterFan)]
        Fan,

        /// <summary>One row of posters across the middle.</summary>
        [Description(TranslationKeys.OptionPosterRow)]
        Row
    }
}
