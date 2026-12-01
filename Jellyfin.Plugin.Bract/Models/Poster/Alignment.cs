using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    public enum Alignment
    {
        [Description(TranslationKeys.ButtonArrowLeft)]
        Left,
        [Description(TranslationKeys.OptionCenter)]
        Center,
        [Description(TranslationKeys.ButtonArrowRight)]
        Right
    }
}
