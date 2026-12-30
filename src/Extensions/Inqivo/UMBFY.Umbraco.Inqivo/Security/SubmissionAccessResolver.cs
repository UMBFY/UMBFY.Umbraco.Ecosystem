using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Inqivo.Security;

internal interface ISubmissionAccessResolver
{
    bool CanRead();
    Task<FormSiteAccess?> ResolveReadAsync(Guid root, CancellationToken ct);
}

/// <summary>An explicit host allowlist is required in addition to the existing native site gate.</summary>
internal sealed class SubmissionAccessResolver(
    IBackOfficeSecurityAccessor securityAccessor,
    IConfiguration configuration,
    IFormSiteAccessResolver roots) : ISubmissionAccessResolver
{
    internal const string ReadGroupKeysPath = "UMBFY:Inqivo:Submissions:ReadGroupKeys";

    public bool CanRead()
    {
        var security = securityAccessor.BackOfficeSecurity;
        return FormSiteAccessResolver.HasSectionAccess(security)
            && security!.CurrentUser is { } user
            && HasConfiguredGroup(user.Groups.Select(group => group.Key),
                configuration.GetSection(ReadGroupKeysPath).GetChildren().Select(child => child.Value));
    }

    public async Task<FormSiteAccess?> ResolveReadAsync(Guid root, CancellationToken ct)
    {
        if (!CanRead() || root == Guid.Empty)
            return null;
        var access = await roots.ResolveAsync(root, ct).ConfigureAwait(false);
        return access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty
            && CanRead() && securityAccessor.BackOfficeSecurity?.CurrentUser?.Key == access.ActorKey ? access : null;
    }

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
