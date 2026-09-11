namespace UMBFY.Umbraco.Shared.Configuration;

public sealed class UmbfyPackageConfigurationDefinition
{
    public required string PackageId { get; init; }
    public required string Title { get; init; }
    public string? Description { get; init; }
    /// <summary>Optional custom Lit element tag for specialized configuration UI.</summary>
    public string? CustomElement { get; init; }
    public required IReadOnlyList<UmbfyConfigurationCategory> Categories { get; init; }
}
