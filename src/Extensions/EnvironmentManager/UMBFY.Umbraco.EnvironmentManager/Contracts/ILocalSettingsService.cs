using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;

namespace UMBFY.Umbraco.EnvironmentManager.Contracts;

/// <summary>
/// Reads and writes the local installation settings an administrator may own from the backoffice,
/// and explains where each effective value came from.
/// </summary>
public interface ILocalSettingsService
{
    /// <summary>Settings currently stored in the database (may be empty).</summary>
    Task<LocalSettings> GetStoredAsync(CancellationToken cancellationToken = default);

    /// <summary>The effective options in force right now, after configuration and database layering.</summary>
    EnvironmentManagerOptions GetEffectiveOptions();

    /// <summary>Per-key effective value plus provenance and whether the backoffice may change it.</summary>
    IReadOnlyList<EffectiveSetting> DescribeEffectiveSettings();

    /// <summary>A suggested identity for a site that has not been named yet.</summary>
    string SuggestLocalIdentity();

    /// <summary>
    /// Saves backoffice-owned settings. Keys pinned in configuration are rejected rather than
    /// silently ignored, so the UI can explain why a field is locked.
    /// </summary>
    Task<LocalSettingsSaveResult> SaveAsync(
        LocalSettings settings,
        string actor,
        CancellationToken cancellationToken = default);
}

/// <param name="Succeeded">False when validation or a configuration pin rejected the change.</param>
/// <param name="Settings">Stored settings after the attempt.</param>
/// <param name="ErrorCode">Stable error code for the client.</param>
/// <param name="Error">Human-readable rejection reason.</param>
public sealed record LocalSettingsSaveResult(
    bool Succeeded,
    LocalSettings Settings,
    string? ErrorCode = null,
    string? Error = null)
{
    public static LocalSettingsSaveResult Ok(LocalSettings settings) => new(true, settings);

    public static LocalSettingsSaveResult Fail(LocalSettings current, string errorCode, string error) =>
        new(false, current, errorCode, error);
}
