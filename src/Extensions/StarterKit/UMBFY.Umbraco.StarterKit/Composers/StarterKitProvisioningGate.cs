using Microsoft.AspNetCore.Http;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Holds requests back while the Starter Kit changes the schema or content at startup.
/// <para>
/// A document type save publishes its cache refresh inside the database transaction and then needs
/// Umbraco's published content type cache. A page request that is building that cache at the same moment
/// waits for the database. The two wait on each other (on SQLite until the process is restarted). Answering
/// requests with 503 for the few seconds an upgrade takes avoids the race completely. Normal starts (nothing
/// to upgrade) never close the gate.
/// </para>
/// </summary>
public sealed class StarterKitProvisioningGate
{
    /// <summary>Longest the gate stays closed, even if an upgrade never reports back.</summary>
    public static readonly TimeSpan MaxClosed = TimeSpan.FromMinutes(5);

    private readonly TimeProvider _time;
    private long _closedUntilTicks;

    public StarterKitProvisioningGate(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    /// <summary>True while an upgrade runs (and at most <see cref="MaxClosed"/> after it started).</summary>
    public bool IsClosed => _time.GetUtcNow().UtcTicks < Interlocked.Read(ref _closedUntilTicks);

    public void Close() => Interlocked.Exchange(ref _closedUntilTicks, (_time.GetUtcNow() + MaxClosed).UtcTicks);

    public void Open() => Interlocked.Exchange(ref _closedUntilTicks, 0);

    /// <summary>
    /// Static files (anything with a file extension) are always served: they never touch the content
    /// type cache, and the "updating" page and the backoffice login need them.
    /// </summary>
    public static bool AppliesTo(PathString path) =>
        !Path.HasExtension(path.Value ?? string.Empty);
}

/// <summary>Answers 503 (Retry-After: 10) while <see cref="StarterKitProvisioningGate"/> is closed.</summary>
public sealed class StarterKitProvisioningGateMiddleware
{
    private const string Page =
        "<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"robots\" content=\"noindex\">" +
        "<meta http-equiv=\"refresh\" content=\"10\"><title>Updating</title></head>" +
        "<body style=\"font-family:system-ui,sans-serif;max-width:32rem;margin:15vh auto;padding:0 1rem;line-height:1.5\">" +
        "<h1>Updating</h1><p>This website is being updated and will be back in a few seconds.</p></body></html>";

    private readonly RequestDelegate _next;
    private readonly StarterKitProvisioningGate _gate;

    public StarterKitProvisioningGateMiddleware(RequestDelegate next, StarterKitProvisioningGate gate)
    {
        _next = next;
        _gate = gate;
    }

    public Task InvokeAsync(HttpContext context)
    {
        if (!_gate.IsClosed || !StarterKitProvisioningGate.AppliesTo(context.Request.Path))
        {
            return _next(context);
        }

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.RetryAfter = "10";
        context.Response.Headers.CacheControl = "no-store";
        context.Response.ContentType = "text/html; charset=utf-8";
        return context.Response.WriteAsync(Page);
    }
}
