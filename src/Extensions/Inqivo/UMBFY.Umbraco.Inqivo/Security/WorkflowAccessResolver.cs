using Microsoft.Extensions.Configuration;
using UMBFY.Umbraco.Inqivo.Application.Forms;
using Umbraco.Cms.Core.Security;

namespace UMBFY.Umbraco.Inqivo.Security;

internal interface IWorkflowAccessResolver
{
    Task<FormSiteAccess?> ResolveViewAsync(Guid root, CancellationToken ct);
    Task<FormSiteAccess?> ResolveManageAsync(Guid root, CancellationToken ct);
}

/// <summary>Separate workflow grants; neither form editing, submission access, nor administration grants them.</summary>
internal sealed class WorkflowAccessResolver(
    IBackOfficeSecurityAccessor securityAccessor, IConfiguration configuration, IFormSiteAccessResolver roots) : IWorkflowAccessResolver
{
    internal const string ViewGroupKeysPath = "UMBFY:Inqivo:Workflows:ViewGroupKeys";
    internal const string ManageGroupKeysPath = "UMBFY:Inqivo:Workflows:ManageGroupKeys";

    private bool HasGrant(string path)
    {
        var security = securityAccessor.BackOfficeSecurity;
        return FormSiteAccessResolver.HasSectionAccess(security)
            && security!.CurrentUser is { } user
            && SubmissionAccessResolver.HasConfiguredGroup(user.Groups.Select(group => group.Key),
                configuration.GetSection(path).GetChildren().Select(child => child.Value));
    }

    private bool Allowed(bool manage) => HasGrant(ViewGroupKeysPath) && (!manage || HasGrant(ManageGroupKeysPath));

    public Task<FormSiteAccess?> ResolveViewAsync(Guid root, CancellationToken ct) => ResolveAsync(root, false, ct);
    public Task<FormSiteAccess?> ResolveManageAsync(Guid root, CancellationToken ct) => ResolveAsync(root, true, ct);

    private async Task<FormSiteAccess?> ResolveAsync(Guid root, bool manage, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (root == Guid.Empty || !Allowed(manage))
            return null;
        FormSiteAccess? access = await roots.ResolveAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty
            && Allowed(manage) && securityAccessor.BackOfficeSecurity?.CurrentUser?.Key == access.ActorKey ? access : null;
    }
}
