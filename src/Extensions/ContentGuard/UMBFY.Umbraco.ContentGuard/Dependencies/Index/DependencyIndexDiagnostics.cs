namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

public sealed class DependencyIndexDiagnostics
{
    public int EdgeCount { get; init; }
    public int SourceCount { get; init; }
    public DateTimeOffset? LastRebuildCompletedUtc { get; init; }
    public DateTimeOffset? LastSuccessfulIndexUtc { get; init; }
    public string SchemaVersion { get; init; } = ContentGuardIndexConstants.SchemaVersion;
    public bool IsHealthy { get; init; } = true;
    public bool IsRebuilding { get; init; }
    public string? LastError { get; init; }
    public DateTimeOffset? RebuildStartedUtc { get; init; }
    public int? RebuildProcessedSources { get; init; }
    public int? RebuildTotalSources { get; init; }
    public DateTimeOffset? RebuildLastProgressUtc { get; init; }
}

public sealed class DependencyIndexRebuildResult
{
    public int SourcesScanned { get; init; }
    public int SourcesIndexed { get; init; }
    public int SourcesFailed { get; init; }
    public int EdgesWritten { get; init; }
    public int StaleSourcesRemoved { get; init; }
    public bool Cancelled { get; init; }
    public IReadOnlyList<DependencyIndexItemFailure> Failures { get; init; } = [];
    public DateTimeOffset CompletedUtc { get; init; }
}

public sealed record DependencyIndexItemFailure(Guid SourceKey, string Message);

public sealed class DependencyIndexUpdateResult
{
    public bool Succeeded { get; init; }
    public int EdgesWritten { get; init; }
    public string? Error { get; init; }

    public static DependencyIndexUpdateResult Success(int edgesWritten) =>
        new() { Succeeded = true, EdgesWritten = edgesWritten };

    public static DependencyIndexUpdateResult Failed(string error) =>
        new() { Succeeded = false, Error = error };
}
