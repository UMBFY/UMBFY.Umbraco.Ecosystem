using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Application.Leads;

internal sealed record LeadCapabilities(bool CanManage, bool CanDelete, bool CanReadSubmissions);

/// <summary>All operations re-resolve current grants and root. Submission references require a separate submission-read grant.</summary>
internal sealed class LeadManagement(ILeadAccessResolver resolver, ISubmissionAccessResolver submissions)
{
    public async Task<FormResult<LeadCapabilities>> CapabilitiesAsync(Guid root, CancellationToken ct)
    {
        var access = await resolver.ResolveAsync(root, LeadGrant.View, ct).ConfigureAwait(false);
        if (!Valid(access, root))
            return new(FormOperationStatus.Forbidden);
        var manage = await resolver.ResolveAsync(root, LeadGrant.Manage, ct).ConfigureAwait(false);
        var delete = await resolver.ResolveAsync(root, LeadGrant.Delete, ct).ConfigureAwait(false);
        var read = await submissions.ResolveReadAsync(root, ct).ConfigureAwait(false);
        var current = await resolver.ResolveAsync(root, LeadGrant.View, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (current != access)
            return new(FormOperationStatus.Forbidden);
        return new(FormOperationStatus.Success, new(manage == access, delete == access, read == access));
    }

    public async Task<FormResult<T>> ExecuteAsync<T>(Guid root, LeadGrant grant, bool submissionRead,
        Func<FormSiteAccess, FormResult<T>> operation, CancellationToken ct) where T : class
    {
        var access = await ResolveAsync(root, grant, submissionRead, ct).ConfigureAwait(false);
        if (access is null)
            return new(FormOperationStatus.Forbidden);
        ct.ThrowIfCancellationRequested();
        return operation(access);
    }

    public async Task<FormOperationStatus> ExecuteStatusAsync(Guid root, LeadGrant grant, bool submissionRead,
        Func<FormSiteAccess, FormOperationStatus> operation, CancellationToken ct)
    {
        var access = await ResolveAsync(root, grant, submissionRead, ct).ConfigureAwait(false);
        if (access is null)
            return FormOperationStatus.Forbidden;
        ct.ThrowIfCancellationRequested();
        return operation(access);
    }

    private async Task<FormSiteAccess?> ResolveAsync(Guid root, LeadGrant grant, bool submissionRead, CancellationToken ct)
    {
        var access = await resolver.ResolveAsync(root, grant, ct).ConfigureAwait(false);
        if (!Valid(access, root))
            return null;
        if (!submissionRead)
            return access;
        var read = await submissions.ResolveReadAsync(root, ct).ConfigureAwait(false);
        var current = await resolver.ResolveAsync(root, grant, ct).ConfigureAwait(false);
        return read == access && current == access ? access : null;
    }

    private static bool Valid(FormSiteAccess? access, Guid root) =>
        root != Guid.Empty && access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty;
}
