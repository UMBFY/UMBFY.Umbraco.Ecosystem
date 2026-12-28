using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;
using UMBFY.Umbraco.SiteTransfer.Domain.Approval;
using UMBFY.Umbraco.SiteTransfer.Domain.Environments;
using UMBFY.Umbraco.SiteTransfer.Domain.Onboarding;

namespace UMBFY.Umbraco.SiteTransfer.Configuration;

/// <summary>
/// Layers backoffice-saved settings onto the bound options, for keys configuration has not pinned.
/// Precedence: configuration &gt; backoffice (database) &gt; package default.
/// </summary>
public sealed class LocalSettingsOptionsConfigurer : IConfigureOptions<SiteTransferOptions>
{
    private readonly LocalSettingsOverlay _overlay;
    private readonly SiteTransferConfiguredKeys _configuredKeys;

    public LocalSettingsOptionsConfigurer(
        LocalSettingsOverlay overlay,
        SiteTransferConfiguredKeys configuredKeys)
    {
        _overlay = overlay;
        _configuredKeys = configuredKeys;
    }

    public void Configure(SiteTransferOptions options)
    {
        LocalSettings stored = _overlay.Current;
        if (!stored.HasAnyValue)
        {
            return;
        }

        Apply(options, stored, _configuredKeys);
    }

    /// <summary>Applies stored values for every key configuration has not pinned.</summary>
    public static void Apply(
        SiteTransferOptions options,
        LocalSettings stored,
        SiteTransferConfiguredKeys configuredKeys)
    {
        if (!string.IsNullOrWhiteSpace(stored.LocalIdentity)
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.LocalIdentity)))
        {
            options.LocalIdentity = stored.LocalIdentity.Trim();
        }

        if (!string.IsNullOrWhiteSpace(stored.LocalEnvironmentType)
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.LocalEnvironmentType))
            && Enum.TryParse<EnvironmentType>(stored.LocalEnvironmentType, ignoreCase: true, out EnvironmentType parsed))
        {
            options.LocalEnvironmentType = parsed.ToString();
        }

        if (!string.IsNullOrWhiteSpace(stored.NodeInstanceIdentity)
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.NodeInstanceIdentity)))
        {
            options.NodeInstanceIdentity = stored.NodeInstanceIdentity.Trim();
        }

        if (stored.AllowHttpForLocalhost is { } allowHttp
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.AllowHttpForLocalhost)))
        {
            options.AllowHttpForLocalhost = allowHttp;
        }

        if (stored.AllowPrivateNetworkEndpoints is { } allowPrivate
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.AllowPrivateNetworkEndpoints)))
        {
            options.AllowPrivateNetworkEndpoints = allowPrivate;
        }

        if (stored.ConnectionTimeoutSeconds is { } timeout
            && timeout is >= 1 and <= 60
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.ConnectionTimeoutSeconds)))
        {
            options.ConnectionTimeoutSeconds = timeout;
        }

        if (stored.SnapshotRetentionCount is { } retention
            && retention is >= 0 and <= 1000
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.SnapshotRetentionCount)))
        {
            options.SnapshotRetentionCount = retention;
        }

        if (stored.RequireConfirmedClusterTopologyForMutation is { } requireTopology
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.RequireConfirmedClusterTopologyForMutation)))
        {
            options.RequireConfirmedClusterTopologyForMutation = requireTopology;
        }

        if (stored.AllowInboundDeployments is { } allowInbound
            && !configuredKeys.IsPinned(nameof(SiteTransferOptions.AllowInboundDeployments)))
        {
            options.AllowInboundDeployments = allowInbound;
        }

        if (stored.RequesterCanApproveOwnPlan is { } ownPlan
            && !configuredKeys.IsPinned(ApprovalOptions.RequesterCanApproveOwnPlanKey))
        {
            options.Approval.RequesterCanApproveOwnPlan = ownPlan;
        }

        foreach ((string typeName, string ruleName) in stored.DeploymentRules ?? new Dictionary<string, string>())
        {
            if (Enum.TryParse(typeName, ignoreCase: true, out EnvironmentType type)
                && Enum.TryParse(ruleName, ignoreCase: true, out DeploymentRule rule)
                && Enum.IsDefined(rule)
                && !configuredKeys.IsPinned(DeploymentRuleOptions.KeyFor(type)))
            {
                options.DeploymentRules.Set(type, rule);
            }
        }
    }
}

/// <summary>Makes <c>IOptionsMonitor</c> recompute options when backoffice settings are saved.</summary>
public sealed class LocalSettingsChangeTokenSource : IOptionsChangeTokenSource<SiteTransferOptions>
{
    private readonly LocalSettingsOverlay _overlay;

    public LocalSettingsChangeTokenSource(LocalSettingsOverlay overlay) => _overlay = overlay;

    public string Name => Options.DefaultName;

    public IChangeToken GetChangeToken() => _overlay.GetReloadToken();
}
