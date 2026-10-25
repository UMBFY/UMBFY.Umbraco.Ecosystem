using UMBFY.Umbraco.EnvironmentManager.Domain.Execution;
using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Sends one already-approved promotion step to a remote environment's mutation/step endpoint.
/// This is not a general remote mutation gateway.
/// </summary>
public interface IRemoteMutationStepClient
{
    Task<StepResult> ExecuteAsync(
        RemoteConnectionRequest connection,
        RemoteMutationStepRequest step,
        CancellationToken cancellationToken = default);
}

public sealed record RemoteMutationStepRequest(
    Guid DeploymentId,
    string StepFingerprint,
    string ExpectedTargetIdentity,
    PlanOperation Operation,
    SnapshotItemKind Kind,
    string Identity,
    string? LogicalAlias,
    string? ExpectedFingerprint,
    string? CanonicalData);
