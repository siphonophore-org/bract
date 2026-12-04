using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Reflection;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    public enum PosterStyle
    {
        [Description(TranslationKeys.StyleStandard)]
        Standard,
        [Description(TranslationKeys.StyleCutout)]
        Cutout,
        [Description(TranslationKeys.StyleNumeral)]
        Numeral,
        /// <summary>
        /// No longer a design of its own: every design can show the logo. Kept only so a design
        /// saved with it still reads, and <see cref="PosterSettings.UpgradeLogoStyle"/> turns it
        /// into Standard with the logo shown. It is never offered.
        /// </summary>
        [Description(TranslationKeys.Logo)]
        [Browsable(false)]
        Logo,
        [Description(TranslationKeys.StyleFrame)]
        Frame,
        [Description(TranslationKeys.StyleBrush)]
        Brush,
        [Description(TranslationKeys.StyleSplit)]
        Split,
        [Description(TranslationKeys.StyleFrostedGlass)]
        FrostedGlass,
        [Description(TranslationKeys.StyleFade)]
        Fade,
        [Description(TranslationKeys.StyleTimeline)]
        Timeline,
        [Description(TranslationKeys.StyleStriped)]
        Striped,
        [Description(TranslationKeys.StyleBloom)]
        Bloom
    }

    /// <summary>
    /// The poster styles a design can be given.
    /// </summary>
    public static class PosterStyles
    {
        /// <summary>
        /// Gets every style that is offered, in declared order, leaving out the ones kept only so
        /// older designs still read.
        /// </summary>
        public static IReadOnlyList<PosterStyle> Offered { get; } = Enum.GetValues<PosterStyle>()
            .Where(style => IsOffered(style.ToString()))
            .ToArray();

        /// <summary>
        /// Whether a style, by name, is offered.
        /// </summary>
        /// <param name="name">The style's name.</param>
        /// <returns>False for a style kept only so older designs still read.</returns>
        public static bool IsOffered(string name)
        {
            var field = typeof(PosterStyle).GetField(name);
            return field != null && (field.GetCustomAttribute<BrowsableAttribute>()?.Browsable ?? true);
        }
    }
}
