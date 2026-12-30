using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Hub.Configuration;

/// <summary>
/// Permission gates for Hub surfaces. View requires authentication; configure/support requires Hub section access.
/// </summary>
public static class HubAccessEvaluator
{
    public static bool CanViewHub(IUser? user) => user is not null;

    public static bool CanConfigure(IUser? user) => HasSectionAccess(user);

    /// <summary>
    /// The header app's notifications (updates, licences, package health) go to the people who can act on them: users
    /// with the UMBFY section, the same rule as its manifest condition.
    /// </summary>
    public static bool CanSeeNotifications(IUser? user) => HasSectionAccess(user);

    /// <summary>Authenticated users with Hub section access may submit feedback.</summary>
    public static bool CanSubmitFeedback(IUser? user) => HasSectionAccess(user);

    /// <summary>Section-access users may list their own submissions (filtered by LocalUserKey).</summary>
    public static bool CanViewSubmissions(IUser? user) => HasSectionAccess(user);

    /// <summary>Section-access users may include sanitized diagnostics in feedback.</summary>
    public static bool CanIncludeDiagnostics(IUser? user) => HasSectionAccess(user);

    /// <summary>Connecting ties the site to a customer account, so it is for administrators with the Hub section.</summary>
    public static bool CanConnect(IUser? user) => HasSectionAccess(user) && user!.IsAdmin();

    public static string? GetLocalUserKey(IUser? user) =>
        user is null ? null : user.Key.ToString("N");

    private static bool HasSectionAccess(IUser? user) =>
        user is not null && user.AllowedSections.Contains(HubConstants.SectionAlias, StringComparer.OrdinalIgnoreCase);
}
