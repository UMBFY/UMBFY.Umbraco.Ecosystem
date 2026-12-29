using UMBFY.Umbraco.Inqivo.Domain.Forms;

namespace UMBFY.Umbraco.Inqivo.Application.Forms;

/// <summary>Internal application entry point: no operation reaches persistence before resolving the current actor and root.</summary>
internal sealed class FormService(IFormSiteAccessResolver accessResolver, IFormStore store)
{
    public Task<FormResult<FormPage<FormSummary>>> ListAsync(Guid root, int page, int pageSize, CancellationToken ct = default) =>
        ExecuteAsync<FormPage<FormSummary>>(root, access => new(FormOperationStatus.Success, store.List(access, page, pageSize)), ct);

    public Task<FormResult<FormDraft>> GetDraftAsync(Guid root, Guid id, CancellationToken ct = default) =>
        ExecuteAsync(root, access => store.GetDraft(access, id), ct);

    public Task<FormResult<FormDraft>> CreateAsync(Guid root, string name, string templateKey, CancellationToken ct = default) =>
        ExecuteAsync<FormDraft>(root, access =>
        {
            FormDefinition? definition = FormTemplates.Create(templateKey);
            return definition is null
                ? new(FormOperationStatus.Invalid, Issues: [new("template", "unknownTemplate")])
                : store.Create(access, name, definition);
        }, ct);

    public Task<FormResult<FormDraft>> SaveDraftAsync(Guid root, Guid id, int expectedRevision, string name, FormDefinition definition, CancellationToken ct = default) =>
        ExecuteAsync(root, access => store.SaveDraft(access, id, expectedRevision, name, definition), ct);

    public Task<FormResult<FormDraft>> PublishAsync(Guid root, Guid id, int expectedRevision, CancellationToken ct = default) =>
        ExecuteAsync(root, access => store.Publish(access, id, expectedRevision), ct);

    public Task<FormResult<FormDraft>> ArchiveAsync(Guid root, Guid id, int expectedRevision, CancellationToken ct = default) =>
        ExecuteAsync(root, access => store.Archive(access, id, expectedRevision), ct);

    public Task<FormResult<FormPage<FormVersionSummary>>> ListVersionsAsync(Guid root, Guid id, int page, int pageSize, CancellationToken ct = default) =>
        ExecuteAsync<FormPage<FormVersionSummary>>(root, access => new(FormOperationStatus.Success, store.ListVersions(access, id, page, pageSize)), ct);

    public Task<FormResult<FormVersion>> GetVersionAsync(Guid root, Guid id, int number, CancellationToken ct = default) =>
        ExecuteAsync(root, access => store.GetVersion(access, id, number), ct);

    private async Task<FormResult<T>> ExecuteAsync<T>(Guid root, Func<FormSiteAccess, FormResult<T>> operation, CancellationToken ct) where T : class
    {
        ct.ThrowIfCancellationRequested();

        FormSiteAccess? access = await accessResolver.ResolveAsync(root, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (access is null || root == Guid.Empty || access.SiteRootKey != root || access.ActorKey == Guid.Empty)
            return new(FormOperationStatus.Forbidden);

        return operation(access);
    }
}
