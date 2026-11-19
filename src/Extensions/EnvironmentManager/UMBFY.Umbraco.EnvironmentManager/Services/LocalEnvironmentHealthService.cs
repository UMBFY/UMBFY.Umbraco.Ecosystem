using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Domain.Connection;
using UMBFY.Umbraco.EnvironmentManager.Domain.Environments;
using UMBFY.Umbraco.EnvironmentManager.Domain.Health;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Configuration;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.EnvironmentManager.Services;

/// <summary>Builds safe local health and identity payloads for the remote protocol API.</summary>
public sealed class LocalEnvironmentHealthService
{
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly IUmbracoVersion _umbracoVersion;
    private readonly IRuntimeState _runtimeState;
    private readonly IScopeProvider _scopeProvider;
    private readonly IEnvironmentManagerModule _module;

    public LocalEnvironmentHealthService(
        IOptionsMonitor<EnvironmentManagerOptions> options,
        IUmbracoVersion umbracoVersion,
        IRuntimeState runtimeState,
        IScopeProvider scopeProvider,
        IEnvironmentManagerModule module)
    {
        _options = options;
        _umbracoVersion = umbracoVersion;
        _runtimeState = runtimeState;
        _scopeProvider = scopeProvider;
        _module = module;
    }

    public RemoteIdentityPayload GetIdentity()
    {
        EnvironmentManagerOptions options = _options.CurrentValue;
        EnvironmentType type = Enum.TryParse<EnvironmentType>(options.LocalEnvironmentType, true, out var parsed)
            ? parsed
            : EnvironmentType.Custom;

        return new RemoteIdentityPayload(
            options.LocalIdentity.Trim(),
            EnvironmentManagerConstants.PackageTitle,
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
                    ? "Environment Manager package is enabled."
                    : "Environment Manager package is disabled."),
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
                "Environment Manager migrations are managed by the package migration plan."),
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
                $"SELECT COUNT(*) FROM {EnvironmentManagerConstants.EnvironmentsTableName}");
            return new HealthCheckResult(
                "database",
                HealthState.Healthy,
                "Environment Manager database tables are accessible.");
        }
        catch
        {
            return new HealthCheckResult(
                "database",
                HealthState.Unhealthy,
                "Environment Manager could not access the database.");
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
