using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Inqivo.Security;

internal interface ISubmissionDeleteAccessResolver
{
    Task<FormSiteAccess?> ResolveDeleteAsync(Guid root, CancellationToken ct);
}

/// <summary>Deletion is independent of inbox read for non-administrators; both require native scope.</summary>
internal sealed class SubmissionDeleteAccessResolver(
    ISubmissionAccessResolver readAccess,
    IBackOfficeSecurityAccessor securityAccessor,
    IConfiguration configuration) : ISubmissionDeleteAccessResolver
{
    internal const string DeleteGroupKeysPath = "UMBFY:Inqivo:Submissions:DeleteGroupKeys";

    private bool CanDelete()
    {
        return readAccess.CanRead() && securityAccessor.BackOfficeSecurity?.CurrentUser is { } user
            && InqivoOperationAccess.HasGrant(user, configuration, DeleteGroupKeysPath);
    }

    public async Task<FormSiteAccess?> ResolveDeleteAsync(Guid root, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (root == Guid.Empty || !CanDelete())
            return null;

        var access = await readAccess.ResolveReadAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty
            && CanDelete() && securityAccessor.BackOfficeSecurity?.CurrentUser?.Key == access.ActorKey ? access : null;
    }
}
