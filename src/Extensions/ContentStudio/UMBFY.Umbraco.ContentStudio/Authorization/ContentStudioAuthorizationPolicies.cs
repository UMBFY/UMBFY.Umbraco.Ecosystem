using Umbraco.Cms.Web.Common.Authorization;

namespace UMBFY.Umbraco.ContentStudio.Authorization;

/// <summary>
/// Policies Content Studio endpoints declare. Every management controller must carry one of these at class level
/// (enforced by <c>ContentStudioSecurityTests</c>), so an endpoint added without a policy fails the build's tests
/// rather than becoming reachable by any back-office user.
/// </summary>
public static class ContentStudioAuthorizationPolicies
{
    /// <summary>
    /// Read-only Content Studio access: an authenticated back-office user with access to the Content section.
    /// Users without the Content section receive 403; anonymous callers receive 401.
    /// </summary>
    public const string Read = AuthorizationPolicies.SectionAccessContent;

    /// <summary>All policies a Content Studio controller may declare.</summary>
    public static IReadOnlyList<string> All { get; } = [Read];
}
