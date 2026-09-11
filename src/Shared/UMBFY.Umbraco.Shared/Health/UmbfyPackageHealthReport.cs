namespace UMBFY.Umbraco.Shared.Health;

public sealed class UmbfyPackageHealthReport
{
    public required string PackageId { get; init; }
    public required UmbfyPackageHealthStatus Status { get; init; }
    public string? Summary { get; init; }
    public IReadOnlyList<string> Details { get; init; } = [];
}
