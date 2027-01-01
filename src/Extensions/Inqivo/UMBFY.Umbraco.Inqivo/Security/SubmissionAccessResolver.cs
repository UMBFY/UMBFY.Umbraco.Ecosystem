using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Inqivo.Security;

internal interface ISubmissionAccessResolver
{
    bool CanRead();
    Task<FormSiteAccess?> ResolveReadAsync(Guid root, CancellationToken ct);
}

/// <summary>Inqivo read permission is required in addition to the existing native site gate.</summary>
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
            && InqivoOperationAccess.HasGrant(user, configuration, ReadGroupKeysPath);
    }

    public async Task<FormSiteAccess?> ResolveReadAsync(Guid root, CancellationToken ct)
    {
        if (!CanRead() || root == Guid.Empty)
            return null;
        var access = await roots.ResolveAsync(root, ct).ConfigureAwait(false);
        return access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty
            && CanRead() && securityAccessor.BackOfficeSecurity?.CurrentUser?.Key == access.ActorKey ? access : null;
    }
}
