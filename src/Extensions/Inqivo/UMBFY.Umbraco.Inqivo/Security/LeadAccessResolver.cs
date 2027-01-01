using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Inqivo.Security;

internal enum LeadGrant { View, Manage, Delete }

internal interface ILeadAccessResolver
{
    bool CanView();
    Task<FormSiteAccess?> ResolveAsync(Guid root, LeadGrant grant, CancellationToken ct);
}

/// <summary>Independent grants for non-administrators; native section and entire site-root Browse access remain required.</summary>
internal sealed class LeadAccessResolver(
    IBackOfficeSecurityAccessor securityAccessor, IConfiguration configuration, IFormSiteAccessResolver roots) : ILeadAccessResolver
{
    internal const string ViewGroupKeysPath = "UMBFY:Inqivo:Leads:ViewGroupKeys";
    internal const string ManageGroupKeysPath = "UMBFY:Inqivo:Leads:ManageGroupKeys";
    internal const string DeleteGroupKeysPath = "UMBFY:Inqivo:Leads:DeleteGroupKeys";

    private bool HasGrant(string path)
    {
        var security = securityAccessor.BackOfficeSecurity;
        return FormSiteAccessResolver.HasSectionAccess(security)
            && security!.CurrentUser is { } user
            && InqivoOperationAccess.HasGrant(user, configuration, path);
    }

    public bool CanView() => HasGrant(ViewGroupKeysPath);

    private bool Allowed(LeadGrant grant) => CanView() && (grant switch
    {
        LeadGrant.View => true,
        LeadGrant.Manage => HasGrant(ManageGroupKeysPath),
        LeadGrant.Delete => HasGrant(DeleteGroupKeysPath),
        _ => false,
    });

    public async Task<FormSiteAccess?> ResolveAsync(Guid root, LeadGrant grant, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (root == Guid.Empty || !Allowed(grant))
            return null;
        var access = await roots.ResolveAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty
            && Allowed(grant) && securityAccessor.BackOfficeSecurity?.CurrentUser?.Key == access.ActorKey ? access : null;
    }
}
