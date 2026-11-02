namespace UMBFY.Umbraco.ContentGuard.Api.Models;

public sealed class ContentGuardIndexStatusResponseModel
{
    public required string Status { get; init; }
    public required bool IsRebuilding { get; init; }
    public required bool IsHealthy { get; init; }
    public required bool RebuildRequired { get; init; }
    public required int EdgeCount { get; init; }
    public required int SourceCount { get; init; }
    public DateTimeOffset? LastSuccessfulIndexUtc { get; init; }
    public DateTimeOffset? LastRebuildCompletedUtc { get; init; }
    public string? LastErrorSummary { get; init; }
    public required string SchemaVersion { get; init; }
    public required bool CanRebuild { get; init; }

    /// <summary>Package license usability for premium Content Guard features.</summary>
    public ContentGuardLicenseStatusResponseModel? License { get; init; }
}

public sealed class ContentGuardIndexRebuildResponseModel
{
    public required string Acceptance { get; init; }
    public required ContentGuardIndexStatusResponseModel Index { get; init; }
}
