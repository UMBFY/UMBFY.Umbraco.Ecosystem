using NPoco;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Persistence;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Package-owned tables. Steps are additive and forward-only: semantic mappings, guidance and audit (M3.1); AI
/// connections, protected credentials, transmission consent, connection audit and the key-ring canary (M3.2.2);
/// generation jobs, job audit and usage (M3.3); proposals, proposal items and job brief column (M3.4);
/// apply/revert operations and items (M3.6); OAuth foundation (M3.8B); business/brand intelligence tables (M3.9.1);
/// knowledge extraction tables and knowledge-source extraction columns (M3.9.3).
/// </summary>
public sealed class ContentStudioPackageMigrationPlan : PackageMigrationPlan
{
    public const string SemanticMappingStep = "content-studio-semantic-mapping-v1";
    public const string AiConnectionsStep = "content-studio-ai-connections-v1";
    public const string GenerationJobsStep = "content-studio-generation-jobs-v1";
    public const string ProposalsStep = "content-studio-proposals-v1";
    public const string ApplyRevertStep = "content-studio-apply-revert-v1";
    public const string AiOAuthStep = "content-studio-ai-oauth-v1";
    public const string AiOAuthSecurityStep = "content-studio-ai-oauth-security-v1";
    public const string AiOAuthLifecycleStep = "content-studio-ai-oauth-lifecycle-v1";
    public const string BusinessIntelligenceStep = "content-studio-business-intelligence-v1";
    public const string KnowledgeExtractionStep = "content-studio-knowledge-extraction-v1";
    public const string BusinessDiscoveryStep = "content-studio-business-discovery-v1";
    public const string BusinessDiscoveryApplyStep = "content-studio-business-discovery-apply-v1";
    public const string BusinessDiscoveryApplyLifecycleStep = "content-studio-business-discovery-apply-lifecycle-v1";
    public const string GeneratedPicturesStep = "content-studio-generated-pictures-v1";
    public const string JobPriorityStep = "content-studio-job-priority-v1";

    public ContentStudioPackageMigrationPlan()
        : base(ContentStudioConstants.PackageId, ContentStudioConstants.PackageTitle, "Content Studio Semantic Mapping")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateContentStudioSemanticMappingTables>(SemanticMappingStep)
            .To<CreateContentStudioAiConnectionTables>(AiConnectionsStep)
            .To<CreateContentStudioGenerationJobTables>(GenerationJobsStep)
            .To<CreateContentStudioProposalTables>(ProposalsStep)
            .To<CreateContentStudioApplyRevertTables>(ApplyRevertStep)
            .To<CreateContentStudioAiOAuthTables>(AiOAuthStep)
            .To<ApplyContentStudioAiOAuthSecurity>(AiOAuthSecurityStep)
            .To<ApplyContentStudioAiOAuthLifecycle>(AiOAuthLifecycleStep)
            .To<CreateContentStudioBusinessIntelligenceTables>(BusinessIntelligenceStep)
            .To<CreateContentStudioKnowledgeExtractionTables>(KnowledgeExtractionStep)
            .To<CreateContentStudioBusinessDiscoveryTables>(BusinessDiscoveryStep)
            .To<CreateContentStudioBusinessDiscoveryApplyTables>(BusinessDiscoveryApplyStep)
            .To<ApplyContentStudioBusinessDiscoveryApplyLifecycle>(BusinessDiscoveryApplyLifecycleStep)
            .To<CreateContentStudioGeneratedPictureTable>(GeneratedPicturesStep)
            .To<AddContentStudioJobPriority>(JobPriorityStep);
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

public sealed class CreateContentStudioProposalTables : AsyncMigrationBase
{
    public CreateContentStudioProposalTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        // Expand: brief column on existing job rows (fresh installs already have it via GenerationJobDto).
        string jobs = ContentStudioPersistenceConstants.JobTableName;
        if (TableExists(jobs) && !ColumnExists(jobs, "briefText"))
            AddColumn<GenerationJobDto>(jobs, "briefText");

        if (!TableExists(ContentStudioPersistenceConstants.ProposalTableName))
            Create.Table<ProposalDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.ProposalItemTableName))
            Create.Table<ProposalItemDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateContentStudioApplyRevertTables : AsyncMigrationBase
{
    public CreateContentStudioApplyRevertTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentStudioPersistenceConstants.ApplyTableName))
            Create.Table<ApplyOperationDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.ApplyItemTableName))
            Create.Table<ApplyItemDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateContentStudioAiOAuthTables : AsyncMigrationBase
{
    public CreateContentStudioAiOAuthTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string connections = ContentStudioPersistenceConstants.AiConnectionTableName;
        // SQLite refuses ADD COLUMN … NOT NULL without a default when the table already has rows.
        if (TableExists(connections) && !ColumnExists(connections, "ownerUserKey"))
            AddNotNullColumnSqliteAware(connections, "ownerUserKey", $"TEXT NOT NULL DEFAULT '{Guid.Empty:D}'", () => AddColumn<AiConnectionDto>(connections, "ownerUserKey"));

        if (!TableExists(ContentStudioPersistenceConstants.AiOAuthTransactionTableName))
            Create.Table<AiOAuthTransactionDto>().Do();

        return Task.CompletedTask;
    }

    private void AddNotNullColumnSqliteAware(string table, string column, string sqliteDefinition, Action sqlServerAdd)
        => ContentStudioOAuthColumnMigration.AddNotNull(Database, DatabaseType, table, column, sqliteDefinition, sqlServerAdd);
}

public sealed class ApplyContentStudioAiOAuthSecurity : AsyncMigrationBase
{
    public ApplyContentStudioAiOAuthSecurity(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string credentials = ContentStudioPersistenceConstants.AiCredentialTableName;
        if (TableExists(credentials))
        {
            if (!ColumnExists(credentials, "oauthTokenRevision"))
                AddNotNullColumnSqliteAware(credentials, "oauthTokenRevision", "INTEGER NOT NULL DEFAULT 0", () => AddColumn<AiCredentialDto>(credentials, "oauthTokenRevision"));
            if (!ColumnExists(credentials, "refreshLeaseExpiresUtc"))
                AddNotNullColumnSqliteAware(credentials, "refreshLeaseExpiresUtc", "TEXT NOT NULL DEFAULT '0001-01-01 00:00:00'", () => AddColumn<AiCredentialDto>(credentials, "refreshLeaseExpiresUtc"));
            if (!ColumnExists(credentials, "refreshLeaseOwner"))
                AddNotNullColumnSqliteAware(credentials, "refreshLeaseOwner", $"TEXT NOT NULL DEFAULT '{Guid.Empty:D}'", () => AddColumn<AiCredentialDto>(credentials, "refreshLeaseOwner"));
        }

        string transactions = ContentStudioPersistenceConstants.AiOAuthTransactionTableName;
        if (TableExists(transactions))
        {
            if (!ColumnExists(transactions, "requireIdToken"))
                AddNotNullColumnSqliteAware(transactions, "requireIdToken", "INTEGER NOT NULL DEFAULT 1", () => AddColumn<AiOAuthTransactionDto>(transactions, "requireIdToken"));
            if (!ColumnExists(transactions, "oidcMetadataAddress"))
                AddNotNullColumnSqliteAware(transactions, "oidcMetadataAddress", "TEXT NOT NULL DEFAULT ''", () => AddColumn<AiOAuthTransactionDto>(transactions, "oidcMetadataAddress"));
        }

        return Task.CompletedTask;
    }

    private void AddNotNullColumnSqliteAware(string table, string column, string sqliteDefinition, Action sqlServerAdd)
        => ContentStudioOAuthColumnMigration.AddNotNull(Database, DatabaseType, table, column, sqliteDefinition, sqlServerAdd);
}

public sealed class ApplyContentStudioAiOAuthLifecycle : AsyncMigrationBase
{
    public ApplyContentStudioAiOAuthLifecycle(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string transactions = ContentStudioPersistenceConstants.AiOAuthTransactionTableName;
        if (!TableExists(transactions))
            return Task.CompletedTask;

        if (!ColumnExists(transactions, "expectedConnectionRevision"))
            AddNotNullColumnSqliteAware(transactions, "expectedConnectionRevision", "INTEGER NOT NULL DEFAULT 0", () => AddColumn<AiOAuthTransactionDto>(transactions, "expectedConnectionRevision"));
        if (!ColumnExists(transactions, "expectedCredentialRevision"))
            AddNotNullColumnSqliteAware(transactions, "expectedCredentialRevision", "INTEGER NOT NULL DEFAULT 0", () => AddColumn<AiOAuthTransactionDto>(transactions, "expectedCredentialRevision"));
        if (!ColumnExists(transactions, "expectedOAuthTokenRevision"))
            AddNotNullColumnSqliteAware(transactions, "expectedOAuthTokenRevision", "INTEGER NOT NULL DEFAULT 0", () => AddColumn<AiOAuthTransactionDto>(transactions, "expectedOAuthTokenRevision"));

        return Task.CompletedTask;
    }

    private void AddNotNullColumnSqliteAware(string table, string column, string sqliteDefinition, Action sqlServerAdd)
        => ContentStudioOAuthColumnMigration.AddNotNull(Database, DatabaseType, table, column, sqliteDefinition, sqlServerAdd);
}

/// <summary>
/// SQLite cannot add a NOT NULL column without a DEFAULT when the target table already has rows.
/// Package upgrades that widen existing AI connection / OAuth tables must supply defaults on SQLite;
/// SQL Server continues to use Umbraco's typed <c>AddColumn</c> path.
/// </summary>
internal static class ContentStudioOAuthColumnMigration
{
    public static void AddNotNull(
        IUmbracoDatabase database,
        IDatabaseType databaseType,
        string table,
        string column,
        string sqliteDefinition,
        Action sqlServerAdd)
    {
        if (databaseType == DatabaseType.SQLite)
        {
            database.Execute($"ALTER TABLE [{table}] ADD COLUMN [{column}] {sqliteDefinition}");
            return;
        }

        sqlServerAdd();
    }
}

public sealed class CreateContentStudioBusinessIntelligenceTables : AsyncMigrationBase
{
    public CreateContentStudioBusinessIntelligenceTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentStudioPersistenceConstants.BusinessProfileTableName))
            Create.Table<BusinessProfileDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.BusinessSiteAssignmentTableName))
            Create.Table<BusinessSiteAssignmentDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.BusinessCultureOverrideTableName))
            Create.Table<BusinessCultureOverrideDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.BusinessAuditTableName))
            Create.Table<BusinessAuditDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.KnowledgeSourceTableName))
            Create.Table<KnowledgeSourceDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateContentStudioKnowledgeExtractionTables : AsyncMigrationBase
{
    public CreateContentStudioKnowledgeExtractionTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string sources = ContentStudioPersistenceConstants.KnowledgeSourceTableName;
        if (TableExists(sources))
        {
            if (!ColumnExists(sources, "contentFingerprint"))
                AddColumn<KnowledgeSourceDto>(sources, "contentFingerprint");

            if (!ColumnExists(sources, "lastError"))
                AddColumn<KnowledgeSourceDto>(sources, "lastError");

            if (!ColumnExists(sources, "itemCount"))
            {
                AddNotNullColumnSqliteAware(
                    sources,
                    "itemCount",
                    "INTEGER NOT NULL DEFAULT 0",
                    () => AddColumn<KnowledgeSourceDto>(sources, "itemCount"));
            }
        }

        if (!TableExists(ContentStudioPersistenceConstants.KnowledgeItemTableName))
            Create.Table<KnowledgeItemDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.KnowledgeExtractionJobTableName))
            Create.Table<KnowledgeExtractionJobDto>().Do();

        return Task.CompletedTask;
    }

    private void AddNotNullColumnSqliteAware(string table, string column, string sqliteDefinition, Action sqlServerAdd)
        => ContentStudioOAuthColumnMigration.AddNotNull(Database, DatabaseType, table, column, sqliteDefinition, sqlServerAdd);
}

public sealed class CreateContentStudioBusinessDiscoveryTables : AsyncMigrationBase
{
    public CreateContentStudioBusinessDiscoveryTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string jobs = ContentStudioPersistenceConstants.JobTableName;
        if (TableExists(jobs) && !ColumnExists(jobs, "jobContextJson"))
            AddColumn<GenerationJobDto>(jobs, "jobContextJson");

        if (!TableExists(ContentStudioPersistenceConstants.BizDiscoveryProposalTableName))
            Create.Table<BusinessDiscoveryProposalDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.BizDiscoveryItemTableName))
            Create.Table<BusinessDiscoveryItemDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateContentStudioBusinessDiscoveryApplyTables : AsyncMigrationBase
{
    public CreateContentStudioBusinessDiscoveryApplyTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentStudioPersistenceConstants.BizDiscoveryApplyTableName))
            Create.Table<BusinessDiscoveryApplyDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.BizDiscoveryApplyItemTableName))
            Create.Table<BusinessDiscoveryApplyItemDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class ApplyContentStudioBusinessDiscoveryApplyLifecycle : AsyncMigrationBase
{
    public ApplyContentStudioBusinessDiscoveryApplyLifecycle(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string applies = ContentStudioPersistenceConstants.BizDiscoveryApplyTableName;
        if (TableExists(applies) && !ColumnExists(applies, "leaseOwner"))
            AddColumn<BusinessDiscoveryApplyDto>(applies, "leaseOwner");
        if (TableExists(applies) && !ColumnExists(applies, "leaseExpiresUtc"))
            AddColumn<BusinessDiscoveryApplyDto>(applies, "leaseExpiresUtc");

        string applyItems = ContentStudioPersistenceConstants.BizDiscoveryApplyItemTableName;
        if (TableExists(applyItems) && !ColumnExists(applyItems, "expectedValue"))
            AddColumn<BusinessDiscoveryApplyItemDto>(applyItems, "expectedValue");

        return Task.CompletedTask;
    }
}

public sealed class CreateContentStudioGeneratedPictureTable : AsyncMigrationBase
{
    public CreateContentStudioGeneratedPictureTable(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentStudioPersistenceConstants.GeneratedPictureTableName))
            Create.Table<GeneratedPictureDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class AddContentStudioJobPriority : AsyncMigrationBase
{
    public AddContentStudioJobPriority(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string jobs = ContentStudioPersistenceConstants.JobTableName;
        if (TableExists(jobs) && !ColumnExists(jobs, "priority"))
            AddColumn<GenerationJobDto>(jobs, "priority");

        return Task.CompletedTask;
    }
}
