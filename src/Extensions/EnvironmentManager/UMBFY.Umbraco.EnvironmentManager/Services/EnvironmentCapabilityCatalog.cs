using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// ENV-01 capability catalog. Local installation advertises only implemented capabilities.
/// </summary>
public sealed class EnvironmentCapabilityCatalog : IEnvironmentCapabilityCatalog
{
    private readonly IEnvironmentRegistry _registry;

    public EnvironmentCapabilityCatalog(IEnvironmentRegistry registry)
    {
        _registry = Ensure.NotNull(registry, nameof(registry));
    }

    public EnvironmentCapabilitySet GetLocalCapabilities()
    {
        // Local installation id is not a registered environment; use empty GUID sentinel replaced by caller when needed.
        return CreateEnv01Set(Guid.Parse("00000000-0000-0000-0000-000000000001"));
    }

    public async Task<EnvironmentCapabilitySet> GetAsync(
        Guid environmentId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        ManagedEnvironment? environment = await _registry.GetByIdAsync(environmentId, cancellationToken)
            .ConfigureAwait(false);

        if (environment is null)
        {
            return EnvironmentCapabilitySet.Empty(environmentId);
        }

        if (environment.Connection.DiscoveredCapabilities.Count > 0)
        {
            IEnumerable<EnvironmentCapability> mapped = environment.Connection.DiscoveredCapabilities
                .Select(name =>
                {
                    if (Enum.TryParse<EnvironmentCapabilityKind>(name, ignoreCase: true, out var kind))
                    {
                        return new EnvironmentCapability(kind, isAvailable: true);
                    }

                    return null;
                })
                .Where(c => c is not null)
                .Cast<EnvironmentCapability>();

            return new EnvironmentCapabilitySet(environmentId, mapped);
        }

        return EnvironmentCapabilitySet.Empty(environmentId);
    }

    public static EnvironmentCapabilitySet CreateEnv01Set(Guid environmentId) =>
        CreateEnv02Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv02Set(Guid environmentId) =>
        CreateEnv07Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv03Set(Guid environmentId) =>
        CreateEnv07Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv04Set(Guid environmentId) =>
        CreateEnv07Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv05Set(Guid environmentId) =>
        CreateEnv07Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv06Set(Guid environmentId) =>
        CreateEnv08Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv07Set(Guid environmentId) =>
        CreateEnv08Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv08Set(Guid environmentId) =>
        CreateEnv09Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv09Set(Guid environmentId) =>
        CreateEnv10Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv10Set(Guid environmentId) =>
        CreateEnv11Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv11Set(Guid environmentId) =>
        CreateEnv12Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv12Set(Guid environmentId) =>
        CreateEnv13Set(environmentId);

    public static EnvironmentCapabilitySet CreateEnv13Set(Guid environmentId) =>
        new(
            environmentId,
            [
                new EnvironmentCapability(EnvironmentCapabilityKind.Health, true, "ENV-01 health probe"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Identity, true, "ENV-01 remote identity"),
                new EnvironmentCapability(EnvironmentCapabilityKind.CapabilityDiscovery, true, "ENV-01 capability discovery"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Snapshot, true, "ENV-02 read-only snapshot"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Compare, true, "ENV-03 read-only comparison"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Drift, true, "ENV-04 read-only drift detection"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Dependencies, true, "ENV-05 read-only dependency graph"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Impact, true, "ENV-06 read-only impact analysis"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Plan, true, "ENV-07 read-only promotion planning"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Approval, true, "ENV-08 read-only approval governance"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Promotion, true, "ENV-09 controlled promotion execution"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Verification, true, "ENV-10 post-promotion verification"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Recovery, true, "ENV-11 rollback recovery"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Dashboard, true, "ENV-12 dashboard and setup UX"),
                new EnvironmentCapability(EnvironmentCapabilityKind.Cluster, true, "ENV-13 cluster coordination"),
            ]);

    public static IReadOnlyList<string> LocalCapabilityNames { get; } =
    [
        nameof(EnvironmentCapabilityKind.Health),
        nameof(EnvironmentCapabilityKind.Identity),
        nameof(EnvironmentCapabilityKind.CapabilityDiscovery),
        nameof(EnvironmentCapabilityKind.Snapshot),
        nameof(EnvironmentCapabilityKind.Compare),
        nameof(EnvironmentCapabilityKind.Drift),
        nameof(EnvironmentCapabilityKind.Dependencies),
        nameof(EnvironmentCapabilityKind.Impact),
        nameof(EnvironmentCapabilityKind.Plan),
        nameof(EnvironmentCapabilityKind.Approval),
        nameof(EnvironmentCapabilityKind.Promotion),
        nameof(EnvironmentCapabilityKind.Verification),
        nameof(EnvironmentCapabilityKind.Recovery),
        nameof(EnvironmentCapabilityKind.Dashboard),
        nameof(EnvironmentCapabilityKind.Cluster),
    ];
}
