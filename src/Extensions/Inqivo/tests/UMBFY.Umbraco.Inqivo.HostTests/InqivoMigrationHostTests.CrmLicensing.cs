using UMBFY.Umbraco.Inqivo.Application.Forms;
using UMBFY.Umbraco.Inqivo.Application.Leads;
using UMBFY.Umbraco.Inqivo.Persistence.Leads;
using UMBFY.Umbraco.Inqivo.Security;
using IScopeProvider = Umbraco.Cms.Infrastructure.Scoping.IScopeProvider;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.HostTests;

public sealed partial class InqivoMigrationHostTests
{
    [Fact]
    public async Task Crm_LicenceLossBlocksOrdinaryDataButPreservesAuthorizedErasureAndRenewal()
    {
        FormSiteAccess access = NewAccess();
        FormSiteAccess foreign = NewAccess();
        var store = new NPocoLeadStore(MultiNodeHost.Get<IScopeProvider>());
        var contact = Success(store.CreateContact(access, "Synthetic private contact", "privacy@example.invalid", "123"));
        var lead = Success(store.CreateLead(access, "Synthetic private lead", contact.Id));
        lead = Success(store.AddNote(access, lead.Id, lead.Revision, "Synthetic private note"));
        var note = Assert.Single(Success(store.ListNotes(access, lead.Id, 1, 20)).Items);
        var other = Success(store.CreateContact(foreign, "Foreign private contact", "privacy@example.invalid", null));
        var grants = new LeadGrants(access) { Manage = true, Delete = true };
        var licence = new WorkerEntitlements(pro: false);
        var management = new LeadManagement(grants, new LeadSubmissionGrant(access), licence);

        var cap = Success(await management.CapabilitiesAsync(access.SiteRootKey, default));
        Assert.False(cap.CrmEnabled);
        Assert.False(cap.CanManage);
        Assert.False(cap.CanReadSubmissions);
        Assert.True(cap.CanDelete);
        Assert.Null(await management.ResolveOrdinaryAsync(access.SiteRootKey, LeadGrant.View, false, default));
        Assert.Null(await management.ResolveOrdinaryAsync(access.SiteRootKey, LeadGrant.Manage, false, default));
        Assert.Equal(FormOperationStatus.Forbidden, (await management.ExecuteAsync<LeadPrivacyResult>(
            access.SiteRootKey, LeadGrant.View, false, _ => throw new InvalidOperationException("Unlicensed read executed"), default)).Status);
        Assert.Equal(FormOperationStatus.Forbidden, await management.ExecuteStatusAsync(
            access.SiteRootKey, LeadGrant.Manage, false, _ => throw new InvalidOperationException("Unlicensed mutation executed"), default));

        var lookup = new LeadPrivacyQuery(null, "privacy@example.invalid");
        var matches = Success(await management.ExecutePrivacyAsync(access.SiteRootKey, a => store.LookupPrivacy(a, lookup), default));
        Assert.False(matches.Truncated);
        Assert.Equal(new[] { lead.Id, contact.Id }, matches.Items.Select(item => item.Id));
        Assert.DoesNotContain(matches.Items, item => item.Id == other.Id);
        Assert.Equal(lead.Revision, matches.Items[0].ExpectedRevision);
        Assert.Equal(contact.UpdatedUtc, matches.Items[1].ExpectedUpdatedUtc);
        Assert.Empty(Success(store.LookupPrivacy(access, new(other.Id, null))).Items);
        Assert.Empty(Success(store.LookupPrivacy(access, new(null, "priv@example.invalid"))).Items);
        Assert.Equal(FormOperationStatus.Invalid, store.LookupPrivacy(access, new(contact.Id, lookup.Email)).Status);
        Assert.Equal(FormOperationStatus.Invalid, store.LookupPrivacy(access, new(null, "Name <privacy@example.invalid>")).Status);
        Assert.Equal(new[] { lead.Id, contact.Id }, Success(store.LookupPrivacy(access, new(contact.Id, null))).Items.Select(item => item.Id));
        var noteMatch = Assert.Single(Success(store.LookupPrivacy(access, new(note.Id, null))).Items);
        Assert.Equal("note", noteMatch.Kind);
        Assert.Equal(lead.Id, noteMatch.LeadId);
        Assert.Equal(lead.Revision, noteMatch.ExpectedRevision);

        Assert.Equal(FormOperationStatus.Forbidden, (await management.ExecutePrivacyAsync(foreign.SiteRootKey, a => store.LookupPrivacy(a, lookup), default)).Status);
        grants.Delete = false;
        Assert.Equal(FormOperationStatus.Forbidden, (await management.ExecutePrivacyAsync(access.SiteRootKey, a => store.LookupPrivacy(a, lookup), default)).Status);
        grants.Delete = true;
        // Explicit erasure is allowed; expiry alone never changes any durable record.
        Assert.Equal(FormOperationStatus.Success, (await management.ExecutePrivacyAsync(access.SiteRootKey,
            a => store.DeleteNote(a, lead.Id, note.Id, lead.Revision), default)).Status);
        Assert.Equal(contact.Id, Success(store.GetContact(access, contact.Id)).Id);
        licence.Pro = true;
        cap = Success(await management.CapabilitiesAsync(access.SiteRootKey, default));
        Assert.True(cap.CrmEnabled);
        Assert.True(cap.CanManage);
        Assert.True(cap.CanReadSubmissions);
        Assert.Equal(lead.Id, Success(await management.ExecuteAsync(access.SiteRootKey, LeadGrant.View, false,
            a => store.GetLead(a, lead.Id), default)).Id);
        var denied = await management.ExecuteAsync(access.SiteRootKey, LeadGrant.View, false, a =>
        {
            var result = store.GetContact(a, contact.Id);
            licence.Pro = false;
            return result;
        }, default);
        Assert.Equal(FormOperationStatus.Forbidden, denied.Status);
        Assert.Null(denied.Value);
        Assert.Equal(contact.Id, Success(store.GetContact(access, contact.Id)).Id);
    }
}
