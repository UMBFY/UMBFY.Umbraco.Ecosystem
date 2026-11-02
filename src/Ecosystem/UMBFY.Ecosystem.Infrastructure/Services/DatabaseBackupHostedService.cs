using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Services;

public sealed class DatabaseBackupHostedService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DatabaseBackupHostedService> _logger;

    public DatabaseBackupHostedService(
        IServiceScopeFactory scopeFactory,
        IOptions<EcosystemHostingOptions> options,
        ILogger<DatabaseBackupHostedService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _ = options?.Value ?? throw new ArgumentNullException(nameof(options));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Delay first run slightly so readiness can complete.
        try
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            return;
        }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                IDatabaseBackupService backups = scope.ServiceProvider.GetRequiredService<IDatabaseBackupService>();
                DatabaseBackupCapabilityDto capability =
                    await backups.GetCapabilityAsync(stoppingToken).ConfigureAwait(false);
                if (!capability.SupportsAppInitiatedBackup)
                {
                    // SQL Server / managed providers: observe only; no app file copy.
                    await backups.VerifyConfigurationAsync(stoppingToken).ConfigureAwait(false);
                }
                else
                {
                    DatabaseBackupResultDto result =
                        await backups.CreateBackupAsync(stoppingToken).ConfigureAwait(false);
                    if (result.Succeeded)
                    {
                        await backups.VerifyConfigurationAsync(stoppingToken).ConfigureAwait(false);
                    }
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Scheduled database backup failed.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
