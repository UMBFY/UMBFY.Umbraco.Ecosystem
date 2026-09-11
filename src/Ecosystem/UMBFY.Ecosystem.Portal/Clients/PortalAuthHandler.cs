using System.Net.Http.Headers;
using System.Security.Claims;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Clients;

public sealed class PortalAuthHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public PortalAuthHandler(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        HttpContext? httpContext = _httpContextAccessor.HttpContext;
        string? token = httpContext?.User.FindFirstValue(PortalClaimTypes.AccessToken);
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        string? orgId = httpContext?.Request.Cookies[PortalSession.OrganizationCookie]
            ?? httpContext?.User.FindFirstValue(PortalClaimTypes.ActiveOrganizationId);
        if (!string.IsNullOrWhiteSpace(orgId)
            && Guid.TryParse(orgId, out _)
            && !request.Headers.Contains(PortalSession.OrganizationHeader))
        {
            request.Headers.TryAddWithoutValidation(PortalSession.OrganizationHeader, orgId);
        }

        return base.SendAsync(request, cancellationToken);
    }
}
