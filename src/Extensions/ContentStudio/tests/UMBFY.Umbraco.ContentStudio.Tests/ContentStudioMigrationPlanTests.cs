using System.Reflection;
using NPoco;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class ContentStudioMigrationPlanTests
{
    [Fact]
    public void Plan_KeepsPriorSteps_AndAppendsApplyRevertStep()
    {
        var plan = new ContentStudioPackageMigrationPlan();

        string[] states = WalkStates(plan).ToArray();

        Assert.Equal(
            [
                string.Empty,
                ContentStudioPackageMigrationPlan.SemanticMappingStep,
                ContentStudioPackageMigrationPlan.AiConnectionsStep,
                ContentStudioPackageMigrationPlan.GenerationJobsStep,
                ContentStudioPackageMigrationPlan.ProposalsStep,
                ContentStudioPackageMigrationPlan.ApplyRevertStep,
                ContentStudioPackageMigrationPlan.AiOAuthStep,
                ContentStudioPackageMigrationPlan.AiOAuthSecurityStep,
                ContentStudioPackageMigrationPlan.AiOAuthLifecycleStep,
                ContentStudioPackageMigrationPlan.BusinessIntelligenceStep,
                ContentStudioPackageMigrationPlan.KnowledgeExtractionStep,
                ContentStudioPackageMigrationPlan.BusinessDiscoveryStep,
                ContentStudioPackageMigrationPlan.BusinessDiscoveryApplyStep,
                ContentStudioPackageMigrationPlan.BusinessDiscoveryApplyLifecycleStep,
                ContentStudioPackageMigrationPlan.GeneratedPicturesStep,
                ContentStudioPackageMigrationPlan.JobPriorityStep,
                ContentStudioPackageMigrationPlan.BlockSettingsStep,
                ContentStudioPackageMigrationPlan.AiRoutingStep,
                ContentStudioPackageMigrationPlan.PlanUseStep,
            ],
            states);
        Assert.Equal("content-studio-semantic-mapping-v1", ContentStudioPackageMigrationPlan.SemanticMappingStep);
        Assert.Equal("content-studio-ai-connections-v1", ContentStudioPackageMigrationPlan.AiConnectionsStep);
        Assert.Equal("content-studio-generation-jobs-v1", ContentStudioPackageMigrationPlan.GenerationJobsStep);
        Assert.Equal("content-studio-proposals-v1", ContentStudioPackageMigrationPlan.ProposalsStep);
        Assert.Equal("content-studio-apply-revert-v1", ContentStudioPackageMigrationPlan.ApplyRevertStep);
        Assert.Equal("content-studio-business-intelligence-v1", ContentStudioPackageMigrationPlan.BusinessIntelligenceStep);
        Assert.Equal("content-studio-knowledge-extraction-v1", ContentStudioPackageMigrationPlan.KnowledgeExtractionStep);
        Assert.Equal(ContentStudioPackageMigrationPlan.PlanUseStep, plan.FinalState);
        Assert.Equal("18", ContentStudioPersistenceConstants.SchemaVersion);
    }

    [Theory]
    [InlineData(typeof(BusinessProfileDto), ContentStudioPersistenceConstants.BusinessProfileTableName)]
    [InlineData(typeof(BusinessSiteAssignmentDto), ContentStudioPersistenceConstants.BusinessSiteAssignmentTableName)]
    [InlineData(typeof(BusinessCultureOverrideDto), ContentStudioPersistenceConstants.BusinessCultureOverrideTableName)]
    [InlineData(typeof(BusinessAuditDto), ContentStudioPersistenceConstants.BusinessAuditTableName)]
    [InlineData(typeof(KnowledgeSourceDto), ContentStudioPersistenceConstants.KnowledgeSourceTableName)]
    [InlineData(typeof(KnowledgeItemDto), ContentStudioPersistenceConstants.KnowledgeItemTableName)]
    [InlineData(typeof(KnowledgeExtractionJobDto), ContentStudioPersistenceConstants.KnowledgeExtractionJobTableName)]
    [InlineData(typeof(BusinessDiscoveryProposalDto), ContentStudioPersistenceConstants.BizDiscoveryProposalTableName)]
    [InlineData(typeof(BusinessDiscoveryItemDto), ContentStudioPersistenceConstants.BizDiscoveryItemTableName)]
    [InlineData(typeof(BusinessDiscoveryApplyDto), ContentStudioPersistenceConstants.BizDiscoveryApplyTableName)]
    [InlineData(typeof(BusinessDiscoveryApplyItemDto), ContentStudioPersistenceConstants.BizDiscoveryApplyItemTableName)]
    [InlineData(typeof(GeneratedPictureDto), ContentStudioPersistenceConstants.GeneratedPictureTableName)]
    [InlineData(typeof(BlockSettingsDto), ContentStudioPersistenceConstants.BlockSettingsTableName)]
    [InlineData(typeof(PlanUseDto), ContentStudioPersistenceConstants.PlanUseTableName)]
    public void BusinessIntelligenceDtos_MapToPackageOwnedTables(Type dto, string table)
    {
        Assert.Equal(table, dto.GetCustomAttribute<TableNameAttribute>()!.Value);
        Assert.StartsWith("umbfyContentStudio", table, StringComparison.Ordinal);
        Assert.True(table.Length <= 64);
    }

    [Fact]
    public void BusinessIntelligenceUniqueKeys_UseSentinelsNotNullableColumns()
    {
        AssertUniqueIndex<BusinessProfileDto>("displayName");
        AssertUniqueIndex<BusinessSiteAssignmentDto>("siteRootKey");
        AssertUniqueIndex<BusinessCultureOverrideDto>("profileId", "culture");
        AssertUniqueIndex<KnowledgeSourceDto>("profileId", "sourceKind", "contentKey", "culture");
        AssertUniqueIndex<KnowledgeItemDto>("sourceId", "contentKey", "propertyAlias", "blockElementKey", "culture");
        AssertUniqueIndex<KnowledgeExtractionJobDto>("idempotencyKey");
    }

    [Fact]
    public void MutableBusinessIntelligenceRows_CarryARevisionForOptimisticConcurrency()
    {
        foreach (Type dto in new[]
                 {
                     typeof(BusinessProfileDto),
                     typeof(BusinessSiteAssignmentDto),
                     typeof(BusinessCultureOverrideDto),
                     typeof(KnowledgeSourceDto),
                 })
        {
            Assert.Contains(Columns(dto), c => c.Name == "revision");
        }
    }

    [Theory]
    [InlineData(typeof(GenerationJobDto), ContentStudioPersistenceConstants.JobTableName)]
    [InlineData(typeof(GenerationJobAuditDto), ContentStudioPersistenceConstants.JobAuditTableName)]
    [InlineData(typeof(GenerationUsageDto), ContentStudioPersistenceConstants.UsageTableName)]
    [InlineData(typeof(ProposalDto), ContentStudioPersistenceConstants.ProposalTableName)]
    [InlineData(typeof(ProposalItemDto), ContentStudioPersistenceConstants.ProposalItemTableName)]
    [InlineData(typeof(ApplyOperationDto), ContentStudioPersistenceConstants.ApplyTableName)]
    [InlineData(typeof(ApplyItemDto), ContentStudioPersistenceConstants.ApplyItemTableName)]
    public void GenerationJobDtos_MapToPackageOwnedTables(Type dto, string table)
    {
        Assert.Equal(table, dto.GetCustomAttribute<TableNameAttribute>()!.Value);
        Assert.StartsWith("umbfyContentStudio", table, StringComparison.Ordinal);
        Assert.True(table.Length <= 64);
    }

    [Fact]
    public void JobIdempotencyKey_IsUnique_AndUsesNonNullableColumns()
    {
        AssertUniqueIndex<GenerationJobDto>("idempotencyKey");
        Assert.Contains(Columns(typeof(GenerationJobDto)), c => c.Name == "revision");
        Assert.Contains(Columns(typeof(GenerationJobDto)), c => c.Name == "leaseOwner");
        Assert.Contains(Columns(typeof(GenerationJobDto)), c => c.Name == "leaseExpiresUtc");
    }

    [Fact]
    public void ApplyUniqueKeys_UseSentinelsNotNullableColumns()
    {
        AssertUniqueIndex<ApplyOperationDto>("idempotencyKey");
        AssertUniqueIndex<ApplyOperationDto>("kind", "scopeKey", "scopeRevision");
        Assert.Equal(typeof(ApplyOperationDto), ForeignKeyTarget<ApplyItemDto>("applyId"));
    }

    [Fact]
    public void BusinessDiscoveryApplyUniqueKeys_UseSentinelsNotNullableColumns()
    {
        AssertUniqueIndex<BusinessDiscoveryApplyDto>("idempotencyKey");
        AssertUniqueIndex<BusinessDiscoveryApplyDto>("proposalId", "proposalRevision");
        Assert.Equal(typeof(BusinessDiscoveryApplyDto), ForeignKeyTarget<BusinessDiscoveryApplyItemDto>("applyId"));
    }

    [Theory]
    [InlineData(typeof(AiConnectionDto), ContentStudioPersistenceConstants.AiConnectionTableName)]
    [InlineData(typeof(AiCredentialDto), ContentStudioPersistenceConstants.AiCredentialTableName)]
    [InlineData(typeof(AiConsentDto), ContentStudioPersistenceConstants.AiConsentTableName)]
    [InlineData(typeof(AiConnectionAuditDto), ContentStudioPersistenceConstants.AiConnectionAuditTableName)]
    [InlineData(typeof(AiKeyRingCanaryDto), ContentStudioPersistenceConstants.AiKeyRingCanaryTableName)]
    public void AiDtos_MapToPackageOwnedTables(Type dto, string table)
    {
        Assert.Equal(table, dto.GetCustomAttribute<TableNameAttribute>()!.Value);
        Assert.StartsWith("umbfyContentStudio", table, StringComparison.Ordinal);
        Assert.True(table.Length <= 64);
    }

    [Fact]
    public void UniqueKeys_UseSentinelsNotNullableColumns()
    {
        AssertUniqueIndex<AiConnectionDto>("siteScopeKey", "displayName");
        AssertUniqueIndex<AiConsentDto>("connectionId", "siteRootKey", "activeSlot");
        AssertUniqueIndex<AiCredentialDto>("connectionId");
    }

    [Fact]
    public void MutableAiRows_CarryARevisionForOptimisticConcurrency()
    {
        foreach (Type dto in new[] { typeof(AiConnectionDto), typeof(AiCredentialDto), typeof(AiConsentDto) })
            Assert.Contains(Columns(dto), c => c.Name == "revision");
    }

    [Fact]
    public void CredentialAndConsentRows_ReferenceTheirConnection()
    {
        Assert.Equal(typeof(AiConnectionDto), ForeignKeyTarget<AiCredentialDto>("connectionId"));
        Assert.Equal(typeof(AiConnectionDto), ForeignKeyTarget<AiConsentDto>("connectionId"));
        Assert.Null(ForeignKeyTarget<AiConnectionAuditDto>("connectionId"));
    }

    private static void AssertUniqueIndex<T>(params string[] columns)
    {
        IndexAttribute[] unique = typeof(T).GetProperties()
            .SelectMany(p => p.GetCustomAttributes<IndexAttribute>())
            .Where(i => i.IndexType == IndexTypes.UniqueNonClustered)
            .ToArray();
        Assert.Contains(unique, i => (i.ForColumns ?? string.Empty)
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .SequenceEqual(columns, StringComparer.Ordinal));

        foreach (string column in columns)
        {
            PropertyInfo property = Columns(typeof(T)).Single(c => c.Name == column).Property;
            Assert.Null(Nullable.GetUnderlyingType(property.PropertyType));
            Assert.NotEqual(NullSettings.Null, property.GetCustomAttribute<NullSettingAttribute>()?.NullSetting ?? NullSettings.NotNull);
        }
    }

    private static Type? ForeignKeyTarget<T>(string column) =>
        Columns(typeof(T)).Single(c => c.Name == column).Property.GetCustomAttribute<ForeignKeyAttribute>()?.Type;

    private static IEnumerable<(string Name, PropertyInfo Property)> Columns(Type dto) =>
        dto.GetProperties()
            .Select(p => (Name: p.GetCustomAttribute<ColumnAttribute>()?.Name ?? string.Empty, Property: p))
            .Where(c => c.Name.Length > 0);

    private static IEnumerable<string> WalkStates(MigrationPlan plan)
    {
        string? state = string.Empty;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        while (state is not null && seen.Add(state))
        {
            yield return state;
            state = plan.Transitions.TryGetValue(state, out MigrationPlan.Transition? transition) ? transition?.TargetState : null;
        }
    }
}
