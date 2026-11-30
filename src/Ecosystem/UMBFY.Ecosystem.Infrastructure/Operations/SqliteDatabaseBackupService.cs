using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

/// <summary>Local SQLite file-copy backups for development/test only.</summary>
public sealed class SqliteDatabaseBackupService : IDatabaseBackupService
{
    private readonly IConfiguration _configuration;
    private readonly EcosystemDatabaseOptions _options;
    private readonly ILogger<SqliteDatabaseBackupService> _logger;
    private readonly object _gate = new();
    private DateTimeOffset? _lastSuccessUtc;
    private DateTimeOffset? _lastFailureUtc;
    private string? _lastFileName;
    private DateTimeOffset? _lastVerifyUtc;
    private bool? _lastVerifyOk;

    public SqliteDatabaseBackupService(
        IConfiguration configuration,
        IOptions<EcosystemDatabaseOptions> options,
        ILogger<SqliteDatabaseBackupService> logger)
    {
        _configuration = configuration;
        _options = options.Value;
        _logger = logger;
    }

    public Task<DatabaseBackupCapabilityDto> GetCapabilityAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new DatabaseBackupCapabilityDto
        {
            Provider = nameof(EcosystemDatabaseProvider.Sqlite),
            BackupMode = "LocalDevelopment",
            SupportsAppInitiatedBackup = true,
            SupportsManagedPointInTimeRestore = false,
            Notes = "SQLite file-copy backups are for development/test only.",
        });

    public Task<DatabaseBackupStatusDto> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        lock (_gate)
        {
            return Task.FromResult(new DatabaseBackupStatusDto
            {
                Provider = nameof(EcosystemDatabaseProvider.Sqlite),
                BackupMode = "LocalDevelopment",
                Status = _lastSuccessUtc is null ? "NoBackupYet" : "Ready",
                LastSuccessfulBackupUtc = _lastSuccessUtc,
                LastFailedBackupUtc = _lastFailureUtc,
                LastBackupFileName = _lastFileName,
                LastVerificationUtc = _lastVerifyUtc,
                LastVerificationSucceeded = _lastVerifyOk,
                Notes = $"RetentionDays={Math.Max(1, _options.SqliteBackupRetentionDays)}",
            });
        }
    }

    public async Task<DatabaseBackupResultDto> CreateBackupAsync(CancellationToken cancellationToken = default)
    {
        string connectionString = _configuration.GetConnectionString("Default") ?? "Data Source=umbfy-ecosystem.db";
        if (!TryGetSqlitePath(connectionString, out string dbPath) || !File.Exists(dbPath))
        {
            RecordFailure();
            return new DatabaseBackupResultDto { Succeeded = false, ErrorMessage = "SQLite database file was not found for backup." };
        }

        try
        {
            Directory.CreateDirectory(_options.SqliteBackupDirectory);
            string fileName = $"umbfy-ecosystem-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss}.db";
            string destination = Path.Combine(_options.SqliteBackupDirectory, fileName);
            // Both connections are scoped so they close before anything touches the files, and both
            // disable pooling. `await using var` at method scope kept the destination open across
            // PruneOldBackups() and past the return, and Microsoft.Data.Sqlite pools by default, so
            // even disposing returned the handle to the pool instead of releasing it to the OS.
            // Windows then refuses to delete or overwrite a backup that is still held, which is how
            // retention could stop working on an IIS host while passing on Linux.
            await using (var source = new SqliteConnection($"Data Source={dbPath};Pooling=False"))
            {
                await source.OpenAsync(cancellationToken).ConfigureAwait(false);
                await using var dest = new SqliteConnection($"Data Source={destination};Pooling=False");
                source.BackupDatabase(dest);
            }

            PruneOldBackups();
            lock (_gate)
            {
                _lastSuccessUtc = DateTimeOffset.UtcNow;
                _lastFileName = fileName;
            }

            _logger.LogInformation("SQLite backup created: {BackupFile}", fileName);
            return new DatabaseBackupResultDto { Succeeded = true, BackupFileName = fileName };
        }
        catch (Exception ex)
        {
            RecordFailure();
            _logger.LogError(ex, "SQLite backup failed.");
            return new DatabaseBackupResultDto { Succeeded = false, ErrorMessage = "SQLite backup failed." };
        }
    }

    public async Task<DatabaseBackupVerificationDto> VerifyConfigurationAsync(CancellationToken cancellationToken = default)
    {
        string? latest = Directory.Exists(_options.SqliteBackupDirectory)
            ? Directory.GetFiles(_options.SqliteBackupDirectory, "umbfy-ecosystem-*.db")
                .OrderByDescending(File.GetCreationTimeUtc)
                .FirstOrDefault()
            : null;

        if (latest is null)
        {
            lock (_gate) { _lastVerifyUtc = DateTimeOffset.UtcNow; _lastVerifyOk = false; }
            return new DatabaseBackupVerificationDto { Succeeded = false, ErrorMessage = "No SQLite backup files found to verify." };
        }

        string tempDb = Path.Combine(Path.GetTempPath(), $"umbfy-verify-{Guid.NewGuid():N}.db");
        try
        {
            File.Copy(latest, tempDb, overwrite: true);
            // Pooling=False for the same reason as the backup itself: a pooled handle outlives the
            // DbContext, so the File.Delete in the finally below threw on Windows and the empty catch
            // swallowed it. Each verification then left a full copy of the database behind in the temp
            // directory — unbounded, unencrypted and silent.
            var options = new DbContextOptionsBuilder<EcosystemDbContext>()
                .UseSqlite($"Data Source={tempDb};Pooling=False")
                .Options;
            bool canConnect;
            int orgs;
            await using (var db = new EcosystemDbContext(options))
            {
                canConnect = await db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
                orgs = canConnect ? await db.Organizations.CountAsync(cancellationToken).ConfigureAwait(false) : 0;
            }

            lock (_gate) { _lastVerifyUtc = DateTimeOffset.UtcNow; _lastVerifyOk = canConnect; }
            return new DatabaseBackupVerificationDto
            {
                Succeeded = canConnect,
                Detail = canConnect ? $"Opened backup; organizations={orgs}." : "Backup file could not be opened.",
                ErrorMessage = canConnect ? null : "Backup verification failed.",
            };
        }
        catch (Exception ex)
        {
            lock (_gate) { _lastVerifyUtc = DateTimeOffset.UtcNow; _lastVerifyOk = false; }
            _logger.LogWarning(ex, "SQLite backup verification failed.");
            return new DatabaseBackupVerificationDto { Succeeded = false, ErrorMessage = "Backup verification failed." };
        }
        finally
        {
            try { File.Delete(tempDb); } catch { /* ignore */ }
        }
    }

    private void PruneOldBackups()
    {
        if (!Directory.Exists(_options.SqliteBackupDirectory))
        {
            return;
        }

        DateTime cutoff = DateTime.UtcNow.AddDays(-Math.Max(1, _options.SqliteBackupRetentionDays));
        foreach (string file in Directory.GetFiles(_options.SqliteBackupDirectory, "umbfy-ecosystem-*.db"))
        {
            if (File.GetCreationTimeUtc(file) < cutoff)
            {
                try { File.Delete(file); } catch { /* ignore */ }
            }
        }
    }

    private void RecordFailure()
    {
        lock (_gate) { _lastFailureUtc = DateTimeOffset.UtcNow; }
    }

    private static bool TryGetSqlitePath(string connectionString, out string path)
    {
        path = string.Empty;
        var builder = new SqliteConnectionStringBuilder(connectionString);
        if (string.IsNullOrWhiteSpace(builder.DataSource)
            || builder.DataSource.Equals(":memory:", StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        path = builder.DataSource;
        return true;
    }
}
