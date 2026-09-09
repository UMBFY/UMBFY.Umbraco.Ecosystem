using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.ContentGuard.Dependencies.Index.Persistence;

public sealed class ContentGuardPackageMigrationPlan : PackageMigrationPlan
{
    public ContentGuardPackageMigrationPlan()
        : base(ContentGuardConstants.PackageId, ContentGuardConstants.PackageTitle, "Content Guard Index")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateContentGuardIndexTables>("content-guard-index-v1");
    }
}

public sealed class CreateContentGuardIndexTables : AsyncMigrationBase
{
    public CreateContentGuardIndexTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentGuardIndexConstants.DependencyTableName))
            Create.Table<DependencyEdgeDto>().Do();

        if (!TableExists(ContentGuardIndexConstants.MetaTableName))
            Create.Table<DependencyIndexMetaDto>().Do();

        if (!IndexExists("IX_umbfyContentGuardDependency_edgeKey") && ColumnExists(ContentGuardIndexConstants.DependencyTableName, "edgeKey"))
        {
            // DTO Create.Table already includes unique index via annotations when keys/indexes are created.
        }

        return Task.CompletedTask;
    }
}
