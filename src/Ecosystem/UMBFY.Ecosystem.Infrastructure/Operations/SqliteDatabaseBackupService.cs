using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

public interface IDatabaseBackupService
{
    Task<DatabaseBackupResult> CreateBackupAsync(CancellationToken cancellationToken = default);

    Task<DatabaseRestoreVerificationResult> VerifyLatestBackupAsync(CancellationToken cancellationToken = default);

    Task<DatabaseBackupStatusDto> GetStatusAsync(CancellationToken cancellationToken = default);
}

public sealed class DatabaseBackupResult
{
    public bool Succeeded { get; init; }
    public string? BackupFileName { get; init; }
    public string? ErrorCategory { get; init; }
    public string? ErrorMessage { get; init; }
    public DateTimeOffset CompletedUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class DatabaseRestoreVerificationResult
{
    public bool Succeeded { get; init; }
    public string? ErrorMessage { get; init; }
    public int OrganizationCount { get; init; }
    public int UserCount { get; init; }
    public int SubscriptionCount { get; init; }
    public int EntitlementCount { get; init; }
    public int LicenseCount { get; init; }
    public int InvoiceCount { get; init; }
    public int ReleaseCount { get; init; }
    public int AuditCount { get; init; }
    public DateTimeOffset VerifiedUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class DatabaseBackupStatusDto
{
    public DateTimeOffset? LastSuccessfulBackupUtc { get; init; }
    public DateTimeOffset? LastFailedBackupUtc { get; init; }
    public string? LastBackupFileName { get; init; }
    public DateTimeOffset? LastRestoreVerificationUtc { get; init; }
    public bool? LastRestoreVerificationSucceeded { get; init; }
    public int RetentionDays { get; init; }
    public string ProviderHint { get; init; } = "sqlite-file-copy";
}

public sealed class SqliteDatabaseBackupService : IDatabaseBackupService
{
    private readonly IConfiguration _configuration;
    private readonly EcosystemHostingOptions _options;
    private readonly IOperationalAlertSink _alerts;
    private readonly ILogger<SqliteDatabaseBackupService> _logger;
    private readonly object _gate = new();
    private DateTimeOffset? _lastSuccessUtc;
    private DateTimeOffset? _lastFailureUtc;
    private string? _lastFileName;
    private DateTimeOffset? _lastVerifyUtc;
    private bool? _lastVerifyOk;

    public SqliteDatabaseBackupService(
        IConfiguration configuration,
        IOptions<EcosystemHostingOptions> options,
        IOperationalAlertSink alerts,
        ILogger<SqliteDatabaseBackupService> logger)
    {
        _configuration = configuration;
        _options = options.Value;
        _alerts = alerts;
        _logger = logger;
    }

    public async Task<DatabaseBackupResult> CreateBackupAsync(CancellationToken cancellationToken = default)
    {
        string? connectionString = _configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString) || !TryGetSqlitePath(connectionString, out string dbPath))
        {
            await FailAsync("Backup skipped: only local SQLite file backups are automated in-process. Use provider backups for SQL Server/PostgreSQL.")
                .ConfigureAwait(false);
            return new DatabaseBackupResult
            {
                Succeeded = false,
                ErrorCategory = nameof(OperationalErrorCategory.BackupFailure),
                ErrorMessage = "Automated in-process backup supports SQLite file databases only.",
            };
        }

        try
        {
            Directory.CreateDirectory(_options.BackupDirectory);
            string fileName = $"umbfy-ecosystem-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.db";
            string destination = Path.Combine(_options.BackupDirectory, fileName);

            await using (var source = new FileStream(dbPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            await using (var target = new FileStream(destination, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await source.CopyToAsync(target, cancellationToken).ConfigureAwait(false);
            }

            ApplyRetention();
            lock (_gate)
            {
                _lastSuccessUtc = DateTimeOffset.UtcNow;
                _lastFileName = fileName;
            }

            EcosystemMetrics.BackupSuccess.Add(1);
            await _alerts.ResolveAsync("backup-failed", cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Database backup created {BackupFile}", fileName);
            return new DatabaseBackupResult { Succeeded = true, BackupFileName = fileName };
        }
        catch (Exception ex)
        {
            await FailAsync(ex.Message).ConfigureAwait(false);
            return new DatabaseBackupResult
            {
                Succeeded = false,
                ErrorCategory = nameof(OperationalErrorCategory.BackupFailure),
                ErrorMessage = "Backup failed.",
            };
        }
    }

    public async Task<DatabaseRestoreVerificationResult> VerifyLatestBackupAsync(
        CancellationToken cancellationToken = default)
    {
        string? latest = Directory.Exists(_options.BackupDirectory)
            ? Directory.GetFiles(_options.BackupDirectory, "umbfy-ecosystem-*.db")
                .OrderByDescending(f => f, StringComparer.Ordinal)
                .FirstOrDefault()
            : null;

        if (latest is null)
        {
            return new DatabaseRestoreVerificationResult
            {
                Succeeded = false,
                ErrorMessage = "No backup files found.",
            };
        }

        string tempDir = Path.Combine(Path.GetTempPath(), "umbfy-restore-verify-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        string tempDb = Path.Combine(tempDir, "verify.db");
        try
        {
            File.Copy(latest, tempDb, overwrite: true);
            var options = new DbContextOptionsBuilder<EcosystemDbContext>()
                .UseSqlite($"Data Source={tempDb}")
                .Options;
            await using var db = new EcosystemDbContext(options);
            if (!await db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false))
            {
                return FailVerify("Restored database could not connect.");
            }

            var result = new DatabaseRestoreVerificationResult
            {
                Succeeded = true,
                OrganizationCount = await db.Organizations.CountAsync(cancellationToken).ConfigureAwait(false),
                UserCount = await db.PortalUsers.CountAsync(cancellationToken).ConfigureAwait(false),
                SubscriptionCount = await db.OrgSubscriptions.CountAsync(cancellationToken).ConfigureAwait(false),
                EntitlementCount = await db.Entitlements.CountAsync(cancellationToken).ConfigureAwait(false),
                LicenseCount = await db.Licenses.CountAsync(cancellationToken).ConfigureAwait(false),
                InvoiceCount = await db.Invoices.CountAsync(cancellationToken).ConfigureAwait(false),
                ReleaseCount = await db.PackageReleases.CountAsync(cancellationToken).ConfigureAwait(false),
                AuditCount = await db.AdminAuditEvents.CountAsync(cancellationToken).ConfigureAwait(false),
            };

            lock (_gate)
            {
                _lastVerifyUtc = result.VerifiedUtc;
                _lastVerifyOk = true;
            }

            await _alerts.ResolveAsync("restore-verify-failed", cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Backup restore verification failed.");
            await _alerts.RaiseAsync(
                new OperationalAlert
                {
                    DedupeKey = "restore-verify-failed",
                    Title = "Backup restore verification failed",
                    Detail = "Isolated restore verification failed.",
                    Severity = OperationalAlertSeverity.High,
                    Category = OperationalErrorCategory.RestoreFailure,
                },
                cancellationToken).ConfigureAwait(false);
            return FailVerify("Restore verification failed.");
        }
        finally
        {
            try
            {
                Directory.Delete(tempDir, recursive: true);
            }
            catch
            {
                // best-effort cleanup
            }
        }
    }

    public Task<DatabaseBackupStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(new DatabaseBackupStatusDto
            {
                LastSuccessfulBackupUtc = _lastSuccessUtc,
                LastFailedBackupUtc = _lastFailureUtc,
                LastBackupFileName = _lastFileName,
                LastRestoreVerificationUtc = _lastVerifyUtc,
                LastRestoreVerificationSucceeded = _lastVerifyOk,
                RetentionDays = _options.BackupRetentionDays,
                ProviderHint = "sqlite-file-copy",
            });
        }
    }

    private DatabaseRestoreVerificationResult FailVerify(string message)
    {
        lock (_gate)
        {
            _lastVerifyUtc = DateTimeOffset.UtcNow;
            _lastVerifyOk = false;
        }

        return new DatabaseRestoreVerificationResult { Succeeded = false, ErrorMessage = message };
    }

    private async Task FailAsync(string detail)
    {
        lock (_gate)
        {
            _lastFailureUtc = DateTimeOffset.UtcNow;
        }

        EcosystemMetrics.BackupFailure.Add(1);
        _logger.LogError("Database backup failed: {Detail}", detail);
        await _alerts.RaiseAsync(
            new OperationalAlert
            {
                DedupeKey = "backup-failed",
                Title = "Database backup failed",
                Detail = detail,
                Severity = OperationalAlertSeverity.Critical,
                Category = OperationalErrorCategory.BackupFailure,
            }).ConfigureAwait(false);
    }

    private void ApplyRetention()
    {
        if (!Directory.Exists(_options.BackupDirectory))
        {
            return;
        }

        DateTimeOffset cutoff = DateTimeOffset.UtcNow.AddDays(-Math.Max(1, _options.BackupRetentionDays));
        foreach (string file in Directory.GetFiles(_options.BackupDirectory, "umbfy-ecosystem-*.db"))
        {
            var info = new FileInfo(file);
            if (info.LastWriteTimeUtc < cutoff.UtcDateTime)
            {
                info.Delete();
            }
        }
    }

    private static bool TryGetSqlitePath(string connectionString, out string path)
    {
        path = string.Empty;
        if (TryReadPathSegment(connectionString, "Data Source=", out path)
            || TryReadPathSegment(connectionString, "Filename=", out path))
        {
            return path.EndsWith(".db", StringComparison.OrdinalIgnoreCase) && File.Exists(path);
        }

        return false;
    }

    private static bool TryReadPathSegment(string connectionString, string marker, out string path)
    {
        path = string.Empty;
        int idx = connectionString.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return false;
        }

        path = connectionString[(idx + marker.Length)..].Trim().Trim('"');
        int semi = path.IndexOf(';', StringComparison.Ordinal);
        if (semi >= 0)
        {
            path = path[..semi];
        }

        return !string.IsNullOrWhiteSpace(path);
    }
}
