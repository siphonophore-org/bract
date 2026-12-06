using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models;

/// <summary>
/// What a design draws behind its logo or static graphic, so it stands out from the picture.
/// </summary>
public enum Backing
{
    /// <summary>Nothing, so the logo or graphic sits on the picture as it is.</summary>
    [Description(TranslationKeys.OptionNothing)]
    None,

    /// <summary>A soft shadow of its own shape, cast down and to the right.</summary>
    [Description(TranslationKeys.LabelDropShadow)]
    Shadow,

    /// <summary>A soft pool of color just larger than it.</summary>
    [Description(TranslationKeys.StyleBloom)]
    Bloom
}
