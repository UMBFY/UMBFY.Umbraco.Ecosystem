namespace UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;

/// <summary>
/// Capability discovery result for an environment. ENV-00 seeds an empty/unknown set;
/// remote probing is intentionally out of scope.
/// </summary>
public sealed class EnvironmentCapabilitySet
{
    public EnvironmentCapabilitySet(Guid environmentId, IEnumerable<EnvironmentCapability> capabilities)
    {
        if (environmentId == Guid.Empty)
        {
            throw new ArgumentException("Environment identity must be a non-empty GUID.", nameof(environmentId));
        }

        EnvironmentId = environmentId;
        Capabilities = capabilities?.ToArray() ?? throw new ArgumentNullException(nameof(capabilities));
    }

    public Guid EnvironmentId { get; }

    public IReadOnlyList<EnvironmentCapability> Capabilities { get; }

    public static EnvironmentCapabilitySet Empty(Guid environmentId) =>
        new(environmentId, Array.Empty<EnvironmentCapability>());

    public bool Supports(EnvironmentCapabilityKind kind) =>
        Capabilities.Any(c => c.Kind == kind && c.IsAvailable);
}
