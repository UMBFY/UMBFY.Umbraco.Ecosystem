using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UMBFY.Ecosystem.Application.Contracts;
using UMBFY.Ecosystem.Admin.Security;

namespace UMBFY.Ecosystem.Admin.Clients;

public sealed class AdminAuthHandler : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly JsonSerializerOptions _json;

    public AdminAuthHandler(
        IHttpContextAccessor httpContextAccessor,
        IHttpClientFactory httpClientFactory,
        IOptions<AdminOptions> options,
        JsonSerializerOptions json)
    {
        _httpContextAccessor = httpContextAccessor;
        _httpClientFactory = httpClientFactory;
        _ = options;
        _json = json;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        HttpContext? httpContext = _httpContextAccessor.HttpContext;
        string? token = httpContext?.User.FindFirstValue(AdminClaimTypes.AccessToken);
        string? refresh = httpContext?.User.FindFirstValue(AdminClaimTypes.RefreshToken);

        if (httpContext is not null
            && !string.IsNullOrWhiteSpace(refresh)
            && ShouldRefresh(httpContext))
        {
            AdminAuthResponseDto? refreshed = await TryRefreshAsync(refresh, cancellationToken).ConfigureAwait(false);
            if (refreshed is not null)
            {
                await AdminSignIn.SignInAsync(httpContext, refreshed).ConfigureAwait(false);
                token = refreshed.AccessToken;
            }
        }

        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        string? sessionId = httpContext?.User.FindFirstValue(AdminClaimTypes.SessionId);
        if (!string.IsNullOrWhiteSpace(sessionId)
            && !request.Headers.Contains(AdminSession.SessionHeader))
        {
            request.Headers.TryAddWithoutValidation(AdminSession.SessionHeader, sessionId);
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static bool ShouldRefresh(HttpContext httpContext)
    {
        string? expValue = httpContext.User.FindFirstValue(AdminClaimTypes.AccessTokenExpires);
        if (!DateTimeOffset.TryParse(expValue, out DateTimeOffset exp))
        {
            return true;
        }

        return exp <= DateTimeOffset.UtcNow.AddMinutes(2);
    }

    private async Task<AdminAuthResponseDto?> TryRefreshAsync(string refreshToken, CancellationToken cancellationToken)
    {
        try
        {
            HttpClient client = _httpClientFactory.CreateClient("AdminApiAnonymous");
            using HttpResponseMessage response = await client
                .PostAsJsonAsync("api/admin/v1/auth/refresh", new { refreshToken }, _json, cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadFromJsonAsync<AdminAuthResponseDto>(_json, cancellationToken)
                .ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }
}
