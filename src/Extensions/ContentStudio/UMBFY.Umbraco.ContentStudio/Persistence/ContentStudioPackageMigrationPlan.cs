using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Package-owned tables for semantic mappings, guidance and audit (M3.1).
/// No job or credential tables — those belong to later M3 slices.
/// </summary>
public sealed class ContentStudioPackageMigrationPlan : PackageMigrationPlan
{
    public ContentStudioPackageMigrationPlan()
        : base(ContentStudioConstants.PackageId, ContentStudioConstants.PackageTitle, "Content Studio Semantic Mapping")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateContentStudioSemanticMappingTables>("content-studio-semantic-mapping-v1");
    }
}

public sealed class CreateContentStudioSemanticMappingTables : AsyncMigrationBase
{
    public CreateContentStudioSemanticMappingTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentStudioPersistenceConstants.MappingTableName))
            Create.Table<SemanticMappingDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.GuidanceTableName))
            Create.Table<SemanticGuidanceDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.AuditTableName))
            Create.Table<SemanticAuditDto>().Do();

        return Task.CompletedTask;
    }
}
