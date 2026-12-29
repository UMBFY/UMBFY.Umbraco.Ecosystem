using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Inqivo.HubDiagnostics;

/// <summary>Non-secret foundation diagnostics; no configuration, forms or submission values are read.</summary>
public sealed class InqivoDiagnosticsProvider : IUmbfyPackageDiagnosticsProvider
{
    public string PackageId => InqivoConstants.PackageId;

    public bool HasDiagnostics => true;

    public Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(new UmbfyDiagnosticsSnapshot
        {
            PackageId = PackageId,
            PackageName = InqivoConstants.PackageName,
            GeneratedUtc = DateTimeOffset.UtcNow,
            Entries =
            [
                PublicEntry("package.version", "Package version", UmbfyPackageVersion.FromType(typeof(InqivoDiagnosticsProvider))),
                PublicEntry("foundation.status", "Foundation status", "Registration only; runtime features are not available yet."),
            ],
        });
    }

    private static UmbfyDiagnosticsEntry PublicEntry(string key, string label, string value) =>
        new()
        {
            Key = key,
            Label = label,
            Value = value,
            Sensitivity = UmbfyDiagnosticsSensitivity.Public,
        };
}
