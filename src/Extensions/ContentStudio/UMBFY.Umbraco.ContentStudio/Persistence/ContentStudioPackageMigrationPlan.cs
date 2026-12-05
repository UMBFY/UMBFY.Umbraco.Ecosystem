using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;

namespace UMBFY.Umbraco.ContentStudio.Persistence;

/// <summary>
/// Package-owned tables. Steps are additive and forward-only: semantic mappings, guidance and audit (M3.1); AI
/// connections, protected credentials, transmission consent, connection audit and the key-ring canary (M3.2.2);
/// generation jobs, job audit and usage (M3.3); proposals, proposal items and job brief column (M3.4);
/// apply/revert operations and items (M3.6); OAuth foundation (M3.8B); business/brand intelligence tables (M3.9.1).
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
            .To<CreateContentStudioBusinessIntelligenceTables>(BusinessIntelligenceStep);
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
        if (TableExists(connections) && !ColumnExists(connections, "ownerUserKey"))
            AddColumn<AiConnectionDto>(connections, "ownerUserKey");

        if (!TableExists(ContentStudioPersistenceConstants.AiOAuthTransactionTableName))
            Create.Table<AiOAuthTransactionDto>().Do();

        return Task.CompletedTask;
    }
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
                AddColumn<AiCredentialDto>(credentials, "oauthTokenRevision");
            if (!ColumnExists(credentials, "refreshLeaseExpiresUtc"))
                AddColumn<AiCredentialDto>(credentials, "refreshLeaseExpiresUtc");
            if (!ColumnExists(credentials, "refreshLeaseOwner"))
                AddColumn<AiCredentialDto>(credentials, "refreshLeaseOwner");
        }

        string transactions = ContentStudioPersistenceConstants.AiOAuthTransactionTableName;
        if (TableExists(transactions))
        {
            if (!ColumnExists(transactions, "requireIdToken"))
                AddColumn<AiOAuthTransactionDto>(transactions, "requireIdToken");
            if (!ColumnExists(transactions, "oidcMetadataAddress"))
                AddColumn<AiOAuthTransactionDto>(transactions, "oidcMetadataAddress");
        }

        return Task.CompletedTask;
    }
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
            AddColumn<AiOAuthTransactionDto>(transactions, "expectedConnectionRevision");
        if (!ColumnExists(transactions, "expectedCredentialRevision"))
            AddColumn<AiOAuthTransactionDto>(transactions, "expectedCredentialRevision");
        if (!ColumnExists(transactions, "expectedOAuthTokenRevision"))
            AddColumn<AiOAuthTransactionDto>(transactions, "expectedOAuthTokenRevision");

        return Task.CompletedTask;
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
