using UMBFY.Umbraco.ContentGuard.Dependencies.Index;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.ContentGuard.HubDiagnostics;

/// <summary>Content Guard dependency-index diagnostics for Hub (never includes secrets).</summary>
public sealed class ContentGuardDiagnosticsProvider : IUmbfyPackageDiagnosticsProvider
{
    private readonly IDependencyIndex _index;

    public ContentGuardDiagnosticsProvider(IDependencyIndex index)
    {
        _index = index ?? throw new ArgumentNullException(nameof(index));
    }

    public string PackageId => ContentGuardConstants.PackageId;

    public bool HasDiagnostics => true;

    public async Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        DependencyIndexDiagnostics diagnostics = await _index.GetDiagnosticsAsync(cancellationToken).ConfigureAwait(false);
        string version = UmbfyPackageVersion.FromType(typeof(ContentGuardDiagnosticsProvider));
        string? lastError = string.IsNullOrWhiteSpace(diagnostics.LastError)
            ? null
            : UmbfyDiagnosticsSanitizer.LooksSensitiveValue(diagnostics.LastError)
                ? "[redacted]"
                : Truncate(diagnostics.LastError, 240);

        var entries = new List<UmbfyDiagnosticsEntry>
        {
            Entry("package.version", "Package version", version),
            Entry("index.healthy", "Index healthy", diagnostics.IsHealthy ? "true" : "false"),
            Entry("index.rebuilding", "Index rebuilding", diagnostics.IsRebuilding ? "true" : "false"),
            Entry("index.edgeCount", "Edge count", diagnostics.EdgeCount.ToString()),
            Entry("index.sourceCount", "Source count", diagnostics.SourceCount.ToString()),
            Entry("index.schemaVersion", "Schema version", diagnostics.SchemaVersion),
            Entry(
                "index.lastRebuildCompletedUtc",
                "Last rebuild completed (UTC)",
                diagnostics.LastRebuildCompletedUtc?.ToString("O") ?? "n/a"),
            Entry(
                "index.lastSuccessfulIndexUtc",
                "Last successful index (UTC)",
                diagnostics.LastSuccessfulIndexUtc?.ToString("O") ?? "n/a"),
            Entry("index.lastErrorSummary", "Last error summary", lastError ?? "none"),
        };

        return new UmbfyDiagnosticsSnapshot
        {
            PackageId = PackageId,
            PackageName = "Content Guard",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Entries = entries,
        };
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max] + "…";

    private static UmbfyDiagnosticsEntry Entry(string key, string label, string value) =>
        new()
        {
            Key = key,
            Label = label,
            Value = value,
            Sensitivity = UmbfyDiagnosticsSensitivity.Public,
        };
}
