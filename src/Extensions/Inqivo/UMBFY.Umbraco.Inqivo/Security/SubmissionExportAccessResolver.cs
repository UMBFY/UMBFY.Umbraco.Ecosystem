using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Inqivo.Security;

internal interface ISubmissionExportAccessResolver
{
    Task<FormSiteAccess?> ResolveExportAsync(Guid root, CancellationToken ct);
}

/// <summary>Export is a separate explicit grant, never a consequence of inbox read or administrator access.</summary>
internal sealed class SubmissionExportAccessResolver(
    ISubmissionAccessResolver readAccess,
    IBackOfficeSecurityAccessor securityAccessor,
    IConfiguration configuration) : ISubmissionExportAccessResolver
{
    internal const string ExportGroupKeysPath = "UMBFY:Inqivo:Submissions:ExportGroupKeys";

    private bool CanExport()
    {
        return readAccess.CanRead() && securityAccessor.BackOfficeSecurity?.CurrentUser is { } user
            && SubmissionAccessResolver.HasConfiguredGroup(user.Groups.Select(group => group.Key),
                configuration.GetSection(ExportGroupKeysPath).GetChildren().Select(child => child.Value));
    }

    public async Task<FormSiteAccess?> ResolveExportAsync(Guid root, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (root == Guid.Empty || !CanExport())
            return null;

        var access = await readAccess.ResolveReadAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty
            && CanExport() && securityAccessor.BackOfficeSecurity?.CurrentUser?.Key == access.ActorKey ? access : null;
    }
}
