using Microsoft.Extensions.Configuration;
using Umbraco.Cms.Core.Models.Membership;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.Inqivo.Security;

/// <summary>Administrator membership implies package operation grants, not resource authorization.</summary>
internal static class InqivoOperationAccess
{
    internal static bool HasGrant(IUser user, IConfiguration configuration, string path) =>
        user.Key != Guid.Empty && user.IsApproved && !user.IsLockedOut
        && user.AllowedSections.Contains(InqivoConstants.SectionAlias, StringComparer.OrdinalIgnoreCase)
        && (user.IsAdmin() || HasConfiguredGroup(
            user.Groups.Select(group => group.Key), configuration.GetSection(path).GetChildren().Select(child => child.Value)));

    internal static bool HasConfiguredGroup(IEnumerable<Guid> memberships, IEnumerable<string?> configured)
    {
        var keys = new HashSet<Guid>();
        foreach (string? value in configured)
        {
            if (!Guid.TryParseExact(value, "D", out Guid key) || key == Guid.Empty)
                return false; // Invalid configuration never partially grants access.
            keys.Add(key);
        }
        return memberships.Any(key => key != Guid.Empty && keys.Contains(key));
    }
}
