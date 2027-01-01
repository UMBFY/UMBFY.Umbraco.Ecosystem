using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Inqivo.Domain.Workflows;
using UMBFY.Umbraco.Inqivo.Licensing;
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
    NPocoWorkflowExecutionEngine engine, WorkflowMetadataExecutors executors, IInqivoEntitlements entitlements, WorkflowEmailDelivery? email = null, WorkflowLeadAutomation? leads = null, WorkflowWebhookDelivery? webhook = null)
{
    internal async Task<(WorkflowProcessResult Result, int Page)> RunOneAsync(Guid siteRootKey, int candidatePage, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (runtime.Level != RuntimeLevel.Run || siteRootKey == Guid.Empty)
            return (WorkflowProcessResult.NoWork, candidatePage);
        WorkflowEmailPolicy? policy = email?.GetPolicy(siteRootKey);
        WorkflowLeadPolicy? leadPolicy = leads?.GetPolicy(siteRootKey);
        WorkflowWebhookPolicy? webhookPolicy = webhook?.GetPolicy(siteRootKey);
        if (!executors.HasAny && policy?.HasAny != true && leadPolicy is null && webhookPolicy is null)
            return (WorkflowProcessResult.NoWork, candidatePage);
        if (!IsLiveRoot(siteRootKey))
            return (WorkflowProcessResult.NoWork, candidatePage);

        cancellationToken.ThrowIfCancellationRequested();
        // Do not even resolve the Hub licence for sites with only executable native email.
        InqivoEntitlementSnapshot? licence = executors.HasAny || leadPolicy is not null || webhookPolicy is not null
            ? await entitlements.GetAsync(cancellationToken).ConfigureAwait(false) : null;
        cancellationToken.ThrowIfCancellationRequested();
        if (!IsLiveRoot(siteRootKey))
            return (WorkflowProcessResult.NoWork, candidatePage);
        // Availability is evaluated under the engine's form fence before claiming or consuming an attempt.
        WorkflowLease? lease = engine.ClaimNextAvailable(siteRootKey,
            alias => WorkflowActionEntitlements.Allows(alias, licence, DateTimeOffset.UtcNow)
                && (WorkflowEmailPolicy.IsEmailAction(alias) ? policy?.CanExecute(alias) == true
                    : alias == WorkflowLeadPolicy.Alias ? leadPolicy is not null
                    : alias == WorkflowWebhookPolicy.Alias ? webhookPolicy is not null : executors.CanExecute(alias)),
            ref candidatePage);
        if (lease is null)
            return (WorkflowProcessResult.NoWork, candidatePage);

        // Re-resolve a paid entitlement after claiming, before any side effect. A revoked/expired
        // unstarted claim can be returned to the queue without spending the just-reserved attempt.
        // Free native email never needs this lookup.
        if (!WorkflowEmailPolicy.IsEmailAction(lease.ProviderAlias))
        {
            licence = await entitlements.GetAsync(cancellationToken).ConfigureAwait(false);
            if (!WorkflowActionEntitlements.Allows(lease.ProviderAlias, licence, DateTimeOffset.UtcNow))
                return (engine.DeferUnstartedClaim(lease), candidatePage);
        }
        string providerAlias = lease.ProviderAlias;
        bool StillEntitled() => WorkflowActionEntitlements.Allows(providerAlias, licence, DateTimeOffset.UtcNow);

        if (lease.ProviderAlias == WorkflowLeadPolicy.Alias)
        {
            cancellationToken.ThrowIfCancellationRequested();
            leadPolicy = leads?.GetPolicy(siteRootKey);
            if (!IsLiveRoot(siteRootKey) || leadPolicy is null)
                return (WorkflowProcessResult.LeaseLost, candidatePage);
            return (engine.ProcessLead(lease, leadPolicy, StillEntitled), candidatePage);
        }
        if (lease.ProviderAlias == WorkflowWebhookPolicy.Alias)
        {
            cancellationToken.ThrowIfCancellationRequested();
            webhookPolicy = webhook?.GetPolicy(siteRootKey);
            if (!IsLiveRoot(siteRootKey) || webhookPolicy is null)
                return (WorkflowProcessResult.LeaseLost, candidatePage);
            WebhookPreparation prepared = engine.PrepareWebhook(lease, webhookPolicy, StillEntitled);
            if (prepared.Request is null)
                return (prepared.Result, candidatePage);
            // The dispatch reservation is committed before any DNS or HTTP work.
            bool accepted = await webhook!.SendAsync(prepared.Request, cancellationToken).ConfigureAwait(false);
            return (engine.CompleteWebhook(lease, accepted), candidatePage);
        }
        if (!WorkflowEmailPolicy.IsEmailAction(lease.ProviderAlias))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!IsLiveRoot(siteRootKey))
                return (WorkflowProcessResult.LeaseLost, candidatePage);
            return (engine.ProcessClaim(lease, executors.Execute, StillEntitled), candidatePage);
        }

        cancellationToken.ThrowIfCancellationRequested();
        policy = email?.GetPolicy(siteRootKey);
        if (!IsLiveRoot(siteRootKey) || policy?.CanExecute(lease.ProviderAlias) != true)
            return (WorkflowProcessResult.LeaseLost, candidatePage);

        EmailPreparation reservation = engine.PrepareEmail(lease, policy!);
        if (reservation.Message is null)
            return (reservation.Result, candidatePage);

        // Reservation has committed and the database scope has disposed. From this boundary onward
        // erasure cannot recall an in-flight send; an abandoned/ambiguous reservation is terminal.
        bool delivered = await email!.SendAsync(reservation.Message, cancellationToken).ConfigureAwait(false);
        return (engine.CompleteEmail(lease, delivered), candidatePage);
    }

    private bool IsLiveRoot(Guid siteRootKey)
    {
        IEntitySlim? root = entityService.Get(siteRootKey, UmbracoObjectTypes.Document);
        return root is not null && root.Key == siteRootKey && FormSiteAccessResolver.IsLiveTopLevel(root.Id, root.Path);
    }
}

/// <summary>Host loop, one bounded candidate page and at most one step per site per tick.
/// </summary>
internal sealed class WorkflowProcessorHostedService(
    IServiceScopeFactory scopeFactory, IConfiguration configuration,
    IHostApplicationLifetime lifetime, ILogger<WorkflowProcessorHostedService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private readonly WorkflowSiteTasks sites = new();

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
                        sites.Tick(WorkflowProcessorSettings.ReadEnabledSites(configuration), RunSiteAsync, stoppingToken);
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
        finally
        {
            await sites.DrainAsync().ConfigureAwait(false);
        }
    }

    private async Task<int> RunSiteAsync(Guid root, int page, CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            using IServiceScope scope = scopeFactory.CreateScope();
            var (_, nextPage) = await scope.ServiceProvider.GetRequiredService<WorkflowProcessorCycle>()
                .RunOneAsync(root, page, cancellationToken).ConfigureAwait(false);
            return nextPage;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return page;
        }
        catch (Exception)
        {
            logger.LogWarning("Inqivo workflow processor site iteration failed; it will retry on the next tick.");
            return page;
        }
    }
}

/// <summary>Only the timer loop updates this map. Each task owns its scope and returns the next page.</summary>
internal sealed class WorkflowSiteTasks
{
    private readonly Dictionary<Guid, Task<int>> iterations = new();

    internal void Tick(IReadOnlyList<Guid> roots, Func<Guid, int, CancellationToken, Task<int>> run,
        CancellationToken cancellationToken)
    {
        // Retain unfinished sends across allowlist changes, including removal and re-addition.
        foreach (Guid old in iterations.Keys.Where(key => !roots.Contains(key) && iterations[key].IsCompleted).ToArray())
            iterations.Remove(old);

        foreach (Guid root in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (iterations.TryGetValue(root, out Task<int>? previous))
            {
                if (!previous.IsCompleted)
                    continue;
            }
            else if (iterations.Count >= WorkflowProcessorSettings.MaxSites)
                continue;

            int page = previous?.GetAwaiter().GetResult() ?? 1;
            iterations[root] = Task.Run(() => run(root, page, cancellationToken));
        }
    }

    internal Task DrainAsync() => Task.WhenAll(iterations.Values);
}
