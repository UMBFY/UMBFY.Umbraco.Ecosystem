using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using UMBFY.Umbraco.SiteTransfer.Licensing;
using Xunit;

namespace UMBFY.Umbraco.SiteTransfer.Tests.Licensing;

public sealed class SiteTransferFeaturesTests
{
    /// <summary>
    /// The portal offers these features for a plan. After a change, write the file again with:
    /// UMBFY_UPDATE_GENERATED=1 dotnet test --filter PortalCapabilityCatalog
    /// </summary>
    [Fact]
    public void PortalCapabilityCatalog_MatchesThePackage()
    {
        string expected = (JsonSerializer.Serialize(
            SiteTransferFeatures.All.Select(f => new { key = f.Key, name = f.Name, group = f.Group, core = f.Core }),
            new JsonSerializerOptions { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n").Replace("\r\n", "\n");
        string path = Path.Combine(
            RepoRoot(), "src", "Ecosystem", "UMBFY.Ecosystem.Application", "Catalog", SiteTransferConstants.PackageId + ".capabilities.json");
        if (Environment.GetEnvironmentVariable("UMBFY_UPDATE_GENERATED") == "1")
        {
            File.WriteAllText(path, expected);
        }

        Assert.True(File.Exists(path), "Missing " + path);
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n"));
    }

    /// <summary>A plan must not sell a feature that works without it, or leave out one that is refused.</summary>
    [Fact]
    public void PaidFeatures_AreTheOnesThatEndpointsRefuse()
    {
        string api = Path.Combine(
            RepoRoot(), "src", "Extensions", "SiteTransfer", "UMBFY.Umbraco.SiteTransfer", "Api");
        string[] refused = Directory.GetFiles(api, "*.cs", SearchOption.AllDirectories)
            .SelectMany(f => Regex.Matches(File.ReadAllText(f), @"EvaluateAsync\(\s*SiteTransferCapabilities\.(\w+)"))
            .Select(m => (string)typeof(SiteTransferCapabilities).GetField(m.Groups[1].Value)!.GetRawConstantValue()!)
            .Distinct()
            .Order(StringComparer.Ordinal)
            .ToArray();

        Assert.Equal(
            refused,
            SiteTransferFeatures.All.Where(f => !f.Core).Select(f => f.Key).Order(StringComparer.Ordinal));
    }

    private static string RepoRoot()
    {
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "LICENSE-COMMERCIAL.txt")))
        {
            root = root.Parent;
        }

        return root!.FullName;
    }
}
