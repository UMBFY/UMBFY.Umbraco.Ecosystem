using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.Shared.Diagnostics;
using UMBFY.Umbraco.Shared.PackageRegistry;

namespace UMBFY.Umbraco.Hub.Services;

/// <summary>
/// Collects Hub + package diagnostics providers, isolates failures, and sanitizes snapshots.
/// </summary>
public sealed class UmbfyDiagnosticsAggregator
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    private readonly IEnumerable<IUmbfyPackageDiagnosticsProvider> _providers;
    private readonly IUmbfyPackageRegistry _registry;
    private readonly ILogger<UmbfyDiagnosticsAggregator> _logger;

    public UmbfyDiagnosticsAggregator(
        IEnumerable<IUmbfyPackageDiagnosticsProvider> providers,
        IUmbfyPackageRegistry registry,
        ILogger<UmbfyDiagnosticsAggregator> logger)
    {
        _providers = providers ?? throw new ArgumentNullException(nameof(providers));
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public async Task<IReadOnlyList<UmbfyDiagnosticsSnapshot>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        var snapshots = new List<UmbfyDiagnosticsSnapshot>();
        foreach (IUmbfyPackageDiagnosticsProvider provider in _providers)
        {
            if (!provider.HasDiagnostics)
            {
                continue;
            }

            UmbfyDiagnosticsSnapshot? snapshot = await TryGetAsync(provider, cancellationToken).ConfigureAwait(false);
            if (snapshot is not null)
            {
                snapshots.Add(snapshot);
            }
        }

        return snapshots;
    }

    public async Task<UmbfyDiagnosticsSnapshot?> GetForPackageAsync(
        string packageId,
        CancellationToken cancellationToken = default)
    {
        string id = UmbfyPackageId.RequireValid(packageId, nameof(packageId));
        IUmbfyPackageDiagnosticsProvider? provider = _providers.FirstOrDefault(item =>
            string.Equals(item.PackageId, id, StringComparison.OrdinalIgnoreCase) && item.HasDiagnostics);

        if (provider is null)
        {
            return null;
        }

        return await TryGetAsync(provider, cancellationToken).ConfigureAwait(false);
    }

    public async Task<string?> SerializeForPackageAsync(string? packageId, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<UmbfyDiagnosticsSnapshot> snapshots;
        if (string.IsNullOrWhiteSpace(packageId))
        {
            snapshots = await GetAllAsync(cancellationToken).ConfigureAwait(false);
        }
        else
        {
            UmbfyDiagnosticsSnapshot? one = await GetForPackageAsync(packageId, cancellationToken).ConfigureAwait(false);
            snapshots = one is null ? [] : [one];
        }

        if (snapshots.Count == 0)
        {
            return null;
        }

        return JsonSerializer.Serialize(snapshots, JsonOptions);
    }

    private async Task<UmbfyDiagnosticsSnapshot?> TryGetAsync(
        IUmbfyPackageDiagnosticsProvider provider,
        CancellationToken cancellationToken)
    {
        try
        {
            UmbfyDiagnosticsSnapshot raw = await provider.GetSnapshotAsync(cancellationToken).ConfigureAwait(false);
            UmbfyDiagnosticsSnapshot sanitized = UmbfyDiagnosticsSanitizer.Sanitize(raw);

            if (string.IsNullOrWhiteSpace(sanitized.PackageName))
            {
                UmbfyPackageInfo? info = _registry.GetById(sanitized.PackageId);
                if (info is not null)
                {
                    return new UmbfyDiagnosticsSnapshot
                    {
                        PackageId = sanitized.PackageId,
                        PackageName = info.Name,
                        GeneratedUtc = sanitized.GeneratedUtc,
                        Entries = sanitized.Entries,
                        Disclaimer = sanitized.Disclaimer,
                    };
                }
            }

            return sanitized;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(
                ex,
                "UMBFY Hub diagnostics provider for package {PackageId} failed; continuing with remaining providers.",
                provider.PackageId);
            return null;
        }
    }
}
