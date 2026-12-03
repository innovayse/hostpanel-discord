using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Innovayse.Hostpanel.Plugins.Discord.Tests.Support;

namespace Innovayse.Hostpanel.Plugins.Discord.Tests;

/// <summary>The Discord logo is the official one, unaltered, wherever the repository shows it, and the listing images exist.</summary>
public sealed partial class BrandAssetsTests
{
    /// <summary>
    /// The SHA-256 of the logo's paths, each written as its fill, a bar, its path data and a line feed, in the order the
    /// official file lists them. It pins the path data and the colors of the file the logo was taken from, so a redrawn
    /// or recolored logo fails.
    /// </summary>
    private const string OfficialLogoDigest = "07006623188b6fd25b39ac45037d64716f8390197f3f6f2e25e16f7376d0ef39";

    /// <summary>The number of paths of the official logo.</summary>
    private const int OfficialPathCount = 1;

    /// <summary>The design sources that show the logo.</summary>
    private static readonly string[] DesignSources =
    [
        "discord-cover.svg",
        "discord-1-hero.svg",
        "discord-2-settings.svg",
        "discord-3-delivery.svg",
    ];

    /// <summary>Finds a class rule that sets a fill, such as <c>.cls-1{fill:#5865f2;}</c>, in the style of an SVG.</summary>
    /// <returns>The pattern.</returns>
    [GeneratedRegex(@"\.([\w-]+)\s*\{\s*fill:\s*(#[0-9a-fA-F]+)\s*;?\s*\}", RegexOptions.CultureInvariant)]
    private static partial Regex FillRule();

    /// <summary>Reads the logo paths of an SVG file: the fill of each path, from its attribute or from its class.</summary>
    /// <param name="path">The file.</param>
    /// <returns>The fill and path data of each path, in order.</returns>
    private static List<(string Fill, string Data)> LogoPaths(string path)
    {
        // XDocument.Load refuses a DTD by default, so the file cannot pull in anything external.
        var document = XDocument.Load(path);
        var rules = FillRule().Matches(string.Concat(
                document.Descendants().Where(element => element.Name.LocalName == "style").Select(element => element.Value)))
            .ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);

        return document.Descendants()
            .Where(element => element.Name.LocalName == "path")
            .Select(element => (
                element.Attribute("fill")?.Value ?? rules[element.Attribute("class")!.Value],
                element.Attribute("d")?.Value ?? string.Empty))
            .ToList();
    }

    /// <summary>Hashes the logo paths the way <see cref="OfficialLogoDigest"/> was made.</summary>
    /// <param name="paths">The paths.</param>
    /// <returns>The lower case hexadecimal digest.</returns>
    private static string Digest(IEnumerable<(string Fill, string Data)> paths)
    {
        var text = string.Concat(paths.Select(p => p.Fill + "|" + p.Data + "\n"));
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
    }

    /// <summary>The icon is the official logo with only a role and a title added to its root.</summary>
    [Fact]
    public void Icon_TheFile_IsTheOfficialLogoWithOnlyARoleAndATitleAdded()
    {
        var iconPath = Path.Combine(
            PluginFiles.RepositoryRoot(), "src", "Innovayse.Hostpanel.Plugins.Discord", "assets", "icon.svg");
        var root = XDocument.Load(iconPath).Root ?? throw new InvalidOperationException("The icon has no root.");

        Assert.Equal(
            new[] { "id=Discord-Logo", "role=img", "viewBox=0 0 126.644 96", "xmlns=http://www.w3.org/2000/svg" },
            root.Attributes().Select(attribute => $"{attribute.Name.LocalName}={attribute.Value}").Order().ToArray());
        Assert.Equal(
            new[] { "title", "defs", "path" },
            root.Elements().Select(element => element.Name.LocalName).ToArray());
        Assert.Equal("Discord", root.Elements().First().Value);
        var paths = LogoPaths(iconPath);
        Assert.Equal(OfficialPathCount, paths.Count);
        Assert.Equal(OfficialLogoDigest, Digest(paths));
    }

    /// <summary>Every design source carries the official path data and colors unchanged.</summary>
    [Fact]
    public void DesignSources_TheLogo_IsTheOfficialPathDataUnchanged()
    {
        foreach (var name in DesignSources)
        {
            var path = Path.Combine(PluginFiles.RepositoryRoot(), "design", name);
            Assert.Equal(OfficialLogoDigest, Digest(LogoPaths(path)));
        }
    }

    /// <summary>Every design source has its rendered WebP in the screenshots folder, the folder that ships.</summary>
    [Fact]
    public void Screenshots_EveryDesignSource_HasItsWebpImage()
    {
        foreach (var name in DesignSources)
        {
            var image = Path.Combine(
                PluginFiles.RepositoryRoot(), "screenshots", Path.GetFileNameWithoutExtension(name) + ".webp");
            Assert.True(File.Exists(image), image + " is missing");
            Assert.Equal("RIFF", Encoding.ASCII.GetString(File.ReadAllBytes(image), 0, 4));
        }
    }

    /// <summary>The readme names where the logo came from.</summary>
    [Fact]
    public void Readme_TheBrandSection_NamesTheSourceOfTheLogo()
    {
        var readme = File.ReadAllText(Path.Combine(PluginFiles.RepositoryRoot(), "README.md"));

        Assert.Contains("https://discord.com/branding", readme, StringComparison.Ordinal);
        Assert.Contains("https://cdn.discordapp.com/assets/content/a736b95923ddbc155e828651c92471292e40727655d770a06cec89c48ba0b41f.zip", readme, StringComparison.Ordinal);
    }
}
