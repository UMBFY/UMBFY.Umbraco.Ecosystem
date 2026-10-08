using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Strongly typed schema mutation boundary. No arbitrary JSON/command/script execution.
/// Implementations must use supported Umbraco APIs only — never direct DB table writes.
/// </summary>
public interface ISchemaMutationAdapter
{
    bool Supports(SnapshotItemKind kind, PlanOperation operation);

    Task<MutationInspectResult> InspectAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        CancellationToken cancellationToken = default);

    Task<StepResult> CreateAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        string canonicalData,
        CancellationToken cancellationToken = default);

    Task<StepResult> UpdateAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        string expectedFingerprint,
        string canonicalData,
        CancellationToken cancellationToken = default);

    Task<StepResult> DeleteAsync(
        SnapshotItemKind kind,
        string identity,
        string? logicalAlias,
        string expectedFingerprint,
        CancellationToken cancellationToken = default);
}

public sealed record MutationInspectResult(
    bool Exists,
    string? Fingerprint,
    string? CanonicalData,
    string? ResolvedIdentity);
