using System.Diagnostics;
using Microsoft.AspNetCore.Http;

namespace UMBFY.Ecosystem.Infrastructure.Operations;

public sealed class RequestMetricsMiddleware
{
    private readonly RequestDelegate _next;

    public RequestMetricsMiddleware(RequestDelegate next)
    {
        _next = next ?? throw new ArgumentNullException(nameof(next));
    }

    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Request.Path.StartsWithSegments("/health", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context).ConfigureAwait(false);
            return;
        }

        var sw = Stopwatch.StartNew();
        string method = context.Request.Method;
        try
        {
            await _next(context).ConfigureAwait(false);
        }
        finally
        {
            sw.Stop();
            int status = context.Response.StatusCode;
            string outcome = status >= 500 ? "error" : status == 429 ? "throttled" : "ok";
            // Low-cardinality labels only: method + status class + outcome.
            string statusClass = status switch
            {
                >= 500 => "5xx",
                >= 400 => "4xx",
                >= 300 => "3xx",
                _ => "2xx",
            };

            TagList tags = new()
            {
                { "method", method },
                { "status_class", statusClass },
                { "outcome", outcome },
            };
            EcosystemMetrics.HttpRequests.Add(1, tags);
            EcosystemMetrics.HttpDurationMs.Record(sw.Elapsed.TotalMilliseconds, tags);
            if (status >= 500)
            {
                EcosystemMetrics.HttpErrors.Add(1, new TagList { { "method", method } });
            }
        }
    }
}
