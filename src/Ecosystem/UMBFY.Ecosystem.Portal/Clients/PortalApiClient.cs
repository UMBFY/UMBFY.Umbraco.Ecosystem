using System.Net;
using System.Text.Json;
using UMBFY.Ecosystem.Portal.Models;

namespace UMBFY.Ecosystem.Portal.Clients;

public interface IPortalApiClient
{
    Task<RegisterResponseDto?> RegisterAsync(
        string email,
        string displayName,
        string password,
        string organizationName,
        CancellationToken cancellationToken = default);

    Task<AuthResponseDto?> LoginAsync(string email, string password, CancellationToken cancellationToken = default);

    Task VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default);

    Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default);

    Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default);

    Task ResetPasswordAsync(string email, string token, string newPassword, CancellationToken cancellationToken = default);

    Task<AuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task ChangePasswordAsync(string currentPassword, string newPassword, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalAuthSessionDto>> ListSessionsAsync(CancellationToken cancellationToken = default);

    Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default);

    Task RevokeOtherSessionsAsync(Guid currentSessionId, CancellationToken cancellationToken = default);

    Task LogoutAsync(Guid? currentSessionId, CancellationToken cancellationToken = default);

    Task<PortalUserDto?> MeAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalOrganizationDto>> ListOrganizationsAsync(CancellationToken cancellationToken = default);

    Task<PortalOrganizationDto?> GetOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalDashboardDto?> GetDashboardAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalInstallationDto>> ListInstallationsAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalInstallationDto?> GetInstallationAsync(Guid organizationId, Guid installationId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalPackageDto>> ListPackagesAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalPackageDto?> GetPackageAsync(Guid organizationId, string packageId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalLicenseDto>> ListLicensesAsync(Guid organizationId, string? status = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PortalSupportDto>> ListSupportAsync(Guid organizationId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> GetSupportAsync(Guid organizationId, Guid submissionId, CancellationToken cancellationToken = default);

    Task<PortalSupportDto?> CreateSupportAsync(Guid organizationId, CreateSupportRequest request, CancellationToken cancellationToken = default);
}

public sealed class PortalApiException : Exception
{
    public PortalApiException(HttpStatusCode statusCode, string message, string? code = null)
        : base(message)
    {
        StatusCode = statusCode;
        Code = code;
    }

    public HttpStatusCode StatusCode { get; }

    public string? Code { get; }
}

public sealed class PortalApiClient : IPortalApiClient
{
    private readonly HttpClient _http;
    private readonly JsonSerializerOptions _json;

    public PortalApiClient(HttpClient http, JsonSerializerOptions json)
    {
        _http = http;
        _json = json;
    }

    public Task<RegisterResponseDto?> RegisterAsync(
        string email,
        string displayName,
        string password,
        string organizationName,
        CancellationToken cancellationToken = default) =>
        PostAsync<RegisterResponseDto>(
            "api/portal/v1/auth/register",
            new { email, displayName, password, organizationName },
            cancellationToken);

    public Task<AuthResponseDto?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default) =>
        PostAsync<AuthResponseDto>("api/portal/v1/auth/login", new { email, password }, cancellationToken);

    public async Task VerifyEmailAsync(string email, string token, CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/portal/v1/auth/verify-email", new { email, token }, cancellationToken)
            .ConfigureAwait(false);

    public async Task ResendVerificationAsync(string email, CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/portal/v1/auth/resend-verification", new { email }, cancellationToken)
            .ConfigureAwait(false);

    public async Task ForgotPasswordAsync(string email, CancellationToken cancellationToken = default) =>
        await PostAsync<object>("api/portal/v1/auth/forgot-password", new { email }, cancellationToken)
            .ConfigureAwait(false);

    public async Task ResetPasswordAsync(
        string email,
        string token,
        string newPassword,
        CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/portal/v1/auth/reset-password",
                new { email, token, newPassword },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<AuthResponseDto?> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default) =>
        PostAsync<AuthResponseDto>("api/portal/v1/auth/refresh", new { refreshToken }, cancellationToken);

    public async Task ChangePasswordAsync(
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/portal/v1/auth/change-password",
                new { currentPassword, newPassword },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<IReadOnlyList<PortalAuthSessionDto>> ListSessionsAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<PortalAuthSessionDto>("api/portal/v1/auth/sessions", cancellationToken);

    public async Task RevokeSessionAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>($"api/portal/v1/auth/sessions/{sessionId:D}/revoke", new { }, cancellationToken)
            .ConfigureAwait(false);

    public async Task RevokeOtherSessionsAsync(Guid currentSessionId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/portal/v1/auth/sessions/revoke-others",
                new { currentSessionId },
                cancellationToken)
            .ConfigureAwait(false);

    public async Task LogoutAsync(Guid? currentSessionId, CancellationToken cancellationToken = default) =>
        await PostAsync<object>(
                "api/portal/v1/auth/logout",
                new { currentSessionId = currentSessionId ?? Guid.Empty },
                cancellationToken)
            .ConfigureAwait(false);

    public Task<PortalUserDto?> MeAsync(CancellationToken cancellationToken = default) =>
        GetAsync<PortalUserDto>("api/portal/v1/auth/me", cancellationToken);

    public Task<IReadOnlyList<PortalOrganizationDto>> ListOrganizationsAsync(CancellationToken cancellationToken = default) =>
        GetListAsync<PortalOrganizationDto>("api/portal/v1/organizations", cancellationToken);

    public Task<PortalOrganizationDto?> GetOrganizationAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetAsync<PortalOrganizationDto>($"api/portal/v1/organizations/{organizationId:D}", cancellationToken);

    public Task<IReadOnlyList<PortalMemberDto>> ListMembersAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetListAsync<PortalMemberDto>($"api/portal/v1/organizations/{organizationId:D}/members", cancellationToken);

    public Task<PortalDashboardDto?> GetDashboardAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetAsync<PortalDashboardDto>($"api/portal/v1/organizations/{organizationId:D}/dashboard", cancellationToken);

    public Task<IReadOnlyList<PortalInstallationDto>> ListInstallationsAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetListAsync<PortalInstallationDto>($"api/portal/v1/organizations/{organizationId:D}/installations", cancellationToken);

    public Task<PortalInstallationDto?> GetInstallationAsync(
        Guid organizationId,
        Guid installationId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalInstallationDto>(
            $"api/portal/v1/organizations/{organizationId:D}/installations/{installationId:D}",
            cancellationToken);

    public Task<IReadOnlyList<PortalPackageDto>> ListPackagesAsync(Guid organizationId, CancellationToken cancellationToken = default) =>
        GetListAsync<PortalPackageDto>($"api/portal/v1/organizations/{organizationId:D}/packages", cancellationToken);

    public Task<PortalPackageDto?> GetPackageAsync(
        Guid organizationId,
        string packageId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalPackageDto>(
            $"api/portal/v1/organizations/{organizationId:D}/packages/{Uri.EscapeDataString(packageId)}",
            cancellationToken);

    public Task<IReadOnlyList<PortalLicenseDto>> ListLicensesAsync(
        Guid organizationId,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        string path = $"api/portal/v1/organizations/{organizationId:D}/licenses";
        if (!string.IsNullOrWhiteSpace(status))
        {
            path += "?status=" + Uri.EscapeDataString(status);
        }

        return GetListAsync<PortalLicenseDto>(path, cancellationToken);
    }

    public Task<IReadOnlyList<PortalSupportDto>> ListSupportAsync(
        Guid organizationId,
        CancellationToken cancellationToken = default) =>
        GetListAsync<PortalSupportDto>($"api/portal/v1/organizations/{organizationId:D}/support", cancellationToken);

    public Task<PortalSupportDto?> GetSupportAsync(
        Guid organizationId,
        Guid submissionId,
        CancellationToken cancellationToken = default) =>
        GetAsync<PortalSupportDto>(
            $"api/portal/v1/organizations/{organizationId:D}/support/{submissionId:D}",
            cancellationToken);

    public Task<PortalSupportDto?> CreateSupportAsync(
        Guid organizationId,
        CreateSupportRequest request,
        CancellationToken cancellationToken = default) =>
        PostAsync<PortalSupportDto>(
            $"api/portal/v1/organizations/{organizationId:D}/support",
            request,
            cancellationToken);

    private async Task<T?> GetAsync<T>(string path, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http.GetAsync(path, cancellationToken).ConfigureAwait(false);
        return await ReadAsync<T>(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<T>> GetListAsync<T>(string path, CancellationToken cancellationToken)
    {
        T[]? items = await GetAsync<T[]>(path, cancellationToken).ConfigureAwait(false);
        return items ?? [];
    }

    private async Task<T?> PostAsync<T>(string path, object body, CancellationToken cancellationToken)
    {
        using HttpResponseMessage response = await _http
            .PostAsJsonAsync(path, body, _json, cancellationToken)
            .ConfigureAwait(false);
        return await ReadAsync<T>(response, cancellationToken).ConfigureAwait(false);
    }

    private async Task<T?> ReadAsync<T>(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (response.StatusCode is HttpStatusCode.NotFound)
        {
            return default;
        }

        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            string? code = null;
            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
                if (doc.RootElement.TryGetProperty("code", out JsonElement codeEl))
                {
                    code = codeEl.GetString();
                }

                if (doc.RootElement.TryGetProperty("error", out JsonElement errorEl))
                {
                    string? error = errorEl.GetString();
                    if (!string.IsNullOrWhiteSpace(error))
                    {
                        throw new PortalApiException(response.StatusCode, error, code);
                    }
                }
            }
            catch (PortalApiException)
            {
                throw;
            }
            catch (JsonException)
            {
                // fall through
            }

            throw new PortalApiException(response.StatusCode, "You do not have access to this resource.", code);
        }

        if (!response.IsSuccessStatusCode)
        {
            string error = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            string message = $"Portal API returned {(int)response.StatusCode}.";
            try
            {
                using JsonDocument doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(error) ? "{}" : error);
                if (doc.RootElement.TryGetProperty("error", out JsonElement errorEl)
                    && errorEl.GetString() is { Length: > 0 } parsed)
                {
                    message = parsed;
                }
            }
            catch (JsonException)
            {
                if (!string.IsNullOrWhiteSpace(error))
                {
                    message = error;
                }
            }

            throw new PortalApiException(response.StatusCode, message);
        }

        if (response.StatusCode == HttpStatusCode.NoContent
            || typeof(T) == typeof(object))
        {
            return default;
        }

        return await response.Content.ReadFromJsonAsync<T>(_json, cancellationToken).ConfigureAwait(false);
    }
}
