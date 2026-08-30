using UMBFY.Umbraco.Collaboration.Resources;

namespace UMBFY.Umbraco.Collaboration.Presence;

/// <summary>
/// Server-normalized resource identity with optional safe display metadata.
/// Display name is never part of canonical identity.
/// </summary>
public sealed record ResolvedResourcePresence
{
    public ResolvedResourcePresence(CollaborationResource resource, string? displayName)
    {
        Resource = resource ?? throw new ArgumentNullException(nameof(resource));
        DisplayName = string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim();
        if (DisplayName is { Length: > MaxDisplayNameLength })
        {
            DisplayName = DisplayName[..MaxDisplayNameLength];
        }
    }

    public const int MaxDisplayNameLength = 200;

    public CollaborationResource Resource { get; }

    public string ResourceKey => Resource.Key;

    public string? DisplayName { get; }

    public string SafeLabel =>
        DisplayName
        ?? Resource.Type switch
        {
            CollaborationResourceType.Content => "Content",
            CollaborationResourceType.Media => "Media",
            _ => Resource.Key,
        };
}
