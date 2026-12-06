using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Xunit;

namespace Jellyfin.Plugin.Bract.Tests;

/// <summary>
/// The plugin's project file references the packages Jellyfin already loads for compiling only, so
/// no second copy ships beside the plugin to clash with the server's.
/// </summary>
public class ProjectFileTests
{
    private static string ProjectFile()
    {
        var dir = AppContext.BaseDirectory;
        while (dir != null)
        {
            var candidate = Path.Combine(dir, "Jellyfin.Plugin.Bract", "Jellyfin.Plugin.Bract.csproj");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            dir = Path.GetDirectoryName(dir);
        }

        throw new FileNotFoundException("Could not locate the plugin project above the test assembly.");
    }

    /// <summary>
    /// Every Jellyfin and Microsoft.Extensions package leaves its runtime assets out of the build
    /// and keeps them from flowing on, since Jellyfin loads its own copy of each.
    /// </summary>
    [Fact]
    public void ServerPackagesAreForCompilingOnly()
    {
        var references = XDocument.Load(ProjectFile())
            .Descendants("PackageReference")
            .Where(reference => ((string?)reference.Attribute("Include") ?? string.Empty) is var name
                && (name.StartsWith("Jellyfin.", StringComparison.Ordinal) || name.StartsWith("Microsoft.Extensions.", StringComparison.Ordinal)))
            .ToList();

        Assert.NotEmpty(references);
        Assert.All(references, reference =>
        {
            Assert.Contains("runtime", (string?)reference.Element("ExcludeAssets") ?? string.Empty, StringComparison.Ordinal);
            Assert.Equal("all", (string?)reference.Element("PrivateAssets"));
        });
    }
}
