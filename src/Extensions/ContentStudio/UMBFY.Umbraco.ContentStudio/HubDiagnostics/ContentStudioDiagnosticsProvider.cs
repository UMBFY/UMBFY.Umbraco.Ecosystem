using UMBFY.Umbraco.Shared.Diagnostics;

namespace UMBFY.Umbraco.ContentStudio.HubDiagnostics;

/// <summary>Non-secret Content Studio diagnostics for Hub.</summary>
public sealed class ContentStudioDiagnosticsProvider : IUmbfyPackageDiagnosticsProvider
{
    private readonly IContentStudioModule _module;

    public ContentStudioDiagnosticsProvider(IContentStudioModule module)
    {
        _module = module ?? throw new ArgumentNullException(nameof(module));
    }

    public string PackageId => ContentStudioConstants.PackageId;

    public bool HasDiagnostics => true;

    public Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(new UmbfyDiagnosticsSnapshot
        {
            PackageId = PackageId,
            PackageName = ContentStudioConstants.PackageName,
            GeneratedUtc = DateTimeOffset.UtcNow,
            Entries =
            [
                Entry("package.version", "Package version", _module.Version),
                Entry("features", "Available features", "Schema discovery, content inventory, content health, semantic mappings, AI connections, generation jobs, proposals, business profiles"),
                Entry("contentWrites", "Content changes", "None"),
            ],
        });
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
