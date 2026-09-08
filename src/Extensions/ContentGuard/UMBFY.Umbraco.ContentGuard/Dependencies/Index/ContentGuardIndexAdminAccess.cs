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
        return user.IsAdmin();
    }
}
