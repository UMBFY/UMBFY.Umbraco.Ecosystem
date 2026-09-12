using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

public sealed class CorrelationIdMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<CorrelationIdMiddleware> _logger;

    public CorrelationIdMiddleware(RequestDelegate next, ILogger<CorrelationIdMiddleware> logger)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string correlationId = ResolveCorrelationId(context);
        context.Items[CorrelationConstants.ItemKey] = correlationId;
        context.Response.Headers[CorrelationConstants.HeaderName] = correlationId;
        Activity.Current?.SetTag("umbfy.correlation_id", correlationId);

        using (_logger.BeginScope(new Dictionary<string, object>
        {
            ["CorrelationId"] = correlationId,
            ["RequestId"] = context.TraceIdentifier,
            ["Service"] = "UMBFY.Ecosystem.Api",
        }))
        {
            await _next(context).ConfigureAwait(false);
        }
    }

    public static string GetCorrelationId(HttpContext context)
    {
        if (context.Items.TryGetValue(CorrelationConstants.ItemKey, out object? value)
            && value is string existing
            && !string.IsNullOrWhiteSpace(existing))
        {
            return existing;
        }

        return ResolveCorrelationId(context);
    }

    private static string ResolveCorrelationId(HttpContext context)
    {
        if (context.Request.Headers.TryGetValue(CorrelationConstants.HeaderName, out var header)
            && !string.IsNullOrWhiteSpace(header))
        {
            return header.ToString().Trim();
        }

        return Guid.NewGuid().ToString("N");
    }
}
