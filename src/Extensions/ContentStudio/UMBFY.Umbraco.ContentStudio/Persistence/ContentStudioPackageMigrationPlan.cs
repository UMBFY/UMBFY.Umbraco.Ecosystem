using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Package-owned tables. Steps are additive and forward-only: semantic mappings, guidance and audit (M3.1); AI
/// connections, protected credentials, transmission consent, connection audit and the key-ring canary (M3.2.2);
/// generation jobs, job audit and usage (M3.3). Proposal tables belong to later M3 slices.
/// </summary>
public sealed class ContentStudioPackageMigrationPlan : PackageMigrationPlan
{
    public const string SemanticMappingStep = "content-studio-semantic-mapping-v1";
    public const string AiConnectionsStep = "content-studio-ai-connections-v1";
    public const string GenerationJobsStep = "content-studio-generation-jobs-v1";

    public ContentStudioPackageMigrationPlan()
        : base(ContentStudioConstants.PackageId, ContentStudioConstants.PackageTitle, "Content Studio Semantic Mapping")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateContentStudioSemanticMappingTables>(SemanticMappingStep)
            .To<CreateContentStudioAiConnectionTables>(AiConnectionsStep)
            .To<CreateContentStudioGenerationJobTables>(GenerationJobsStep);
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

public sealed class CreateContentStudioAiConnectionTables : AsyncMigrationBase
{
    public CreateContentStudioAiConnectionTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        // Order matters: credential and consent rows reference the connection table.
        if (!TableExists(ContentStudioPersistenceConstants.AiConnectionTableName))
            Create.Table<AiConnectionDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.AiCredentialTableName))
            Create.Table<AiCredentialDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.AiConsentTableName))
            Create.Table<AiConsentDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.AiConnectionAuditTableName))
            Create.Table<AiConnectionAuditDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.AiKeyRingCanaryTableName))
            Create.Table<AiKeyRingCanaryDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateContentStudioGenerationJobTables : AsyncMigrationBase
{
    public CreateContentStudioGenerationJobTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentStudioPersistenceConstants.JobTableName))
            Create.Table<GenerationJobDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.JobAuditTableName))
            Create.Table<GenerationJobAuditDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.UsageTableName))
            Create.Table<GenerationUsageDto>().Do();

        return Task.CompletedTask;
    }
}
