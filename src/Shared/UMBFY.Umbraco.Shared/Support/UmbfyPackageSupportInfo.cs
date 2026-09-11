namespace UMBFY.Umbraco.Shared.Support;

/// <summary>Local support foundation metadata. Remote submission is intentionally out of scope.</summary>
public sealed class UmbfyPackageSupportInfo
{
    public required string PackageId { get; init; }
    public string? DocumentationUrl { get; init; }
    public string? IssuesUrl { get; init; }
    public IReadOnlyList<string> AvailableActions { get; init; } = [];
}
