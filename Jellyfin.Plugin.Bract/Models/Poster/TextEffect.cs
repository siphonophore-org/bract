using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models;

/// <summary>
/// A word art effect drawn with lettering, behind it or in place of its fill.
/// </summary>
public enum TextEffect
{
    /// <summary>No effect.</summary>
    [Description(TranslationKeys.None)]
    None,

    /// <summary>A crisp copy of the letters, offset down and to the right.</summary>
    [Description(TranslationKeys.OptionHardShadow)]
    HardShadow,

    /// <summary>A shadow that trails far down and to the right, in flat design style.</summary>
    [Description(TranslationKeys.OptionLongShadow)]
    LongShadow,

    /// <summary>A solid block of depth under the letters, as 3D lettering.</summary>
    [Description(TranslationKeys.OptionExtrude)]
    Extrude,

    /// <summary>A soft halo of the text color around the letters.</summary>
    [Description(TranslationKeys.OptionGlow)]
    Glow,

    /// <summary>The letters as glowing tubes of the text color, as a neon sign.</summary>
    [Description(TranslationKeys.OptionNeon)]
    Neon
}
