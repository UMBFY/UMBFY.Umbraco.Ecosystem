using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Submissions;
using UMBFY.Umbraco.Inqivo.Security;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.Tests;

public sealed class SubmissionErasureTests
{
    [Fact]
    public async Task RequiresCurrentScopedPermissionAndExplicitConfirmationForEveryOperation()
    {
        var access = new FormSiteAccess(Guid.NewGuid(), Guid.NewGuid());
        var resolver = new Resolver(access);
        var store = new Store();
        var service = new SubmissionErasure(resolver, store);
        Guid form = Guid.NewGuid(), submission = Guid.NewGuid();
        Assert.Equal(FormOperationStatus.Invalid, await service.EraseAsync(access.SiteRootKey, form, submission, false, default));
        Assert.Equal(FormOperationStatus.Invalid, await service.EraseAsync(access.SiteRootKey, Guid.Empty, submission, true, default));
        Assert.Equal(FormOperationStatus.Forbidden, await service.EraseAsync(Guid.NewGuid(), form, submission, true, default));
        Assert.Equal(0, store.EraseCalls);
        Assert.Equal(FormOperationStatus.Success, await service.EraseAsync(access.SiteRootKey, form, submission, true, default));
        Assert.Equal(1, store.EraseCalls);
        Assert.Equal(access, store.LastAccess);
        Assert.Equal(FormOperationStatus.Invalid, (await service.HistoryAsync(access.SiteRootKey, 1, 101, default)).Status);
        Assert.Equal(0, store.HistoryCalls);
        Assert.Equal(FormOperationStatus.Success, (await service.HistoryAsync(access.SiteRootKey, 1, 20, default)).Status);
        Assert.Equal(1, store.HistoryCalls);
        resolver.Access = null;
        Assert.Equal(FormOperationStatus.Forbidden, await service.EraseAsync(access.SiteRootKey, form, submission, true, default));
        Assert.Equal(FormOperationStatus.Forbidden, (await service.HistoryAsync(access.SiteRootKey, 1, 20, default)).Status);
        Assert.Equal(1, store.EraseCalls);
        Assert.Equal(1, store.HistoryCalls);
    }

    private sealed class Resolver(FormSiteAccess access) : ISubmissionDeleteAccessResolver
    {
        public FormSiteAccess? Access { get; set; } = access;
        public Task<FormSiteAccess?> ResolveDeleteAsync(Guid root, CancellationToken ct) => Task.FromResult(Access);
    }

    private sealed class Store : ISubmissionErasureStore
    {
        public int EraseCalls { get; private set; }
        public int HistoryCalls { get; private set; }
        public FormSiteAccess? LastAccess { get; private set; }
        public FormOperationStatus Erase(FormSiteAccess access, Guid formId, Guid submissionId)
        {
            EraseCalls++;
            LastAccess = access;
            return FormOperationStatus.Success;
        }

        public FormPage<ErasureHistoryItem> History(FormSiteAccess access, int page, int pageSize)
        {
            HistoryCalls++;
            return new(0, []);
        }
    }
}
