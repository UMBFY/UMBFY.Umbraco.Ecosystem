using System.Globalization;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseModelDefinitions;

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
    public const string BlockSettingsStep = "content-studio-block-settings-v1";
    public const string AiRoutingStep = "content-studio-ai-routing-v1";
    public const string PlanUseStep = "content-studio-plan-use-v1";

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
            .To<AddContentStudioJobPriority>(JobPriorityStep)
            .To<CreateContentStudioBlockSettingsTable>(BlockSettingsStep)
            .To<AddContentStudioAiRouting>(AiRoutingStep)
            .To<CreateContentStudioPlanUseTable>(PlanUseStep);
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

public sealed class CreateContentStudioProposalTables : ContentStudioColumnMigration
{
    public CreateContentStudioProposalTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        // Expand: brief column on existing job rows (fresh installs already have it via GenerationJobDto).
        string jobs = ContentStudioPersistenceConstants.JobTableName;
        AddRequiredColumn<GenerationJobDto>(jobs, "briefText", string.Empty);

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

public sealed class CreateContentStudioAiOAuthTables : ContentStudioColumnMigration
{
    public CreateContentStudioAiOAuthTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string connections = ContentStudioPersistenceConstants.AiConnectionTableName;
        AddRequiredColumn<AiConnectionDto>(connections, "ownerUserKey", Guid.Empty.ToString());

        if (!TableExists(ContentStudioPersistenceConstants.AiOAuthTransactionTableName))
            Create.Table<AiOAuthTransactionDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class ApplyContentStudioAiOAuthSecurity : ContentStudioColumnMigration
{
    public ApplyContentStudioAiOAuthSecurity(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string credentials = ContentStudioPersistenceConstants.AiCredentialTableName;
        AddRequiredColumn<AiCredentialDto>(credentials, "oauthTokenRevision", "0");
        AddRequiredColumn<AiCredentialDto>(credentials, "refreshLeaseExpiresUtc", NoLease);
        AddRequiredColumn<AiCredentialDto>(credentials, "refreshLeaseOwner", Guid.Empty.ToString());

        string transactions = ContentStudioPersistenceConstants.AiOAuthTransactionTableName;
        AddRequiredColumn<AiOAuthTransactionDto>(transactions, "requireIdToken", "1");
        AddRequiredColumn<AiOAuthTransactionDto>(transactions, "oidcMetadataAddress", string.Empty);

        return Task.CompletedTask;
    }
}

public sealed class ApplyContentStudioAiOAuthLifecycle : ContentStudioColumnMigration
{
    public ApplyContentStudioAiOAuthLifecycle(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string transactions = ContentStudioPersistenceConstants.AiOAuthTransactionTableName;
        AddRequiredColumn<AiOAuthTransactionDto>(transactions, "expectedConnectionRevision", "0");
        AddRequiredColumn<AiOAuthTransactionDto>(transactions, "expectedCredentialRevision", "0");
        AddRequiredColumn<AiOAuthTransactionDto>(transactions, "expectedOAuthTokenRevision", "0");

        return Task.CompletedTask;
    }
}

/// <summary>
/// Adds required columns to tables that may already have rows. SQL Server and SQLite both refuse that without a
/// default value, and Umbraco's <c>AddColumn</c> only writes one when the DTO declares it.
/// </summary>
public abstract class ContentStudioColumnMigration : AsyncMigrationBase
{
    protected ContentStudioColumnMigration(IMigrationContext context)
        : base(context)
    {
    }

    /// <summary><see cref="ContentStudioPersistenceConstants.NoLeaseExpiresUtc"/>, in a form that both databases read.</summary>
    protected const string NoLease = "2000-01-01 00:00:00";

    /// <summary>Adds the column when the table is there without it. Existing rows get <paramref name="value"/>.</summary>
    protected void AddRequiredColumn<TDto>(string table, string column, string value)
    {
        if (!TableExists(table) || ColumnExists(table, column))
            return;

        ColumnDefinition definition = DefinitionFactory.GetTableDefinition(typeof(TDto), SqlSyntax).Columns.Single(c => c.Name == column);
        definition.DefaultValue = value;
        Database.Execute(string.Format(
            CultureInfo.InvariantCulture, SqlSyntax.AddColumn, SqlSyntax.GetQuotedTableName(table), SqlSyntax.Format(definition)));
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

public sealed class CreateContentStudioKnowledgeExtractionTables : ContentStudioColumnMigration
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
        }

        AddRequiredColumn<KnowledgeSourceDto>(sources, "itemCount", "0");

        if (!TableExists(ContentStudioPersistenceConstants.KnowledgeItemTableName))
            Create.Table<KnowledgeItemDto>().Do();

        if (!TableExists(ContentStudioPersistenceConstants.KnowledgeExtractionJobTableName))
            Create.Table<KnowledgeExtractionJobDto>().Do();

        return Task.CompletedTask;
    }
}

public sealed class CreateContentStudioBusinessDiscoveryTables : ContentStudioColumnMigration
{
    public CreateContentStudioBusinessDiscoveryTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string jobs = ContentStudioPersistenceConstants.JobTableName;
        AddRequiredColumn<GenerationJobDto>(jobs, "jobContextJson", string.Empty);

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

public sealed class ApplyContentStudioBusinessDiscoveryApplyLifecycle : ContentStudioColumnMigration
{
    public ApplyContentStudioBusinessDiscoveryApplyLifecycle(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string applies = ContentStudioPersistenceConstants.BizDiscoveryApplyTableName;
        AddRequiredColumn<BusinessDiscoveryApplyDto>(applies, "leaseOwner", Guid.Empty.ToString());
        AddRequiredColumn<BusinessDiscoveryApplyDto>(applies, "leaseExpiresUtc", NoLease);

        string applyItems = ContentStudioPersistenceConstants.BizDiscoveryApplyItemTableName;
        AddRequiredColumn<BusinessDiscoveryApplyItemDto>(applyItems, "expectedValue", string.Empty);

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

public sealed class CreateContentStudioBlockSettingsTable : AsyncMigrationBase
{
    public CreateContentStudioBlockSettingsTable(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentStudioPersistenceConstants.BlockSettingsTableName))
            Create.Table<BlockSettingsDto>().Do();

        return Task.CompletedTask;
    }
}

/// <summary>Several models for one connection, a default for each kind of work, and what follows when a limit is reached.</summary>
public sealed class AddContentStudioAiRouting : AsyncMigrationBase
{
    public AddContentStudioAiRouting(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string connections = ContentStudioPersistenceConstants.AiConnectionTableName;
        if (TableExists(connections) && !ColumnExists(connections, "allowedModelsJson"))
            AddColumn<AiConnectionDto>(connections, "allowedModelsJson");

        string jobs = ContentStudioPersistenceConstants.JobTableName;
        if (TableExists(jobs) && !ColumnExists(jobs, "aiRouteJson"))
            AddColumn<GenerationJobDto>(jobs, "aiRouteJson");

        if (!TableExists(ContentStudioPersistenceConstants.AiDefaultsTableName))
            Create.Table<AiDefaultsDto>().Do();
        if (!TableExists(ContentStudioPersistenceConstants.AiConnectorTableName))
            Create.Table<AiConnectorDto>().Do();

        return Task.CompletedTask;
    }
}

/// <summary>The pages that count for a plan with a limit.</summary>
public sealed class CreateContentStudioPlanUseTable : AsyncMigrationBase
{
    public CreateContentStudioPlanUseTable(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(ContentStudioPersistenceConstants.PlanUseTableName))
            Create.Table<PlanUseDto>().Do();

        return Task.CompletedTask;
    }
}
