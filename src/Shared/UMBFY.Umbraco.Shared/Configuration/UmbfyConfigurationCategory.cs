namespace UMBFY.Umbraco.Shared.Configuration;

public sealed class UmbfyConfigurationCategory
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public required IReadOnlyList<UmbfyConfigurationField> Fields { get; init; }
}
