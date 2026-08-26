using UMBFY.Umbraco.Collaboration.Domain;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Contracts;

/// <summary>
/// Resolves the current persisted revision for a collaboration resource.
/// Umbraco-specific mapping lives in the integration implementation.
/// </summary>
public interface ICollaborationResourceRevisionResolver
{
    /// <summary>
    /// Returns the current opaque revision token, or null when resolution fails.
    /// Must not fabricate a revision.
    /// </summary>
    Task<ResourceRevision?> TryResolveAsync(
        CollaborationResource resource,
        CancellationToken cancellationToken = default);
}
