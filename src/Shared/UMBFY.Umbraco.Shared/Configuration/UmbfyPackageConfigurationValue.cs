namespace UMBFY.Umbraco.Shared.Configuration;

public sealed class UmbfyPackageConfigurationValue
{
    public required string PackageId { get; init; }
    /// <summary>Flat key/value map. Secrets must be omitted or represented as configured flags.</summary>
    public required IReadOnlyDictionary<string, object?> Values { get; init; }
}
