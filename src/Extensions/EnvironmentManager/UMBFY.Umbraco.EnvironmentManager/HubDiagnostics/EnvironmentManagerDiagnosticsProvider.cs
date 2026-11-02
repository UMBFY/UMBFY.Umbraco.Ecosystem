using Microsoft.Extensions.Options;
using UMBFY.Umbraco.EnvironmentManager.Configuration;
using UMBFY.Umbraco.EnvironmentManager.Contracts;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.EnvironmentManager.HubDiagnostics;

/// <summary>Non-secret Environment Manager diagnostics for Hub discovery (local only).</summary>
public sealed class EnvironmentManagerDiagnosticsProvider : IUmbfyPackageDiagnosticsProvider
{
    private readonly IOptionsMonitor<EnvironmentManagerOptions> _options;
    private readonly IEnvironmentRegistry _registry;
    private readonly IRemoteMutationGateway _remoteMutationGateway;

    public EnvironmentManagerDiagnosticsProvider(
        IOptionsMonitor<EnvironmentManagerOptions> options,
        IEnvironmentRegistry registry,
        IRemoteMutationGateway remoteMutationGateway)
    {
        _options = options;
        _registry = registry;
        _remoteMutationGateway = remoteMutationGateway;
    }

    public string PackageId => EnvironmentManagerConstants.PackageId;

    public bool HasDiagnostics => true;

    public async Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var environments = await _registry.GetAllAsync(cancellationToken).ConfigureAwait(false);
        string version = UmbfyPackageVersion.FromType(typeof(EnvironmentManagerDiagnosticsProvider));

        return new UmbfyDiagnosticsSnapshot
        {
            PackageId = PackageId,
            PackageName = "Environment Manager",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Entries =
            [
                Entry("package.version", "Package version", version),
                Entry("enabled", "Enabled", _options.CurrentValue.Enabled ? "true" : "false"),
                Entry("environments.count", "Registered environments", environments.Count.ToString()),
                Entry("safety.remoteMutationEnabled", "Remote mutation enabled", _remoteMutationGateway.IsRemoteMutationEnabled ? "true" : "false"),
                Entry("safety.phase", "Foundation phase", "ENV-00"),
            ],
        };
    }

    private static UmbfyDiagnosticsEntry Entry(string key, string label, string value) =>
        new()
        {
            Key = key,
            Label = label,
            Value = value,
            Sensitivity = UmbfyDiagnosticsSensitivity.Public,
        };
}
