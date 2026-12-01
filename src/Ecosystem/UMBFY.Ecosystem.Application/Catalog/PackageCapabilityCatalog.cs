using System.Reflection;
using System.Text.Json;
using UMBFY.Ecosystem.Application.Contracts;

namespace UMBFY.Ecosystem.Application.Catalog;

/// <summary>
/// The features each UMBFY package can licence, so plans can include exactly the features they sell. One file per
/// package, <c>Catalog/{PackageId}.capabilities.json</c>, generated from the package itself (the Starter Kit's test
/// suite rewrites and checks it), so the portal and the package never disagree about keys.
/// </summary>
public static class PackageCapabilityCatalog
{
    private const string ResourcePrefix = "UMBFY.Ecosystem.Application.Catalog.";
    private const string ResourceSuffix = ".capabilities.json";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Lazy<IReadOnlyDictionary<string, IReadOnlyList<AdminCapabilityOptionDto>>> Catalogs = new(Load);

    /// <summary>
    /// The package ids that ship a catalogue, in order. Only a product whose package id appears here
    /// can back an offline licence key, so the operator UI names them rather than leaving someone to
    /// guess why their plan is not offered.
    /// </summary>
    public static IReadOnlyList<string> PackageIds =>
        Catalogs.Value.Keys.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>The features of a package, or an empty list for packages without a catalogue.</summary>
    public static IReadOnlyList<AdminCapabilityOptionDto> For(string? packageId) =>
        packageId is not null && Catalogs.Value.TryGetValue(packageId.Trim(), out IReadOnlyList<AdminCapabilityOptionDto>? catalog) ? catalog : [];

    private static IReadOnlyDictionary<string, IReadOnlyList<AdminCapabilityOptionDto>> Load()
    {
        Assembly assembly = typeof(PackageCapabilityCatalog).Assembly;
        Dictionary<string, IReadOnlyList<AdminCapabilityOptionDto>> catalogs = new(StringComparer.OrdinalIgnoreCase);
        foreach (string name in assembly.GetManifestResourceNames()
                     .Where(n => n.StartsWith(ResourcePrefix, StringComparison.Ordinal) && n.EndsWith(ResourceSuffix, StringComparison.Ordinal)))
        {
            using Stream stream = assembly.GetManifestResourceStream(name)!;
            catalogs[name[ResourcePrefix.Length..^ResourceSuffix.Length]] =
                JsonSerializer.Deserialize<List<AdminCapabilityOptionDto>>(stream, Json) ?? [];
        }

        return catalogs;
    }
}
