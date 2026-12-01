using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    public enum Position
    {
        [Description(TranslationKeys.OptionTop)]
        Top,
        [Description(TranslationKeys.OptionCenter)]
        Center,
        [Description(TranslationKeys.OptionBottom)]
        Bottom
    }
}
