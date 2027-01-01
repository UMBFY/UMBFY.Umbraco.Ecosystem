using NPoco;
using UMBFY.Umbraco.Inqivo.Persistence;
using UMBFY.Umbraco.Inqivo.Persistence.Dtos;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Migrations;
using Umbraco.Cms.Core.Scoping;
using Umbraco.Cms.Infrastructure.Migrations;
using IScope = Umbraco.Cms.Infrastructure.Scoping.IScope;
using IScopeProvider = Umbraco.Cms.Infrastructure.Scoping.IScopeProvider;
using Xunit;

namespace UMBFY.Umbraco.Inqivo.HostTests;

[Collection("Inqivo database hosts")]
public sealed class InqivoLeadFollowUpUpgradeHostTests(InqivoMigrationHost host) : IClassFixture<InqivoMigrationHost>
{
    [Fact]
    public async Task Upgrade_FromLeadState_PreservesOriginalLeadAndActivity()
    {
        DateTime now = DateTime.UtcNow;
        var contact = new InqivoContactDto { Id = Guid.NewGuid(), SiteRootKey = Guid.NewGuid(), DisplayName = "Existing contact", CreatedUtc = now, UpdatedUtc = now };
        var lead = new InqivoLeadDto { Id = Guid.NewGuid(), SiteRootKey = contact.SiteRootKey, ContactId = contact.Id,
            DisplayName = "Existing lead", CreatedUtc = now, UpdatedUtc = now, Revision = 1 };
        var activity = new InqivoLeadActivityDto { Id = Guid.NewGuid(), SiteRootKey = contact.SiteRootKey, LeadId = lead.Id,
            ActorKey = Guid.NewGuid(), Revision = 1, OccurredUtc = now };
        using (IScope before = host.Get<IScopeProvider>().CreateScope())
        {
            before.Database.Execute("DROP TABLE umbfyInqivoWorkflowLeadOrigin");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadNote");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadWork");
            before.Database.Execute("DROP TABLE umbfyInqivoLeadErasure");
            before.Database.Insert(contact);
            before.Database.Insert(lead);
            before.Database.Insert(activity);
            before.Complete();
        }
        using (ICoreScope migration = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            migration.EagerWriteLock(Constants.Locks.KeyValues);
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new InqivoPackageMigrationPlan(), InqivoPersistenceConstants.LeadPersistenceState);
            Assert.True(result.Successful, result.Exception?.ToString());
            migration.Complete();
        }
        using IScope after = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(contact.Id, after.Database.FirstOrDefault<InqivoLeadDto>(
            new Sql("SELECT * FROM umbfyInqivoLead WHERE id = @0", lead.Id))!.ContactId);
        Assert.Equal(activity.Id, after.Database.FirstOrDefault<InqivoLeadActivityDto>(
            new Sql("SELECT * FROM umbfyInqivoLeadActivity WHERE id = @0", activity.Id))!.Id);
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadWork"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadNote"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoLeadErasure"));
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowLeadOrigin"));
    }
    [Fact]
    public async Task Upgrade_FromLeadFollowUpState_AddsOnlyEmptyProvenanceTable()
    {
        DateTime now = DateTime.UtcNow;
        var contact = new InqivoContactDto { Id = Guid.NewGuid(), SiteRootKey = Guid.NewGuid(), DisplayName = "Independent contact", CreatedUtc = now, UpdatedUtc = now };
        var lead = new InqivoLeadDto { Id = Guid.NewGuid(), SiteRootKey = contact.SiteRootKey, ContactId = contact.Id,
            DisplayName = "Independent lead", CreatedUtc = now, UpdatedUtc = now, Revision = 1 };
        using (IScope before = host.Get<IScopeProvider>().CreateScope())
        {
            before.Database.Execute("DROP TABLE umbfyInqivoWorkflowLeadOrigin");
            before.Database.Insert(contact);
            before.Database.Insert(lead);
            before.Complete();
        }
        using (ICoreScope migration = host.Get<ICoreScopeProvider>().CreateCoreScope())
        {
            migration.EagerWriteLock(Constants.Locks.KeyValues);
            ExecutedMigrationPlan result = await host.Get<IMigrationPlanExecutor>().ExecutePlanAsync(
                new InqivoPackageMigrationPlan(), InqivoPersistenceConstants.LeadFollowUpState);
            Assert.True(result.Successful, result.Exception?.ToString());
            migration.Complete();
        }
        using IScope after = host.Get<IScopeProvider>().CreateScope(autoComplete: true);
        Assert.Equal(contact.Id, after.Database.FirstOrDefault<InqivoLeadDto>(
            new Sql("SELECT * FROM umbfyInqivoLead WHERE id = @0", lead.Id))!.ContactId);
        Assert.Equal(0, after.Database.ExecuteScalar<int>("SELECT COUNT(*) FROM umbfyInqivoWorkflowLeadOrigin"));
    }
}
