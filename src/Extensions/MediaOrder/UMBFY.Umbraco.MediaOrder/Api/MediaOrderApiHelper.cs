using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.MediaOrder.Api;

/// <summary>
/// Shared helpers for the Media Order Management API controllers.
/// </summary>
internal static class MediaOrderApiHelper
{
    /// <summary>
    /// Resolves the current back office user, or <c>null</c> when the request is unauthenticated.
    /// Controllers should translate a <c>null</c> result into <c>401 Unauthorized</c>.
    /// </summary>
    public static IUser? GetCurrentUser(this IBackOfficeSecurityAccessor backOfficeSecurityAccessor) =>
        backOfficeSecurityAccessor?.BackOfficeSecurity?.CurrentUser;
}
