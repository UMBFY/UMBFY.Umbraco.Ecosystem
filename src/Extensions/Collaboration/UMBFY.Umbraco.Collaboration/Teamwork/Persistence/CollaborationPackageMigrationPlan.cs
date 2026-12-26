using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.Collaboration.Teamwork.Persistence;

public sealed class CollaborationPackageMigrationPlan : PackageMigrationPlan
{
    public CollaborationPackageMigrationPlan()
        : base(CollaborationConstants.PackageId, CollaborationConstants.PackageTitle, "Collaboration Teamwork")
    {
    }

    protected override void DefinePlan() =>
        From(string.Empty).To<CreateDiscussionTables>("collaboration-v2-discussions");
}

public sealed class CreateDiscussionTables(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        if (!TableExists(DiscussionTables.Threads))
            Create.Table<DiscussionThreadDto>().Do();

        if (!TableExists(DiscussionTables.Replies))
            Create.Table<DiscussionReplyDto>().Do();

        return Task.CompletedTask;
    }
}
