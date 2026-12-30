using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Domain.Forms;
using UMBFY.Umbraco.Inqivo.Domain.Submissions;
using UMBFY.Umbraco.Inqivo.Security;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class SubmissionInboxTests
{
    [Fact]
    public void GroupAllowlistIsExplicitAndFailsClosed()
    {
        Guid group = Guid.NewGuid();
        Assert.False(SubmissionAccessResolver.HasConfiguredGroup([group], []));
        Assert.False(SubmissionAccessResolver.HasConfiguredGroup([group], [Guid.NewGuid().ToString("D")]));
        Assert.False(SubmissionAccessResolver.HasConfiguredGroup([group], [group.ToString("D"), "malformed"]));
        Assert.False(SubmissionAccessResolver.HasConfiguredGroup([Guid.Empty], [Guid.Empty.ToString("D")]));
        Assert.True(SubmissionAccessResolver.HasConfiguredGroup([Guid.NewGuid(), group], [group.ToString("D")]));
        Assert.False(SubmissionAccessResolver.HasConfiguredGroup([], [group.ToString("D")]));
    }

    [Fact]
    public void SnapshotRequiresCanonicalValuesAndExactConsentEvidence()
    {
        FormField text = new(Guid.NewGuid(), FormFieldKind.ShortText, "Name", true, "", []);
        FormField consent = new(Guid.NewGuid(), FormFieldKind.Consent, "Consent", false, "Exact wording", []);
        FormDefinition definition = FormDefinition.Empty() with { Fields = [text, consent] };
        var normalized = Assert.IsType<NormalizedSubmission>(SubmissionValueValidator.Normalize(definition, [new(text.Id, ["Example"])]).Value);
        Assert.True(SubmissionSnapshotReader.TryRead(definition, 1, normalized.ValuesJson, normalized.Consents, out var fields));
        Assert.Equal("Example", Assert.Single(fields[0].Values!));
        Assert.False(SubmissionSnapshotReader.TryRead(definition, 99, normalized.ValuesJson, normalized.Consents, out _));
        Assert.False(SubmissionSnapshotReader.TryRead(definition, 1, normalized.ValuesJson, [], out _));
        Assert.False(SubmissionSnapshotReader.TryRead(definition, 1, normalized.ValuesJson, [normalized.Consents[0] with { Granted = true }], out _));
        Assert.False(SubmissionSnapshotReader.TryRead(definition, 1, normalized.ValuesJson + " ", normalized.Consents, out _));
        Assert.False(SubmissionSnapshotReader.TryRead(definition, 1, "[null]", normalized.Consents, out _));
    }

    [Fact]
    public async Task RevokedAccessDoesNotReachTheStore()
    {
        Guid root = Guid.NewGuid();
        var access = new Access(new(root, Guid.NewGuid()));
        var store = new Store();
        var inbox = new SubmissionInbox(access, store);
        var query = new InboxQuery(1, 20, null, null, null);
        Assert.Equal(FormOperationStatus.Success, (await inbox.ListAsync(root, query, default)).Status);
        Assert.Equal(FormOperationStatus.NotFound, (await inbox.DetailAsync(root, Guid.NewGuid(), default)).Status);
        access.Allowed = false;
        Assert.Equal(FormOperationStatus.Forbidden, (await inbox.ListAsync(root, query, default)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, (await inbox.DetailAsync(root, Guid.NewGuid(), default)).Status);
        Assert.Equal(2, store.Calls);
        access.Allowed = true;
        Assert.Equal(FormOperationStatus.Invalid, (await inbox.ListAsync(root, query with { PageSize = 101 }, default)).Status);
        Assert.Equal(FormOperationStatus.Invalid, (await inbox.ListAsync(root, query with { From = new(2026, 1, 2), Before = new(2026, 1, 1) }, default)).Status);
        Assert.Equal(2, store.Calls);
    }

    private sealed class Access(FormSiteAccess access) : ISubmissionAccessResolver
    {
        public bool Allowed { get; set; } = true;
        public bool CanRead() => Allowed;
        public Task<FormSiteAccess?> ResolveReadAsync(Guid root, CancellationToken ct) =>
            Task.FromResult<FormSiteAccess?>(Allowed && root == access.SiteRootKey ? access : null);
    }

    private sealed class Store : ISubmissionInboxStore
    {
        public int Calls { get; private set; }
        public FormPage<InboxSummary> List(FormSiteAccess access, InboxQuery query)
        {
            Calls++;
            return new(0, []);
        }
        public FormResult<InboxDetail> Detail(FormSiteAccess access, Guid id)
        {
            Calls++;
            return new(FormOperationStatus.NotFound);
        }
    }
}
