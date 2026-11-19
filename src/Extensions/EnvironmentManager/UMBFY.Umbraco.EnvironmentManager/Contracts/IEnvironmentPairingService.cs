using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// One-paste environment pairing: the environment to be read issues a code, the managing
/// environment redeems it. Registration still goes through the normal registry validation and
/// SSRF policy — pairing removes transcription, not safety checks.
/// </summary>
public interface IEnvironmentPairingService
{
    Task<PairingIssueResult> IssueAsync(
        PairingIssueRequest request,
        string actor,
        CancellationToken cancellationToken = default);

    Task<PairingRedeemResult> RedeemAsync(
        PairingRedeemRequest request,
        string actor,
        CancellationToken cancellationToken = default);
}

/// <param name="BaseUrl">Public base URL peers should call. Falls back to the current request origin.</param>
/// <param name="Lifetime">Validity window; defaults to <see cref="PairingCode.DefaultLifetime" />.</param>
public sealed record PairingIssueRequest(Uri? BaseUrl = null, TimeSpan? Lifetime = null);

/// <param name="Code">The token to copy into the managing environment.</param>
/// <param name="Identity">Logical identity advertised by this environment.</param>
/// <param name="EnvironmentType">Environment type advertised by this environment.</param>
/// <param name="BaseUrl">Base URL embedded in the code.</param>
/// <param name="ExpiresUtc">When the code stops being redeemable.</param>
/// <param name="CredentialReference">Reference of the stored inbound credential.</param>
/// <param name="Warnings">Non-fatal issues (plain HTTP, placeholder identity, loopback URL …).</param>
public sealed record PairingIssueResult(
    string Code,
    string Identity,
    string EnvironmentType,
    Uri BaseUrl,
    DateTimeOffset ExpiresUtc,
    string CredentialReference,
    IReadOnlyList<string> Warnings);

/// <param name="Code">Pasted pairing code.</param>
/// <param name="NameOverride">Optional display name instead of the code's suggestion.</param>
/// <param name="CreateRouteFromLocal">Create a promotion route Local → paired environment.</param>
/// <param name="CreateRouteToLocal">Create a promotion route paired environment → Local.</param>
public sealed record PairingRedeemRequest(
    string Code,
    string? NameOverride = null,
    bool CreateRouteFromLocal = false,
    bool CreateRouteToLocal = false);

/// <param name="Succeeded">False when the code was rejected or the environment could not be registered.</param>
/// <param name="Environment">Registered (or updated) environment on success.</param>
/// <param name="Probe">Connectivity probe performed immediately after registration.</param>
/// <param name="ReplacedExisting">True when an existing registration for the same identity was updated.</param>
/// <param name="RouteIds">Promotion routes created as part of the redeem.</param>
/// <param name="RouteWarning">
/// Set when routes were requested but could not be created, so the caller can say so instead of
/// leaving the operator to discover it later from a blocked promotion.
/// </param>
/// <param name="ErrorCode">Stable error code when the redeem failed.</param>
/// <param name="Error">Human-readable failure reason.</param>
public sealed record PairingRedeemResult(
    bool Succeeded,
    ManagedEnvironment? Environment,
    ConnectionProbeResult? Probe,
    bool ReplacedExisting,
    IReadOnlyList<Guid> RouteIds,
    string? RouteWarning = null,
    string? ErrorCode = null,
    string? Error = null)
{
    public static PairingRedeemResult Fail(string errorCode, string error) =>
        new(false, null, null, false, Array.Empty<Guid>(), null, errorCode, error);
}
