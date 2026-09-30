using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.EnvironmentManager.Persistence;

public sealed class EnvironmentManagerPackageMigrationPlan : PackageMigrationPlan
{
    public EnvironmentManagerPackageMigrationPlan()
        : base(EnvironmentManagerConstants.PackageId, EnvironmentManagerConstants.PackageTitle, "Environment Manager Registry")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateEnvironmentManagerTables>("environment-manager-registry-v1")
            .To<AddEnvironmentConnectionState>("environment-manager-connectivity-v2");
    }
}

/// <summary>ENV-00 baseline table. Kept as a frozen shape for deterministic upgrades.</summary>
public sealed class CreateEnvironmentManagerTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.EnvironmentsTableName))
        {
            Create.Table<EnvironmentDtoV1>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-01: connection metadata columns + protected credentials table.</summary>
public sealed class AddEnvironmentConnectionState : AsyncMigrationBase
{
    public AddEnvironmentConnectionState(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string table = EnvironmentManagerConstants.EnvironmentsTableName;

        AddIntColumn(table, "authenticationType", defaultValue: 0);
        AddNullableStringColumn(table, "credentialReference", 128);
        AddNullableStringColumn(table, "expectedRemoteIdentity", 128);
        AddNullableStringColumn(table, "verifiedRemoteIdentity", 128);
        AddIntColumn(table, "connectionStatus", defaultValue: 1); // NotConfigured
        AddNullableDateColumn(table, "lastCheckedUtc");
        AddNullableDateColumn(table, "lastSuccessfulConnectionUtc");
        AddNullableStringColumn(table, "detectedUmbracoVersion", 64);
        AddNullableStringColumn(table, "detectedPackageVersion", 64);
        AddNullableIntColumn(table, "detectedProtocolVersion");
        AddNullableIntColumn(table, "lastHealthState");
        AddNullableStringColumn(table, "lastStatusDetail", 1000);
        AddNullableStringColumn(table, "discoveredCapabilities", 2000);

        if (!TableExists(EnvironmentManagerConstants.CredentialsTableName))
        {
            Create.Table<CredentialDto>().Do();
        }

        return Task.CompletedTask;
    }

    private void AddIntColumn(string table, string column, int defaultValue)
    {
        if (ColumnExists(table, column))
        {
            return;
        }

        Alter.Table(table).AddColumn(column).AsInt32().NotNullable().WithDefaultValue(defaultValue).Do();
    }

    private void AddNullableIntColumn(string table, string column)
    {
        if (ColumnExists(table, column))
        {
            return;
        }

        Alter.Table(table).AddColumn(column).AsInt32().Nullable().Do();
    }

    private void AddNullableDateColumn(string table, string column)
    {
        if (ColumnExists(table, column))
        {
            return;
        }

        Alter.Table(table).AddColumn(column).AsDateTime().Nullable().Do();
    }

    private void AddNullableStringColumn(string table, string column, int length)
    {
        if (ColumnExists(table, column))
        {
            return;
        }

        Alter.Table(table).AddColumn(column).AsString(length).Nullable().Do();
    }
}

/// <summary>Frozen ENV-00 table shape used only by migration v1.</summary>
[NPoco.TableName(EnvironmentManagerConstants.EnvironmentsTableName)]
[NPoco.PrimaryKey("id", AutoIncrement = false)]
[NPoco.ExplicitColumns]
public sealed class EnvironmentDtoV1
{
    [NPoco.Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerEnvironments")]
    public Guid Id { get; set; }

    [NPoco.Column("name")]
    [Length(255)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyEnvironmentManagerEnvironments_name", ForColumns = "name")]
    public string Name { get; set; } = string.Empty;

    [NPoco.Column("environmentType")]
    public int EnvironmentType { get; set; }

    [NPoco.Column("endpointUrl")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? EndpointUrl { get; set; }

    [NPoco.Column("isEnabled")]
    public bool IsEnabled { get; set; }

    [NPoco.Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [NPoco.Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [NPoco.Column("createdBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? CreatedBy { get; set; }

    [NPoco.Column("updatedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? UpdatedBy { get; set; }
}
