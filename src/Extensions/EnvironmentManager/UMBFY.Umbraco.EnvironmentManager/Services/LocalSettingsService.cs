using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Onboarding;
using UMBFY.Umbraco.Shared;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>
/// Backoffice-owned configuration. Lets an implementor finish setup from the UI while keeping
/// configuration authoritative wherever it is pinned, and reports provenance for every field.
/// </summary>
public sealed partial class LocalSettingsService : ILocalSettingsService
{
    /// <summary>Identity is compared across environments and echoed in headers, so keep it boring.</summary>
    [GeneratedRegex("^[A-Za-z0-9._-]{2,128}$", RegexOptions.CultureInvariant)]
    private static partial Regex IdentityPattern();

    [GeneratedRegex("[^A-Za-z0-9]+", RegexOptions.CultureInvariant)]
    private static partial Regex NonIdentityCharacters();

    private readonly ILocalSettingsStore _store;
    private readonly LocalSettingsOverlay _overlay;
    private readonly EnvironmentManagerConfiguredKeys _configuredKeys;
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly IHostEnvironment _hostEnvironment;

    public LocalSettingsService(
        ILocalSettingsStore store,
        LocalSettingsOverlay overlay,
        EnvironmentManagerConfiguredKeys configuredKeys,
        IOptionsMonitor<EnvironmentManagerOptions> options,
        IHostEnvironment hostEnvironment)
    {
        _store = Ensure.NotNull(store, nameof(store));
        _overlay = Ensure.NotNull(overlay, nameof(overlay));
        _configuredKeys = Ensure.NotNull(configuredKeys, nameof(configuredKeys));
        _options = Ensure.NotNull(options, nameof(options));
        _hostEnvironment = Ensure.NotNull(hostEnvironment, nameof(hostEnvironment));
    }

    public Task<LocalSettings> GetStoredAsync(CancellationToken cancellationToken = default) =>
        _store.GetAsync(cancellationToken);

    public EnvironmentManagerOptions GetEffectiveOptions() => _options.CurrentValue;

    public IReadOnlyList<EffectiveSetting> DescribeEffectiveSettings()
    {
        EnvironmentManagerOptions effective = _options.CurrentValue;
        LocalSettings stored = _overlay.Current;

        return
        [
            Describe(nameof(EnvironmentManagerOptions.LocalIdentity), effective.LocalIdentity, stored.LocalIdentity is not null),
            Describe(nameof(EnvironmentManagerOptions.LocalEnvironmentType), effective.LocalEnvironmentType, stored.LocalEnvironmentType is not null),
            Describe(nameof(EnvironmentManagerOptions.NodeInstanceIdentity), effective.NodeInstanceIdentity, stored.NodeInstanceIdentity is not null),
            Describe(nameof(EnvironmentManagerOptions.AllowHttpForLocalhost), effective.AllowHttpForLocalhost, stored.AllowHttpForLocalhost is not null),
            Describe(nameof(EnvironmentManagerOptions.AllowPrivateNetworkEndpoints), effective.AllowPrivateNetworkEndpoints, stored.AllowPrivateNetworkEndpoints is not null),
            Describe(nameof(EnvironmentManagerOptions.ConnectionTimeoutSeconds), effective.ConnectionTimeoutSeconds, stored.ConnectionTimeoutSeconds is not null),
            Describe(nameof(EnvironmentManagerOptions.SnapshotRetentionCount), effective.SnapshotRetentionCount, stored.SnapshotRetentionCount is not null),
            Describe(
                nameof(EnvironmentManagerOptions.RequireConfirmedClusterTopologyForMutation),
                effective.RequireConfirmedClusterTopologyForMutation,
                stored.RequireConfirmedClusterTopologyForMutation is not null),
        ];
    }

    public string SuggestLocalIdentity()
    {
        string application = NonIdentityCharacters().Replace(_hostEnvironment.ApplicationName ?? "SITE", "-").Trim('-');
        string environment = NonIdentityCharacters().Replace(_hostEnvironment.EnvironmentName ?? "LOCAL", "-").Trim('-');

        var builder = new StringBuilder();
        builder.Append(string.IsNullOrEmpty(application) ? "SITE" : application.ToUpperInvariant());
        builder.Append('-');
        builder.Append(string.IsNullOrEmpty(environment) ? "LOCAL" : environment.ToUpperInvariant());

        string suggestion = builder.ToString();
        return suggestion.Length > 128 ? suggestion[..128].TrimEnd('-') : suggestion;
    }

    public async Task<LocalSettingsSaveResult> SaveAsync(
        LocalSettings settings,
        string actor,
        CancellationToken cancellationToken = default)
    {
        Ensure.NotNull(settings, nameof(settings));
        LocalSettings current = await _store.GetAsync(cancellationToken).ConfigureAwait(false);

        LocalSettings normalised = settings with
        {
            DisplayName = Trim(settings.DisplayName),
            LocalIdentity = Trim(settings.LocalIdentity),
            LocalEnvironmentType = Trim(settings.LocalEnvironmentType),
            NodeInstanceIdentity = Trim(settings.NodeInstanceIdentity),
            UpdatedUtc = DateTimeOffset.UtcNow,
            UpdatedBy = string.IsNullOrWhiteSpace(actor) ? "backoffice" : actor.Trim(),
        };

        LocalSettingsSaveResult? rejection = Validate(current, normalised);
        if (rejection is not null)
        {
            return rejection;
        }

        LocalSettings saved = await _store.SaveAsync(normalised, cancellationToken).ConfigureAwait(false);
        _overlay.Invalidate(saved);
        return LocalSettingsSaveResult.Ok(saved);
    }

    private LocalSettingsSaveResult? Validate(LocalSettings current, LocalSettings candidate)
    {
        if (candidate.DisplayName is { Length: > 128 })
        {
            return LocalSettingsSaveResult.Fail(current, "DisplayNameTooLong", "Display name must be 128 characters or fewer.");
        }

        if (candidate.LocalIdentity is { } identity)
        {
            if (!IdentityPattern().IsMatch(identity))
            {
                return LocalSettingsSaveResult.Fail(
                    current,
                    "InvalidLocalIdentity",
                    "Identity must be 2–128 characters using letters, numbers, dot, dash, or underscore (for example PROD or acme-staging).");
            }

            if (Pinned(nameof(EnvironmentManagerOptions.LocalIdentity), identity, _options.CurrentValue.LocalIdentity))
            {
                return PinnedRejection(current, nameof(EnvironmentManagerOptions.LocalIdentity));
            }
        }

        if (candidate.LocalEnvironmentType is { } type)
        {
            if (!Enum.TryParse<EnvironmentType>(type, ignoreCase: true, out _))
            {
                return LocalSettingsSaveResult.Fail(
                    current,
                    "InvalidEnvironmentType",
                    $"Environment type must be one of: {string.Join(", ", Enum.GetNames<EnvironmentType>())}.");
            }

            if (Pinned(nameof(EnvironmentManagerOptions.LocalEnvironmentType), type, _options.CurrentValue.LocalEnvironmentType))
            {
                return PinnedRejection(current, nameof(EnvironmentManagerOptions.LocalEnvironmentType));
            }
        }

        if (candidate.NodeInstanceIdentity is { } node && !IdentityPattern().IsMatch(node))
        {
            return LocalSettingsSaveResult.Fail(
                current,
                "InvalidNodeInstanceIdentity",
                "Node identity must be 2–128 characters using letters, numbers, dot, dash, or underscore.");
        }

        if (candidate.ConnectionTimeoutSeconds is { } timeout && timeout is < 1 or > 60)
        {
            return LocalSettingsSaveResult.Fail(current, "InvalidConnectionTimeout", "Connection timeout must be between 1 and 60 seconds.");
        }

        if (candidate.SnapshotRetentionCount is { } retention && retention is < 0 or > 1000)
        {
            return LocalSettingsSaveResult.Fail(current, "InvalidSnapshotRetention", "Snapshot retention must be between 0 and 1000 (0 disables pruning).");
        }

        foreach ((string key, bool changed) in new[]
        {
            (nameof(EnvironmentManagerOptions.NodeInstanceIdentity), candidate.NodeInstanceIdentity is not null),
            (nameof(EnvironmentManagerOptions.AllowHttpForLocalhost), candidate.AllowHttpForLocalhost is not null),
            (nameof(EnvironmentManagerOptions.AllowPrivateNetworkEndpoints), candidate.AllowPrivateNetworkEndpoints is not null),
            (nameof(EnvironmentManagerOptions.ConnectionTimeoutSeconds), candidate.ConnectionTimeoutSeconds is not null),
            (nameof(EnvironmentManagerOptions.SnapshotRetentionCount), candidate.SnapshotRetentionCount is not null),
            (nameof(EnvironmentManagerOptions.RequireConfirmedClusterTopologyForMutation), candidate.RequireConfirmedClusterTopologyForMutation is not null),
        })
        {
            if (changed && _configuredKeys.IsPinned(key))
            {
                return PinnedRejection(current, key);
            }
        }

        return null;
    }

    /// <summary>
    /// A pinned key is only a rejection when the submitted value differs from what configuration
    /// already produces — re-saving the same effective value is a no-op, not an error.
    /// </summary>
    private bool Pinned(string key, string submitted, string effective) =>
        _configuredKeys.IsPinned(key)
        && !string.Equals(submitted, effective, StringComparison.OrdinalIgnoreCase);

    private static LocalSettingsSaveResult PinnedRejection(LocalSettings current, string key) =>
        LocalSettingsSaveResult.Fail(
            current,
            "SettingPinnedByConfiguration",
            $"'{key}' is set in configuration ({EnvironmentManagerOptions.SectionName}:{key}) and cannot be changed from the backoffice. Remove it from configuration to manage it here.");

    private EffectiveSetting Describe(string key, object? value, bool storedInDatabase)
    {
        bool pinned = _configuredKeys.IsPinned(key);
        SettingSource source = pinned
            ? SettingSource.Configuration
            : storedInDatabase
                ? SettingSource.Database
                : SettingSource.Default;

        return new EffectiveSetting(key, value, source, !pinned);
    }

    private static string? Trim(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
