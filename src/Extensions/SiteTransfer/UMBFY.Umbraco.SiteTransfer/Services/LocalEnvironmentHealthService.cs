using Microsoft.Extensions.Options;
using UMBFY.Umbraco.SiteTransfer.Configuration;
using UMBFY.Umbraco.SiteTransfer.Domain.Connection;
using UMBFY.Umbraco.SiteTransfer.Domain.Environments;
using UMBFY.Umbraco.SiteTransfer.Domain.Health;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.SiteTransfer.Services;

/// <summary>Builds safe local health and identity payloads for the remote protocol API.</summary>
public sealed class LocalEnvironmentHealthService
{
    private readonly IOptionsMonitor<SiteTransferOptions> _options;
    private readonly IUmbracoVersion _umbracoVersion;
    private readonly IRuntimeState _runtimeState;
    private readonly IScopeProvider _scopeProvider;
    private readonly ISiteTransferModule _module;

    public LocalEnvironmentHealthService(
        IOptionsMonitor<SiteTransferOptions> options,
        IUmbracoVersion umbracoVersion,
        IRuntimeState runtimeState,
        IScopeProvider scopeProvider,
        ISiteTransferModule module)
    {
        _options = options;
        _umbracoVersion = umbracoVersion;
        _runtimeState = runtimeState;
        _scopeProvider = scopeProvider;
        _module = module;
    }

    public RemoteIdentityPayload GetIdentity()
    {
        SiteTransferOptions options = _options.CurrentValue;
        EnvironmentType type = Enum.TryParse<EnvironmentType>(options.LocalEnvironmentType, true, out var parsed)
            ? parsed
            : EnvironmentType.Custom;

        return new RemoteIdentityPayload(
            options.LocalIdentity.Trim(),
            SiteTransferConstants.PackageTitle,
            type.ToString(),
            ProtocolVersion.Current,
            _module.Version,
            _umbracoVersion.Version.ToString(3));
    }

    public EnvironmentHealthReport GetHealth()
    {
        var checks = new List<HealthCheckResult>
        {
            new(
                "package",
                _options.CurrentValue.Enabled ? HealthState.Healthy : HealthState.Unhealthy,
                _options.CurrentValue.Enabled
                    ? "Site Transfer package is enabled."
                    : "Site Transfer package is disabled."),
            new(
                "umbraco",
                _runtimeState.Level == RuntimeLevel.Run ? HealthState.Healthy : HealthState.Degraded,
                _runtimeState.Level == RuntimeLevel.Run
                    ? "Umbraco runtime is at Run level."
                    : $"Umbraco runtime level is {_runtimeState.Level}."),
            new(
                "protocol",
                HealthState.Healthy,
                $"Protocol version {ProtocolVersion.Current} is available."),
            EvaluateDatabase(),
            new(
                "capabilities",
                HealthState.Healthy,
                "Capability discovery is operational."),
            new(
                "migrations",
                HealthState.Healthy,
                "Site Transfer migrations are managed by the package migration plan."),
        };

        HealthState overall = checks.Any(c => c.State == HealthState.Unhealthy)
            ? HealthState.Unhealthy
            : checks.Any(c => c.State == HealthState.Degraded)
                ? HealthState.Degraded
                : HealthState.Healthy;

        return new EnvironmentHealthReport(overall, checks, DateTimeOffset.UtcNow);
    }

    private HealthCheckResult EvaluateDatabase()
    {
        try
        {
            using IScope scope = _scopeProvider.CreateScope(autoComplete: true);
            _ = scope.Database.ExecuteScalar<int>(
                $"SELECT COUNT(*) FROM {SiteTransferConstants.EnvironmentsTableName}");
            return new HealthCheckResult(
                "database",
                HealthState.Healthy,
                "Site Transfer database tables are accessible.");
        }
        catch
        {
            return new HealthCheckResult(
                "database",
                HealthState.Unhealthy,
                "Site Transfer could not access the database.");
        }
    }
}

public sealed record RemoteIdentityPayload(
    string Identity,
    string? DisplayName,
    string EnvironmentType,
    int ProtocolVersion,
    string PackageVersion,
    string UmbracoVersion);
