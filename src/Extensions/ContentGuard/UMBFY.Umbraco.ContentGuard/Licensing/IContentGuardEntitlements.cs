using UMBFY.Umbraco.Shared.Licensing;

namespace UMBFY.Umbraco.ContentGuard.Licensing;

/// <summary>Outcome of a capability check, with enough detail for the UI to explain itself.</summary>
public sealed record ContentGuardEntitlement
{
    public required string Capability { get; init; }

    public required bool Granted { get; init; }

    /// <summary>Edition the decision was made against; "Free" when there is no usable licence.</summary>
    public required string Edition { get; init; }

    /// <summary>Why it was refused, for the UI. Null when granted.</summary>
    public string? Reason { get; init; }

    /// <summary>Where the customer manages the subscription, when the licence context knows.</summary>
    public string? ManageSubscriptionUrl { get; init; }
}

/// <summary>
/// Asks whether this installation may use a Content Guard capability.
///
/// Never throws and never blocks a site: an unavailable licence resolves to the
/// Free matrix, so protective features degrade to their free behaviour instead of
/// refusing content operations (REVIEW.md R-BEH-2, R-BEH-3, R-DATA-5).
/// </summary>
public interface IContentGuardEntitlements
{
    Task<ContentGuardEntitlement> EvaluateAsync(string capability, CancellationToken cancellationToken = default);

    /// <summary>Convenience for call sites that only need the boolean.</summary>
    Task<bool> IsGrantedAsync(string capability, CancellationToken cancellationToken = default);

    /// <summary>The licence as the gate currently sees it, for status endpoints.</summary>
    Task<UmbfyLicenseInfo> GetLicenseAsync(CancellationToken cancellationToken = default);
}
