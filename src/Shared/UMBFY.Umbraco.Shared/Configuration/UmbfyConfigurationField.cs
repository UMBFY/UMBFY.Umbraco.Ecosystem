namespace UMBFY.Umbraco.Shared.Configuration;

public sealed class UmbfyConfigurationField
{
    public required string Key { get; init; }
    public required string Label { get; init; }
    public string? Description { get; init; }
    public required UmbfyConfigurationFieldType Type { get; init; }
    public bool Required { get; init; }
    public bool ReadOnly { get; init; }
    public bool Sensitive { get; init; }
    public int? Min { get; init; }
    public int? Max { get; init; }
    public IReadOnlyList<UmbfyConfigurationSelectOption>? Options { get; init; }
}
