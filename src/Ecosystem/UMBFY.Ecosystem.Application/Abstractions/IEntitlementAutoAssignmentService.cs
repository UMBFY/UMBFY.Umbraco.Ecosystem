namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>
/// Puts an entitlement to work on the organization's sites without the customer having to.
/// </summary>
/// <remarks>
/// An entitlement and a licensed site are two different things: buying, starting a trial or being
/// granted a plan creates capacity, and the site stays unlicensed until someone assigns it. Nothing
/// says so, so the common outcome is a customer who has paid and a site that behaves as though they
/// had not.
///
/// Where the answer is not in doubt this closes the gap by itself. It never guesses: with more
/// candidate sites than remaining capacity it assigns nothing and leaves the choice to the customer,
/// because picking the wrong site is worse than picking none.
/// </remarks>
public interface IEntitlementAutoAssignmentService
{
    /// <summary>Assigns what can be assigned without ambiguity. Safe to call repeatedly.</summary>
    Task<EntitlementAutoAssignmentResult> AutoAssignAsync(
        Guid entitlementId,
        CancellationToken cancellationToken = default);
}

/// <param name="Assigned">Installations newly assigned by this call.</param>
/// <param name="RemainingCapacity">Installations the entitlement could still cover.</param>
/// <param name="AwaitingChoice">
/// Candidate sites that were left alone because they outnumber the remaining capacity, so the
/// customer has to choose. Zero when nothing is pending.
/// </param>
public readonly record struct EntitlementAutoAssignmentResult(
    int Assigned,
    int RemainingCapacity,
    int AwaitingChoice);
