using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Sync;

namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;

/// <summary>Where a signup goes: a connection, one of its lists, and how.</summary>
public sealed record NewsletterTarget(string Connection, string ListId, bool DoubleOptIn, IReadOnlyList<string> Tags);

/// <summary>A visitor's signup, already validated.</summary>
public sealed record NewsletterRequest(
    NewsletterTarget Target,
    string Email,
    string? FirstName,
    string? LastName,
    string? ConsentText,
    string? SourceUrl,
    string? SourceName,
    IReadOnlyDictionary<string, string> Attribution,
    Guid SiteKey,
    Guid PageKey,
    Guid BlockKey,
    string Source,
    string? IpAddress = null,
    string? TrackingToken = null);

public enum NewsletterSubmitOutcome
{
    /// <summary>Delivered, or saved and queued for another attempt.</summary>
    Accepted,

    /// <summary>The tool refused this address for good; ask the visitor for another one.</summary>
    Rejected,

    /// <summary>Not delivered and not saved (signups are not stored and the tool failed).</summary>
    Unavailable,
}

public interface INewsletterService
{
    Task<NewsletterSubmitOutcome> SubscribeAsync(NewsletterRequest request, CancellationToken cancellationToken = default);

    /// <summary>Delivers stored signups that failed earlier. Returns how many were delivered.</summary>
    Task<int> RetryFailedAsync(CancellationToken cancellationToken = default);
}

public sealed class NewsletterService : INewsletterService
{
    private static readonly TimeSpan RetryWindow = TimeSpan.FromDays(3);

    private readonly IMarketingConnections _connections;
    private readonly INewsletterSignupStore _store;
    private readonly IOptionsMonitor<StarterKitOptions> _options;
    private readonly ILogger<NewsletterService> _logger;
    private readonly TimeProvider _time;

    public NewsletterService(
        IMarketingConnections connections,
        INewsletterSignupStore store,
        IOptionsMonitor<StarterKitOptions> options,
        ILogger<NewsletterService> logger,
        TimeProvider? time = null)
    {
        _connections = connections;
        _store = store;
        _options = options;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    public async Task<NewsletterSubmitOutcome> SubscribeAsync(NewsletterRequest request, CancellationToken cancellationToken = default)
    {
        StarterKitMarketingOptions options = _options.CurrentValue.Marketing;
        DateTimeOffset now = _time.GetUtcNow();
        NewsletterSignup signup = new(
            Guid.NewGuid(),
            now.UtcDateTime,
            request.SiteKey,
            request.PageKey,
            request.BlockKey,
            request.Source,
            request.Target.Connection,
            request.Target.ListId,
            request.Email,
            request.FirstName,
            request.LastName,
            request.Target.DoubleOptIn,
            request.ConsentText,
            request.SourceUrl,
            request.Target.Tags,
            request.Attribution,
            NewsletterSignupStatus.Pending,
            0,
            null);

        bool stored = false;
        if (options.StoreSignups)
        {
            try
            {
                await _store.SaveAsync(signup, cancellationToken).ConfigureAwait(false);
                stored = true;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogError(ex, "Could not store newsletter signup {Key}", signup.Key);
            }
        }

        // The visitor is waiting: deliver now, but never longer than the configured timeout.
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(options.TimeoutSeconds, 2, 60)));
        NewsletterResult result = await DeliverAsync(signup, request.IpAddress, request.TrackingToken, timeout.Token).ConfigureAwait(false);
        if (stored)
        {
            await UpdateAsync(signup.Key, result, 1).ConfigureAwait(false);
        }

        return result.Outcome switch
        {
            NewsletterOutcome.Delivered => NewsletterSubmitOutcome.Accepted,
            NewsletterOutcome.Rejected => NewsletterSubmitOutcome.Rejected,
            _ => stored ? NewsletterSubmitOutcome.Accepted : NewsletterSubmitOutcome.Unavailable,
        };
    }

    public async Task<int> RetryFailedAsync(CancellationToken cancellationToken = default)
    {
        StarterKitMarketingOptions options = _options.CurrentValue.Marketing;
        if (!options.StoreSignups)
        {
            return 0;
        }

        int maxAttempts = Math.Clamp(options.MaxDeliveryAttempts, 1, 20);
        IReadOnlyList<NewsletterSignup> due = await _store
            .ListRetryableAsync(maxAttempts, _time.GetUtcNow().UtcDateTime - RetryWindow, 50, cancellationToken)
            .ConfigureAwait(false);
        int delivered = 0;
        foreach (NewsletterSignup signup in due)
        {
            cancellationToken.ThrowIfCancellationRequested();
            NewsletterResult result = await DeliverAsync(signup, null, null, cancellationToken).ConfigureAwait(false);
            await UpdateAsync(signup.Key, result, signup.Attempts + 1).ConfigureAwait(false);
            if (result.Outcome == NewsletterOutcome.Delivered)
            {
                delivered++;
            }
        }

        if (due.Count > 0)
        {
            _logger.LogInformation("Newsletter retry: {Delivered} of {Due} signups delivered", delivered, due.Count);
        }

        return delivered;
    }

    private async Task<NewsletterResult> DeliverAsync(NewsletterSignup signup, string? ip, string? trackingToken, CancellationToken cancellationToken)
    {
        MarketingConnection? connection = _connections.Find(signup.Connection);
        if (connection is null)
        {
            return NewsletterResult.Failed($"No marketing connection named \"{signup.Connection}\" is configured.");
        }

        if (!connection.IsUsable)
        {
            return NewsletterResult.Failed(connection.Problem ?? "The connection is not usable.");
        }

        NewsletterSubscription subscription = new(
            signup.Email,
            signup.FirstName,
            signup.LastName,
            signup.ListId,
            signup.DoubleOptIn,
            signup.Tags,
            signup.SourceUrl,
            null,
            signup.ConsentText,
            new DateTimeOffset(signup.CreatedUtc, TimeSpan.Zero),
            signup.Attribution,
            ip,
            trackingToken);

        NewsletterResult result;
        try
        {
            result = await connection.Provider!.SubscribeAsync(connection.Options, subscription, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            result = NewsletterResult.Failed($"{connection.Provider!.Name} did not answer in time.");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogError(ex, "Newsletter provider {Provider} threw for signup {Key}", connection.Provider!.Id, signup.Key);
            result = NewsletterResult.Failed("Unexpected error: " + ex.GetType().Name);
        }

        if (result.Outcome == NewsletterOutcome.Delivered)
        {
            _logger.LogInformation(
                "Newsletter signup {Key} for {Email} delivered to {Connection} ({Detail})",
                signup.Key,
                NewsletterProviderBase.Mask(signup.Email),
                signup.Connection,
                result.Detail);
        }
        else
        {
            _logger.LogWarning(
                "Newsletter signup {Key} for {Email} not delivered to {Connection}: {Outcome} {Detail}",
                signup.Key,
                NewsletterProviderBase.Mask(signup.Email),
                signup.Connection,
                result.Outcome,
                result.Detail);
        }

        return result;
    }

    private async Task UpdateAsync(Guid key, NewsletterResult result, int attempts)
    {
        string status = result.Outcome switch
        {
            NewsletterOutcome.Delivered => NewsletterSignupStatus.Delivered,
            NewsletterOutcome.Rejected => NewsletterSignupStatus.Rejected,
            _ => NewsletterSignupStatus.Failed,
        };
        try
        {
            await _store.UpdateStatusAsync(key, status, attempts, result.Detail).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            _logger.LogWarning(ex, "Could not update newsletter signup {Key}", key);
        }
    }
}

/// <summary>
/// Retries failed signups every 10 minutes on the scheduling (or single) server. A plain hosted service
/// rather than Umbraco's recurring job interface, whose shape differs between Umbraco 17 and 18.
/// </summary>
public sealed class NewsletterRetryService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);

    private readonly IServiceProvider _services;
    private readonly IRuntimeState _runtime;
    private readonly IServerRoleAccessor _serverRole;
    private readonly ILogger<NewsletterRetryService> _logger;

    public NewsletterRetryService(IServiceProvider services, IRuntimeState runtime, IServerRoleAccessor serverRole, ILogger<NewsletterRetryService> logger)
    {
        _services = services;
        _runtime = runtime;
        _serverRole = serverRole;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using PeriodicTimer timer = new(Interval);
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false))
        {
            if (_runtime.Level != RuntimeLevel.Run || _serverRole.CurrentServerRole is not (ServerRole.SchedulingPublisher or ServerRole.Single))
            {
                continue;
            }

            try
            {
                using Microsoft.Extensions.DependencyInjection.IServiceScope scope = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.CreateScope(_services);
                INewsletterService newsletter = Microsoft.Extensions.DependencyInjection.ServiceProviderServiceExtensions.GetRequiredService<INewsletterService>(scope.ServiceProvider);
                await newsletter.RetryFailedAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex) when (ex is not OutOfMemoryException)
            {
                _logger.LogError(ex, "Newsletter retry run failed");
            }
        }
    }
}
