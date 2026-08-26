namespace UMBFY.Umbraco.Collaboration.Resources;

/// <summary>
/// Client resource claim. Not authoritative for access control or display names.
/// </summary>
public sealed class ResourcePresenceClaim
{
    public const int MaxTypeLength = 32;
    public const int MaxIdLength = 128;
    public const int MaxClaimedNameLength = 200;

    public string? ResourceType { get; init; }

    public string? ResourceId { get; init; }

    /// <summary>
    /// Optional client hint. Ignored for identity and not trusted for UI labels.
    /// </summary>
    public string? ClaimedDisplayName { get; init; }

    public static void ValidateBounds(ResourcePresenceClaim? claim)
    {
        if (claim is null)
        {
            throw new ArgumentNullException(nameof(claim));
        }

        if (claim.ResourceType is { Length: > MaxTypeLength })
        {
            throw new ArgumentOutOfRangeException(nameof(claim.ResourceType), "Resource type exceeds maximum length.");
        }

        if (claim.ResourceId is { Length: > MaxIdLength })
        {
            throw new ArgumentOutOfRangeException(nameof(claim.ResourceId), "Resource id exceeds maximum length.");
        }

        if (claim.ClaimedDisplayName is { Length: > MaxClaimedNameLength })
        {
            throw new ArgumentOutOfRangeException(
                nameof(claim.ClaimedDisplayName),
                "Claimed display name exceeds maximum length.");
        }
    }
}
