using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

/// <summary>
/// SQL Server / Azure SQL backup posture: observe managed backups only (no app file copy).
/// </summary>
public sealed class ManagedSqlDatabaseBackupService : IDatabaseBackupService
{
    private readonly EcosystemDatabaseOptions _options;
    private readonly EcosystemDbContext _db;
    private readonly ILogger<ManagedSqlDatabaseBackupService> _logger;
    private DateTimeOffset? _lastVerifyUtc;
    private bool? _lastVerifyOk;

    public ManagedSqlDatabaseBackupService(
        IOptions<EcosystemDatabaseOptions> options,
        EcosystemDbContext db,
        ILogger<ManagedSqlDatabaseBackupService> logger)
    {
        _options = options.Value;
        _db = db;
        _logger = logger;
    }

    public Task<DatabaseBackupCapabilityDto> GetCapabilityAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new DatabaseBackupCapabilityDto
        {
            Provider = nameof(EcosystemDatabaseProvider.SqlServer),
            BackupMode = "Managed",
            SupportsAppInitiatedBackup = false,
            SupportsManagedPointInTimeRestore = true,
            Notes = string.IsNullOrWhiteSpace(_options.ManagedBackupNotes)
                ? "Use Azure SQL automatic backups / PITR (or SQL Server native backups). The app does not file-copy SQL Server databases."
                : _options.ManagedBackupNotes,
        });

    public Task<DatabaseBackupStatusDto> GetStatusAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new DatabaseBackupStatusDto
        {
            Provider = nameof(EcosystemDatabaseProvider.SqlServer),
            BackupMode = "Managed",
            Status = "ManagedProvider",
            LastVerificationUtc = _lastVerifyUtc,
            LastVerificationSucceeded = _lastVerifyOk,
            Notes = string.IsNullOrWhiteSpace(_options.ManagedBackupNotes)
                ? "PITR and retention are owned by Azure SQL / DBA tooling."
                : _options.ManagedBackupNotes,
        });

    public Task<DatabaseBackupResultDto> CreateBackupAsync(CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("App-initiated SQL Server backup is not supported; use managed backups.");
        return Task.FromResult(new DatabaseBackupResultDto
        {
            Succeeded = false,
            ErrorMessage =
                "SQL Server / Azure SQL backups are managed by the hosting platform (automatic backups / PITR). The application does not create database file copies.",
        });
    }

    public async Task<DatabaseBackupVerificationDto> VerifyConfigurationAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            bool canConnect = await _db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
            _lastVerifyUtc = DateTimeOffset.UtcNow;
            _lastVerifyOk = canConnect;
            return new DatabaseBackupVerificationDto
            {
                Succeeded = canConnect,
                Detail = canConnect
                    ? "SQL Server connectivity OK. Confirm Azure SQL PITR / native backup jobs in the hosting portal."
                    : "SQL Server connectivity failed.",
                ErrorMessage = canConnect ? null : "Database connectivity check failed.",
            };
        }
        catch (Exception ex)
        {
            _lastVerifyUtc = DateTimeOffset.UtcNow;
            _lastVerifyOk = false;
            _logger.LogWarning(ex, "SQL Server backup configuration verification failed.");
            return new DatabaseBackupVerificationDto
            {
                Succeeded = false,
                ErrorMessage = "Database connectivity check failed.",
            };
        }
    }
}
