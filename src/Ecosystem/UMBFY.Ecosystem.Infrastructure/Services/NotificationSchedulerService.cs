using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Domain.Entities;
using UMBFY.Ecosystem.Domain.Enums;
using UMBFY.Ecosystem.Infrastructure.Options;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Services;

/// <summary>Publishes TrialEndingSoon (and related) scheduled notifications.</summary>
public sealed class NotificationSchedulerService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NotificationSchedulerService> _logger;

    public NotificationSchedulerService(
        IServiceScopeFactory scopeFactory,
        ILogger<NotificationSchedulerService> logger)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using IServiceScope scope = _scopeFactory.CreateScope();
                await ProcessAsync(scope.ServiceProvider, stoppingToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Notification scheduler failed.");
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

    internal static async Task ProcessAsync(IServiceProvider services, CancellationToken cancellationToken)
    {
        EcosystemDbContext db = services.GetRequiredService<EcosystemDbContext>();
        INotificationPublisher publisher = services.GetRequiredService<INotificationPublisher>();
        EcosystemNotificationOptions options = services.GetRequiredService<IOptions<EcosystemNotificationOptions>>().Value;
        DateTimeOffset now = DateTimeOffset.UtcNow;

        int[] thresholds = (options.TrialEndingDays is { Length: > 0 } days)
            ? days.Where(d => d > 0).Distinct().OrderByDescending(d => d).ToArray()
            : [7, 3, 1];

        List<OrgSubscription> trials = await db.OrgSubscriptions
            .AsNoTracking()
            .Where(x => x.Status == SubscriptionStatus.Trialing && x.TrialEndsUtc != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (OrgSubscription subscription in trials)
        {
            if (subscription.TrialEndsUtc is not DateTimeOffset ends || ends <= now)
            {
                continue;
            }

            double remainingDays = (ends - now).TotalDays;
            foreach (int threshold in thresholds)
            {
                // Fire when remaining days is within threshold window (and not past previous larger bucket already handled by dedupe).
                if (remainingDays <= threshold && remainingDays > threshold - 1)
                {
                    await publisher.PublishAsync(
                            new NotificationPublishRequest(
                                NotificationEventTypes.TrialEndingSoon,
                                $"TrialEnding:{subscription.Id:N}:{threshold}",
                                OrganizationId: subscription.OrganizationId,
                                RelatedEntityType: "OrgSubscription",
                                RelatedEntityId: subscription.Id.ToString("D"),
                                PayloadJson: System.Text.Json.JsonSerializer.Serialize(new
                                {
                                    DaysRemaining = threshold.ToString(),
                                    TrialEndsUtc = ends.ToString("u"),
                                })),
                            cancellationToken)
                        .ConfigureAwait(false);
                }
            }
        }

        // Grace ending soon — covers cases not already hooked by dunning scan timing.
        int graceDays = Math.Max(1, options.GraceEndingSoonDays);
        DateTimeOffset graceSoon = now.AddDays(graceDays);
        List<DunningCase> endingSoon = (await db.DunningCases.AsNoTracking()
                .Where(x => x.Status == DunningCaseStatus.Grace
                    || x.Status == DunningCaseStatus.Retrying
                    || x.Status == DunningCaseStatus.Open)
                .ToListAsync(cancellationToken)
                .ConfigureAwait(false))
            .Where(x => x.GraceEndsUtc is DateTimeOffset ends && ends > now && ends <= graceSoon)
            .ToList();

        foreach (DunningCase dunning in endingSoon)
        {
            await publisher.PublishAsync(
                    new NotificationPublishRequest(
                        NotificationEventTypes.GraceEndingSoon,
                        $"GraceEnding:{dunning.SubscriptionId:N}:{dunning.GraceEndsUtc:yyyyMMdd}",
                        OrganizationId: dunning.OrganizationId,
                        RelatedEntityType: "DunningCase",
                        RelatedEntityId: dunning.Id.ToString("D"),
                        PayloadJson: System.Text.Json.JsonSerializer.Serialize(new
                        {
                            GraceEndsUtc = dunning.GraceEndsUtc?.ToString("u"),
                        })),
                    cancellationToken)
                .ConfigureAwait(false);
        }
    }
}
