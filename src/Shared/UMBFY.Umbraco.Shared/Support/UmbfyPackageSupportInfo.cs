namespace UMBFY.Umbraco.Shared.Support;

/// <summary>Local support metadata contributed by packages or derived by Hub.</summary>
public sealed class UmbfyPackageSupportInfo
{
    public required string PackageId { get; init; }

    public string? SupportUrl { get; init; }

    public string? DocumentationUrl { get; init; }

    public string? IssuesUrl { get; init; }

    public bool DiagnosticsAvailable { get; init; }

    public IReadOnlyList<string> AvailableActions { get; init; } = [];
}
