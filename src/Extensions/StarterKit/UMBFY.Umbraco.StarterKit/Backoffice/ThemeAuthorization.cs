using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Cms.Core.Security;
using Umbraco.Extensions;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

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

/// <summary>
/// Production default gate: deny when unauthenticated; otherwise use <see cref="IThemeAuthorizationService"/>.
/// </summary>
public sealed class BackofficeThemeMutationGate : IThemeMutationGate
{
    private readonly IThemeAuthorizationService _authorization;

    public BackofficeThemeMutationGate(IThemeAuthorizationService authorization)
    {
        _authorization = authorization;
    }

    public bool CanRead => _authorization.CanRead(_authorization.CurrentUser);

    public bool CanEditDraft => _authorization.CanEditDraft(_authorization.CurrentUser);

    public bool CanPublish => _authorization.CanPublish(_authorization.CurrentUser);

    public bool CanActivate => _authorization.CanActivate(_authorization.CurrentUser);

    public bool CanRollback => _authorization.CanRollback(_authorization.CurrentUser);

    public bool CanMutateThemes => CanEditDraft;

    public void EnsureCanRead() => Ensure(CanRead, "read");

    public void EnsureCanEditDraft() => Ensure(CanEditDraft, "edit draft");

    public void EnsureCanPublish() => Ensure(CanPublish, "publish");

    public void EnsureCanActivate() => Ensure(CanActivate, "activate");

    public void EnsureCanRollback() => Ensure(CanRollback, "rollback");

    public void EnsureAuthorized() => EnsureCanEditDraft();

    private static void Ensure(bool allowed, string operation)
    {
        if (!allowed)
        {
            throw new UnauthorizedAccessException(
                $"Theme {operation} is not authorized for the current principal.");
        }
    }
}
