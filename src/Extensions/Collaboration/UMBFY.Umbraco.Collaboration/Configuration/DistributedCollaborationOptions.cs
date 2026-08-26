namespace UMBFY.Umbraco.Collaboration.Configuration;

/// <summary>
/// Multi-node Collaboration settings (COL-08). Single-node/dev keeps <see cref="Enabled"/> false.
/// </summary>
public sealed class DistributedCollaborationOptions
{
    public const string SectionName = CollaborationConstants.OptionsSectionName + ":Distributed";

    /// <summary>
    /// When false (default), in-memory presence and local SignalR are used.
    /// When true, Redis presence store + SignalR Redis backplane are required.
    /// </summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// Redis connection string. Prefer <see cref="ConnectionStringName"/> indirection in production.
    /// Never log this value.
    /// </summary>
    public string? ConnectionString { get; set; }

    /// <summary>
    /// Optional name under <c>ConnectionStrings</c> resolved when <see cref="ConnectionString"/> is empty.
    /// </summary>
    public string? ConnectionStringName { get; set; } = "UMBFY.Collaboration";

    /// <summary>
    /// Bounded Redis key prefix. Default keeps Collaboration keys namespaced.
    /// </summary>
    public string KeyPrefix { get; set; } = "umbfy:collaboration:";

    /// <summary>
    /// Optional SignalR/Redis channel + key instance label. Defaults to <see cref="KeyPrefix"/>.
    /// </summary>
    public string? InstanceName { get; set; }

    public void Validate()
    {
        if (!Enabled)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(KeyPrefix))
        {
            throw new InvalidOperationException("Distributed:KeyPrefix must be non-empty when Distributed:Enabled is true.");
        }

        if (KeyPrefix.Length > 64)
        {
            throw new InvalidOperationException("Distributed:KeyPrefix must be at most 64 characters.");
        }
    }
}
