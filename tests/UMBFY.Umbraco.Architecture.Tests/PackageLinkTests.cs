using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

/// <summary>
/// What a published package links to: the UMBFY website, never GitHub. The project URL and the Marketplace listing
/// point to https://www.umbfy.com; no repository or Source Link URL is written into the package. The READMEs are
/// left as written (the owner's choice). Paid packages say they are freemium on NuGet and on the Marketplace.
/// </summary>
public sealed class PackageLinkTests
{
    private const string Website = "https://www.umbfy.com";

    private static readonly string[] Freemium = ["StarterKit", "ContentGuard", "EnvironmentManager", "ContentStudio"];

    [Fact]
    public void TheSharedBuildSettingsWriteNoRepositoryUrl()
    {
        string props = File.ReadAllText(Path.Combine(RepositoryRoot(), "Directory.Build.props"));

        Assert.Contains($"<PackageProjectUrl>{Website}</PackageProjectUrl>", props, StringComparison.Ordinal);
        Assert.Contains("<PublishRepositoryUrl>false</PublishRepositoryUrl>", props, StringComparison.Ordinal);
        Assert.Contains("<EnableSourceLink>false</EnableSourceLink>", props, StringComparison.Ordinal);
        Assert.DoesNotContain("<RepositoryUrl>", props, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryPackableProjectLinksOnlyToTheWebsite()
    {
        foreach (string path in PackableProjects())
        {
            string csproj = File.ReadAllText(path);
            string name = Path.GetFileName(path);

            Assert.False(csproj.Contains("github", StringComparison.OrdinalIgnoreCase), $"{name} mentions GitHub");
            Assert.False(csproj.Contains("<RepositoryUrl>", StringComparison.Ordinal), $"{name} sets a repository URL");
            Assert.False(Regex.IsMatch(csproj, @"<PublishRepositoryUrl>\s*true"), $"{name} publishes the repository URL");
            foreach (Match url in Regex.Matches(csproj, @"<PackageProjectUrl>(?<url>[^<]*)</PackageProjectUrl>"))
            {
                Assert.Equal(Website, url.Groups["url"].Value);
            }
        }
    }

    [Fact]
    public void EveryMarketplaceListingLinksOnlyToTheWebsite()
    {
        foreach (string path in Listings())
        {
            List<string> urls = [];
            Collect(JsonDocument.Parse(File.ReadAllText(path)).RootElement, urls);

            Assert.All(urls, url => Assert.Equal(Website, url));
        }
    }

    [Theory]
    [MemberData(nameof(FreemiumPackages))]
    public void APaidPackageSaysItIsFreemium(string package)
    {
        string name = "UMBFY.Umbraco." + package;
        string csproj = File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Extensions", package, name, name + ".csproj"));
        Assert.Matches(@"<PackageTags>[^<]*\bfreemium\b[^<]*</PackageTags>", csproj);
        Assert.Contains("Freemium:", csproj, StringComparison.Ordinal);

        JsonElement listing = JsonDocument.Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "src", "Extensions", package, "umbraco-marketplace.json"))).RootElement;
        Assert.Contains("freemium", listing.GetProperty("Tags").EnumerateArray().Select(t => t.GetString()), StringComparer.Ordinal);
        Assert.Equal(["Free", "Subscription"], listing.GetProperty("LicenseTypes").EnumerateArray().Select(t => t.GetString()!).ToArray());
    }

    public static TheoryData<string> FreemiumPackages() => [.. Freemium];

    private static void Collect(JsonElement element, List<string> urls)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (property.Name == "$schema")
                    {
                        continue;
                    }

                    if (property.Value.ValueKind == JsonValueKind.String
                        && property.Value.GetString() is { } value
                        && value.StartsWith("http", StringComparison.OrdinalIgnoreCase))
                    {
                        urls.Add(value);
                    }
                    else
                    {
                        Collect(property.Value, urls);
                    }
                }

                break;
            case JsonValueKind.Array:
                foreach (JsonElement item in element.EnumerateArray())
                {
                    Collect(item, urls);
                }

                break;
        }
    }

    private static IEnumerable<string> Listings() =>
        Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src", "Extensions"), "umbraco-marketplace*.json", SearchOption.AllDirectories)
            .Where(p => !p.Contains("node_modules", StringComparison.Ordinal)
                        && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
                        && !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.Ordinal));

    private static IEnumerable<string> PackableProjects() =>
        Directory.EnumerateFiles(Path.Combine(RepositoryRoot(), "src"), "*.csproj", SearchOption.AllDirectories)
            .Where(p => Regex.IsMatch(File.ReadAllText(p), @"<IsPackable>\s*true\s*</IsPackable>"));

    private static string RepositoryRoot()
    {
        DirectoryInfo? dir = new(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }
}
