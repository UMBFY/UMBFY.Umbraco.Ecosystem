using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// V1 issue #269, release prep: what a customer sees before they install — the Marketplace listing and the README
/// NuGet renders — has to be true and has to work. These are the claims that cannot be checked by reading code.
/// </summary>
public sealed class ReleasePrepTests
{
    private const string Blob = "https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/blob/main/";

    [Fact]
    public void TheMarketplaceDescriptionsCountsMatchTheSource()
    {
        // The listing is public and cannot be corrected without a new submission, so its numbers are pinned here
        // rather than trusted. Change the source, and this says which sentence now lies.
        string description = Marketplace().GetProperty("Description").GetString()!;

        ComponentRegistry registry = new();
        FoundationComponentRegistration.RegisterAll(registry);
        MarketingComponentRegistration.RegisterAll(registry);

        int components = registry.GetAll().Count();
        int variants = registry.GetAll().Sum(c => c.SupportedVariants.Count);
        int editors = PropertyEditorCatalog.All.Count;

        Assert.Contains($"{components} Block Grid components", description, StringComparison.Ordinal);
        Assert.Contains($"{variants} built-in variants", description, StringComparison.Ordinal);
        Assert.Contains($"{editors} visual property editors", description, StringComparison.Ordinal);
    }

    [Fact]
    public void TheMarketplaceListingNamesBothSupportedChannels()
    {
        JsonElement listing = Marketplace();
        Assert.Contains("Umbraco 17 and 18", listing.GetProperty("Description").GetString()!, StringComparison.Ordinal);

        // A listing nobody can file a bug against is worse than no listing.
        Assert.StartsWith(
            "https://github.com/UMBFY/UMBFY.Umbraco.Ecosystem/issues",
            listing.GetProperty("IssueTrackerUrl").GetString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public void ThePackagedReadmeHasNoRelativeLinks_BecauseNuGetDoesNotResolveThem()
    {
        // nuget.org renders this README on the package page, where a relative link resolves to nothing.
        string readme = File.ReadAllText(Path.Combine(PackageDirectory(), "README.md"));
        string[] relative =
        [
            .. Regex.Matches(readme, @"\]\((?<target>[^)]+)\)")
                .Select(m => m.Groups["target"].Value)
                .Where(t => !t.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                            && !t.StartsWith('#')
                            && !t.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase)),
        ];

        Assert.Empty(relative);
    }

    [Fact]
    public void ThePackagedReadmeLinksToDocsThatExist()
    {
        string readme = File.ReadAllText(Path.Combine(PackageDirectory(), "README.md"));
        string root = RepositoryRoot();

        string[] missing =
        [
            .. Regex.Matches(readme, Regex.Escape(Blob) + @"(?<path>[A-Za-z0-9._/\-]+\.md)")
                .Select(m => m.Groups["path"].Value)
                .Distinct(StringComparer.Ordinal)
                .Where(p => !File.Exists(Path.Combine(root, p.Replace('/', Path.DirectorySeparatorChar)))),
        ];

        Assert.Empty(missing);
    }

    [Fact]
    public void ThePackageVersionAndTheChangelogAgreeOnWhatIsUnreleased()
    {
        Assert.Matches(@"^\d+\.\d+\.\d+$", PackageVersion());

        // This repository cuts a changelog heading when the version is bumped, not when it is published, so the
        // version being built must have one. Work started since belongs under Unreleased.
        string changelog = File.ReadAllText(Path.Combine(PackageDirectory(), "CHANGELOG.md"));
        Assert.Contains("## Unreleased", changelog, StringComparison.Ordinal);
        Assert.Contains("## " + PackageVersion(), changelog, StringComparison.Ordinal);
    }

    [Fact]
    public void EveryManifestThatCarriesTheVersionAgreesWithTheProject()
    {
        // Four tracked files repeat the version; the backoffice manifest is what Umbraco shows an administrator,
        // so a stale one misreports the installed package. wwwroot is build output and regenerates from Client.
        string version = PackageVersion();
        string client = Path.Combine(PackageDirectory(), "UMBFY.Umbraco.StarterKit", "Client");

        Assert.Equal(version, JsonVersion(Path.Combine(client, "package.json")));
        Assert.Equal(version, JsonVersion(Path.Combine(client, "public", "umbraco-package.json")));

        JsonElement lockFile = JsonDocument
            .Parse(File.ReadAllText(Path.Combine(RepositoryRoot(), "package-lock.json")))
            .RootElement;
        Assert.Equal(
            version,
            lockFile.GetProperty("packages")
                .GetProperty("src/Extensions/StarterKit/UMBFY.Umbraco.StarterKit/Client")
                .GetProperty("version")
                .GetString());
    }

    private static string JsonVersion(string path) =>
        JsonDocument.Parse(File.ReadAllText(path)).RootElement.GetProperty("version").GetString()!;

    private static string PackageVersion()
    {
        string csproj = File.ReadAllText(Path.Combine(
            PackageDirectory(),
            "UMBFY.Umbraco.StarterKit",
            "UMBFY.Umbraco.StarterKit.csproj"));
        return Regex.Match(csproj, @"<Version>(?<v>[^<]+)</Version>").Groups["v"].Value;
    }

    private static JsonElement Marketplace() =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(PackageDirectory(), "umbraco-marketplace.json"))).RootElement;

    private static string PackageDirectory() =>
        Path.Combine(RepositoryRoot(), "src", "Extensions", "StarterKit");

    private static string RepositoryRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir is not null && !File.Exists(Path.Combine(dir, "UMBFY.Umbraco.Ecosystem.sln")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        return dir ?? throw new InvalidOperationException("Repository root not found.");
    }
}
