using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

/// <summary>
/// Every package declares its version in three places: the csproj, the Backoffice manifest, and the
/// client package.json. They drifted silently - Hub shipped a 1.0.0 assembly behind a manifest that
/// still said 0.1.0, and Collaboration and Content Guard were a full minor behind at 1.0.2 - which
/// is the kind of thing nobody notices until a customer reports the wrong version in the Backoffice.
///
/// A release is the worst moment to discover it, so it fails here instead.
/// </summary>
public sealed class PackageVersionConsistencyTests
{
    private static readonly string[] Packages =
    [
        "Hub",
        "Collaboration",
        "ContentGuard",
        "MediaOrder",
        "StarterKit",
        "EnvironmentManager",
        "ContentStudio",
    ];

    [Theory]
    [MemberData(nameof(PackageNames))]
    public void BackofficeManifestVersion_MatchesTheCsproj(string package)
    {
        string expected = CsprojVersion(package);
        string actual = ManifestVersion(package);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(PackageNames))]
    public void ClientPackageVersion_MatchesTheCsproj(string package)
    {
        string expected = CsprojVersion(package);
        string? actual = ClientVersion(package);

        // Not every package ships a client project.
        if (actual is null)
        {
            return;
        }

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(PackageNames))]
    public void AssemblyVersion_TracksTheCsprojVersion(string package)
    {
        string version = CsprojVersion(package);
        string csproj = File.ReadAllText(CsprojPath(package));

        // A prerelease such as 1.0.0-rc.1 carries the release version in the assembly.
        string numeric = version.Split('-')[0];
        var expected = $"{numeric}.0";

        foreach (string element in new[] { "AssemblyVersion", "FileVersion" })
        {
            Match m = Regex.Match(csproj, $"<{element}>([^<]+)</{element}>");
            if (!m.Success)
            {
                continue;
            }

            Assert.Equal(expected, m.Groups[1].Value);
        }
    }

    /// <summary>
    /// A package that accepts Shared 1.1.0 gets 1.1.0 from NuGet. If it was built against a higher assembly version,
    /// .NET refuses to load Shared and the site does not start. The file version still shows the real release.
    /// </summary>
    [Fact]
    public void SharedAssemblyVersion_IsNotNewerThanTheOldestSharedThatPackagesAccept()
    {
        string csproj = File.ReadAllText(Path.Combine(RepoRoot(), "src", "Shared", "UMBFY.Umbraco.Shared", "UMBFY.Umbraco.Shared.csproj"));
        string scripts = File.ReadAllText(Path.Combine(RepoRoot(), "scripts", "common.ps1"));
        Version Read(string text, string pattern)
        {
            Match m = Regex.Match(text, pattern);
            Assert.True(m.Success, $"Not found: {pattern}");
            return Version.Parse(m.Groups[1].Value);
        }

        Version oldest = Read(scripts, @"\$UmbfySharedDependencyRange = '\[([\d.]+),");
        Version assembly = Read(csproj, "<AssemblyVersion>([^<]+)</AssemblyVersion>");
        Version file = Read(csproj, "<FileVersion>([^<]+)</FileVersion>");
        Version package = Read(csproj, "<Version>([\\d.]+)");

        Assert.True(assembly <= new Version(oldest.Major, oldest.Minor, oldest.Build, 0), $"Shared {assembly} does not load where {oldest} is installed.");
        Assert.Equal(new Version(package.Major, package.Minor, package.Build, 0), file);
    }

    public static TheoryData<string> PackageNames()
    {
        var data = new TheoryData<string>();
        foreach (string p in Packages)
        {
            data.Add(p);
        }

        return data;
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        return dir!.FullName;
    }

    private static string CsprojPath(string package) =>
        Path.Combine(RepoRoot(), "src", "Extensions", package, $"UMBFY.Umbraco.{package}", $"UMBFY.Umbraco.{package}.csproj");

    private static string CsprojVersion(string package)
    {
        Match m = Regex.Match(File.ReadAllText(CsprojPath(package)), "<Version>([^<]+)</Version>");
        Assert.True(m.Success, $"{package}: no <Version> in the csproj.");
        return m.Groups[1].Value.Trim();
    }

    private static string ManifestVersion(string package)
    {
        string path = Path.Combine(
            RepoRoot(), "src", "Extensions", package, $"UMBFY.Umbraco.{package}",
            "Client", "public", "umbraco-package.json");

        Assert.True(File.Exists(path), $"{package}: no Backoffice manifest at {path}.");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.GetProperty("version").GetString()!.Trim();
    }

    private static string? ClientVersion(string package)
    {
        string path = Path.Combine(
            RepoRoot(), "src", "Extensions", package, $"UMBFY.Umbraco.{package}",
            "Client", "package.json");

        if (!File.Exists(path))
        {
            return null;
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
        return doc.RootElement.TryGetProperty("version", out JsonElement v) ? v.GetString()?.Trim() : null;
    }
}
