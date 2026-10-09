using System.Collections.Concurrent;
using System.Text;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// File-backed + in-memory active pointer store for theme asset manifests.
/// Active pointers are also kept in-process for fast resolution; durable copies live in storage.
/// </summary>
public sealed class ThemeAssetManifestService : IThemeAssetManifestStore
{
    private readonly IAssetStorageProvider _storage;
    private readonly ConcurrentDictionary<string, ThemeAssetManifest> _active = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ThemeAssetManifest> _revisions = new(StringComparer.Ordinal);

    public ThemeAssetManifestService(IAssetStorageProvider storage)
    {
        _storage = storage;
    }

    public async Task SaveRevisionManifestAsync(ThemeAssetManifest manifest, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        string path = AssetPathValidation.RevisionManifestRelativePath(manifest.ThemeId, manifest.RevisionId);
        string json = ThemeAssetManifestSerializer.Serialize(manifest);
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        await using MemoryStream stream = new(bytes);
        // Manifests for the same revision are idempotent (same content).
        if (await _storage.ExistsAsync(path, cancellationToken).ConfigureAwait(false))
        {
            _revisions[RevisionKey(manifest.ThemeId, manifest.RevisionId)] = manifest;
            return;
        }

        await _storage.WriteAsync(path, stream, cancellationToken).ConfigureAwait(false);
        _revisions[RevisionKey(manifest.ThemeId, manifest.RevisionId)] = manifest;
    }

    public async Task<ThemeAssetManifest?> GetRevisionManifestAsync(
        string themeId,
        Guid revisionId,
        CancellationToken cancellationToken = default)
    {
        string key = RevisionKey(themeId, revisionId);
        if (_revisions.TryGetValue(key, out ThemeAssetManifest? cached))
        {
            return cached;
        }

        string path = AssetPathValidation.RevisionManifestRelativePath(themeId, revisionId);
        await using Stream? stream = await _storage.OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return null;
        }

        using StreamReader reader = new(stream, Encoding.UTF8);
        string json = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        ThemeAssetManifest manifest = ThemeAssetManifestSerializer.Deserialize(json);
        _revisions[key] = manifest;
        return manifest;
    }

    public async Task SetActiveAsync(
        string siteScopeId,
        ThemeAssetManifest manifest,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteScopeId);
        ArgumentNullException.ThrowIfNull(manifest);

        ThemeAssetManifest active = manifest with
        {
            SiteScopeId = siteScopeId,
            PublicationState = AssetPublicationState.Active,
        };

        string path = AssetPathValidation.ActivePointerRelativePath(siteScopeId);
        string json = ThemeAssetManifestSerializer.Serialize(active);
        // Active pointers are mutable — write via temp then replace using storage provider's
        // immutable write would conflict. Use a dedicated mutable write path via delete+write
        // only for active pointer files.
        if (_storage is ISharedAssetStorageProvider shared &&
            await shared.ExistsAsync(path, cancellationToken).ConfigureAwait(false))
        {
            await shared.DeleteAsync(path, cancellationToken).ConfigureAwait(false);
        }

        await using MemoryStream stream = new(Encoding.UTF8.GetBytes(json));
        await _storage.WriteAsync(path, stream, cancellationToken).ConfigureAwait(false);
        _active[siteScopeId] = active;
    }

    public async Task<ThemeAssetManifest?> GetActiveAsync(
        string siteScopeId,
        CancellationToken cancellationToken = default)
    {
        if (_active.TryGetValue(siteScopeId, out ThemeAssetManifest? cached))
        {
            return cached;
        }

        string path = AssetPathValidation.ActivePointerRelativePath(siteScopeId);
        await using Stream? stream = await _storage.OpenReadAsync(path, cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return null;
        }

        using StreamReader reader = new(stream, Encoding.UTF8);
        string json = await reader.ReadToEndAsync(cancellationToken).ConfigureAwait(false);
        ThemeAssetManifest manifest = ThemeAssetManifestSerializer.Deserialize(json);
        _active[siteScopeId] = manifest;
        return manifest;
    }

    public Task<IReadOnlyList<ThemeAssetManifest>> ListActiveAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<ThemeAssetManifest>>(_active.Values.ToArray());
    }

    /// <summary>
    /// Clears process-local caches (used by distributed invalidation on peer nodes).
    /// </summary>
    public void InvalidateLocal(string? siteScopeId, string? themeId)
    {
        if (siteScopeId is not null)
        {
            _active.TryRemove(siteScopeId, out _);
        }
        else if (themeId is not null)
        {
            foreach (string key in _active.Where(p => string.Equals(p.Value.ThemeId, themeId, StringComparison.Ordinal))
                         .Select(p => p.Key)
                         .ToArray())
            {
                _active.TryRemove(key, out _);
            }
        }
        else
        {
            _active.Clear();
        }
    }

    private static string RevisionKey(string themeId, Guid revisionId) =>
        themeId + "|" + revisionId.ToString("N");
}

/// <summary>
/// In-memory-only manifest store for unit tests without filesystem.
/// </summary>
public sealed class InMemoryThemeAssetManifestStore : IThemeAssetManifestStore
{
    private readonly ConcurrentDictionary<string, ThemeAssetManifest> _revisions = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, ThemeAssetManifest> _active = new(StringComparer.Ordinal);

    public Task SaveRevisionManifestAsync(ThemeAssetManifest manifest, CancellationToken cancellationToken = default)
    {
        _revisions[manifest.ThemeId + "|" + manifest.RevisionId.ToString("N")] = manifest;
        return Task.CompletedTask;
    }

    public Task<ThemeAssetManifest?> GetRevisionManifestAsync(
        string themeId,
        Guid revisionId,
        CancellationToken cancellationToken = default)
    {
        _revisions.TryGetValue(themeId + "|" + revisionId.ToString("N"), out ThemeAssetManifest? manifest);
        return Task.FromResult(manifest);
    }

    public Task SetActiveAsync(string siteScopeId, ThemeAssetManifest manifest, CancellationToken cancellationToken = default)
    {
        _active[siteScopeId] = manifest with
        {
            SiteScopeId = siteScopeId,
            PublicationState = AssetPublicationState.Active,
        };
        return Task.CompletedTask;
    }

    public Task<ThemeAssetManifest?> GetActiveAsync(string siteScopeId, CancellationToken cancellationToken = default)
    {
        _active.TryGetValue(siteScopeId, out ThemeAssetManifest? manifest);
        return Task.FromResult(manifest);
    }

    public Task<IReadOnlyList<ThemeAssetManifest>> ListActiveAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<ThemeAssetManifest>>(_active.Values.ToArray());
}
