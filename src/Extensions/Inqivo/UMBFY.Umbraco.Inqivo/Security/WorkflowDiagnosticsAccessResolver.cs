using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Inqivo.Security;

internal interface IWorkflowDiagnosticsAccessResolver
{
    Task<FormSiteAccess?> ResolveAsync(Guid root, CancellationToken ct);
}

/// <summary>Diagnostics is an independent grant for non-administrators, not implied by workflow management or submission access.</summary>
internal sealed class WorkflowDiagnosticsAccessResolver(
    IBackOfficeSecurityAccessor securityAccessor, IConfiguration configuration,
    IWorkflowAccessResolver workflows) : IWorkflowDiagnosticsAccessResolver
{
    internal const string GroupKeysPath = "UMBFY:Inqivo:Workflows:DiagnosticsViewGroupKeys";

    private Guid? GrantedActor()
    {
        var security = securityAccessor.BackOfficeSecurity;
        return FormSiteAccessResolver.HasSectionAccess(security)
            && security!.CurrentUser is { } user
            && InqivoOperationAccess.HasGrant(user, configuration, GroupKeysPath)
            ? user.Key : null;
    }

    public async Task<FormSiteAccess?> ResolveAsync(Guid root, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        Guid? actor = GrantedActor();
        if (root == Guid.Empty || actor is null || actor == Guid.Empty)
            return null;
        FormSiteAccess? view = await workflows.ResolveViewAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return view is not null && view.SiteRootKey == root && view.ActorKey == actor
            && GrantedActor() == actor ? view : null;
    }
}
