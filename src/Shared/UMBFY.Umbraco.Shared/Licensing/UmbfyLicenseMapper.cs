using UMBFY.Umbraco.Shared.Ecosystem;

namespace UMBFY.Umbraco.Shared.Licensing;

/// <summary>
/// Maps Ecosystem installation license DTOs / status strings into <see cref="UmbfyLicenseInfo"/>.
/// </summary>
public static class UmbfyLicenseMapper
{
    /// <summary>
    /// Maps a remote installation license DTO. Prefer <see cref="UmbfyInstallationLicenseDto.Status"/>;
    /// falls back to <see cref="UmbfyInstallationLicenseDto.HumanStatus"/> when Status is empty.
    /// </summary>
    public static UmbfyLicenseInfo FromInstallationLicense(
        UmbfyInstallationLicenseDto license,
        DateTimeOffset utcNow,
        DateTimeOffset? lastValidatedUtc = null)
    {
        ArgumentNullException.ThrowIfNull(license);

        string packageId = string.IsNullOrWhiteSpace(license.PackageId)
            ? string.Empty
            : license.PackageId.Trim();

        UmbfyLicenseState state = MapState(license.Status, license.HumanStatus, license.ValidToUtc, utcNow);
        bool usable = IsUsableState(state);

        return new UmbfyLicenseInfo
        {
            PackageId = packageId,
            State = state,
            IsUsable = usable,
            // UmbfyLicenseInfo has carried a LicenseId all along and nothing ever set it, so the
            // Licensing panel showed "License id —" for every portal-licensed site. It is the value a
            // customer quotes in a support ticket, and the one an operator matches against Admin.
            LicenseId = license.LicenseId == Guid.Empty ? null : license.LicenseId.ToString("D"),
            ValidUntil = license.ValidToUtc,
            Reason = BuildReason(state, license.HumanStatus, license.ValidToUtc),
            LastValidatedUtc = lastValidatedUtc ?? utcNow,
            PlanName = license.PlanName,
            ManageSubscriptionUrl = license.ManageSubscriptionUrl,
            Capabilities = license.Capabilities?.Where(c => !string.IsNullOrWhiteSpace(c)).Select(c => c.Trim()).ToArray(),
            SiteAllowance = license.SiteAllowance,
            Limits = license.Limits,
        };
    }

    /// <summary>
    /// Maps raw status / human-status strings (case-insensitive).
    /// </summary>
    public static UmbfyLicenseState MapState(
        string? status,
        string? humanStatus,
        DateTimeOffset? validToUtc,
        DateTimeOffset utcNow)
    {
        string primary = FirstNonEmpty(status, humanStatus);

        if (string.IsNullOrWhiteSpace(primary))
        {
            return UmbfyLicenseState.Unknown;
        }

        UmbfyLicenseState fromToken = MapToken(primary);

        // HumanStatus "ExpiringSoon" maps to Active (still usable) unless ValidTo already passed.
        if (fromToken == UmbfyLicenseState.Active
            && validToUtc is { } ended
            && ended < utcNow)
        {
            return UmbfyLicenseState.Expired;
        }

        // Explicit Grace stays Grace even if ValidTo is in the past (grace window).
        if (fromToken is UmbfyLicenseState.Active or UmbfyLicenseState.Trial
            && string.Equals(humanStatus, "Grace", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Grace;
        }

        return fromToken;
    }

    public static bool IsUsableState(UmbfyLicenseState state) =>
        state is UmbfyLicenseState.Active
            or UmbfyLicenseState.Trial
            or UmbfyLicenseState.Grace;

    private static UmbfyLicenseState MapToken(string token)
    {
        string normalized = token.Trim();

        if (normalized.Equals("Active", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("ExpiringSoon", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("Expiring", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Active;
        }

        if (normalized.Equals("Trial", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Trial;
        }

        if (normalized.Equals("Grace", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Grace;
        }

        if (normalized.Equals("Expired", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Expired;
        }

        if (normalized.Equals("Suspended", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Suspended;
        }

        if (normalized.Equals("Revoked", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("Invalid", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Revoked;
        }

        if (normalized.Equals("Unavailable", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Unavailable;
        }

        if (normalized.Equals("Unlicensed", StringComparison.OrdinalIgnoreCase)
            || normalized.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Unlicensed;
        }

        if (normalized.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
        {
            return UmbfyLicenseState.Unknown;
        }

        // Unknown remote token — do not invent Active.
        return UmbfyLicenseState.Unknown;
    }

    private static string BuildReason(
        UmbfyLicenseState state,
        string? humanStatus,
        DateTimeOffset? validToUtc) =>
        state switch
        {
            UmbfyLicenseState.Active when string.Equals(humanStatus, "ExpiringSoon", StringComparison.OrdinalIgnoreCase)
                => validToUtc is { } until
                    ? $"License is active but ends soon ({until:u})."
                    : "License is active but ends soon.",
            UmbfyLicenseState.Active => "License is active.",
            UmbfyLicenseState.Trial => "Trial license is active.",
            UmbfyLicenseState.Grace => "License is in a grace period.",
            UmbfyLicenseState.Expired => "License has expired.",
            UmbfyLicenseState.Suspended => "License is suspended.",
            UmbfyLicenseState.Revoked => "License has been revoked.",
            UmbfyLicenseState.Unlicensed => "No license is assigned for this package.",
            UmbfyLicenseState.Unavailable => "License status is temporarily unavailable.",
            _ => "License status is unknown.",
        };

    private static string FirstNonEmpty(params string?[] values)
    {
        foreach (string? value in values)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }

        return string.Empty;
    }
}
