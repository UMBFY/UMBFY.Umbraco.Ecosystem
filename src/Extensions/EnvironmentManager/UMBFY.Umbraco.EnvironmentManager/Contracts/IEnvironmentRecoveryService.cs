using UMBFY.Umbraco.EnvironmentManager.Domain.Recovery;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// ENV-11 recovery assessment, planning, approval, and execution.
/// Clients never supply recovery steps — only deployment/assessment/plan ids.
/// </summary>
public interface IEnvironmentRecoveryService
{
    Task<RecoveryAssessment> AssessAsync(
        Guid deploymentId,
        string actor,
        RecoveryMode mode = RecoveryMode.FullManagedState,
        IReadOnlyList<string>? selectedKeys = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecoveryAssessment>> ListAssessmentsAsync(
        Guid deploymentId,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<RecoveryAssessment?> GetAssessmentAsync(Guid assessmentId, CancellationToken cancellationToken = default);

    Task<RecoveryPlan> CreatePlanAsync(
        Guid assessmentId,
        string actor,
        RecoveryMode mode = RecoveryMode.FullManagedState,
        IReadOnlyList<string>? selectedKeys = null,
        CancellationToken cancellationToken = default);

    Task<RecoveryPlan?> GetPlanAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<RecoveryApproval> RequestApprovalAsync(
        Guid recoveryPlanId,
        string actor,
        CancellationToken cancellationToken = default);

    Task<RecoveryApproval> ApproveAsync(
        Guid approvalId,
        string actor,
        string? comment,
        bool destructiveAck,
        bool criticalAck,
        CancellationToken cancellationToken = default);

    Task<RecoveryApproval> RejectAsync(
        Guid approvalId,
        string actor,
        string? comment,
        CancellationToken cancellationToken = default);

    Task<RecoveryExecution> ExecuteAsync(
        Guid recoveryPlanId,
        string actor,
        bool productionConfirmed = false,
        CancellationToken cancellationToken = default);

    Task<RecoveryExecution?> GetExecutionAsync(Guid executionId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecoveryExecution>> ListExecutionsAsync(
        Guid? deploymentId = null,
        Guid? recoveryPlanId = null,
        Guid? targetEnvironmentId = null,
        RecoveryExecutionStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    Task<RecoveryVerification?> GetExecutionVerificationAsync(
        Guid executionId,
        CancellationToken cancellationToken = default);
}
