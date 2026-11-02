using System.ComponentModel.DataAnnotations;

namespace UMBFY.Ecosystem.Infrastructure.Options;

/// <summary>
/// Database provider and hosting policy for Ecosystem persistence.
/// Bound from <c>Ecosystem:Database</c>.
/// </summary>
public sealed class EcosystemDatabaseOptions
{
    public const string SectionName = "Ecosystem:Database";

    /// <summary>
    /// Required. Development/tests may use <see cref="EcosystemDatabaseProvider.Sqlite"/>.
    /// Production must use <see cref="EcosystemDatabaseProvider.SqlServer"/>.
    /// </summary>
    [Required]
    public EcosystemDatabaseProvider Provider { get; set; } = EcosystemDatabaseProvider.Sqlite;

    /// <summary>
    /// When true, EF migrations run during API startup before accepting traffic.
    /// Prefer a dedicated deploy migrate step in Production for multi-instance hosts.
    /// </summary>
    public bool ApplyMigrationsOnStartup { get; set; } = true;

    /// <summary>
    /// SQL Server / Azure SQL transient-fault retry count (bounded 0–10).
    /// </summary>
    public int SqlServerMaxRetryCount { get; set; } = 5;

    /// <summary>
    /// Max delay between SQL Server retries (seconds, clamped 1–120).
    /// </summary>
    public int SqlServerMaxRetryDelaySeconds { get; set; } = 30;

    /// <summary>
    /// Local SQLite file-copy backup directory (ignored for SQL Server managed backups).
    /// </summary>
    public string SqliteBackupDirectory { get; set; } = "Data/backups";

    /// <summary>
    /// Retention for local SQLite backup files.
    /// </summary>
    public int SqliteBackupRetentionDays { get; set; } = 14;

    /// <summary>
    /// Optional operator-facing note for Azure SQL PITR / geo-backup configuration
    /// (never a secret). Surfaces in Admin Operations.
    /// </summary>
    public string? ManagedBackupNotes { get; set; }
}
