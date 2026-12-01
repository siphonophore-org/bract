using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    public enum PosterFill
    {
        [Description(TranslationKeys.Original)]
        Original,
        [Description(TranslationKeys.OptionFill)]
        Fill,
        [Description(TranslationKeys.OptionFit)]
        Fit
    }
}
