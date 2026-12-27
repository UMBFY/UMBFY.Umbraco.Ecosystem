using Microsoft.Extensions.Options;
using UMBFY.Umbraco.SiteTransfer.Configuration;
using UMBFY.Umbraco.SiteTransfer.Contracts;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.SiteTransfer.HubDiagnostics;

/// <summary>Non-secret Site Transfer diagnostics for Hub discovery (local only).</summary>
public sealed class SiteTransferDiagnosticsProvider : IUmbfyPackageDiagnosticsProvider
{
    private readonly IOptionsMonitor<SiteTransferOptions> _options;
    private readonly IEnvironmentRegistry _registry;
    private readonly IRemoteMutationGateway _remoteMutationGateway;

    public SiteTransferDiagnosticsProvider(
        IOptionsMonitor<SiteTransferOptions> options,
        IEnvironmentRegistry registry,
        IRemoteMutationGateway remoteMutationGateway)
    {
        _options = options;
        _registry = registry;
        _remoteMutationGateway = remoteMutationGateway;
    }

    public string PackageId => SiteTransferConstants.PackageId;

    public bool HasDiagnostics => true;

    public async Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        var environments = await _registry.GetAllAsync(cancellationToken).ConfigureAwait(false);
        string version = UmbfyPackageVersion.FromType(typeof(SiteTransferDiagnosticsProvider));

        return new UmbfyDiagnosticsSnapshot
        {
            PackageId = PackageId,
            PackageName = "Site Transfer",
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
