using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using UMBFY.Ecosystem.Infrastructure.Persistence;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

/// <summary>
/// Readiness check for critical configuration already validated at startup.
/// Does not probe optional providers (email, Stripe availability).
/// </summary>
public sealed class CriticalConfigurationHealthCheck : IHealthCheck
{
    private readonly StartupValidationState _state;

    public CriticalConfigurationHealthCheck(StartupValidationState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
    }

    public Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        if (!_state.Completed)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("Startup validation incomplete."));
        }

        if (!_state.IsValid)
        {
            return Task.FromResult(HealthCheckResult.Unhealthy("Critical configuration invalid."));
        }

        return Task.FromResult(HealthCheckResult.Healthy("Critical configuration valid."));
    }
}

/// <summary>
/// Confirms outbox store is queryable (same DB as primary, separate check for ops clarity).
/// </summary>
public sealed class OutboxStoreHealthCheck : IHealthCheck
{
    private readonly EcosystemDbContext _db;

    public OutboxStoreHealthCheck(EcosystemDbContext db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        try
        {
            bool canConnect = await _db.Database.CanConnectAsync(cancellationToken).ConfigureAwait(false);
            return canConnect
                ? HealthCheckResult.Healthy("Outbox store available.")
                : HealthCheckResult.Unhealthy("Outbox store unavailable.");
        }
        catch
        {
            return HealthCheckResult.Unhealthy("Outbox store unavailable.");
        }
    }
}

public static class SanitizedHealthCheckResponseWriter
{
    public static Task WriteAsync(HttpContext httpContext, HealthReport report)
    {
        ArgumentNullException.ThrowIfNull(httpContext);
        ArgumentNullException.ThrowIfNull(report);

        httpContext.Response.ContentType = "application/json";
        var payload = new
        {
            status = report.Status.ToString().ToLowerInvariant(),
            checks = report.Entries.Select(e => new
            {
                name = e.Key,
                status = e.Value.Status.ToString().ToLowerInvariant(),
            }),
        };
        return httpContext.Response.WriteAsJsonAsync(payload);
    }
}
