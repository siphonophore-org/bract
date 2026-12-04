using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models;

/// <summary>
/// What fills the letters of a poster's title or subtitle.
/// </summary>
public enum TextFill
{
    /// <summary>A solid color.</summary>
    [Description(TranslationKeys.OptionColor)]
    Color,

    /// <summary>A top to bottom blend from the font color to the gradient end color.</summary>
    [Description(TranslationKeys.OptionGradient)]
    Gradient,

    /// <summary>A polished metal sheen in the font color, chrome for white and gold for yellow.</summary>
    [Description(TranslationKeys.OptionMetallic)]
    Metallic
}
