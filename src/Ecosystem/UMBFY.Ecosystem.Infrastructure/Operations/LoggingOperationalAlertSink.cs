using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Abstractions;
using UMBFY.Ecosystem.Infrastructure.Options;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

public sealed class LoggingOperationalAlertSink : IOperationalAlertSink
{
    private readonly ConcurrentDictionary<string, AlertState> _states = new(StringComparer.Ordinal);
    private readonly ILogger<LoggingOperationalAlertSink> _logger;
    private readonly EcosystemHostingOptions _options;

    public LoggingOperationalAlertSink(
        ILogger<LoggingOperationalAlertSink> logger,
        IOptions<EcosystemHostingOptions> options)
    {
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
        _options = options?.Value ?? throw new ArgumentNullException(nameof(options));
    }

    public Task RaiseAsync(OperationalAlert alert, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(alert);
        DateTimeOffset now = alert.OccurredUtc == default ? DateTimeOffset.UtcNow : alert.OccurredUtc;
        int cooldownMinutes = Math.Max(1, _options.AlertCooldownMinutes);

        AlertState state = _states.AddOrUpdate(
            alert.DedupeKey,
            _ => new AlertState
            {
                DedupeKey = alert.DedupeKey,
                Title = alert.Title,
                Detail = alert.Detail,
                Severity = alert.Severity.ToString(),
                Category = alert.Category.ToString(),
                Count = 1,
                FirstSeenUtc = now,
                LastSeenUtc = now,
                LastEmittedUtc = now,
                Resolved = false,
            },
            (_, existing) =>
            {
                existing.Count += 1;
                existing.LastSeenUtc = now;
                existing.Title = alert.Title;
                existing.Detail = alert.Detail;
                existing.Severity = alert.Severity.ToString();
                existing.Category = alert.Category.ToString();
                existing.Resolved = false;
                return existing;
            });

        bool emit = state.Count == 1
            || now - state.LastEmittedUtc >= TimeSpan.FromMinutes(cooldownMinutes);
        if (emit)
        {
            state.LastEmittedUtc = now;
            _logger.Log(
                MapLevel(alert.Severity),
                "Operational alert {Severity} {Category} {DedupeKey}: {Title}. Count={Count}. CorrelationId={CorrelationId}. {Detail}",
                alert.Severity,
                alert.Category,
                alert.DedupeKey,
                alert.Title,
                state.Count,
                alert.CorrelationId,
                alert.Detail);
        }

        return Task.CompletedTask;
    }

    public Task ResolveAsync(string dedupeKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(dedupeKey))
        {
            return Task.CompletedTask;
        }

        if (_states.TryGetValue(dedupeKey, out AlertState? state) && !state.Resolved)
        {
            state.Resolved = true;
            state.LastSeenUtc = DateTimeOffset.UtcNow;
            _logger.LogInformation("Operational alert resolved {DedupeKey}", dedupeKey);
        }

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<OperationalAlertStateDto>> ListActiveAsync(
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<OperationalAlertStateDto> items = _states.Values
            .Where(x => !x.Resolved)
            .OrderByDescending(x => x.LastSeenUtc)
            .Select(x => new OperationalAlertStateDto
            {
                DedupeKey = x.DedupeKey,
                Title = x.Title,
                Detail = x.Detail,
                Severity = x.Severity,
                Category = x.Category,
                Count = x.Count,
                FirstSeenUtc = x.FirstSeenUtc,
                LastSeenUtc = x.LastSeenUtc,
                Resolved = x.Resolved,
            })
            .ToList();
        return Task.FromResult(items);
    }

    private static LogLevel MapLevel(Domain.Enums.OperationalAlertSeverity severity) =>
        severity switch
        {
            Domain.Enums.OperationalAlertSeverity.Info => LogLevel.Information,
            Domain.Enums.OperationalAlertSeverity.Warning => LogLevel.Warning,
            Domain.Enums.OperationalAlertSeverity.High => LogLevel.Error,
            Domain.Enums.OperationalAlertSeverity.Critical => LogLevel.Critical,
            _ => LogLevel.Warning,
        };

    private sealed class AlertState
    {
        public required string DedupeKey { get; init; }
        public required string Title { get; set; }
        public string? Detail { get; set; }
        public required string Severity { get; set; }
        public required string Category { get; set; }
        public int Count { get; set; }
        public DateTimeOffset FirstSeenUtc { get; set; }
        public DateTimeOffset LastSeenUtc { get; set; }
        public DateTimeOffset LastEmittedUtc { get; set; }
        public bool Resolved { get; set; }
    }
}
