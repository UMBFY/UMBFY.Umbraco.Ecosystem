using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Collaboration.Contracts;

namespace UMBFY.Umbraco.Collaboration.Changes;

/// <summary>
/// Coalesces Saved vs Published within a single HTTP request without timers.
/// Save handlers schedule; publish handlers mark the resource; pending saves flush on response completion.
/// Non-HTTP callers should invoke <see cref="FlushDeferredAsync"/> after the notification cascade.
/// </summary>
public sealed class ChangeNotificationCoalescer : IChangeNotificationCoalescer
{
    private static readonly object FlushRegisteredKey = new();

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly ILogger<ChangeNotificationCoalescer> _logger;
    private readonly AsyncLocal<RequestBucket?> _bucket = new();

    public ChangeNotificationCoalescer(
        IHttpContextAccessor httpContextAccessor,
        ILogger<ChangeNotificationCoalescer> logger)
    {
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void ScheduleSaved(Func<CancellationToken, Task> emitSavedAsync)
    {
        ArgumentNullException.ThrowIfNull(emitSavedAsync);
        RequestBucket bucket = GetOrCreateBucket();
        bucket.PendingSaves.Add(emitSavedAsync);

        HttpContext? http = _httpContextAccessor.HttpContext;
        if (http is not null)
        {
            EnsureFlushRegistered(http, bucket);
        }
    }

    public void NotePublished(string resourceKey)
    {
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return;
        }

        RequestBucket bucket = GetOrCreateBucket();
        bucket.PublishedResourceKeys.Add(resourceKey.Trim());
    }

    public bool WasPublishedInRequest(string resourceKey)
    {
        if (string.IsNullOrWhiteSpace(resourceKey))
        {
            return false;
        }

        RequestBucket? bucket = _bucket.Value;
        return bucket is not null
            && bucket.PublishedResourceKeys.Contains(resourceKey.Trim());
    }

    public async Task FlushDeferredAsync(CancellationToken cancellationToken = default)
    {
        RequestBucket? bucket = _bucket.Value;
        if (bucket is null)
        {
            return;
        }

        await FlushBucketAsync(bucket, cancellationToken).ConfigureAwait(false);
        if (ReferenceEquals(_bucket.Value, bucket))
        {
            _bucket.Value = null;
        }
    }

    private RequestBucket GetOrCreateBucket()
    {
        RequestBucket? bucket = _bucket.Value;
        if (bucket is not null)
        {
            return bucket;
        }

        bucket = new RequestBucket();
        _bucket.Value = bucket;
        return bucket;
    }

    private void EnsureFlushRegistered(HttpContext http, RequestBucket bucket)
    {
        if (http.Items.ContainsKey(FlushRegisteredKey))
        {
            return;
        }

        http.Items[FlushRegisteredKey] = true;
        http.Response.OnCompleted(async () =>
        {
            await FlushBucketAsync(bucket, CancellationToken.None).ConfigureAwait(false);
            if (ReferenceEquals(_bucket.Value, bucket))
            {
                _bucket.Value = null;
            }
        });
    }

    private async Task FlushBucketAsync(RequestBucket bucket, CancellationToken cancellationToken)
    {
        if (bucket.Flushed)
        {
            return;
        }

        bucket.Flushed = true;
        foreach (Func<CancellationToken, Task> pending in bucket.PendingSaves.ToArray())
        {
            try
            {
                await pending(cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "UMBFY Collaboration deferred change notification failed.");
            }
        }

        bucket.PendingSaves.Clear();
    }

    private sealed class RequestBucket
    {
        public HashSet<string> PublishedResourceKeys { get; } = new(StringComparer.OrdinalIgnoreCase);

        public List<Func<CancellationToken, Task>> PendingSaves { get; } = new();

        public bool Flushed { get; set; }
    }
}
