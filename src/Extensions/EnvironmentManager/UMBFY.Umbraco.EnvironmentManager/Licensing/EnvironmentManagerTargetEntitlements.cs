using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.Shared.Licensing;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;

namespace UMBFY.Umbraco.EnvironmentManager.Licensing;

/// <summary>Licence decision for an operation that changes a target environment.</summary>
public interface IEnvironmentManagerTargetEntitlements
{
    /// <summary>
    /// As the entitlement service decides, but a development host is free only while the target is one too.
    /// An error denies, as <see cref="EntitlementResponses.EvaluateSafeAsync"/> does.
    /// </summary>
    Task<EntitlementDecision> EvaluateAsync(
        string capability,
        Guid targetEnvironmentId,
        CancellationToken cancellationToken = default);
}

/// <inheritdoc />
public sealed class EnvironmentManagerTargetEntitlements : IEnvironmentManagerTargetEntitlements
{
    /// <summary>What someone reads who works on localhost, where everything else is free.</summary>
    public const string LiveTargetReason =
        "The target is not a development site, so this needs a paid licence. Targets on localhost or *.test are free.";

    private readonly EnvironmentManagerEntitlementService _entitlements;
    private readonly IEnvironmentRegistry _registry;

    public EnvironmentManagerTargetEntitlements(
        EnvironmentManagerEntitlementService entitlements,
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
        if (!decision.Allowed || decision.Edition != EnvironmentManagerDevelopmentHost.Edition)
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
                .EvaluateLicenceAsync(capability, cancellationToken)
                .ConfigureAwait(false);
            return licensed.Allowed
                ? licensed
                : EntitlementDecision.Deny(
                    licensed.PackageId, licensed.Capability, LiveTargetReason, licensed.Edition, licensed.LicenseState);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return EntitlementDecision.Deny(
                EnvironmentManagerConstants.PackageId,
                capability,
                "Entitlement evaluation failed unexpectedly.",
                state: UmbfyLicenseState.Unavailable);
        }
    }

    /// <summary>An environment without an address is this site. One that is not registered is never "development".</summary>
    private static bool IsDevelopment(ManagedEnvironment? target) =>
        target is not null && (target.Endpoint is null || UmbfyLicenseHosts.IsDevelopment(target.Endpoint.Host));
}
