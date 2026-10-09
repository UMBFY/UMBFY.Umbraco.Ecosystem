namespace UMBFY.Umbraco.StarterKit.Core;

/// <summary>
/// Host configuration for UMBFY Starter Kit.
/// </summary>
public sealed class StarterKitOptions
{
    public const string SectionName = "UMBFY:StarterKit";

    /// <summary>
    /// Theme id resolved when no request-scoped override is active.
    /// </summary>
    public string ActiveThemeId { get; set; } = StarterKitConstants.DefaultThemeId;

    /// <summary>
    /// When true, composer registers the neutral demonstration theme and text-section component.
    /// </summary>
    public bool RegisterBuiltInDefaults { get; set; } = true;

    /// <summary>
    /// Trusted local root for generated theme assets (immutable CSS + manifests).
    /// Defaults to a temp directory when unset.
    /// </summary>
    public string AssetStorageRoot { get; set; } = string.Empty;

    /// <summary>
    /// Optional absolute CDN/origin base URL (https recommended). When empty, assets are
    /// served from the local <c>/assets/umbfy/…</c> endpoint.
    /// </summary>
    public string? AssetPublicBaseUrl { get; set; }

    /// <summary>
    /// When true, provision SK-05 Element Types / Block Grid demo schema at runtime start.
    /// Default false — validation hosts enable explicitly.
    /// </summary>
    public bool AutoInstallComponentSchema { get; set; }
}
