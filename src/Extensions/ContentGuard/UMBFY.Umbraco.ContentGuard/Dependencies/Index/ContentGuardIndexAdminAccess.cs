using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index;

/// <summary>
/// Gates expensive administrative index operations (site-wide rebuild).
/// </summary>
public interface IContentGuardIndexAdminAccess
{
    bool CanRebuildIndex(IUser user);
}

public sealed class ContentGuardIndexAdminAccess : IContentGuardIndexAdminAccess
{
    public bool CanRebuildIndex(IUser user)
    {
        ArgumentNullException.ThrowIfNull(user);
        // Super user is not always in the Administrators group (Umbraco docs).
        if (user.IsSuper() || user.IsAdmin())
            return true;

        // Settings-section operators may recover the index without being Administrators.
        return user.AllowedSections.Contains(
            Constants.Applications.Settings,
            StringComparer.OrdinalIgnoreCase);
    }
}
