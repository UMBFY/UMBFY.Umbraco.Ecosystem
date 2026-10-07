using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IEnvironmentApprovalService
{
    Task<ApprovalRequest> RequestApprovalAsync(Guid planId, string actor, CancellationToken cancellationToken = default);

    Task<ApprovalRequest?> GetRequestAsync(Guid requestId, CancellationToken cancellationToken = default);

    Task<ApprovalRequest?> GetLatestForPlanAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalEvent>> GetHistoryAsync(Guid requestId, CancellationToken cancellationToken = default);

    Task<ApprovalRequest> ApproveAsync(
        Guid requestId,
        string actor,
        string? comment = null,
        bool destructiveAcknowledged = false,
        bool criticalRiskAcknowledged = false,
        CancellationToken cancellationToken = default);

    Task<ApprovalRequest> RejectAsync(
        Guid requestId,
        string actor,
        string reason,
        CancellationToken cancellationToken = default);

    Task<ApprovalRequest> CancelAsync(
        Guid requestId,
        string actor,
        string? reason = null,
        CancellationToken cancellationToken = default);

    Task<ExecutionEligibility> GetExecutionEligibilityAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<ApprovalRequest?> RevalidateAndInvalidateIfNeededAsync(Guid planId, CancellationToken cancellationToken = default);
}
