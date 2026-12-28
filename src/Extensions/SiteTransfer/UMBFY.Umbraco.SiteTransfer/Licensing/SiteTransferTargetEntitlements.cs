using UMBFY.Umbraco.SiteTransfer.Contracts;
using UMBFY.Umbraco.SiteTransfer.Domain.Environments;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.SiteTransfer.Licensing;

/// <summary>Licence decision for an operation that changes a target environment.</summary>
public interface ISiteTransferTargetEntitlements
{
    /// <summary>
    /// As the entitlement service decides, but a development host is free only while the target is one too, and a licence
    /// for a domain has to cover this site and the target.
    /// An error denies, as <see cref="EntitlementResponses.EvaluateSafeAsync"/> does.
    /// </summary>
    Task<EntitlementDecision> EvaluateAsync(
        string capability,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class SiteTransferTargetEntitlements : ISiteTransferTargetEntitlements
{
    /// <summary>What someone reads who works on localhost, where everything else is free.</summary>
    public const string LiveTargetReason =
        "The target is not a development site, so this needs a paid licence. Targets on localhost or *.test are free.";

    private readonly SiteTransferEntitlementService _entitlements;
    private readonly IEnvironmentRegistry _registry;

    public SiteTransferTargetEntitlements(
        SiteTransferEntitlementService entitlements,
        IEnvironmentRegistry registry)
    {
        _entitlements = entitlements;
        _registry = registry;
    }

    public async Task<EntitlementDecision> EvaluateAsync(
        string capability,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default)
    {
        EntitlementDecision decision = await EntitlementResponses
            .EvaluateSafeAsync(_entitlements, capability, cancellationToken)
            .ConfigureAwait(false);
        if (!decision.Allowed)
        {
            return decision;
        }

        try
        {
            ManagedEnvironment? target = await _registry
                .GetByIdAsync(targetEnvironmentId, cancellationToken)
                .ConfigureAwait(false);
            if (IsDevelopment(target))
            {
                return decision;
            }

            EntitlementDecision licensed = await _entitlements
                .EvaluateLicenceAsync(capability, target?.Endpoint?.Host, cancellationToken)
                .ConfigureAwait(false);

            // A licence that says no gives its own reason.
            return licensed.Allowed || licensed.LicenseState == UmbfyLicenseState.Active
                ? licensed
                : EntitlementDecision.Deny(
                    licensed.PackageId, licensed.Capability, LiveTargetReason, licensed.Edition, licensed.LicenseState);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return EntitlementDecision.Deny(
                SiteTransferConstants.PackageId,
                capability,
                "Entitlement evaluation failed unexpectedly.",
                state: UmbfyLicenseState.Unavailable);
        }
    }

    /// <summary>An environment without an address is this site. One that is not registered is never "development".</summary>
    private static bool IsDevelopment(ManagedEnvironment? target) =>
        target is not null && (target.Endpoint is null || UmbfyLicenseHosts.IsDevelopment(target.Endpoint.Host));
}
