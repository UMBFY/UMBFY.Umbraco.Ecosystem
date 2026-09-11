using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Diagnostics;

namespace UMBFY.Umbraco.MediaOrder.HubDiagnostics;

/// <summary>Non-secret Media Order options diagnostics for Hub.</summary>
public sealed class MediaOrderDiagnosticsProvider : IUmbfyPackageDiagnosticsProvider
{
    private readonly IOptionsMonitor<MediaOrderOptions> _options;

    public MediaOrderDiagnosticsProvider(IOptionsMonitor<MediaOrderOptions> options)
    {
        _options = options ?? throw new ArgumentNullException(nameof(options));
    }

    public string PackageId => MediaOrderConstants.PackageId;

    public bool HasDiagnostics => true;

    public Task<UmbfyDiagnosticsSnapshot> GetSnapshotAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        MediaOrderOptions current = _options.CurrentValue;
        string version = Shared.PackageRegistry.UmbfyPackageVersion.FromType(typeof(MediaOrderDiagnosticsProvider));

        return Task.FromResult(new UmbfyDiagnosticsSnapshot
        {
            PackageId = PackageId,
            PackageName = "Media Order",
            GeneratedUtc = DateTimeOffset.UtcNow,
            Entries =
            [
                Entry("package.version", "Package version", version),
                Entry("defaultSortField", "Default sort field", current.DefaultSortField),
                Entry("defaultSortDirection", "Default sort direction", current.DefaultSortDirection),
                Entry("rememberUserChoice", "Remember user choice", current.RememberUserChoice ? "true" : "false"),
                Entry("maxPageSize", "Max page size", current.MaxPageSize.ToString()),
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
