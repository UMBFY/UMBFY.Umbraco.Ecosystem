namespace UMBFY.Umbraco.EnvironmentManager.Domain.Capabilities;

/// <summary>Describes whether a capability is known/available for an environment.</summary>
public sealed class EnvironmentCapability
{
    public EnvironmentCapability(EnvironmentCapabilityKind kind, bool isAvailable, string? detail = null)
    {
        Kind = kind;
        IsAvailable = isAvailable;
        Detail = string.IsNullOrWhiteSpace(detail) ? null : detail.Trim();
    }

    public EnvironmentCapabilityKind Kind { get; }

    public bool IsAvailable { get; }

    public string? Detail { get; }
}
