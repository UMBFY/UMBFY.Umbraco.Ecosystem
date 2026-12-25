using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Apply;

public interface IProposalApplyService
{
    Task<ApplyPreflightView> PreflightAsync(
        Guid proposalId,
        int expectedRevision,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ApplyOutcomeView> ApplyAsync(
        Guid proposalId,
        int expectedRevision,
        string? idempotencyKey,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ApplyOutcomeView?> GetOutcomeAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ApplyHistoryView> ListHistoryAsync(
        IUser user,
        Guid? contentKey,
        Guid? proposalId,
        int skip,
        int take,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Completes package bookkeeping for an apply whose draft write already succeeded
    /// (outcome BookkeepingIncomplete) when the live draft still matches the recorded
    /// applied values. Never writes content. Mismatch → conflict (no overwrite).
    /// </summary>
    Task<ApplyOutcomeView> ReconcileApplyBookkeepingAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken = default);
}
