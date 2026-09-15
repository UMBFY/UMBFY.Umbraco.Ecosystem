namespace UMBFY.Ecosystem.Application.Abstractions;

/// <summary>
/// Provider-aware backup capability. SQLite may create local file copies;
/// SQL Server / Azure SQL reports managed backup readiness (no unsafe file copy).
/// </summary>
public interface IDatabaseBackupService
{
    Task<DatabaseBackupCapabilityDto> GetCapabilityAsync(CancellationToken cancellationToken = default);

    Task<DatabaseBackupStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a backup when the provider supports app-initiated backups (SQLite).
    /// For SQL Server this returns a non-success result explaining managed backups.
    /// </summary>
    Task<DatabaseBackupResultDto> CreateBackupAsync(CancellationToken cancellationToken = default);

    Task<DatabaseBackupVerificationDto> VerifyConfigurationAsync(CancellationToken cancellationToken = default);
}

public sealed class DatabaseBackupCapabilityDto
{
    public required string Provider { get; init; }
    public required string BackupMode { get; init; }
    public bool SupportsAppInitiatedBackup { get; init; }
    public bool SupportsManagedPointInTimeRestore { get; init; }
    public string? Notes { get; init; }
}

public sealed class DatabaseBackupStatusDto
{
    public required string Provider { get; init; }
    public required string BackupMode { get; init; }
    public required string Status { get; init; }
    public DateTimeOffset? LastSuccessfulBackupUtc { get; init; }
    public DateTimeOffset? LastFailedBackupUtc { get; init; }
    public string? LastBackupFileName { get; init; }
    public DateTimeOffset? LastVerificationUtc { get; init; }
    public bool? LastVerificationSucceeded { get; init; }
    public string? Notes { get; init; }
}

public sealed class DatabaseBackupResultDto
{
    public bool Succeeded { get; init; }
    public string? BackupFileName { get; init; }
    public string? ErrorMessage { get; init; }
    public DateTimeOffset CompletedUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class DatabaseBackupVerificationDto
{
    public bool Succeeded { get; init; }
    public string? ErrorMessage { get; init; }
    public string? Detail { get; init; }
    public DateTimeOffset VerifiedUtc { get; init; } = DateTimeOffset.UtcNow;
}
