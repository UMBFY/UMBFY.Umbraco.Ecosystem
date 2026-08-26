using UMBFY.Umbraco.Collaboration.Contracts;
using UMBFY.Umbraco.Collaboration.Presence;
using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Services;

/// <summary>
/// Umbraco-neutral resource identity validation/normalization for COL-03.
/// Display names are not taken from client claims.
/// </summary>
public sealed class CollaborationResourceResolver : ICollaborationResourceResolver
{
    private static readonly HashSet<CollaborationResourceType> PresenceSupportedTypes =
    [
        CollaborationResourceType.Content,
        CollaborationResourceType.Media,
    ];

    private readonly ICollaborationResourceDisplayNameLookup? _displayNameLookup;

    public CollaborationResourceResolver(ICollaborationResourceDisplayNameLookup? displayNameLookup = null)
    {
        _displayNameLookup = displayNameLookup;
    }

    public bool TryResolve(string key, out CollaborationResource resource)
    {
        resource = default!;
        if (string.IsNullOrWhiteSpace(key))
        {
            return false;
        }

        try
        {
            resource = CollaborationResource.Parse(key);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public ResourceResolutionResult ResolveClaim(ResourcePresenceClaim claim)
    {
        ArgumentNullException.ThrowIfNull(claim);
        ResourcePresenceClaim.ValidateBounds(claim);

        if (string.IsNullOrWhiteSpace(claim.ResourceType) || string.IsNullOrWhiteSpace(claim.ResourceId))
        {
            return ResourceResolutionResult.Fail("Resource type and id are required.");
        }

        if (!Enum.TryParse(claim.ResourceType.Trim(), ignoreCase: true, out CollaborationResourceType type))
        {
            return ResourceResolutionResult.Fail($"Unsupported resource type '{claim.ResourceType}'.");
        }

        if (!PresenceSupportedTypes.Contains(type))
        {
            return ResourceResolutionResult.Fail($"Resource type '{type}' is not enabled for presence.");
        }

        if (!Guid.TryParse(claim.ResourceId.Trim(), out Guid guid) || guid == Guid.Empty)
        {
            return ResourceResolutionResult.Fail("Resource id must be a non-empty GUID.");
        }

        string normalizedId = guid.ToString("D");
        CollaborationResource resource = new(type, normalizedId);

        // Client ClaimedDisplayName is intentionally ignored (injection / spoofing prevention).
        string? displayName = _displayNameLookup?.TryGetDisplayName(resource);
        return ResourceResolutionResult.Ok(new ResolvedResourcePresence(resource, displayName));
    }
}

/// <summary>
/// Optional Umbraco-side display name lookup. Absence is safe — labels fall back to type.
/// </summary>
public interface ICollaborationResourceDisplayNameLookup
{
    string? TryGetDisplayName(CollaborationResource resource);
}
