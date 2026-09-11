namespace UMBFY.Umbraco.Hub.Api.Models;

public sealed class HubConfigurationFieldResponseModel
{
    public required string Key { get; init; }
    public required string Label { get; init; }
    public string? Description { get; init; }
    public required string Type { get; init; }
    public required bool Required { get; init; }
    public required bool ReadOnly { get; init; }
    public required bool Sensitive { get; init; }
    public int? Min { get; init; }
    public int? Max { get; init; }
    public IReadOnlyList<HubConfigurationSelectOptionResponseModel>? Options { get; init; }
}

public sealed class HubConfigurationSelectOptionResponseModel
{
    public required string Value { get; init; }
    public required string Label { get; init; }
}
