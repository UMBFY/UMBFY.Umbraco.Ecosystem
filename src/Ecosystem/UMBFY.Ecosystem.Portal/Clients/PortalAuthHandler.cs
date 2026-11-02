using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Portal.Models;
using UMBFY.Ecosystem.Portal.Security;

namespace UMBFY.Ecosystem.Portal.Clients;

/// <summary>
/// Attaches the server-held API access token and org preference header.
/// Refreshes short-lived access tokens using the refresh session when near expiry.
/// </summary>
public sealed class PortalAuthHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IOptions<PortalOptions> _options;
    private readonly JsonSerializerOptions _json;

    public PortalAuthHandler(
        IHttpContextAccessor httpContextAccessor,
        IHttpClientFactory httpClientFactory,
        IOptions<PortalOptions> options,
        JsonSerializerOptions json)
    {
        _httpContextAccessor = httpContextAccessor;
        _httpClientFactory = httpClientFactory;
        _options = options;
        _json = json;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        HttpContext? httpContext = _httpContextAccessor.HttpContext;
        string? token = httpContext?.User.FindFirstValue(PortalClaimTypes.AccessToken);
        string? refresh = httpContext?.User.FindFirstValue(PortalClaimTypes.RefreshToken);

        if (httpContext is not null
            && !string.IsNullOrWhiteSpace(refresh)
            && ShouldRefresh(httpContext))
        {
            AuthResponseDto? refreshed = await TryRefreshAsync(refresh, cancellationToken).ConfigureAwait(false);
            if (refreshed is not null)
            {
                PortalSession session = httpContext.RequestServices.GetRequiredService<PortalSession>();
                await PortalSignIn.SignInAsync(httpContext, refreshed, session).ConfigureAwait(false);
                token = refreshed.AccessToken;
            }
        }

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        string? sessionId = httpContext?.User.FindFirstValue(PortalClaimTypes.SessionId);
        if (!string.IsNullOrWhiteSpace(sessionId)
            && !request.Headers.Contains(PortalSession.SessionHeader))
        {
            request.Headers.TryAddWithoutValidation(PortalSession.SessionHeader, sessionId);
        }

        string? orgId = httpContext?.Request.Cookies[PortalSession.OrganizationCookie]
            ?? httpContext?.User.FindFirstValue(PortalClaimTypes.ActiveOrganizationId);
        if (!string.IsNullOrWhiteSpace(orgId)
            && Guid.TryParse(orgId, out _)
            && !request.Headers.Contains(PortalSession.OrganizationHeader))
        {
            request.Headers.TryAddWithoutValidation(PortalSession.OrganizationHeader, orgId);
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static bool ShouldRefresh(HttpContext httpContext)
    {
        string? expValue = httpContext.User.FindFirstValue(PortalClaimTypes.AccessTokenExpires);
        if (!DateTimeOffset.TryParse(expValue, out DateTimeOffset exp))
        {
            return true;
        }

        return exp <= DateTimeOffset.UtcNow.AddMinutes(2);
    }

    private async Task<AuthResponseDto?> TryRefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            HttpClient client = _httpClientFactory.CreateClient("PortalApiAnonymous");
            using HttpResponseMessage response = await client
                .PostAsJsonAsync("api/portal/v1/auth/refresh", new { refreshToken }, _json, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<AuthResponseDto>(_json, cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }
}
