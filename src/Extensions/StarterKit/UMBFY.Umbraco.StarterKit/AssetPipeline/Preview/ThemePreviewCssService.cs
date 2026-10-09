using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.AssetPipeline;

/// <summary>
/// Draft preview CSS — isolated from public manifests and long-lived CDN caching.
/// </summary>
public sealed class ThemePreviewCssService : IThemePreviewCssService
{
    private readonly IThemeStore _store;
    private readonly IThemeRegistry _registry;
    private readonly IThemeInheritanceResolver _inheritance;
    private readonly IThemeAssetPublisher _publisher;
    private readonly IThemeMutationGate _mutationGate;
    private readonly AssetPipelineOptionsAccessor _options;

    public ThemePreviewCssService(
        IThemeStore store,
        IThemeRegistry registry,
        IThemeInheritanceResolver inheritance,
        IThemeAssetPublisher publisher,
        IThemeMutationGate mutationGate,
        AssetPipelineOptionsAccessor options)
    {
        _store = store;
        _registry = registry;
        _inheritance = inheritance;
        _publisher = publisher;
        _mutationGate = mutationGate;
        _options = options;
    }

    public async Task<ThemeStylesheetReference> CreatePreviewAsync(
        string themeId,
        Guid draftRevisionId,
        CancellationToken cancellationToken = default)
    {
        _mutationGate.EnsureCanEditDraft();

        ThemeRevision? draft = await _store.GetDraftAsync(themeId, cancellationToken).ConfigureAwait(false);
        if (draft is null || draft.RevisionId != draftRevisionId)
        {
            throw new UnauthorizedAccessException("Preview rejected: draft revision is not available.");
        }

        ThemeRecord? record = await _store.GetThemeAsync(themeId, cancellationToken).ConfigureAwait(false);
        ThemeMetadata metadata = record?.Metadata ?? new ThemeMetadata(
            themeId,
            themeId,
            "0.0.0",
            ParentThemeId: null,
            Description: "Preview draft");

        ThemeDefinition preview = new(metadata with { IsBuiltIn = false }, draft.Configuration);
        _registry.UpsertManaged(preview);
        try
        {
            EffectiveTheme effective = _inheritance.ResolveEffective(themeId);
            string previewId = Guid.NewGuid().ToString("N");
            ThemeAssetPublicationResult result = await _publisher
                .PreparePreviewAsync(previewId, effective, draftRevisionId, cancellationToken)
                .ConfigureAwait(false);

            return result.Reference with
            {
                PublicUrl = _options.ResolvePublicUrl(result.Reference.RelativePath),
                IsPreview = true,
            };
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

    public Task<ThemeStylesheetReference?> TryGetPreviewAsync(
        string previewId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _mutationGate.EnsureCanEditDraft();
        ArgumentException.ThrowIfNullOrWhiteSpace(previewId);
        // Preview bytes are served via the guarded HTTP endpoint from storage; no public listing.
        return Task.FromResult<ThemeStylesheetReference?>(null);
    }
}

/// <summary>
/// Authorization policy helper for preview asset HTTP access.
/// </summary>
public sealed class PreviewAssetAccessPolicy
{
    private readonly IThemeMutationGate _mutationGate;

    public PreviewAssetAccessPolicy(IThemeMutationGate mutationGate)
    {
        _mutationGate = mutationGate;
    }

    public bool CanAccessPreview()
    {
        try
        {
            _mutationGate.EnsureCanEditDraft();
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
