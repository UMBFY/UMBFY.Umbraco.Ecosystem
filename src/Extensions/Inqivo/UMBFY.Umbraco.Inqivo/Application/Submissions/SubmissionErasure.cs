using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Application.Submissions;

internal sealed record ErasureHistoryItem(Guid Id, Guid ActorKey, DateTime DeletedUtc);

internal interface ISubmissionErasureStore
{
    FormOperationStatus Erase(FormSiteAccess access, Guid formId, Guid submissionId);
    FormPage<ErasureHistoryItem> History(FormSiteAccess access, int page, int pageSize);
}

internal sealed class SubmissionErasure(ISubmissionDeleteAccessResolver accessResolver, ISubmissionErasureStore store)
{
    public async Task<FormOperationStatus> EraseAsync(Guid root, Guid formId, Guid submissionId, bool confirmed, CancellationToken ct)
    {
        var access = await ResolveAsync(root, ct).ConfigureAwait(false);
        if (access is null)
            return FormOperationStatus.Forbidden;
        if (!confirmed || formId == Guid.Empty || submissionId == Guid.Empty)
            return FormOperationStatus.Invalid;
        ct.ThrowIfCancellationRequested();
        return store.Erase(access, formId, submissionId);
    }

    public async Task<FormResult<FormPage<ErasureHistoryItem>>> HistoryAsync(Guid root, int page, int pageSize, CancellationToken ct)
    {
        var access = await ResolveAsync(root, ct).ConfigureAwait(false);
        if (access is null)
            return new(FormOperationStatus.Forbidden);
        if (page is < 1 or > 100_000 || pageSize is < 1 or > 100)
            return new(FormOperationStatus.Invalid);
        ct.ThrowIfCancellationRequested();
        return new(FormOperationStatus.Success, store.History(access, page, pageSize));
    }

    private async Task<FormSiteAccess?> ResolveAsync(Guid root, CancellationToken ct)
    {
        var access = await accessResolver.ResolveDeleteAsync(root, ct).ConfigureAwait(false);
        return root != Guid.Empty && access is not null && access.SiteRootKey == root && access.ActorKey != Guid.Empty
            ? access : null;
    }
}
