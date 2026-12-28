using System.Globalization;
using System.Reflection;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NPoco;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseModelDefinitions;
using Umbraco.Cms.Persistence.Sqlite.Services;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Generates the package tables with Umbraco's own SQLite syntax provider (the same DDL the migration emits) and proves
/// the unique, foreign-key and active-consent constraints on a real SQLite engine.
/// </summary>
public sealed class ContentStudioSqliteSchemaTests : IDisposable
{
    private static readonly Type[] TablesInMigrationOrder =
    [
        typeof(SemanticMappingDto),
        typeof(SemanticGuidanceDto),
        typeof(SemanticAuditDto),
        typeof(AiConnectionDto),
        typeof(AiCredentialDto),
        typeof(AiConsentDto),
        typeof(AiConnectionAuditDto),
        typeof(AiKeyRingCanaryDto),
        typeof(AiOAuthTransactionDto),
        typeof(GenerationJobDto),
        typeof(GenerationJobAuditDto),
        typeof(GenerationUsageDto),
        typeof(ProposalDto),
        typeof(ProposalItemDto),
        typeof(ApplyOperationDto),
        typeof(ApplyItemDto),
        typeof(BusinessProfileDto),
        typeof(BusinessSiteAssignmentDto),
        typeof(BusinessCultureOverrideDto),
        typeof(BusinessAuditDto),
        typeof(KnowledgeSourceDto),
        typeof(KnowledgeItemDto),
        typeof(KnowledgeExtractionJobDto),
        typeof(BusinessDiscoveryProposalDto),
        typeof(BusinessDiscoveryItemDto),
        typeof(BusinessDiscoveryApplyDto),
        typeof(BusinessDiscoveryApplyItemDto),
    ];

    private readonly SqliteConnection _connection;

    public ContentStudioSqliteSchemaTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();
        Execute("PRAGMA foreign_keys = ON;");

        var syntax = new SqliteSyntaxProvider(Options.Create(new GlobalSettings()), NullLogger<SqliteSyntaxProvider>.Instance);
        foreach (Type dto in TablesInMigrationOrder)
        {
            TableDefinition table = DefinitionFactory.GetTableDefinition(dto, syntax);
            Execute(syntax.Format(table));
            foreach (string index in syntax.Format(table.Indexes))
                Execute(index);
        }
    }

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void BothMigrationSteps_CreateEveryPackageTable()
    {
        string[] tables = Query("SELECT name FROM sqlite_master WHERE type = 'table' ORDER BY name");

        Assert.Contains(ContentStudioPersistenceConstants.MappingTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiConnectionTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiCredentialTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiConsentTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiConnectionAuditTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiKeyRingCanaryTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiOAuthTransactionTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.JobTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.JobAuditTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.UsageTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.ProposalTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.ProposalItemTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.ApplyTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.ApplyItemTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BusinessProfileTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BusinessSiteAssignmentTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BusinessCultureOverrideTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BusinessAuditTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.KnowledgeSourceTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.KnowledgeItemTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.KnowledgeExtractionJobTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BizDiscoveryProposalTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BizDiscoveryItemTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BizDiscoveryApplyTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BizDiscoveryApplyItemTableName, tables);

        string[] indexes = Query("SELECT name FROM sqlite_master WHERE type = 'index'");
        Assert.Contains("IX_umbfyCSAiConnection_name", indexes);
        Assert.Contains("IX_umbfyCSBusinessProfile_name", indexes);
        Assert.Contains("IX_umbfyCSBusinessSiteAssignment_site", indexes);
        Assert.Contains("IX_umbfyCSBusinessCultureOverride_scope", indexes);
        Assert.Contains("IX_umbfyCSKnowledgeSource_scope", indexes);
        Assert.Contains("IX_umbfyCSKnowledgeItem_scope", indexes);
        Assert.Contains("IX_umbfyCSKnowledgeExtractionJob_idempotency", indexes);
        Assert.Contains("IX_umbfyCSKnowledgeExtractionJob_state_lease", indexes);
        Assert.Contains("IX_umbfyCSAiConsent_active", indexes);
        Assert.Contains("IX_umbfyCSAiCredential_connection", indexes);
        Assert.Contains("IX_umbfyCSJob_idempotency", indexes);
        Assert.Contains("IX_umbfyCSApply_idempotency", indexes);
        Assert.Contains("IX_umbfyCSApply_kind_scope", indexes);
        Assert.Contains("IX_umbfyCSJob_state_lease", indexes);
        Assert.Contains("IX_umbfyCSJob_expires", indexes);
        Assert.Contains("IX_umbfyCSProposal_job", indexes);
        Assert.Contains("IX_umbfyCSProposalItem_proposal", indexes);
    }

    [Fact]
    public void JobIdempotencyKeys_AreUnique_AndLeaseClaimIsRevisionGuarded()
    {
        Insert(Job("idem-a"));
        Assert.Throws<SqliteException>(() => Insert(Job("idem-a")));

        GenerationJobDto job = Job("idem-b");
        Insert(job);

        int stale = Execute(
            $"UPDATE {ContentStudioPersistenceConstants.JobTableName} SET state = 'Running', revision = 3 WHERE id = $id AND state = 'Queued' AND revision = 2",
            ("$id", Text(job.Id)));
        int current = Execute(
            $"UPDATE {ContentStudioPersistenceConstants.JobTableName} SET state = 'Running', leaseOwner = 'w1', revision = 2 WHERE id = $id AND state = 'Queued' AND revision = 1",
            ("$id", Text(job.Id)));

        Assert.Equal(0, stale);
        Assert.Equal(1, current);
    }

    [Fact]
    public void ConnectionNames_AreUniquePerSiteScope()
    {
        Insert(Connection("Primary", Guid.Empty));

        Assert.Throws<SqliteException>(() => Insert(Connection("Primary", Guid.Empty)));
        Insert(Connection("Primary", Guid.NewGuid()));
    }

    [Fact]
    public void Credentials_RequireAnExistingConnection_AndAreOnePerConnection()
    {
        AiConnectionDto connection = Connection("Primary", Guid.Empty);
        Insert(connection);

        Assert.Throws<SqliteException>(() => Insert(Credential(Guid.NewGuid())));
        Insert(Credential(connection.Id));
        Assert.Throws<SqliteException>(() => Insert(Credential(connection.Id)));
    }

    [Fact]
    public void OnlyOneActiveConsent_PerConnectionAndSite_AndRevokingFreesTheSlot()
    {
        AiConnectionDto connection = Connection("Primary", Guid.Empty);
        Insert(connection);
        Guid site = Guid.NewGuid();
        AiConsentDto first = Consent(connection.Id, site);
        Insert(first);

        Assert.Throws<SqliteException>(() => Insert(Consent(connection.Id, site)));
        Insert(Consent(connection.Id, Guid.Empty));

        // Same statement shape as NPocoAiConnectionStore.RevokeConsentAsync.
        int revoked = Execute(
            $"UPDATE {ContentStudioPersistenceConstants.AiConsentTableName} SET revoked = 1, activeSlot = id, revision = revision + 1 "
            + "WHERE id = $id AND revision = 1 AND activeSlot = $active",
            ("$id", Text(first.Id)),
            ("$active", Text(ContentStudioPersistenceConstants.ActiveConsentSlot)));
        Assert.Equal(1, revoked);

        Insert(Consent(connection.Id, site));
        Assert.Equal(
            "2",
            Query($"SELECT COUNT(*) FROM {ContentStudioPersistenceConstants.AiConsentTableName} WHERE siteRootKey = '{Text(site)}'")[0]);
    }

    [Fact]
    public void RevisionGuardedUpdates_AffectNoRowsWhenStale()
    {
        AiConnectionDto connection = Connection("Primary", Guid.Empty);
        Insert(connection);

        int stale = Execute(
            $"UPDATE {ContentStudioPersistenceConstants.AiConnectionTableName} SET displayName = 'x', revision = 3 WHERE id = $id AND revision = 2",
            ("$id", Text(connection.Id)));
        int current = Execute(
            $"UPDATE {ContentStudioPersistenceConstants.AiConnectionTableName} SET displayName = 'x', revision = 2 WHERE id = $id AND revision = 1",
            ("$id", Text(connection.Id)));

        Assert.Equal(0, stale);
        Assert.Equal(1, current);
    }

    /// <summary>
    /// Proves M3.10.2 scoped inventory filters (site + culture before pagination) against real SQLite DDL.
    /// SQL Server remains an outstanding infrastructure gate when unavailable.
    /// </summary>
    [Fact]
    public void KnowledgeInventory_ScopesSiteAndCultureBeforePagination_OnSqlite()
    {
        Guid profileId = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
        Guid sourceId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");
        Guid siteA = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        Guid siteB = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd");
        Guid contentKey = Guid.Parse("eeeeeeee-eeee-eeee-eeee-eeeeeeeeeeee");
        Guid typeKey = Guid.Parse("ffffffff-ffff-ffff-ffff-ffffffffffff");
        Guid actor = Guid.Parse("11111111-1111-1111-1111-111111111111");

        Insert(new BusinessProfileDto
        {
            Id = profileId,
            DisplayName = "Shared profile",
            Status = "Active",
            BusinessDocumentJson = "{}",
            BrandDocumentJson = "{}",
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = actor,
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = actor,
        });
        Insert(new KnowledgeSourceDto
        {
            Id = sourceId,
            ProfileId = profileId,
            SourceKind = "ContentNode",
            ContentKey = contentKey,
            SiteRootKey = siteA,
            Culture = "",
            DisplayLabel = "Home",
            Status = "Ready",
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            CreatedBy = actor,
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = actor,
        });

        void Seed(Guid site, string culture, string alias)
        {
            Insert(new KnowledgeItemDto
            {
                Id = Guid.NewGuid(),
                ProfileId = profileId,
                SourceId = sourceId,
                SiteRootKey = site,
                ContentKey = contentKey,
                ContentTypeKey = typeKey,
                PropertyAlias = alias,
                BlockElementKey = Guid.Empty,
                Culture = culture,
                SemanticRole = "",
                ExtractedText = alias,
                SourceRevision = "1",
                ExtractedUtc = DateTime.UtcNow,
                ContentFingerprint = alias,
                ExtractionStatus = "Extracted",
                Revision = 1,
                CreatedUtc = DateTime.UtcNow,
                CreatedBy = actor,
                UpdatedUtc = DateTime.UtcNow,
                UpdatedBy = actor,
            });
        }

        for (int i = 0; i < 40; i++)
            Seed(siteA, "en-US", $"a-en-{i}");
        for (int i = 0; i < 20; i++)
            Seed(siteA, "ar-SA", $"a-ar-{i}");
        for (int i = 0; i < 15; i++)
            Seed(siteB, "en-US", $"b-en-{i}");
        for (int i = 0; i < 5; i++)
            Seed(siteA, "", $"a-shared-{i}");

        string table = ContentStudioPersistenceConstants.KnowledgeItemTableName;
        // Same WHERE shape as NPocoKnowledgeExtractionStore.ListItemsAsync when cultureScoped + siteRootKey set.
        string where =
            $"profileId = '{Text(profileId)}' AND sourceId IN ('{Text(sourceId)}') "
            + $"AND siteRootKey = '{Text(siteA)}' AND (culture = 'en-US' OR culture IS NULL OR culture = '')";

        Assert.Equal("45", Query($"SELECT COUNT(*) FROM {table} WHERE {where}")[0]);
        Assert.Equal(
            "25",
            Query($"SELECT COUNT(*) FROM (SELECT * FROM {table} WHERE {where} ORDER BY extractedUtc DESC LIMIT 25 OFFSET 0)")[0]);
        Assert.Equal("80", Query($"SELECT COUNT(*) FROM {table} WHERE profileId = '{Text(profileId)}'")[0]);
    }

    private static AiConnectionDto Connection(string name, Guid site) =>
        new()
        {
            Id = Guid.NewGuid(),
            SiteScopeKey = site,
            ProviderId = "umbfy.test.fake",
            DisplayName = name,
            Enabled = true,
            EndpointHost = "api.provider.example",
            EndpointBaseUrl = "https://api.provider.example/v1",
            ModelId = "model-a",
            AuthenticationMode = "ApiKeyHeader",
            SettingsJson = "{}",
            ProviderIdentityFingerprint = "fp",
            Status = "Available",
            Revision = 1,
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
        };

    private static AiCredentialDto Credential(Guid connectionId) =>
        new()
        {
            Id = Guid.NewGuid(),
            ConnectionId = connectionId,
            ProtectedPayload = "ciphertext",
            ProtectionPurpose = "purpose",
            KeyRingFingerprint = "0123456789abcdef",
            MaterialKind = "ApiKeyHeader",
            CreatedUtc = DateTime.UtcNow,
            RotatedUtc = DateTime.UtcNow,
            Revision = 1,
        };

    private static AiConsentDto Consent(Guid connectionId, Guid site) =>
        new()
        {
            Id = Guid.NewGuid(),
            ConnectionId = connectionId,
            SiteRootKey = site,
            ActiveSlot = ContentStudioPersistenceConstants.ActiveConsentSlot,
            ProviderDestinationHost = "api.provider.example",
            DataCategoriesJson = "[]",
            PolicyVersion = "content-studio-transmission-consent-v1",
            AcknowledgedUtc = DateTime.UtcNow,
            Revision = 1,
        };

    private static GenerationJobDto Job(string idempotencyKey) =>
        new()
        {
            Id = Guid.NewGuid(),
            State = "Queued",
            Revision = 1,
            SiteRootKey = Guid.NewGuid(),
            ContentKey = Guid.NewGuid(),
            Culture = string.Empty,
            Segment = string.Empty,
            ScopeKind = "Improve",
            JobType = "generate-fields",
            RequestedRolesJson = "[]",
            RequestedByPrincipalKey = Guid.NewGuid(),
            PermissionSnapshotHash = "hash",
            ProviderConnectionId = Guid.NewGuid(),
            ProviderId = "umbfy.test.fake",
            ModelId = "fake-1",
            PromptTemplateVersion = "m3.3-fake-v1",
            ContentVersionId = "v1",
            SchemaFingerprint = "fp",
            MappingRevision = 1,
            IdempotencyKey = idempotencyKey,
            AttemptCount = 0,
            MaxAttempts = 3,
            LeaseOwner = string.Empty,
            LeaseExpiresUtc = ContentStudioPersistenceConstants.NoLeaseExpiresUtc,
            CancelRequestedBy = Guid.Empty,
            EstimatedTokens = 10,
            UsageEstimated = true,
            CorrelationId = Guid.NewGuid(),
            CreatedUtc = DateTime.UtcNow,
            UpdatedUtc = DateTime.UtcNow,
            ExpiresUtc = DateTime.UtcNow.AddDays(30),
        };

    private void Insert<T>(T dto)
    {
        string table = typeof(T).GetCustomAttribute<TableNameAttribute>()!.Value;
        (string Column, object? Value)[] columns = typeof(T).GetProperties()
            .Select(p => (Column: p.GetCustomAttribute<ColumnAttribute>()?.Name, Value: p.GetValue(dto)))
            .Where(c => c.Column is not null)
            .Select(c => (c.Column!, c.Value))
            .ToArray();

        using SqliteCommand command = _connection.CreateCommand();
        command.CommandText = $"INSERT INTO {table} ({string.Join(", ", columns.Select(c => c.Column))}) "
            + $"VALUES ({string.Join(", ", columns.Select((_, i) => $"$p{i}"))})";
        for (int i = 0; i < columns.Length; i++)
            command.Parameters.AddWithValue($"$p{i}", ToDb(columns[i].Value));
        command.ExecuteNonQuery();
    }

    private int Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using SqliteCommand command = _connection.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return command.ExecuteNonQuery();
    }

    private string[] Query(string sql)
    {
        using SqliteCommand command = _connection.CreateCommand();
        command.CommandText = sql;
        using SqliteDataReader reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
            values.Add(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)!);
        return values.ToArray();
    }

    private static string Text(Guid value) => value.ToString("D");

    private static object ToDb(object? value) => value switch
    {
        null => DBNull.Value,
        Guid guid => Text(guid),
        bool flag => flag ? 1 : 0,
        DateTime utc => utc.ToString("O", CultureInfo.InvariantCulture),
        _ => value,
    };
}
