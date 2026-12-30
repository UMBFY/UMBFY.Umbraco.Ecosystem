using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Security;

namespace UMBFY.Umbraco.Inqivo.Application.Submissions;

internal sealed record InboxQuery(int Page, int PageSize, Guid? FormId, DateOnly? From, DateOnly? Before)
{
    internal bool IsValid => Page is >= 1 and <= 100_000 && PageSize is >= 1 and <= 100
        && FormId != Guid.Empty && (From is null || From >= new DateOnly(1753, 1, 1))
        && (Before is null || Before >= new DateOnly(1753, 1, 1))
        && (From is null || Before is null || From < Before);
}

internal interface ISubmissionInboxStore
{
    FormPage<InboxSummary> List(FormSiteAccess access, InboxQuery query);
    FormResult<InboxDetail> Detail(FormSiteAccess access, Guid id);
}

internal sealed class SubmissionInbox(ISubmissionAccessResolver accessResolver, ISubmissionInboxStore store)
{
    public async Task<FormResult<FormPage<InboxSummary>>> ListAsync(Guid root, InboxQuery query, CancellationToken ct)
    {
        var access = await accessResolver.ResolveReadAsync(root, ct).ConfigureAwait(false);
        if (access is null || root == Guid.Empty || access.SiteRootKey != root || access.ActorKey == Guid.Empty)
            return new(FormOperationStatus.Forbidden);
        if (!query.IsValid)
            return new(FormOperationStatus.Invalid);
        ct.ThrowIfCancellationRequested();
        return new(FormOperationStatus.Success, store.List(access, query));
    }

    public async Task<FormResult<InboxDetail>> DetailAsync(Guid root, Guid id, CancellationToken ct)
    {
        var access = await accessResolver.ResolveReadAsync(root, ct).ConfigureAwait(false);
        if (access is null || root == Guid.Empty || access.SiteRootKey != root || access.ActorKey == Guid.Empty)
            return new(FormOperationStatus.Forbidden);
        if (id == Guid.Empty)
            return new(FormOperationStatus.NotFound);
        ct.ThrowIfCancellationRequested();
        return store.Detail(access, id);
    }
}

internal sealed record InboxSummary(Guid Id, Guid FormId, Guid FormVersionId, string FormName, int VersionNumber, DateTime AcceptedUtc);
internal sealed record InboxField(Guid FieldId, string Label, string Kind, IReadOnlyList<string> Values)
{
    public override string ToString() => nameof(InboxField);
}
internal sealed record InboxConsent(Guid FieldId, bool Granted, string Label, string HelpText);
internal sealed record InboxDetail(InboxSummary Summary, IReadOnlyList<InboxField> Fields, IReadOnlyList<InboxConsent> Consents)
{
    public override string ToString() => nameof(InboxDetail);
}
