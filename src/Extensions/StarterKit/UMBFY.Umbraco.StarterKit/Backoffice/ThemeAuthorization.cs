using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Backoffice;

/// <summary>
/// Maps Umbraco backoffice identity to Starter Kit theme permissions.
/// Content editors may read; designers (Settings) edit drafts; administrators publish/activate/rollback.
/// </summary>
public interface IThemeAuthorizationService
{
    IUser? CurrentUser { get; }

    bool CanRead(IUser? user);

    bool CanEditDraft(IUser? user);

    bool CanPublish(IUser? user);

    bool CanActivate(IUser? user);

    bool CanRollback(IUser? user);
}

public sealed class ThemeAuthorizationService : IThemeAuthorizationService
{
    public const string DesignerGroupAlias = "umbfyDesigner";

    private readonly IBackOfficeSecurityAccessor _backOfficeSecurityAccessor;

    public ThemeAuthorizationService(IBackOfficeSecurityAccessor backOfficeSecurityAccessor)
    {
        _backOfficeSecurityAccessor = backOfficeSecurityAccessor;
    }

    public IUser? CurrentUser =>
        _backOfficeSecurityAccessor.BackOfficeSecurity?.CurrentUser;

    public bool CanRead(IUser? user) => user is not null && user.IsApproved;

    public bool CanEditDraft(IUser? user)
    {
        if (!CanRead(user) || user is null)
        {
            return false;
        }

        if (IsAdministrator(user))
        {
            return true;
        }

        if (HasGroup(user, DesignerGroupAlias))
        {
            return true;
        }

        // Settings-section operators act as designers until SK-10 role UI lands.
        return user.AllowedSections.Contains(
            Constants.Applications.Settings,
            StringComparer.OrdinalIgnoreCase);
    }

    public bool CanPublish(IUser? user) => IsAdministrator(user);

    public bool CanActivate(IUser? user) => IsAdministrator(user);

    public bool CanRollback(IUser? user) => IsAdministrator(user);

    private static bool IsAdministrator(IUser? user) =>
        user is not null && (user.IsSuper() || user.IsAdmin());

    private static bool HasGroup(IUser user, string alias) =>
        user.Groups.Any(g => string.Equals(g.Alias, alias, StringComparison.OrdinalIgnoreCase));
}
