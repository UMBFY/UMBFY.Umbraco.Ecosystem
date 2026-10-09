using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Optionally provisions SK-05 component Element Types when the CMS reaches Run.
/// </summary>
public sealed class StarterKitComponentSchemaHostedService : IHostedService
{
    private readonly IOptions<StarterKitOptions> _options;
    private readonly IServiceProvider _services;
    private readonly ILogger<StarterKitComponentSchemaHostedService> _logger;

    public StarterKitComponentSchemaHostedService(
        IOptions<StarterKitOptions> options,
        IServiceProvider services,
        ILogger<StarterKitComponentSchemaHostedService> logger)
    {
        _options = options;
        _services = services;
        _logger = logger;
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!_options.Value.AutoInstallComponentSchema)
        {
            return Task.CompletedTask;
        }

        _ = Task.Run(() => InstallWhenReadyAsync(cancellationToken), cancellationToken);
        return Task.CompletedTask;
    }

    private async Task InstallWhenReadyAsync(CancellationToken cancellationToken)
    {
        try
        {
            for (int i = 0; i < 60; i++)
            {
                await Task.Delay(1000, cancellationToken).ConfigureAwait(false);
                IRuntimeState? runtime = _services.GetService<IRuntimeState>();
                if (runtime?.Level != RuntimeLevel.Run)
                {
                    continue;
                }

                IStarterKitComponentSchemaInstaller installer =
                    _services.GetRequiredService<IStarterKitComponentSchemaInstaller>();
                ComponentSchemaInstallationResult result =
                    await installer.EnsureInstalledAsync(cancellationToken).ConfigureAwait(false);
                _logger.LogInformation(
                    "SK-05 schema auto-install success={Success} created={Created} skipped={Skipped}",
                    result.Success,
                    result.Created.Count,
                    result.Skipped.Count);
                return;
            }

            _logger.LogWarning("SK-05 schema auto-install timed out waiting for RuntimeLevel.Run");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SK-05 schema auto-install failed");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
