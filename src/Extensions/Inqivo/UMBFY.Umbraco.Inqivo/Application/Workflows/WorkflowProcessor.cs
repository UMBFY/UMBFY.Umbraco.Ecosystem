using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Inqivo.Persistence.Workflows;
using UMBFY.Umbraco.Inqivo.Security;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.Entities;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.Inqivo.Application.Workflows;

/// <summary>Host-owned opt-in allowlist. Invalid configurations fail closed; no implicit all-sites mode.</summary>
internal static class WorkflowProcessorSettings
{
    internal const string Path = "UMBFY:Inqivo:WorkflowProcessor";
    internal const int MaxSites = 32;

    internal static IReadOnlyList<Guid> ReadEnabledSites(IConfiguration configuration)
    {
        IConfigurationSection section = configuration.GetSection(Path);
        if (!bool.TryParse(section["Enabled"], out bool enabled) || !enabled)
            return [];

        IConfigurationSection[] entries = section.GetSection("SiteRootKeys").GetChildren().Take(MaxSites + 1).ToArray();
        if (entries.Length == 0 || entries.Length > MaxSites)
            return [];

        var roots = new HashSet<Guid>();
        var ordered = new List<Guid>(entries.Length);
        foreach (IConfigurationSection entry in entries)
        {
            if (!Guid.TryParse(entry.Value, out Guid key) || key == Guid.Empty || !roots.Add(key) || entry.GetChildren().Any())
                return [];
            ordered.Add(key);
        }
        return ordered;
    }
}

/// <summary>One bounded cycle per verified root, independently scoped from interactive management authorization.</summary>
internal sealed class WorkflowProcessorCycle(
    IRuntimeState runtime, IEntityService entityService,
    NPocoWorkflowExecutionEngine engine, WorkflowMetadataExecutors executors)
{
    internal WorkflowProcessResult RunOne(Guid siteRootKey, ref int candidatePage, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        // No database work or root resolution when the runtime or executable catalog is not ready.
        if (runtime.Level != RuntimeLevel.Run || !executors.HasAny || siteRootKey == Guid.Empty)
            return WorkflowProcessResult.NoWork;

        IEntitySlim? root = entityService.Get(siteRootKey, UmbracoObjectTypes.Document);
        if (root is null || root.Key != siteRootKey || !FormSiteAccessResolver.IsLiveTopLevel(root.Id, root.Path))
            return WorkflowProcessResult.NoWork;

        cancellationToken.ThrowIfCancellationRequested();
        return engine.ProcessNextAvailable(siteRootKey, executors, ref candidatePage);
    }
}

/// <summary>Sequential host loop, one bounded candidate page and at most one step per site per tick.
/// </summary>
internal sealed class WorkflowProcessorHostedService(
    IServiceScopeFactory scopeFactory, IConfiguration configuration,
    IHostApplicationLifetime lifetime, ILogger<WorkflowProcessorHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private readonly Dictionary<Guid, int> candidatePages = new();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
            {
                if (lifetime.ApplicationStarted.IsCancellationRequested && !lifetime.ApplicationStopping.IsCancellationRequested)
                {
                    try
                    {
                        RunCycle(stoppingToken);
                    }
                    catch (Exception) when (!stoppingToken.IsCancellationRequested)
                    {
                        // Do not log configuration keys, resource IDs, submission data, SQL or exception text.
                        logger.LogWarning("Inqivo workflow processor cycle failed; processing will retry on the next tick.");
                    }
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Graceful host shutdown. A persisted lease can be recovered by another node.
        }
    }

    internal void RunCycle(CancellationToken cancellationToken)
    {
        IReadOnlyList<Guid> roots = WorkflowProcessorSettings.ReadEnabledSites(configuration);
        foreach (Guid old in candidatePages.Keys.Where(key => !roots.Contains(key)).ToArray())
            candidatePages.Remove(old);

        foreach (Guid root in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                using IServiceScope scope = scopeFactory.CreateScope();
                int page = candidatePages.GetValueOrDefault(root, 1);
                _ = scope.ServiceProvider.GetRequiredService<WorkflowProcessorCycle>().RunOne(root, ref page, cancellationToken);
                candidatePages[root] = page;
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // An unavailable database or invalid registration for one site must not stop other sites.
                logger.LogWarning("An Inqivo workflow processor site iteration failed; it will retry on the next tick.");
            }
        }
    }
}
