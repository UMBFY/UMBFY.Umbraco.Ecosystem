using NPoco;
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
            .To<AddEnvironmentConnectionState>("environment-manager-connectivity-v2")
            .To<CreateEnvironmentManagerSnapshotTables>("environment-manager-snapshots-v3")
            .To<CreateEnvironmentManagerComparisonTables>("environment-manager-comparisons-v4")
            .To<CreateEnvironmentManagerDriftTables>("environment-manager-drift-v5")
            .To<CreateEnvironmentManagerDependencyTables>("environment-manager-dependencies-v6")
            .To<CreateEnvironmentManagerImpactTables>("environment-manager-impact-v7")
            .To<CreateEnvironmentManagerPromotionPlanTables>("environment-manager-promotion-planning-v8")
            .To<CreateEnvironmentManagerApprovalTables>("environment-manager-approval-governance-v9")
            .To<CreateEnvironmentManagerDeploymentTables>("environment-manager-controlled-promotion-v10")
            .To<CreateEnvironmentManagerVerificationTables>("environment-manager-verification-v11")
            .To<CreateEnvironmentManagerRecoveryTables>("environment-manager-recovery-v12")
            .To<CreateEnvironmentManagerDashboardTables>("environment-manager-dashboard-v13")
            .To<CreateEnvironmentManagerClusterTables>("environment-manager-cluster-v14")
            .To<CreateEnvironmentManagerLocalSettingsTable>("environment-manager-local-settings-v15")
            .To<AddSnapshotContentScope>("environment-manager-content-scope-v16");
    }
}

/// <summary>Snapshots can hold content and media besides the schema.</summary>
public sealed class AddSnapshotContentScope(IMigrationContext context) : AsyncMigrationBase(context)
{
    protected override Task MigrateAsync()
    {
        // A new install already has the column: the table is created from the current model.
        if (!ColumnExists(EnvironmentManagerConstants.SnapshotsTableName, "contentScope"))
        {
            AddColumn<SnapshotDto>(EnvironmentManagerConstants.SnapshotsTableName, "contentScope");
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-15: backoffice-owned local settings so configuration no longer requires appsettings edits.</summary>
public sealed class CreateEnvironmentManagerLocalSettingsTable : AsyncMigrationBase
{
    public CreateEnvironmentManagerLocalSettingsTable(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.LocalSettingsTableName))
        {
            Create.Table<LocalSettingsDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-13: cluster node heartbeats + fencing columns on deployment locks.</summary>
public sealed class CreateEnvironmentManagerClusterTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerClusterTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.ClusterNodesTableName))
        {
            Create.Table<ClusterNodeDto>().Do();
        }

        string locks = EnvironmentManagerConstants.DeploymentLocksTableName;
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
public sealed class CreateEnvironmentManagerDashboardTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerDashboardTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.PromotionRoutesTableName))
        {
            Create.Table<PromotionRouteDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.CredentialAuditsTableName))
        {
            Create.Table<CredentialAuditDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.SetupStateTableName))
        {
            Create.Table<SetupStateDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-11: recovery assessments, plans, executions, and approvals.</summary>
public sealed class CreateEnvironmentManagerRecoveryTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerRecoveryTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.RecoveryAssessmentsTableName))
        {
            Create.Table<RecoveryAssessmentDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.RecoveryPlansTableName))
        {
            Create.Table<RecoveryPlanDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.RecoveryExecutionsTableName))
        {
            Create.Table<RecoveryExecutionDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.RecoveryApprovalsTableName))
        {
            Create.Table<RecoveryApprovalDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-10: immutable post-promotion verification evidence.</summary>
public sealed class CreateEnvironmentManagerVerificationTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerVerificationTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.VerificationsTableName))
        {
            Create.Table<VerificationDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-09: deployments, locks, and remote execution receipts.</summary>
public sealed class CreateEnvironmentManagerDeploymentTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerDeploymentTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.DeploymentsTableName))
        {
            Create.Table<DeploymentDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.DeploymentLocksTableName))
        {
            Create.Table<DeploymentLockDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.RemoteExecutionReceiptsTableName))
        {
            Create.Table<RemoteExecutionReceiptDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-07: persisted promotion plans + immutable step payload.</summary>
public sealed class CreateEnvironmentManagerPromotionPlanTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerPromotionPlanTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.PromotionPlansTableName))
        {
            Create.Table<PromotionPlanDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-08: persisted approval requests + decision/event payload.</summary>
public sealed class CreateEnvironmentManagerApprovalTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerApprovalTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.ApprovalRequestsTableName))
        {
            Create.Table<ApprovalRequestDto>().Do();
        }

        return Task.CompletedTask;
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
        string table = EnvironmentManagerConstants.EnvironmentsTableName;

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

        if (!TableExists(EnvironmentManagerConstants.CredentialsTableName))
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
public sealed class CreateEnvironmentManagerSnapshotTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerSnapshotTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.SnapshotsTableName))
        {
            Create.Table<SnapshotDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.SnapshotItemsTableName))
        {
            Create.Table<SnapshotItemDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-03: comparison metadata + difference rows.</summary>
public sealed class CreateEnvironmentManagerComparisonTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerComparisonTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.ComparisonsTableName))
        {
            Create.Table<ComparisonDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.ComparisonDifferencesTableName))
        {
            Create.Table<ComparisonDifferenceDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-04: baselines, drift checks, findings, and events.</summary>
public sealed class CreateEnvironmentManagerDriftTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerDriftTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.BaselinesTableName))
        {
            Create.Table<BaselineDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.BaselineHistoryTableName))
        {
            Create.Table<BaselineHistoryDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.DriftChecksTableName))
        {
            Create.Table<DriftCheckDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.DriftFindingsTableName))
        {
            Create.Table<DriftFindingDto>().Do();
        }

        if (!TableExists(EnvironmentManagerConstants.DriftEventsTableName))
        {
            Create.Table<DriftEventDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-05: persisted dependency analysis summaries + graph payload.</summary>
public sealed class CreateEnvironmentManagerDependencyTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerDependencyTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.DependencyAnalysesTableName))
        {
            Create.Table<DependencyAnalysisDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>ENV-06: persisted impact analyses + finding payload.</summary>
public sealed class CreateEnvironmentManagerImpactTables : AsyncMigrationBase
{
    public CreateEnvironmentManagerImpactTables(IMigrationContext context)
        : base(context)
    {
    }

    protected override Task MigrateAsync()
    {
        if (!TableExists(EnvironmentManagerConstants.ImpactAnalysesTableName))
        {
            Create.Table<ImpactAnalysisDto>().Do();
        }

        return Task.CompletedTask;
    }
}

/// <summary>Frozen ENV-00 table shape used only by migration v1.</summary>
[TableName(EnvironmentManagerConstants.EnvironmentsTableName)]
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
