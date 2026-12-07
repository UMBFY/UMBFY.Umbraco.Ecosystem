using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.Hub.UsageStatistics;

/// <summary>
/// Checks every six hours whether an anonymous usage report is due and sends it. Runs only on the single or
/// scheduling-publisher server, so a load-balanced site reports once.
/// </summary>
public sealed class UmbfyUsageStatisticsHostedService : BackgroundService
{
    private static readonly TimeSpan FirstCheck = TimeSpan.FromMinutes(10);
    private static readonly TimeSpan Every = TimeSpan.FromHours(6);

    private readonly IServiceProvider _services;
    private readonly IServerRoleAccessor _serverRole;
    private readonly ILogger<UmbfyUsageStatisticsHostedService> _logger;

    public UmbfyUsageStatisticsHostedService(
        IServiceProvider services,
        IServerRoleAccessor serverRole,
        ILogger<UmbfyUsageStatisticsHostedService> logger)
    {
        _services = services;
        _serverRole = serverRole;
        _logger = logger;
    }

    /// <summary>Only one server of a site sends.</summary>
    public static bool ShouldRun(ServerRole role) => role is ServerRole.Single or ServerRole.SchedulingPublisher;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstCheck, stoppingToken).ConfigureAwait(false);
            while (!stoppingToken.IsCancellationRequested)
            {
                if (ShouldRun(_serverRole.CurrentServerRole))
                {
                    try
                    {
                        using IServiceScope scope = _services.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<UmbfyUsageStatisticsService>()
                            .SendIfDueAsync(DateTimeOffset.UtcNow, stoppingToken)
                            .ConfigureAwait(false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        _logger.LogWarning(ex, "Anonymous usage statistics check failed.");
                    }
                }

                await Task.Delay(Every, stoppingToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Shutting down.
        }
    }
}
