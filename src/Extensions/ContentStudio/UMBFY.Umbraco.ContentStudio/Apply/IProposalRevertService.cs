using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Apply;

public interface IProposalRevertService
{
    Task<RevertAvailabilityView> GetAvailabilityAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<RevertPreflightView> PreflightAsync(
        Guid applyId,
        IUser user,
        CancellationToken cancellationToken = default);

    Task<ApplyOutcomeView> RevertAsync(
        Guid applyId,
        string? idempotencyKey,
        IUser user,
        CancellationToken cancellationToken = default);

    /// <summary>Bounded retention sweep: purge expired before/after values, keep hashes.</summary>
    Task<int> PurgeExpiredValuesAsync(CancellationToken cancellationToken = default);
}
