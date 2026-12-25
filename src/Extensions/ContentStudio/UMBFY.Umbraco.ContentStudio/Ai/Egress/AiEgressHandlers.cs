using System.Net;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;

namespace UMBFY.Umbraco.ContentStudio.Ai.Egress;

/// <summary>Request options shared by the egress handlers.</summary>
public static class AiEgressRequestOptions
{
    /// <summary>Header names that carry credential material; stripped from any redirected request.</summary>
    public static readonly HttpRequestOptionsKey<string[]> CredentialHeaderNames = new("UMBFY.ContentStudio.AiEgress.CredentialHeaders");
}

/// <summary>Outermost handler: every request URI passes the endpoint validator before anything is sent.</summary>
public sealed class AiEgressPolicyHandler : DelegatingHandler
{
    private readonly AiOutboundEndpointValidator _validator;

    public AiEgressPolicyHandler(AiOutboundEndpointValidator validator)
    {
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        AiEndpointValidationResult result = _validator.Validate(request.RequestUri);
        if (!result.IsValid)
            throw new AiEgressBlockedException(result.Error ?? "The outbound request was blocked by policy.");

        return base.SendAsync(request, cancellationToken);
    }
}

/// <summary>
/// Follows at most three same-scheme, same-host, same-port redirects for GET/HEAD only (adapted from Environment
/// Manager's <c>SameHostRedirectHandler</c>). Credential headers are never forwarded to a redirect target.
/// Requires the primary handler to disable automatic redirects.
/// </summary>
public sealed class AiSameHostRedirectHandler : DelegatingHandler
{
    private const int MaxHops = 3;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        Uri? current = request.RequestUri;
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        int hops = 0;
        while (IsRedirect(response.StatusCode))
        {
            Uri? location = response.Headers.Location;
            response.Dispose();

            if (hops >= MaxHops)
                throw new AiEgressBlockedException("Too many redirects.");
            if (request.Method != HttpMethod.Get && request.Method != HttpMethod.Head)
                throw new AiEgressBlockedException("Redirects are only followed for GET and HEAD requests.");
            if (location is null || current is null)
                throw new AiEgressBlockedException("Redirect response did not include a Location header.");

            if (!location.IsAbsoluteUri)
                location = new Uri(current, location);

            if (!string.Equals(location.Scheme, current.Scheme, StringComparison.OrdinalIgnoreCase)
                || !string.Equals(location.IdnHost, current.IdnHost, StringComparison.OrdinalIgnoreCase)
                || location.Port != current.Port)
            {
                throw new AiEgressBlockedException("Redirect to a different scheme, host or port was blocked.");
            }

            if (!string.IsNullOrEmpty(location.UserInfo))
                throw new AiEgressBlockedException("Redirect target contained embedded credentials.");

            using var redirect = new HttpRequestMessage(request.Method, location);
            HashSet<string> stripped = CredentialHeaders(request);
            foreach (KeyValuePair<string, IEnumerable<string>> header in request.Headers)
            {
                if (!stripped.Contains(header.Key))
                    redirect.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }

            response = await base.SendAsync(redirect, cancellationToken).ConfigureAwait(false);
            current = location;
            hops++;
        }

        return response;
    }

    private static HashSet<string> CredentialHeaders(HttpRequestMessage request)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Authorization", "Proxy-Authorization", "Cookie" };
        if (request.Options.TryGetValue(AiEgressRequestOptions.CredentialHeaderNames, out string[]? extra))
        {
            foreach (string name in extra)
                names.Add(name);
        }

        return names;
    }

    private static bool IsRedirect(HttpStatusCode statusCode) =>
        statusCode is HttpStatusCode.Moved
            or HttpStatusCode.Redirect
            or HttpStatusCode.RedirectMethod
            or HttpStatusCode.TemporaryRedirect
            or HttpStatusCode.PermanentRedirect;
}

/// <summary>Bounds response bodies so a hostile or broken endpoint cannot exhaust memory.</summary>
public sealed class AiResponseSizeLimitHandler : DelegatingHandler
{
    private readonly long _maxBytes;

    public AiResponseSizeLimitHandler(long maxBytes)
    {
        _maxBytes = maxBytes > 0 ? maxBytes : 2_000_000;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        long maxBytes = request.Options.TryGetValue(AiImageResponse.IsImageCall, out bool image) && image
            ? Math.Max(_maxBytes, AiImageResponse.MaxResponseBytes)
            : _maxBytes;
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        HttpContent? content = response.Content;
        if (content is null)
            return response;

        if (content.Headers.ContentLength is long declared && declared > maxBytes)
        {
            response.Dispose();
            throw new AiEgressBlockedException("The provider response exceeded the configured maximum size.");
        }

        Stream inner = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        var limited = new StreamContent(new LimitedReadStream(inner, maxBytes));
        foreach (KeyValuePair<string, IEnumerable<string>> header in content.Headers)
            limited.Headers.TryAddWithoutValidation(header.Key, header.Value);
        response.Content = limited;
        return response;
    }

    private sealed class LimitedReadStream(Stream inner, long maxBytes) : Stream
    {
        private long _read;

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => _read; set => throw new NotSupportedException(); }

        public override int Read(byte[] buffer, int offset, int count) => Count(inner.Read(buffer, offset, count));

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) =>
            Count(await inner.ReadAsync(buffer, cancellationToken).ConfigureAwait(false));

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) =>
            ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

        public override void Flush()
        {
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
                inner.Dispose();
            base.Dispose(disposing);
        }

        private int Count(int read)
        {
            _read += read;
            if (_read > maxBytes)
                throw new AiEgressBlockedException("The provider response exceeded the configured maximum size.");
            return read;
        }
    }
}
