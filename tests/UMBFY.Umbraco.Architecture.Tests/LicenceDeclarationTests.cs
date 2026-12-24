using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace UMBFY.Umbraco.Architecture.Tests;

/// <summary>
/// Which licence each published package carries, pinned.
///
/// Every package used to inherit <c>PackageLicenseExpression=MIT</c> from Directory.Build.props, including the
/// three whose own code decides whether a paid feature runs - which under MIT grants every recipient the right to
/// delete that check, rebuild and redistribute. The default was removed so each project states its licence, and
/// these tests keep it that way: a new package cannot inherit one by accident, and a gated package cannot quietly
/// become MIT. See docs/publishing/LICENCE-DECISION.md.
/// </summary>
public sealed class LicenceDeclarationTests
{
    /// <summary>Packages that gate paid features in their own code, so they are not MIT.</summary>
    private static readonly string[] Commercial = ["StarterKit", "ContentGuard", "EnvironmentManager", "ContentStudio"];

    /// <summary>Packages that gate nothing. MIT on purpose: everything depends on Shared and Hub.</summary>
    private static readonly string[] Mit = ["Shared", "Hub", "Collaboration", "MediaOrder", "PropertyRules"];

    private const string LicenceFile = "LICENSE-COMMERCIAL.txt";

    [Fact]
    public void NoPackageInheritsALicence()
    {
        Assert.DoesNotContain(
            "<PackageLicenseExpression>",
            File.ReadAllText(Path.Combine(RepositoryRoot(), "Directory.Build.props")),
            StringComparison.Ordinal);
    }

    [Fact]
    public void EveryPackableProjectDeclaresExactlyOneLicence()
    {
        foreach (string path in PackableProjects())
        {
            string csproj = File.ReadAllText(path);
            bool expression = csproj.Contains("<PackageLicenseExpression>", StringComparison.Ordinal);
            bool file = csproj.Contains("<PackageLicenseFile>", StringComparison.Ordinal);

            Assert.True(expression || file, $"{Path.GetFileName(path)} declares no licence");
            Assert.False(expression && file, $"{Path.GetFileName(path)} declares two licences");
        }
    }

    [Theory]
    [MemberData(nameof(CommercialPackages))]
    public void AGatedPackageShipsTheCommercialLicence(string package)
    {
        string csproj = File.ReadAllText(CsprojPath(package));

        Assert.Contains($"<PackageLicenseFile>{LicenceFile}</PackageLicenseFile>", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("<PackageLicenseExpression>", csproj, StringComparison.Ordinal);

        // NuGet refuses a PackageLicenseFile that is not packed, so the pack has to carry it too.
        Assert.Contains($"{LicenceFile}\" Pack=\"true\"", csproj, StringComparison.Ordinal);
        Assert.Contains(
            "<PackageRequireLicenseAcceptance>true</PackageRequireLicenseAcceptance>",
            csproj,
            StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(MitPackages))]
    public void APackageThatGatesNothingStaysMit(string package)
    {
        string csproj = File.ReadAllText(CsprojPath(package));

        Assert.Contains("<PackageLicenseExpression>MIT</PackageLicenseExpression>", csproj, StringComparison.Ordinal);
        Assert.DoesNotContain("<PackageLicenseFile>", csproj, StringComparison.Ordinal);
    }

    [Fact]
    public void TheCommercialLicenceNamesEveryPackageItGoverns_AndNoOther()
    {
        string licence = File.ReadAllText(Path.Combine(RepositoryRoot(), LicenceFile));

        foreach (string package in Commercial)
        {
            Assert.Contains("UMBFY.Umbraco." + package, licence, StringComparison.Ordinal);
        }

        // The MIT packages are named too, but only to say they are *not* covered.
        Assert.Contains("are published under the MIT Licence", licence, StringComparison.Ordinal);
    }

    [Fact]
    public void TheRootLicenceSaysWhatItDoesNotCover()
    {
        string licence = File.ReadAllText(Path.Combine(RepositoryRoot(), "LICENSE"));

        foreach (string package in Commercial)
        {
            Assert.Contains("UMBFY.Umbraco." + package, licence, StringComparison.Ordinal);
        }

        Assert.Contains(LicenceFile, licence, StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(CommercialPackages))]
    public void AGatedPackagesListingDoesNotSayItIsSimplyFree(string package)
    {
        string[] types = ListingLicenceTypes(package);

        Assert.Contains("Subscription", types, StringComparer.Ordinal);

        // LicenseType (singular) is deprecated in the Marketplace schema and its enum has no "Freemium".
        Assert.DoesNotContain(
            "\"LicenseType\"",
            File.ReadAllText(ListingPath(package)),
            StringComparison.Ordinal);
    }

    [Theory]
    [MemberData(nameof(MitPackages))]
    public void AnMitPackagesListingSaysFree(string package)
    {
        if (package == "Shared")
        {
            return; // Shared is a contracts library with no Marketplace listing.
        }

        Assert.Equal(["Free"], ListingLicenceTypes(package));
    }

    public static TheoryData<string> CommercialPackages() => [.. Commercial];

    public static TheoryData<string> MitPackages() => [.. Mit];

    private static string[] ListingLicenceTypes(string package) =>
        [.. JsonDocument.Parse(File.ReadAllText(ListingPath(package)))
            .RootElement.GetProperty("LicenseTypes")
            .EnumerateArray()
            .Select(v => v.GetString()!)];

    private static string ListingPath(string package) =>
        Path.Combine(RepositoryRoot(), "src", "Extensions", package, "umbraco-marketplace.json");

    private static string CsprojPath(string package)
    {
        string name = "UMBFY.Umbraco." + package;
        string area = package == "Shared" ? "Shared" : Path.Combine("Extensions", package);
        return Path.Combine(RepositoryRoot(), "src", area, name, name + ".csproj");
    }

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
