using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Jellyfin.Plugin.Bract.Models;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// Checks the shipped example templates against the settings model. They are the plugin's worked
/// examples and the source of every demo image, so a template naming a setting that no longer
/// exists would silently render with a default rather than failing, and a style or text edge with
/// no template would go unseen in the demos.
/// </summary>
public class TemplateCoverageTests
{
    /// <summary>The setting names used before the primary/secondary rename. No template may use them.</summary>
    private static readonly string[] LegacyNames =
    [
        "ShowTitle", "ShowEpisode", "TitleUseCustomFont", "EpisodeUseCustomFont",
        "TitleFontFamily", "TitleFontPath", "TitleFontStyle", "TitleFontSize", "TitleFontColor",
        "EpisodeFontFamily", "EpisodeFontPath", "EpisodeFontStyle", "EpisodeFontSize", "EpisodeFontColor",
        "TitleEdge", "LongTitleHandling"
    ];

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() }
    };

    // ExamplesDirectory
    // Walks up from the test assembly to the repository's docs/examples folder.
    private static string ExamplesDirectory()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null)
        {
            var candidate = Path.Combine(dir, "docs", "examples");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = Path.GetDirectoryName(dir);
        }

        throw new DirectoryNotFoundException("Could not locate docs/examples above the test assembly.");
    }

    // The folder holding the word art examples. They show off lettering across several styles, so
    // they are not counted among any style's own pair.
    private const string WordArtFolder = "WordArt";

    private static IEnumerable<(string Name, JsonElement Settings)> Templates() => Read("Template.json", wordArt: null);

    private static IEnumerable<(string Name, JsonElement Settings)> StyleTemplates() => Read("Template.json", wordArt: false);

    private static IEnumerable<(string Name, JsonElement Settings)> WordArtTemplates() => Read("Template.json", wordArt: true);

    private static IEnumerable<(string Name, JsonElement Settings)> LogoExamples() => Read("Logo.json", wordArt: null);

    // Read
    // Every example file of one name, with its folder's name and its settings. With wordArt set,
    // only the examples in, or only those outside, the word art folder.
    private static IEnumerable<(string Name, JsonElement Settings)> Read(string fileName, bool? wordArt)
    {
        foreach (var file in Directory.GetFiles(ExamplesDirectory(), fileName, SearchOption.AllDirectories))
        {
            var folder = Path.GetDirectoryName(file)!;
            var inWordArt = string.Equals(Path.GetFileName(Path.GetDirectoryName(folder)), WordArtFolder, StringComparison.Ordinal);
            if (wordArt.HasValue && wordArt.Value != inWordArt)
            {
                continue;
            }

            using var doc = JsonDocument.Parse(File.ReadAllText(file));
            yield return (Path.GetFileName(folder), doc.RootElement.GetProperty("settings").Clone());
        }
    }

    // Values
    // The distinct values one setting takes across some examples, leaving out the ones that skip it.
    private static HashSet<string> Values(IEnumerable<(string Name, JsonElement Settings)> examples, string key)
    {
        return examples
            .Select(e => e.Settings.TryGetProperty(key, out var value) ? value.ToString() : null)
            .OfType<string>()
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Every template deserializes into the settings model the renderer is given.</summary>
    [Fact]
    public void EveryTemplateDeserializes()
    {
        var count = 0;
        foreach (var (name, settings) in Templates())
        {
            var parsed = settings.Deserialize<PosterSettings>(Options);
            Assert.True(parsed != null, $"{name} did not deserialize into the settings model.");
            count++;
        }

        Assert.True(count > 0, "No templates were found to check.");
    }

    /// <summary>
    /// Every key a template sets names a real setting. A typo or a setting renamed without its
    /// templates would otherwise pass silently and render with the default.
    /// </summary>
    [Fact]
    public void EveryTemplateKeyNamesARealSetting()
    {
        var known = typeof(PosterSettings)
            .GetProperties()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var (name, settings) in Templates())
        {
            foreach (var property in settings.EnumerateObject())
            {
                Assert.True(known.Contains(property.Name), $"{name} sets unknown setting '{property.Name}'.");
            }
        }
    }

    /// <summary>No template still uses a name from before the primary/secondary rename.</summary>
    [Fact]
    public void NoTemplateUsesLegacyNames()
    {
        foreach (var (name, settings) in Templates())
        {
            foreach (var legacy in LegacyNames)
            {
                Assert.False(settings.TryGetProperty(legacy, out _), $"{name} still uses the legacy setting '{legacy}'.");
            }
        }
    }

    /// <summary>
    /// Every poster style has exactly two examples. One would not show what a style can be talked
    /// into; a pile of near-identical ones buries the differences, which is what the set had become.
    /// </summary>
    [Fact]
    public void EveryStyleHasExactlyTwoTemplates()
    {
        var counts = StyleTemplates()
            .GroupBy(t => t.Settings.GetProperty("PosterStyle").GetString(), StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key!, g => g.Count(), StringComparer.OrdinalIgnoreCase);

        foreach (var style in Enum.GetNames<PosterStyle>())
        {
            counts.TryGetValue(style, out var count);
            Assert.True(count == 2, $"The {style} style has {count} example templates; it should have exactly 2.");
        }
    }

    /// <summary>
    /// The framed pair shows the title on both border edges, which is the choice that design turns
    /// on. Which edge is the ordinary text position now, not a control of its own.
    /// </summary>
    [Fact]
    public void TheFramedPairPutsTheTitleOnBothEdges()
    {
        var positions = StyleTemplates()
            .Where(t => string.Equals(t.Settings.GetProperty("PosterStyle").GetString(), nameof(PosterStyle.Frame), StringComparison.OrdinalIgnoreCase))
            .Select(t => t.Settings.TryGetProperty("TextPosition", out var p) ? p.GetString() : "Auto")
            .ToList();

        Assert.Equal(2, positions.Count);
        Assert.Equal(2, positions.Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    /// <summary>No template may still name the control the frame used to carry.</summary>
    [Fact]
    public void NoTemplateStillUsesTheTextEdgeSetting()
    {
        foreach (var template in Templates())
        {
            Assert.False(template.Settings.TryGetProperty("TextEdge", out _),
                $"{template.Name} still sets TextEdge.");
        }
    }

    /// <summary>
    /// The word art examples show every title effect and every fill beyond a plain color, so each
    /// one is seen drawn on a real poster.
    /// </summary>
    [Fact]
    public void WordArtExamplesShowEveryEffectAndFill()
    {
        var effects = Values(WordArtTemplates(), "PrimaryEffect");
        foreach (var effect in Enum.GetNames<TextEffect>().Where(e => e != nameof(TextEffect.None)))
        {
            Assert.True(effects.Contains(effect), $"No word art example draws the {effect} effect.");
        }

        var fills = Values(WordArtTemplates(), "PrimaryFill");
        foreach (var fill in Enum.GetNames<TextFill>().Where(f => f != nameof(TextFill.Color)))
        {
            Assert.True(fills.Contains(fill), $"No word art example fills the title with {fill}.");
        }
    }

    /// <summary>Every logo example deserializes, and every key it sets names a real logo setting.</summary>
    [Fact]
    public void EveryLogoExampleNamesRealSettings()
    {
        var known = typeof(LogoSettings)
            .GetProperties()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var count = 0;
        foreach (var (name, settings) in LogoExamples())
        {
            Assert.True(settings.Deserialize<LogoSettings>(Options) != null, $"{name} did not deserialize into the logo settings.");
            foreach (var property in settings.EnumerateObject())
            {
                Assert.True(known.Contains(property.Name), $"{name} sets unknown logo setting '{property.Name}'.");
            }

            count++;
        }

        Assert.True(count > 0, "No logo examples were found to check.");
    }

    /// <summary>The logo examples show every fill, every effect, and every warp.</summary>
    [Fact]
    public void LogoExamplesShowEveryFillEffectAndWarp()
    {
        var examples = LogoExamples().ToList();
        var fills = Values(examples, "Fill");
        fills.Add(nameof(LogoFill.Color));
        var effects = Values(examples, "Effect");
        var warps = Values(examples, "Warp");

        foreach (var fill in Enum.GetNames<LogoFill>())
        {
            Assert.True(fills.Contains(fill), $"No logo example is filled with {fill}.");
        }

        foreach (var effect in Enum.GetNames<TextEffect>().Where(e => e != nameof(TextEffect.None)))
        {
            Assert.True(effects.Contains(effect), $"No logo example draws the {effect} effect.");
        }

        foreach (var warp in Enum.GetNames<LogoWarp>().Where(w => w != nameof(LogoWarp.None)))
        {
            Assert.True(warps.Contains(warp), $"No logo example uses the {warp} warp.");
        }
    }
}
