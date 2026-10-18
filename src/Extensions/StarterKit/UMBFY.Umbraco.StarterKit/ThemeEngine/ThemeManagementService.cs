using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.AssetPipeline;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Orchestrates theme persistence, inheritance preview, publish, activation, rollback, and import/export.
/// Coordinates asset publication after successful theme publish/activate/rollback (SK-04).
/// </summary>
public sealed class ThemeManagementService : IThemeManagementService
{
    private readonly IThemeStore _store;
    private readonly IThemeRegistry _registry;
    private readonly IThemeInheritanceResolver _inheritance;
    private readonly ThemeConfigurationValidator _validator;
    private readonly IThemeMutationGate _mutationGate;
    private readonly IThemeCacheInvalidator _cacheInvalidator;
    private readonly ThemeEffectiveCache _effectiveCache;
    private readonly ThemeImportExportService _importExport;
    private readonly AssetPublicationCoordinator? _assetCoordinator;
    private readonly IThemeAssetRecoveryService? _assetRecovery;
    private readonly ILogger<ThemeManagementService>? _logger;

    public ThemeManagementService(
        IThemeStore store,
        IThemeRegistry registry,
        IThemeInheritanceResolver inheritance,
        ThemeConfigurationValidator validator,
        IThemeMutationGate mutationGate,
        IThemeCacheInvalidator cacheInvalidator,
        ThemeEffectiveCache effectiveCache,
        ThemeImportExportService importExport,
        AssetPublicationCoordinator? assetCoordinator = null,
        IThemeAssetRecoveryService? assetRecovery = null,
        ILogger<ThemeManagementService>? logger = null)
    {
        _store = store;
        _registry = registry;
        _inheritance = inheritance;
        _validator = validator;
        _mutationGate = mutationGate;
        _cacheInvalidator = cacheInvalidator;
        _effectiveCache = effectiveCache;
        _importExport = importExport;
        _assetCoordinator = assetCoordinator;
        _assetRecovery = assetRecovery;
        _logger = logger;
    }

    public async Task<IReadOnlyList<ThemeDefinition>> ListAvailableThemesAsync(CancellationToken cancellationToken = default)
    {
        Dictionary<string, ThemeDefinition> map = _registry.GetAll()
            .ToDictionary(t => t.Metadata.Id, StringComparer.Ordinal);

        foreach (ThemeRecord record in await _store.ListThemesAsync(cancellationToken).ConfigureAwait(false))
        {
            ThemeRevision? published = await _store.GetPublishedAsync(record.Metadata.Id, cancellationToken)
                .ConfigureAwait(false);
            if (published is null)
            {
                continue;
            }

            ThemeDefinition definition = new(record.Metadata, published.Configuration);
            if (map.TryGetValue(definition.Metadata.Id, out ThemeDefinition? existing) && existing.Metadata.IsBuiltIn)
            {
                continue;
            }

            map[definition.Metadata.Id] = definition;
            _registry.UpsertManaged(definition);
        }

        return map.Values.OrderBy(t => t.Metadata.Id, StringComparer.Ordinal).ToArray();
    }

    public Task<EffectiveTheme> GetEffectivePublishedAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        EnsurePublishedInRegistry(themeId);
        return Task.FromResult(_inheritance.ResolveEffective(themeId));
    }

    public async Task<EffectiveTheme> GetEffectiveForSiteAsync(
        ThemeSiteScope scope,
        CancellationToken cancellationToken = default)
    {
        // A site without its own activation uses the default site's theme (same fallback as ThemeAssetResolver).
        ThemeActivation? activation = await _store.GetActivationAsync(scope, cancellationToken).ConfigureAwait(false);
        if (activation is null && scope != ThemeSiteScope.Default)
        {
            activation = await _store.GetActivationAsync(ThemeSiteScope.Default, cancellationToken).ConfigureAwait(false);
        }

        string themeId = activation?.ActiveThemeId ?? StarterKitConstants.DefaultThemeId;
        Guid revisionId = activation?.PublishedRevisionId ?? Guid.Empty;

        if (activation is not null)
        {
            await EnsureManagedPublishedAsync(themeId, cancellationToken).ConfigureAwait(false);
        }
        else if (!_registry.TryGet(themeId, out _))
        {
            themeId = StarterKitConstants.DefaultThemeId;
        }

        ThemeCacheKey cacheKey = new(
            scope.ScopeId,
            themeId,
            revisionId,
            ThemeConfiguration.ColorSchemeSystem);

        if (_effectiveCache.TryGet(cacheKey, out EffectiveTheme? cached) && cached is not null)
        {
            return cached;
        }

        EffectiveTheme effective = _inheritance.ResolveEffective(themeId);
        _effectiveCache.Set(cacheKey, effective);
        return effective;
    }

    public Task<ThemeRevision?> GetDraftAsync(string themeId, CancellationToken cancellationToken = default) =>
        _store.GetDraftAsync(themeId, cancellationToken);

    public Task<ThemeRevision?> GetPublishedRevisionAsync(string themeId, CancellationToken cancellationToken = default) =>
        _store.GetPublishedAsync(themeId, cancellationToken);

    public async Task<ThemeRecord> UpsertThemeAsync(
        ThemeMetadata metadata,
        long? expectedRowVersion,
        CancellationToken cancellationToken = default)
    {
        _mutationGate.EnsureCanEditDraft();
        if (metadata.IsBuiltIn ||
            string.Equals(metadata.Id, StarterKitConstants.DefaultThemeId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Built-in themes cannot be upserted into the store.");
        }

        if (metadata.ParentThemeId is string parent && !_registry.TryGet(parent, out _))
        {
            throw new KeyNotFoundException($"Parent theme '{parent}' is not registered.");
        }

        return await _store.UpsertThemeAsync(metadata with { IsBuiltIn = false }, expectedRowVersion, cancellationToken)
            .ConfigureAwait(false);
    }

    public async Task<ThemeRevision> SaveDraftAsync(
        string themeId,
        ThemeConfiguration configuration,
        string? changeDescription,
        string? createdBy,
        long expectedThemeRowVersion,
        CancellationToken cancellationToken = default)
    {
        _mutationGate.EnsureCanEditDraft();
        ThemeConfigurationValidationResult validation = _validator.Validate(configuration);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                $"Draft validation failed: {string.Join("; ", validation.Errors)}");
        }

        return await _store.SaveDraftAsync(
                themeId,
                configuration,
                changeDescription,
                createdBy,
                expectedThemeRowVersion,
                cancellationToken)
            .ConfigureAwait(false);
    }

    public Task<ThemeConfigurationValidationResult> ValidateAsync(
        ThemeConfiguration configuration,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(_validator.Validate(configuration));
    }

    public async Task<EffectiveTheme> PreviewDraftAsync(string themeId, CancellationToken cancellationToken = default)
    {
        ThemeRevision draft = await _store.GetDraftAsync(themeId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"No draft exists for theme '{themeId}'.");

        ThemeRecord? record = await _store.GetThemeAsync(themeId, cancellationToken).ConfigureAwait(false);
        ThemeMetadata metadata = record?.Metadata ?? new ThemeMetadata(
            themeId,
            themeId,
            "0.0.0",
            draft.Configuration.ThemeId == themeId ? null : null,
            "Preview draft");

        ThemeDefinition preview = new(metadata with { IsBuiltIn = false }, draft.Configuration);
        _registry.UpsertManaged(preview);
        try
        {
            return _inheritance.ResolveEffective(themeId);
        }
        finally
        {
            ThemeRevision? published = await _store.GetPublishedAsync(themeId, cancellationToken).ConfigureAwait(false);
            if (published is not null && record is not null)
            {
                _registry.UpsertManaged(new ThemeDefinition(record.Metadata, published.Configuration));
            }
        }
    }

    public async Task<ThemeRevision> PublishAsync(
        string themeId,
        Guid draftRevisionId,
        long expectedThemeRowVersion,
        string? publishedBy,
        CancellationToken cancellationToken = default)
    {
        _mutationGate.EnsureCanPublish();
        ThemeRevision? draft = await _store.GetRevisionAsync(draftRevisionId, cancellationToken).ConfigureAwait(false);
        if (draft is null)
        {
            throw new InvalidOperationException($"Draft revision '{draftRevisionId}' was not found.");
        }

        ThemeConfigurationValidationResult validation = _validator.Validate(draft.Configuration);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                $"Publish validation failed: {string.Join("; ", validation.Errors)}");
        }

        ThemeRevision published = await _store.PublishAsync(
                themeId,
                draftRevisionId,
                expectedThemeRowVersion,
                publishedBy,
                cancellationToken)
            .ConfigureAwait(false);

        ThemeRecord? record = await _store.GetThemeAsync(themeId, cancellationToken).ConfigureAwait(false);
        if (record is not null)
        {
            _registry.UpsertManaged(new ThemeDefinition(record.Metadata, published.Configuration));
        }

        EffectiveTheme effective = _inheritance.ResolveEffective(themeId);
        if (_assetCoordinator is not null)
        {
            try
            {
                await _assetCoordinator
                    .AfterThemePublishedAsync(effective, published.RevisionId, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                // Theme revision remains published; preserve last-known-good CSS active pointer.
                _logger?.LogError(ex, "Asset publication failed after theme publish for {ThemeId}", themeId);
            }
        }

        _cacheInvalidator.InvalidateTheme(themeId);
        return published;
    }

    public async Task<ThemeActivation> ActivateAsync(
        ThemeSiteScope scope,
        string themeId,
        long? expectedActivationRowVersion,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        _mutationGate.EnsureCanActivate();
        await EnsureManagedPublishedAsync(themeId, cancellationToken).ConfigureAwait(false);
        if (!_registry.TryGet(themeId, out _))
        {
            throw new KeyNotFoundException($"Theme '{themeId}' is unknown or incompatible.");
        }

        ThemeRevision published = await _store.GetPublishedAsync(themeId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Theme '{themeId}' has no published revision to activate.");

        ThemeRecord? record = await _store.GetThemeAsync(themeId, cancellationToken).ConfigureAwait(false);
        if (record is null)
        {
            throw new InvalidOperationException(
                $"Theme '{themeId}' is not store-managed; activate a persisted customer theme, or rely on default neutral fallback.");
        }

        EffectiveTheme effective = _inheritance.ResolveEffective(themeId);

        // Stage immutable CSS before DB activation; switch active pointer only after DB commit.
        ThemeAssetPublicationResult? prepared = null;
        if (_assetCoordinator is not null)
        {
            prepared = await _assetCoordinator
                .PrepareOnlyAsync(effective, published.RevisionId, cancellationToken)
                .ConfigureAwait(false);
        }

        ThemeActivation activation = await _store.ActivateAsync(
                scope,
                themeId,
                published.RevisionId,
                expectedActivationRowVersion,
                updatedBy,
                cancellationToken)
            .ConfigureAwait(false);

        if (prepared is not null && _assetCoordinator is not null)
        {
            try
            {
                await _assetCoordinator
                    .ActivatePreparedAsync(scope.ScopeId, prepared.Manifest, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger?.LogError(
                    ex,
                    "Asset activation failed after theme activation for {SiteScope}; theme remains activated",
                    scope.ScopeId);
            }
        }

        _cacheInvalidator.InvalidateSite(scope.ScopeId);
        return activation;
    }

    public Task<IReadOnlyList<ThemeRevision>> GetRevisionHistoryAsync(
        string themeId,
        CancellationToken cancellationToken = default) =>
        _store.ListRevisionsAsync(themeId, cancellationToken);

    public async Task<ThemeRevision> RollbackAsync(
        string themeId,
        Guid targetRevisionId,
        long expectedThemeRowVersion,
        string? rolledBackBy,
        string? changeDescription,
        CancellationToken cancellationToken = default)
    {
        _mutationGate.EnsureCanRollback();
        ThemeRevision? target = await _store.GetRevisionAsync(targetRevisionId, cancellationToken).ConfigureAwait(false);
        if (target is null || !string.Equals(target.ThemeId, themeId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Cannot rollback: revision '{targetRevisionId}' is not part of '{themeId}'.");
        }

        ThemeConfigurationValidationResult validation = _validator.Validate(target.Configuration);
        if (!validation.IsValid)
        {
            throw new InvalidOperationException(
                $"Rollback rejected — target revision incompatible with current schema: {string.Join("; ", validation.Errors)}");
        }

        ThemeRecord? record = await _store.GetThemeAsync(themeId, cancellationToken).ConfigureAwait(false);
        if (record?.Metadata.ParentThemeId is string parent && !_registry.TryGet(parent, out _))
        {
            throw new KeyNotFoundException($"Rollback rejected — parent theme '{parent}' is missing.");
        }

        ThemeRevision published = await _store.RollbackAsync(
                themeId,
                targetRevisionId,
                expectedThemeRowVersion,
                rolledBackBy,
                changeDescription,
                cancellationToken)
            .ConfigureAwait(false);

        if (record is not null)
        {
            _registry.UpsertManaged(new ThemeDefinition(record.Metadata, published.Configuration));
        }

        EffectiveTheme effective = _inheritance.ResolveEffective(themeId);
        if (_assetRecovery is not null)
        {
            IReadOnlyList<ThemeActivation> activations = await _store.ListActivationsAsync(cancellationToken)
                .ConfigureAwait(false);
            foreach (ThemeActivation activation in activations.Where(a =>
                         string.Equals(a.ActiveThemeId, themeId, StringComparison.Ordinal)))
            {
                try
                {
                    await _assetRecovery
                        .RollbackAssetsAsync(activation.SiteScopeId, effective, published.RevisionId, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    _logger?.LogError(
                        ex,
                        "Asset rollback failed for site {SiteScope}; preserving prior stylesheet",
                        activation.SiteScopeId);
                }
            }
        }
        else if (_assetCoordinator is not null)
        {
            try
            {
                await _assetCoordinator
                    .AfterThemePublishedAsync(effective, published.RevisionId, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Asset publication after rollback failed for {ThemeId}", themeId);
            }
        }

        _cacheInvalidator.InvalidateTheme(themeId);
        return published;
    }

    public async Task<string> ExportAsync(string themeId, CancellationToken cancellationToken = default)
    {
        if (_registry.TryGet(themeId, out ThemeDefinition? builtIn) && builtIn is not null && builtIn.Metadata.IsBuiltIn)
        {
            return _importExport.Export(builtIn.Metadata, builtIn.Configuration);
        }

        ThemeRecord record = await _store.GetThemeAsync(themeId, cancellationToken).ConfigureAwait(false)
            ?? throw new KeyNotFoundException($"Theme '{themeId}' was not found.");
        ThemeRevision published = await _store.GetPublishedAsync(themeId, cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidOperationException($"Theme '{themeId}' has no published revision to export.");
        return _importExport.Export(record.Metadata, published.Configuration);
    }

    public async Task<ThemeImportResult> ImportAsync(
        string json,
        bool dryRun,
        CancellationToken cancellationToken = default)
    {
        if (!dryRun)
        {
            _mutationGate.EnsureCanEditDraft();
        }

        ThemeImportResult analysis = _importExport.Analyze(json, allowOverwriteExisting: true);
        if (!analysis.Success || analysis.Document is null)
        {
            return analysis with { DryRun = dryRun };
        }

        if (dryRun)
        {
            return analysis with { DryRun = true };
        }

        ThemePackageDocument document = analysis.Document;
        ThemeRecord? existing = await _store.GetThemeAsync(document.Metadata.Id, cancellationToken).ConfigureAwait(false);
        ThemeRecord record = existing is null
            ? await _store.UpsertThemeAsync(document.Metadata, expectedRowVersion: null, cancellationToken)
                .ConfigureAwait(false)
            : await _store.UpsertThemeAsync(document.Metadata, existing.RowVersion, cancellationToken)
                .ConfigureAwait(false);

        await _store.SaveDraftAsync(
                document.Metadata.Id,
                document.Configuration,
                "Imported theme package",
                createdBy: null,
                record.RowVersion,
                cancellationToken)
            .ConfigureAwait(false);

        return analysis with
        {
            DryRun = false,
            Diagnostics = analysis.Diagnostics.Append("Imported as draft; not published or activated.").ToArray(),
        };
    }

    private void EnsurePublishedInRegistry(string themeId)
    {
        if (_registry.TryGet(themeId, out _))
        {
            return;
        }

        throw new KeyNotFoundException($"Theme '{themeId}' is not registered.");
    }

    private async Task EnsureManagedPublishedAsync(string themeId, CancellationToken cancellationToken)
    {
        if (_registry.TryGet(themeId, out ThemeDefinition? existing) && existing is not null && existing.Metadata.IsBuiltIn)
        {
            return;
        }

        ThemeRevision? published = await _store.GetPublishedAsync(themeId, cancellationToken).ConfigureAwait(false);
        ThemeRecord? record = await _store.GetThemeAsync(themeId, cancellationToken).ConfigureAwait(false);
        if (published is null || record is null)
        {
            if (!_registry.TryGet(themeId, out _))
            {
                throw new KeyNotFoundException($"Theme '{themeId}' is unknown or has no published revision.");
            }

            return;
        }

        _registry.UpsertManaged(new ThemeDefinition(record.Metadata, published.Configuration));
    }
}
