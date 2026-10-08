using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Domain.Execution;

/// <summary>Target-side replay-protection receipt. Contains no secrets.</summary>
public sealed class RemoteExecutionReceipt
{
    public RemoteExecutionReceipt(
        Guid deploymentId,
        string stepFingerprint,
        string targetIdentity,
        DeploymentStepStatus status,
        StepResult? result,
        DateTimeOffset recordedUtc)
    {
        DeploymentId = deploymentId;
        StepFingerprint = Ensure.NotEmpty(stepFingerprint, nameof(stepFingerprint));
        TargetIdentity = Ensure.NotEmpty(targetIdentity, nameof(targetIdentity));
        Status = status;
        Result = result;
        RecordedUtc = recordedUtc;
    }

    public Guid DeploymentId { get; }
    public string StepFingerprint { get; }
    public string TargetIdentity { get; }
    public DeploymentStepStatus Status { get; }
    public StepResult? Result { get; }
    public DateTimeOffset RecordedUtc { get; }

    public string IdempotencyKey => $"{DeploymentId:D}:{StepFingerprint}";
}
