using System.Diagnostics;

namespace UMBFY.Ecosystem.Admin.Security;

public static class AdminCorrelation
{
    public const string HeaderName = "X-Correlation-ID";
    public const string ItemKey = "UMBFY.CorrelationId";

    public static string GetOrCreate(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.Items.TryGetValue(ItemKey, out object? value)
            && value is string existing
            && !string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        if (context.Request.Headers.TryGetValue(HeaderName, out var header)
            && !string.IsNullOrWhiteSpace(header))
        {
            string fromHeader = header.ToString().Trim();
            context.Items[ItemKey] = fromHeader;
            return fromHeader;
        }

        string created = Guid.NewGuid().ToString("N");
        context.Items[ItemKey] = created;
        return created;
    }
}

/// <summary>
/// Ensures every request has an <c>X-Correlation-ID</c> (generated if missing) and echoes it on the response.
/// </summary>
public sealed class AdminCorrelationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AdminCorrelationMiddleware> _logger;

    public AdminCorrelationMiddleware(RequestDelegate next, ILogger<AdminCorrelationMiddleware> logger)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string correlationId = AdminCorrelation.GetOrCreate(context);
        context.Response.Headers[AdminCorrelation.HeaderName] = correlationId;
        Activity.Current?.SetTag("umbfy.correlation_id", correlationId);

        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["RequestId"] = context.TraceIdentifier,
            ["Service"] = "UMBFY.Ecosystem.Admin",
        }))
        {
            await _next(context).ConfigureAwait(false);
        }
    }
}
