using UMBFY.Umbraco.EnvironmentManager.Domain.Planning;
using UMBFY.Umbraco.EnvironmentManager.Domain.Snapshots;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>Structured per-step result. Must not store secrets.</summary>
public sealed class StepResult
{
    public StepResult(
        bool success,
        PlanOperation operation,
        SnapshotItemKind kind,
        string identity,
        string? beforeFingerprint,
        string? expectedFingerprint,
        string? observedFingerprint,
        string message,
        DeploymentFailureCode failureCode = DeploymentFailureCode.None,
        string? evidence = null)
    {
        Success = success;
        Operation = operation;
        Kind = kind;
        Identity = identity ?? string.Empty;
        BeforeFingerprint = string.IsNullOrWhiteSpace(beforeFingerprint) ? null : beforeFingerprint.Trim();
        ExpectedFingerprint = string.IsNullOrWhiteSpace(expectedFingerprint) ? null : expectedFingerprint.Trim();
        ObservedFingerprint = string.IsNullOrWhiteSpace(observedFingerprint) ? null : observedFingerprint.Trim();
        Message = message ?? string.Empty;
        FailureCode = failureCode;
        Evidence = string.IsNullOrWhiteSpace(evidence) ? null : evidence.Trim();
    }

    public bool Success { get; }
    public PlanOperation Operation { get; }
    public SnapshotItemKind Kind { get; }
    public string Identity { get; }
    public string? BeforeFingerprint { get; }
    public string? ExpectedFingerprint { get; }
    public string? ObservedFingerprint { get; }
    public string Message { get; }
    public DeploymentFailureCode FailureCode { get; }
    public string? Evidence { get; }
}
