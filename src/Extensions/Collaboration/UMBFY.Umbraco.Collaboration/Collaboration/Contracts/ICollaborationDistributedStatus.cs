namespace UMBFY.Umbraco.Collaboration.Contracts;

/// <summary>
/// Redis-free distributed Collaboration status for Hub diagnostics and other consumers
/// that must not take a StackExchange.Redis dependency.
/// </summary>
public interface ICollaborationDistributedStatus
{
    bool IsDistributedEnabled { get; }

    /// <summary>True when a live connection to the distributed store is available.</summary>
    bool IsStoreReachable { get; }
}
