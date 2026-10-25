using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Web;

/// <summary>
/// Seeds after startup returns. Running the seed inside UmbracoApplicationStarted holds
/// SQLite locks at the same time as Content Guard's initial rebuild and can stall boot.
/// </summary>
public sealed class CiDisposableSeedHostedService : IHostedService
{
    private readonly IServiceScopeFactory _scopes;

    public CiDisposableSeedHostedService(IServiceScopeFactory scopes) => _scopes = scopes;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        _ = Task.Run(() => RunAsync(cancellationToken), CancellationToken.None);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task RunAsync(CancellationToken cancellationToken)
    {
        const int attempts = 40;
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                using IServiceScope scope = _scopes.CreateScope();
                IRuntimeState runtime = scope.ServiceProvider.GetRequiredService<IRuntimeState>();
                if (runtime.Level != RuntimeLevel.Run)
                {
                    Console.WriteLine($"[UMBFY] CI seed waiting. Runtime {runtime.Level}.");
                    Console.Out.Flush();
                    await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
                    continue;
                }

                CiDisposableSeedHandler handler = scope.ServiceProvider.GetRequiredService<CiDisposableSeedHandler>();
                await handler.SeedForHostAsync(cancellationToken).ConfigureAwait(false);
                return;
            }
            catch (Exception exception) when (attempt < attempts && IsTransient(exception))
            {
                Console.WriteLine($"[UMBFY] CI seed waiting for database lock (attempt {attempt}).");
                Console.Out.Flush();
                await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception)
            {
                Console.WriteLine("[UMBFY] CI seed failed: " + exception);
                Console.Out.Flush();
                return;
            }
        }
    }

    private static bool IsTransient(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current.GetType().Name.Contains("DistributedWriteLockTimeout", StringComparison.Ordinal)
                || current.Message.Contains("database is locked", StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains("Failed to acquire write lock", StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains("unable to open database file", StringComparison.OrdinalIgnoreCase)
                || current.Message.Contains("waiting for runtime Run", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
