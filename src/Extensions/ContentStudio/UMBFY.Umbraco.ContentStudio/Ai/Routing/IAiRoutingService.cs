using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Ai.Routing;

/// <summary>Which AI model does which work, and which one continues when a limit is reached.</summary>
public interface IAiRoutingService
{
    /// <summary>What this person can choose on a website. Contains no settings and no credential state.</summary>
    Task<AiChoicesView> GetAsync(Guid siteRootKey, IUser user, CancellationToken cancellationToken = default);

    Task<AiChoicesView> SaveAsync(AiDefaultsWriteRequest request, IUser user, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AiConnectorView>> ListConnectorsAsync(CancellationToken cancellationToken = default);

    /// <summary>Off stops every connection of the package. On brings each one back as it was.</summary>
    Task SetConnectorEnabledAsync(string providerId, bool enabled, Guid actorKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// Checks the choice for one job and freezes what may continue after it. Throws when the connection is not available to the
    /// person on this website, or does not allow the model.
    /// </summary>
    Task<AiRoute> ResolveAsync(
        string task, Guid siteRootKey, Guid connectionId, string? modelId, IUser user, CancellationToken cancellationToken = default);
}
