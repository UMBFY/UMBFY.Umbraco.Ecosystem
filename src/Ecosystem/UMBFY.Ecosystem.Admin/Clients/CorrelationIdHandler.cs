using UMBFY.Ecosystem.Admin.Security;

namespace UMBFY.Ecosystem.Admin.Clients;

/// <summary>
/// Forwards the inbound <c>X-Correlation-ID</c> on outbound Ecosystem API calls.
/// </summary>
public sealed class CorrelationIdHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CorrelationIdHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor ?? throw new ArgumentNullException(nameof(httpContextAccessor));
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!request.Headers.Contains(AdminCorrelation.HeaderName))
        {
            HttpContext? httpContext = _httpContextAccessor.HttpContext;
            string correlationId = httpContext is null
                ? Guid.NewGuid().ToString("N")
                : AdminCorrelation.GetOrCreate(httpContext);
            request.Headers.TryAddWithoutValidation(AdminCorrelation.HeaderName, correlationId);
        }

        return base.SendAsync(request, cancellationToken);
    }
}