using UMBFY.Umbraco.EnvironmentManager.Domain.Approval;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

public interface IApprovalRequestStore
{
    Task<ApprovalRequest> SaveAsync(ApprovalRequest request, CancellationToken cancellationToken = default);

    Task<ApprovalRequest?> GetByIdAsync(Guid requestId, CancellationToken cancellationToken = default);

    Task<ApprovalRequest?> GetLatestForPlanAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalRequest>> ListForPlanAsync(Guid planId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ApprovalRequest>> ListAsync(
        Guid? planId = null,
        Guid? sourceEnvironmentId = null,
        Guid? targetEnvironmentId = null,
        ApprovalRequestStatus? status = null,
        int skip = 0,
        int take = 50,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Atomically replace request when concurrency token matches. Returns null on conflict.
    /// </summary>
    Task<ApprovalRequest?> TryUpdateAsync(ApprovalRequest request, int expectedConcurrencyToken, CancellationToken cancellationToken = default);
}
