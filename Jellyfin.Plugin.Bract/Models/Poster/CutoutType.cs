using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    public enum CutoutType
    {
        [Description(TranslationKeys.LabelTypeText)]
        Text,
        [Description(TranslationKeys.OptionCode)]
        Code
    }
}
