using NPoco;
using Umbraco.Cms.Core.Packaging;
using Umbraco.Cms.Infrastructure.Migrations;
using Umbraco.Cms.Infrastructure.Persistence.DatabaseAnnotations;

namespace UMBFY.Umbraco.SiteTransfer.Persistence;

public sealed class SiteTransferPackageMigrationPlan : PackageMigrationPlan
{
    // The plan name and the state names below are stored in the database. They keep the former package name.
    public SiteTransferPackageMigrationPlan()
        : base(SiteTransferConstants.PackageId, SiteTransferConstants.PackageTitle, "Environment Manager Registry")
    {
    }

    protected override void DefinePlan()
    {
        From(string.Empty)
            .To<CreateSiteTransferTables>("environment-manager-registry-v1")
            .To<AddEnvironmentConnectionState>("environment-manager-connectivity-v2")
            .To<CreateSiteTransferSnapshotTables>("environment-manager-snapshots-v3")
            .To<CreateSiteTransferComparisonTables>("environment-manager-comparisons-v4")
            .To<CreateSiteTransferDriftTables>("environment-manager-drift-v5")
            .To<CreateSiteTransferDependencyTables>("environment-manager-dependencies-v6")
            .To<CreateSiteTransferImpactTables>("environment-manager-impact-v7")
            .To<CreateSiteTransferPromotionPlanTables>("environment-manager-promotion-planning-v8")
            .To<CreateSiteTransferApprovalTables>("environment-manager-approval-governance-v9")
            .To<CreateSiteTransferDeploymentTables>("environment-manager-controlled-promotion-v10")
            .To<CreateSiteTransferVerificationTables>("environment-manager-verification-v11")
            .To<CreateSiteTransferRecoveryTables>("environment-manager-recovery-v12")
            .To<CreateSiteTransferDashboardTables>("environment-manager-dashboard-v13")
            .To<CreateSiteTransferClusterTables>("environment-manager-cluster-v14")
            .To<CreateSiteTransferLocalSettingsTable>("environment-manager-local-settings-v15")
            .To<AddSnapshotContentScope>("environment-manager-content-scope-v16");
    }
}

/// <summary>Snapshots can hold content and media besides the schema.</summary>
public sealed class AddSnapshotContentScope(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        // A new install already has the column: the table is created from the current model.
        if (!ColumnExists(SiteTransferConstants.SnapshotsTableName, "contentScope"))
        {
            AddColumn<SnapshotDto>(SiteTransferConstants.SnapshotsTableName, "contentScope");
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-15: backoffice-owned local settings so configuration no longer requires appsettings edits.</summary>
public sealed class CreateSiteTransferLocalSettingsTable : AsyncMigrationBase
{
    public CreateSiteTransferLocalSettingsTable(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.LocalSettingsTableName))
        {
            Create.Table<LocalSettingsDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-13: cluster node heartbeats + fencing columns on deployment locks.</summary>
public sealed class CreateSiteTransferClusterTables : AsyncMigrationBase
{
    public CreateSiteTransferClusterTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.ClusterNodesTableName))
        {
            Create.Table<ClusterNodeDto>().Do();
        }

        string locks = SiteTransferConstants.DeploymentLocksTableName;
        AddIntegerColumn(locks, "fencingToken", defaultValue: 1, nullable: false);
        AddStringColumn(locks, "coordinatorNodeIdentity", 128, nullable: true);
        AddDateColumn(locks, "lastRenewedUtc", nullable: true);

        return Task.CompletedTask;
    }

    private void AddIntegerColumn(string table, string column, int? defaultValue, bool nullable)
    {
        if (!TableExists(table) || ColumnExists(table, column))
        {
            return;
        }

        bool sqlite = Database.DatabaseType == DatabaseType.SQLite;
        string type = sqlite ? "INTEGER" : "BIGINT";
        string nullSql = nullable ? "NULL" : "NOT NULL";
        string defaultSql = defaultValue is null ? string.Empty : $" DEFAULT {defaultValue.Value}";
        string add = sqlite ? "ADD COLUMN" : "ADD";
        Database.Execute($"ALTER TABLE {Quote(table)} {add} {Quote(column)} {type} {nullSql}{defaultSql}");
    }

    private void AddStringColumn(string table, string column, int length, bool nullable)
    {
        if (!TableExists(table) || ColumnExists(table, column))
        {
            return;
        }

        bool sqlite = Database.DatabaseType == DatabaseType.SQLite;
        string type = sqlite ? "TEXT" : $"NVARCHAR({length})";
        string nullSql = nullable ? "NULL" : "NOT NULL";
        string add = sqlite ? "ADD COLUMN" : "ADD";
        Database.Execute($"ALTER TABLE {Quote(table)} {add} {Quote(column)} {type} {nullSql}");
    }

    private void AddDateColumn(string table, string column, bool nullable)
    {
        if (!TableExists(table) || ColumnExists(table, column))
        {
            return;
        }

        bool sqlite = Database.DatabaseType == DatabaseType.SQLite;
        string type = sqlite ? "TEXT" : "DATETIME";
        string nullSql = nullable ? "NULL" : "NOT NULL";
        string add = sqlite ? "ADD COLUMN" : "ADD";
        Database.Execute($"ALTER TABLE {Quote(table)} {add} {Quote(column)} {type} {nullSql}");
    }

    private string Quote(string identifier) =>
        Database.DatabaseType == DatabaseType.SQLite
            ? $"\"{identifier}\""
            : $"[{identifier}]";
}

/// <summary>ENV-12: promotion routes, credential audits, and setup progress.</summary>
public sealed class CreateSiteTransferDashboardTables : AsyncMigrationBase
{
    public CreateSiteTransferDashboardTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.PromotionRoutesTableName))
        {
            Create.Table<PromotionRouteDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.CredentialAuditsTableName))
        {
            Create.Table<CredentialAuditDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.SetupStateTableName))
        {
            Create.Table<SetupStateDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-11: recovery assessments, plans, executions, and approvals.</summary>
public sealed class CreateSiteTransferRecoveryTables : AsyncMigrationBase
{
    public CreateSiteTransferRecoveryTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.RecoveryAssessmentsTableName))
        {
            Create.Table<RecoveryAssessmentDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.RecoveryPlansTableName))
        {
            Create.Table<RecoveryPlanDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.RecoveryExecutionsTableName))
        {
            Create.Table<RecoveryExecutionDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.RecoveryApprovalsTableName))
        {
            Create.Table<RecoveryApprovalDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-10: immutable post-promotion verification evidence.</summary>
public sealed class CreateSiteTransferVerificationTables : AsyncMigrationBase
{
    public CreateSiteTransferVerificationTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.VerificationsTableName))
        {
            Create.Table<VerificationDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-09: deployments, locks, and remote execution receipts.</summary>
public sealed class CreateSiteTransferDeploymentTables : AsyncMigrationBase
{
    public CreateSiteTransferDeploymentTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.DeploymentsTableName))
        {
            Create.Table<DeploymentDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.DeploymentLocksTableName))
        {
            Create.Table<DeploymentLockDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.RemoteExecutionReceiptsTableName))
        {
            Create.Table<RemoteExecutionReceiptDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-07: persisted promotion plans + immutable step payload.</summary>
public sealed class CreateSiteTransferPromotionPlanTables : AsyncMigrationBase
{
    public CreateSiteTransferPromotionPlanTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.PromotionPlansTableName))
        {
            Create.Table<PromotionPlanDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-08: persisted approval requests + decision/event payload.</summary>
public sealed class CreateSiteTransferApprovalTables : AsyncMigrationBase
{
    public CreateSiteTransferApprovalTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.ApprovalRequestsTableName))
        {
            Create.Table<ApprovalRequestDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-00 baseline table. Kept as a frozen shape for deterministic upgrades.</summary>
public sealed class CreateSiteTransferTables : AsyncMigrationBase
{
    public CreateSiteTransferTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.EnvironmentsTableName))
        {
            Create.Table<EnvironmentDtoV1>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>
/// ENV-01: connection metadata columns + protected credentials table.
/// Uses dialect-safe ADD COLUMN SQL because Umbraco's Alter.Table fluent API is unsupported on SQLite.
/// </summary>
public sealed class AddEnvironmentConnectionState : AsyncMigrationBase
{
    public AddEnvironmentConnectionState(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        string table = SiteTransferConstants.EnvironmentsTableName;

        AddIntegerColumn(table, "authenticationType", defaultValue: 0, nullable: false);
        AddStringColumn(table, "credentialReference", 128, nullable: true);
        AddStringColumn(table, "expectedRemoteIdentity", 128, nullable: true);
        AddStringColumn(table, "verifiedRemoteIdentity", 128, nullable: true);
        AddIntegerColumn(table, "connectionStatus", defaultValue: 1, nullable: false); // NotConfigured
        AddDateColumn(table, "lastCheckedUtc", nullable: true);
        AddDateColumn(table, "lastSuccessfulConnectionUtc", nullable: true);
        AddStringColumn(table, "detectedUmbracoVersion", 64, nullable: true);
        AddStringColumn(table, "detectedPackageVersion", 64, nullable: true);
        AddIntegerColumn(table, "detectedProtocolVersion", defaultValue: null, nullable: true);
        AddIntegerColumn(table, "lastHealthState", defaultValue: null, nullable: true);
        AddStringColumn(table, "lastStatusDetail", 1000, nullable: true);
        AddStringColumn(table, "discoveredCapabilities", 2000, nullable: true);

        if (!TableExists(SiteTransferConstants.CredentialsTableName))
        {
            Create.Table<CredentialDto>().Do();
        }

        return Task.CompletedTask;
    }

    private void AddIntegerColumn(string table, string column, int? defaultValue, bool nullable)
    {
        if (ColumnExists(table, column))
        {
            return;
        }

        bool sqlite = Database.DatabaseType == DatabaseType.SQLite;
        string type = sqlite ? "INTEGER" : "INT";
        string nullSql = nullable ? "NULL" : "NOT NULL";
        string defaultSql = defaultValue is null ? string.Empty : $" DEFAULT {defaultValue.Value}";
        // SQLite requires ADD COLUMN; SQL Server rejects the COLUMN keyword.
        string add = sqlite ? "ADD COLUMN" : "ADD";
        Database.Execute($"ALTER TABLE {Quote(table)} {add} {Quote(column)} {type} {nullSql}{defaultSql}");
    }

    private void AddStringColumn(string table, string column, int length, bool nullable)
    {
        if (ColumnExists(table, column))
        {
            return;
        }

        bool sqlite = Database.DatabaseType == DatabaseType.SQLite;
        string type = sqlite ? "TEXT" : $"NVARCHAR({length})";
        string nullSql = nullable ? "NULL" : "NOT NULL";
        string add = sqlite ? "ADD COLUMN" : "ADD";
        Database.Execute($"ALTER TABLE {Quote(table)} {add} {Quote(column)} {type} {nullSql}");
    }

    private void AddDateColumn(string table, string column, bool nullable)
    {
        if (ColumnExists(table, column))
        {
            return;
        }

        bool sqlite = Database.DatabaseType == DatabaseType.SQLite;
        string type = sqlite ? "TEXT" : "DATETIME";
        string nullSql = nullable ? "NULL" : "NOT NULL";
        string add = sqlite ? "ADD COLUMN" : "ADD";
        Database.Execute($"ALTER TABLE {Quote(table)} {add} {Quote(column)} {type} {nullSql}");
    }

    private string Quote(string identifier) =>
        Database.DatabaseType == DatabaseType.SQLite
            ? $"\"{identifier}\""
            : $"[{identifier}]";
}

/// <summary>ENV-02: snapshot metadata + items tables for historical deterministic snapshots.</summary>
public sealed class CreateSiteTransferSnapshotTables : AsyncMigrationBase
{
    public CreateSiteTransferSnapshotTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.SnapshotsTableName))
        {
            Create.Table<SnapshotDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.SnapshotItemsTableName))
        {
            Create.Table<SnapshotItemDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-03: comparison metadata + difference rows.</summary>
public sealed class CreateSiteTransferComparisonTables : AsyncMigrationBase
{
    public CreateSiteTransferComparisonTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.ComparisonsTableName))
        {
            Create.Table<ComparisonDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.ComparisonDifferencesTableName))
        {
            Create.Table<ComparisonDifferenceDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-04: baselines, drift checks, findings, and events.</summary>
public sealed class CreateSiteTransferDriftTables : AsyncMigrationBase
{
    public CreateSiteTransferDriftTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.BaselinesTableName))
        {
            Create.Table<BaselineDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.BaselineHistoryTableName))
        {
            Create.Table<BaselineHistoryDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.DriftChecksTableName))
        {
            Create.Table<DriftCheckDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.DriftFindingsTableName))
        {
            Create.Table<DriftFindingDto>().Do();
        }

        if (!TableExists(SiteTransferConstants.DriftEventsTableName))
        {
            Create.Table<DriftEventDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-05: persisted dependency analysis summaries + graph payload.</summary>
public sealed class CreateSiteTransferDependencyTables : AsyncMigrationBase
{
    public CreateSiteTransferDependencyTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.DependencyAnalysesTableName))
        {
            Create.Table<DependencyAnalysisDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-06: persisted impact analyses + finding payload.</summary>
public sealed class CreateSiteTransferImpactTables : AsyncMigrationBase
{
    public CreateSiteTransferImpactTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(SiteTransferConstants.ImpactAnalysesTableName))
        {
            Create.Table<ImpactAnalysisDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>Frozen ENV-00 table shape used only by migration v1.</summary>
[TableName(SiteTransferConstants.EnvironmentsTableName)]
[PrimaryKey("id", AutoIncrement = false)]
[ExplicitColumns]
public sealed class EnvironmentDtoV1
{
    [Column("id")]
    [PrimaryKeyColumn(AutoIncrement = false, Name = "PK_umbfyEnvironmentManagerEnvironments")]
    public Guid Id { get; set; }

    [Column("name")]
    [Length(255)]
    [Index(IndexTypes.UniqueNonClustered, Name = "IX_umbfyEnvironmentManagerEnvironments_name", ForColumns = "name")]
    public string Name { get; set; } = string.Empty;

    [Column("environmentType")]
    public int EnvironmentType { get; set; }

    [Column("endpointUrl")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(2000)]
    public string? EndpointUrl { get; set; }

    [Column("isEnabled")]
    public bool IsEnabled { get; set; }

    [Column("createdUtc")]
    public DateTime CreatedUtc { get; set; }

    [Column("updatedUtc")]
    public DateTime UpdatedUtc { get; set; }

    [Column("createdBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? CreatedBy { get; set; }

    [Column("updatedBy")]
    [NullSetting(NullSetting = NullSettings.Null)]
    [Length(255)]
    public string? UpdatedBy { get; set; }
}
