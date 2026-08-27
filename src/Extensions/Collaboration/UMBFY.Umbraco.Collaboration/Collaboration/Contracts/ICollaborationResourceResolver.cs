using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Contracts;

public interface ICollaborationResourceResolver
{
    bool TryResolve(string key, out CollaborationResource resource);

    /// <summary>
    /// Validates and normalizes a client resource claim. Display names are resolved server-side.
    /// </summary>
    ResourceResolutionResult ResolveClaim(ResourcePresenceClaim claim);
}

public sealed record ResourceResolutionResult(
    bool Success,
    ResolvedResourcePresence? Resource,
    string? Error)
{
    public static ResourceResolutionResult Ok(ResolvedResourcePresence resource) =>
        new(true, resource, null);

    public static ResourceResolutionResult Fail(string error) =>
        new(false, null, error);
}
