using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Shared.Ecosystem;

namespace UMBFY.Umbraco.Hub.Ecosystem;

public sealed partial class HttpUmbfyEcosystemClient : IUmbfyAllowanceClient
{
    public async Task<UmbfyPackageAllowances?> GetAllowancesAsync(
        string packageId,
        CancellationToken cancellationToken = default)
    {
        AllowancesResponse? body = await AskAsync<AllowancesResponse>(
                HttpMethod.Get,
                packageId,
                suffix: string.Empty,
                references: null,
                cancellationToken)
            .ConfigureAwait(false);
        return body is null
            ? null
            : new UmbfyPackageAllowances(packageId, body.Licensed, body.PlanName, body.Allowances ?? []);
    }

    public async Task<UmbfyAllowanceReservation> ReserveAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default)
    {
        ReservationResponse? body = await AskAsync<ReservationResponse>(
                HttpMethod.Post,
                packageId,
                Suffix(key, "reserve"),
                references,
                cancellationToken)
            .ConfigureAwait(false);
        if (body is null)
        {
            return UmbfyAllowanceReservation.Unavailable;
        }

        UmbfyAllowanceOutcome outcome = body switch
        {
            { Allowed: true } => UmbfyAllowanceOutcome.Allowed,
            { Reason: "limit-reached" } => UmbfyAllowanceOutcome.LimitReached,
            { Reason: "not-licensed" } => UmbfyAllowanceOutcome.NotLicensed,
            // An answer this version does not know is not permission.
            _ => UmbfyAllowanceOutcome.Unavailable,
        };
        return new UmbfyAllowanceReservation(outcome, body.Limit, body.Used, body.Remaining, body.PlanName);
    }

    public Task<bool> ConfirmAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default) =>
        SettleAsync(packageId, key, "confirm", references, cancellationToken);

    public Task<bool> ReleaseAsync(
        string packageId,
        string key,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken = default) =>
        SettleAsync(packageId, key, "release", references, cancellationToken);

    private async Task<bool> SettleAsync(
        string packageId,
        string key,
        string action,
        IReadOnlyCollection<string> references,
        CancellationToken cancellationToken)
    {
        if (AllowancePath(packageId) is not { } path)
        {
            return false;
        }

        UmbfySubmissionResult result = await SendAuthenticatedAsync(
                HttpMethod.Post,
                path + Suffix(key, action),
                new { references },
                cancellationToken)
            .ConfigureAwait(false);
        return result.Mode == UmbfySubmissionMode.RemoteSubmitted;
    }

    private async Task<T?> AskAsync<T>(
        HttpMethod method,
        string packageId,
        string suffix,
        IReadOnlyCollection<string>? references,
        CancellationToken cancellationToken)
        where T : class
    {
        if (AllowancePath(packageId) is not { } path)
        {
            return null;
        }

        UmbfyEcosystemOptions options = _options.Value;
        try
        {
            using HttpResponseMessage response = await SendWithRetriesAsync(
                    () =>
                    {
                        HttpRequestMessage message = new(method, path + suffix);
                        if (references is not null)
                        {
                            message.Content = JsonContent.Create(new { references }, options: JsonOptions);
                        }

                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Key", options.InstallationKey!.Value.ToString("D"));
                        message.Headers.TryAddWithoutValidation("X-UMBFY-Installation-Credential", options.Credential);
                        return message;
                    },
                    cancellationToken)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("UMBFY Ecosystem answered {StatusCode} to an allowance request.", (int)response.StatusCode);
                return null;
            }

            return await response.Content.ReadFromJsonAsync<T>(JsonOptions, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException
            && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "UMBFY Ecosystem allowance request failed.");
            return null;
        }
    }

    /// <summary>Null when this website is not registered with the portal.</summary>
    private string? AllowancePath(string packageId)
    {
        UmbfyEcosystemOptions options = _options.Value;
        return _httpClient.BaseAddress is null
            || options.InstallationId is not { } installationId
            || installationId == Guid.Empty
            || options.InstallationKey is not { } key
            || key == Guid.Empty
            || string.IsNullOrWhiteSpace(options.Credential)
                ? null
                : $"api/v1/installations/{installationId:D}/packages/{Uri.EscapeDataString(packageId)}/allowances";
    }

    private static string Suffix(string key, string action) => $"/{Uri.EscapeDataString(key)}/{action}";

    private sealed class AllowancesResponse
    {
        public bool Licensed { get; set; }

        public string? PlanName { get; set; }

        public List<UmbfyAllowance>? Allowances { get; set; }
    }

    private sealed class ReservationResponse
    {
        public bool Allowed { get; set; }

        public string? Reason { get; set; }

        public string? PlanName { get; set; }

        public int? Limit { get; set; }

        public int Used { get; set; }

        public int? Remaining { get; set; }
    }
}
