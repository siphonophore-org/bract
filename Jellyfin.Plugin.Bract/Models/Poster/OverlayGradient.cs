using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models
{
    public enum OverlayGradient
    {
        [Description(TranslationKeys.None)]
        None,
        [Description(TranslationKeys.ViewLeftToRight)]
        LeftToRight,
        [Description(TranslationKeys.OptionBottomToTop)]
        BottomToTop,
        [Description(TranslationKeys.OptionTopLeftCornerToBottomRightCorner)]
        TopLeftCornerToBottomRightCorner,
        [Description(TranslationKeys.OptionTopRightCornerToBottomLeftCorner)]
        TopRightCornerToBottomLeftCorner
    }
}
