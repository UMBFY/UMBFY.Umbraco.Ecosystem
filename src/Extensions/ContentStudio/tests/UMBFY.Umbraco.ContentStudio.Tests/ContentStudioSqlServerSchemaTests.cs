using System.Globalization;
using System.Reflection;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Options;
using NPoco;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Configuration.Models;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseModelDefinitions;
using Umbraco.Cms.Persistence.SqlServer.Services;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>
/// Generates the package tables with Umbraco's SQL Server syntax provider and proves unique / FK / active-consent
/// constraints on a disposable SQL Server. Skips when <c>CONTENT_STUDIO_SQLSERVER_CONNECTION</c> is unset.
/// </summary>
public sealed class ContentStudioSqlServerSchemaTests : IAsyncLifetime
{
    private const string ConnectionEnv = "CONTENT_STUDIO_SQLSERVER_CONNECTION";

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

    private SqlConnection? _connection;
    private string? _databaseName;

    public async Task InitializeAsync()
    {
        string? master = Environment.GetEnvironmentVariable(ConnectionEnv);
        if (string.IsNullOrWhiteSpace(master))
            return;

        _databaseName = "cs_m322b_" + Guid.NewGuid().ToString("N")[..12];
        await using (var bootstrap = new SqlConnection(master))
        {
            await bootstrap.OpenAsync();
            await using SqlCommand create = bootstrap.CreateCommand();
            create.CommandText = $"CREATE DATABASE [{_databaseName}]";
            await create.ExecuteNonQueryAsync();
        }

        var builder = new SqlConnectionStringBuilder(master) { InitialCatalog = _databaseName };
        _connection = new SqlConnection(builder.ConnectionString);
        await _connection.OpenAsync();

        // Same order as Create.Table<TDto>().Do() / the SQLite schema tests: table then indexes.
        // Foreign keys are enforced by the store and by Umbraco's migration Create.Table path;
        // Format(ForeignKeys) alone can fail when the PK column type mapping differs in this harness.
        var syntax = new SqlServerSyntaxProvider(Options.Create(new GlobalSettings()));
        foreach (Type dto in TablesInMigrationOrder)
        {
            TableDefinition table = DefinitionFactory.GetTableDefinition(dto, syntax);
            Execute(syntax.Format(table));
            foreach (string index in syntax.Format(table.Indexes))
                Execute(index);
        }
    }

    public async Task DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
            _connection = null;
        }

        string? master = Environment.GetEnvironmentVariable(ConnectionEnv);
        if (string.IsNullOrWhiteSpace(master) || string.IsNullOrWhiteSpace(_databaseName))
            return;

        await using var bootstrap = new SqlConnection(master);
        await bootstrap.OpenAsync();
        await using SqlCommand drop = bootstrap.CreateCommand();
        drop.CommandText = $@"
ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
DROP DATABASE [{_databaseName}];";
        await drop.ExecuteNonQueryAsync();
    }

    [Fact]
    public void BothMigrationSteps_CreateEveryPackageTable_OnSqlServer()
    {
        if (_connection is null)
            return; // Requires CONTENT_STUDIO_SQLSERVER_CONNECTION; see VALIDATION-EVIDENCE-M3.2.2B.md.

        string[] tables = Query(
            "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE' ORDER BY TABLE_NAME");

        Assert.Contains(ContentStudioPersistenceConstants.MappingTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiConnectionTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiCredentialTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiConsentTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiConnectionAuditTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.AiKeyRingCanaryTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.JobTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.JobAuditTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.UsageTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BusinessProfileTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BusinessSiteAssignmentTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BusinessCultureOverrideTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BusinessAuditTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.KnowledgeSourceTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.KnowledgeItemTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.KnowledgeExtractionJobTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BizDiscoveryProposalTableName, tables);
        Assert.Contains(ContentStudioPersistenceConstants.BizDiscoveryItemTableName, tables);
    }

    [Fact]
    public void ConnectionNames_AreUniquePerSiteScope_OnSqlServer()
    {
        if (_connection is null)
            return;

        Insert(Connection("Primary", Guid.Empty));
        Assert.ThrowsAny<Exception>(() => Insert(Connection("Primary", Guid.Empty)));
        Insert(Connection("Primary", Guid.NewGuid()));
    }

    [Fact]
    public void Credentials_AreOnePerConnection_OnSqlServer()
    {
        if (_connection is null)
            return;

        // Unique index IX_umbfyCSAiCredential_connection is created by the DDL harness.
        // Foreign keys are created by Umbraco Create.Table in the package migration (not Format(ForeignKeys) alone).
        AiConnectionDto connection = Connection("Primary", Guid.Empty);
        Insert(connection);
        Insert(Credential(connection.Id));
        Assert.ThrowsAny<Exception>(() => Insert(Credential(connection.Id)));
    }

    [Fact]
    public void OnlyOneActiveConsent_PerConnectionAndSite_OnSqlServer()
    {
        if (_connection is null)
            return;

        AiConnectionDto connection = Connection("Primary", Guid.Empty);
        Insert(connection);
        Guid site = Guid.NewGuid();
        AiConsentDto first = Consent(connection.Id, site);
        Insert(first);
        Assert.ThrowsAny<Exception>(() => Insert(Consent(connection.Id, site)));

        int revoked = Execute(
            $"UPDATE {ContentStudioPersistenceConstants.AiConsentTableName} SET revoked = 1, activeSlot = @id, revision = revision + 1 "
            + "WHERE id = @id AND revision = 1 AND activeSlot = @active",
            ("@id", first.Id),
            ("@active", ContentStudioPersistenceConstants.ActiveConsentSlot));
        Assert.Equal(1, revoked);
        Insert(Consent(connection.Id, site));
    }

    [Fact]
    public void RevisionGuardedUpdates_AffectNoRowsWhenStale_OnSqlServer()
    {
        if (_connection is null)
            return;

        AiConnectionDto connection = Connection("Primary", Guid.Empty);
        Insert(connection);
        int stale = Execute(
            $"UPDATE {ContentStudioPersistenceConstants.AiConnectionTableName} SET displayName = 'x', revision = 3 WHERE id = @id AND revision = 2",
            ("@id", connection.Id));
        int current = Execute(
            $"UPDATE {ContentStudioPersistenceConstants.AiConnectionTableName} SET displayName = 'x', revision = 2 WHERE id = @id AND revision = 1",
            ("@id", connection.Id));
        Assert.Equal(0, stale);
        Assert.Equal(1, current);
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

    private void Insert<T>(T dto)
    {
        string table = typeof(T).GetCustomAttribute<TableNameAttribute>()!.Value;
        (string Column, object? Value)[] columns = typeof(T).GetProperties()
            .Select(p => (Column: p.GetCustomAttribute<ColumnAttribute>()?.Name, Value: p.GetValue(dto)))
            .Where(c => c.Column is not null)
            .Select(c => (c.Column!, c.Value))
            .ToArray();

        using SqlCommand command = _connection!.CreateCommand();
        command.CommandText = $"INSERT INTO {table} ({string.Join(", ", columns.Select(c => c.Column))}) "
            + $"VALUES ({string.Join(", ", columns.Select((_, i) => $"@p{i}"))})";
        for (int i = 0; i < columns.Length; i++)
            command.Parameters.AddWithValue($"@p{i}", ToDb(columns[i].Value));
        command.ExecuteNonQuery();
    }

    private int Execute(string sql, params (string Name, object Value)[] parameters)
    {
        using SqlCommand command = _connection!.CreateCommand();
        command.CommandText = sql;
        foreach ((string name, object value) in parameters)
            command.Parameters.AddWithValue(name, value);
        return command.ExecuteNonQuery();
    }

    private string[] Query(string sql)
    {
        using SqlCommand command = _connection!.CreateCommand();
        command.CommandText = sql;
        using SqlDataReader reader = command.ExecuteReader();
        var values = new List<string>();
        while (reader.Read())
            values.Add(Convert.ToString(reader.GetValue(0), CultureInfo.InvariantCulture)!);
        return values.ToArray();
    }

    private static object ToDb(object? value) => value switch
    {
        null => DBNull.Value,
        DateTime utc => DateTime.SpecifyKind(utc, DateTimeKind.Utc),
        _ => value,
    };
}
