using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.Hub.Configuration;

/// <summary>
/// Permission gates for Hub surfaces. View requires authentication; configure requires Hub section access.
/// </summary>
public static class HubAccessEvaluator
{
    public static bool CanViewHub(IUser? user) => user is not null;

    public static bool CanConfigure(IUser? user) =>
        user is not null && user.AllowedSections.Contains(HubConstants.SectionAlias, StringComparer.OrdinalIgnoreCase);
}
