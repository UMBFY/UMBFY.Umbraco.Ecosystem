using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.ContentStudio.Authorization;

/// <summary>
/// Policies Content Studio endpoints declare. Every management controller must carry one of these at class level
/// (enforced by <c>ContentStudioSecurityTests</c>), so an endpoint added without a policy fails the build's tests
/// rather than becoming reachable by any back-office user.
/// </summary>
/// <remarks>
/// OD-08 (M3.2.2 portion) Accepted 2026-12-04: every manage verb has its own named policy so a later release can bind
/// them to granular Umbraco permissions without touching controllers. In this release all manage policies bind to
/// Umbraco's <see cref="AuthorizationPolicies.SectionAccessSettings"/> (administrator-oriented by default), distinct from
/// the Content-section read access used by inventory and health. Native node permissions are layered on top in the
/// controllers when a request names a site root.
/// </remarks>
public static class ContentStudioAuthorizationPolicies
{
    /// <summary>
    /// Read-only Content Studio access: an authenticated back-office user with access to the Content section.
    /// Users without the Content section receive 403; anonymous callers receive 401.
    /// </summary>
    public const string Read = AuthorizationPolicies.SectionAccessContent;

    /// <summary>Create/change/promote/delete/import/export semantic mappings and guidance.</summary>
    public const string ManageMappings = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Provider-level administration (reserved for provider package settings; discovery stays on <see cref="Read"/>).</summary>
    public const string ManageProviders = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>List, view, create, edit, enable, disable and delete AI connections (masked; never returns secrets).</summary>
    public const string ManageConnections = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Replace or delete a connection's write-only credential.</summary>
    public const string ManageCredentials = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Record or revoke transmission consent.</summary>
    public const string ManageConsent = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Run a connection test or model discovery against a provider (no authored content is sent).</summary>
    public const string TestConnections = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>Read the connection, credential and consent audit trail.</summary>
    public const string ViewConnectionAudit = AuthorizationPolicies.SectionAccessSettings;

    /// <summary>All policies a Content Studio controller may declare.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Read,
        ManageMappings,
        ManageProviders,
        ManageConnections,
        ManageCredentials,
        ManageConsent,
        TestConnections,
        ViewConnectionAudit,
    ];
}
