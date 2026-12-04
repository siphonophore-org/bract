using System.ComponentModel;
using Siphonophore.Stolon;

namespace Jellyfin.Plugin.Bract.Models;

/// <summary>
/// What a design draws in the logo's place when the item has no logo.
/// </summary>
public enum LogoFallback
{
    /// <summary>Nothing, so the poster has no logo.</summary>
    [Description(TranslationKeys.OptionNothing)]
    Nothing,

    /// <summary>The item's name, drawn with a logo design from the Logos tool.</summary>
    [Description(TranslationKeys.LabelTypeText)]
    Text
}
