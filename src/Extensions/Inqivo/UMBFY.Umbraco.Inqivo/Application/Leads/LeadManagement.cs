using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Licensing;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Application.Leads;

internal sealed record LeadCapabilities(bool CanManage, bool CanDelete, bool CanReadSubmissions, bool CrmEnabled);

/// <summary>Ordinary CRM operations require the current licence and native grants. Erasure never requires a paid licence.</summary>
internal sealed class LeadManagement(ILeadAccessResolver resolver, ISubmissionAccessResolver submissions, IInqivoEntitlements entitlements)
{
    public async Task<FormResult<LeadCapabilities>> CapabilitiesAsync(Guid root, CancellationToken ct)
    {
        var access = await resolver.ResolveAsync(root, LeadGrant.View, ct).ConfigureAwait(false);
        if (!Valid(access, root))
            return new(FormOperationStatus.Forbidden);
        var manage = await resolver.ResolveAsync(root, LeadGrant.Manage, ct).ConfigureAwait(false);
        var delete = await resolver.ResolveAsync(root, LeadGrant.Delete, ct).ConfigureAwait(false);
        var read = await submissions.ResolveReadAsync(root, ct).ConfigureAwait(false);
        var licence = await entitlements.GetAsync(ct).ConfigureAwait(false);
        var current = await resolver.ResolveAsync(root, LeadGrant.View, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (current != access)
            return new(FormOperationStatus.Forbidden);
        bool enabled = licence.AllowsAt(InqivoFeatures.Crm, DateTimeOffset.UtcNow);
        return new(FormOperationStatus.Success, new(enabled && manage == access, delete == access, enabled && read == access, enabled));
    }

    public async Task<FormResult<T>> ExecuteAsync<T>(Guid root, LeadGrant grant, bool submissionRead,
        Func<FormSiteAccess, FormResult<T>> operation, CancellationToken ct) where T : class
    {
        var access = await ResolveOrdinaryAsync(root, grant, submissionRead, ct).ConfigureAwait(false);
        if (access is null)
            return new(FormOperationStatus.Forbidden);
        ct.ThrowIfCancellationRequested();
        var result = operation(access);
        return await ResolveOrdinaryAsync(root, grant, submissionRead, ct).ConfigureAwait(false) == access
            ? result : new(FormOperationStatus.Forbidden);
    }

    public async Task<FormOperationStatus> ExecuteStatusAsync(Guid root, LeadGrant grant, bool submissionRead,
        Func<FormSiteAccess, FormOperationStatus> operation, CancellationToken ct)
    {
        var access = await ResolveOrdinaryAsync(root, grant, submissionRead, ct).ConfigureAwait(false);
        if (access is null)
            return FormOperationStatus.Forbidden;
        ct.ThrowIfCancellationRequested();
        return operation(access);
    }

    internal async Task<FormSiteAccess?> ResolveOrdinaryAsync(Guid root, LeadGrant grant, bool submissionRead, CancellationToken ct)
    {
        if (grant is not (LeadGrant.View or LeadGrant.Manage))
            return null;
        var access = await resolver.ResolveAsync(root, grant, ct).ConfigureAwait(false);
        if (!Valid(access, root))
            return null;
        var licence = await entitlements.GetAsync(ct).ConfigureAwait(false);
        if (submissionRead && await submissions.ResolveReadAsync(root, ct).ConfigureAwait(false) != access)
            return null;
        var current = await resolver.ResolveAsync(root, grant, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return current == access && licence.AllowsAt(InqivoFeatures.Crm, DateTimeOffset.UtcNow) ? access : null;
    }

    // This path is intentionally restricted to deletion-authorized minimal lookup/history and erasure.
    public async Task<FormResult<T>> ExecutePrivacyAsync<T>(Guid root, Func<FormSiteAccess, FormResult<T>> operation,
        CancellationToken ct) where T : class
    {
        var access = await resolver.ResolveAsync(root, LeadGrant.Delete, ct).ConfigureAwait(false);
        if (!Valid(access, root))
            return new(FormOperationStatus.Forbidden);
        ct.ThrowIfCancellationRequested();
        var result = operation(access!);
        return await resolver.ResolveAsync(root, LeadGrant.Delete, ct).ConfigureAwait(false) == access
            ? result : new(FormOperationStatus.Forbidden);
    }

    public async Task<FormOperationStatus> ExecuteErasureAsync(Guid root, Func<FormSiteAccess, FormOperationStatus> operation, CancellationToken ct)
    {
        var access = await resolver.ResolveAsync(root, LeadGrant.Delete, ct).ConfigureAwait(false);
        if (!Valid(access, root))
            return FormOperationStatus.Forbidden;
        ct.ThrowIfCancellationRequested();
        return operation(access!);
    }

    private static bool Valid(FormSiteAccess? access, Guid root) =>
        root != Guid.Empty && access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty;
}
