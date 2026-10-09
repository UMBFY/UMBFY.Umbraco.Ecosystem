using System.Collections.Concurrent;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence;

/// <summary>
/// Process-local theme store for unit tests and environments without DB migrations yet.
/// </summary>
public sealed class InMemoryThemeStore : IThemeStore
{
    private readonly object _gate = new();
    private readonly ConcurrentDictionary<string, ThemeRecord> _themes = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Guid, ThemeRevision> _revisions = new();
    private readonly ConcurrentDictionary<string, ThemeActivation> _activations = new(StringComparer.Ordinal);

    public Task<IReadOnlyList<ThemeRecord>> ListThemesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<ThemeRecord>>(
            _themes.Values.OrderBy(t => t.Metadata.Id, StringComparer.Ordinal).ToArray());
    }

    public Task<ThemeRecord?> GetThemeAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _themes.TryGetValue(themeId, out ThemeRecord? record);
        return Task.FromResult(record);
    }

    public Task<ThemeRevision?> GetRevisionAsync(Guid revisionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _revisions.TryGetValue(revisionId, out ThemeRevision? revision);
        return Task.FromResult(revision);
    }

    public Task<ThemeRevision?> GetDraftAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_themes.TryGetValue(themeId, out ThemeRecord? theme) || theme.DraftRevisionId is null)
        {
            return Task.FromResult<ThemeRevision?>(null);
        }

        _revisions.TryGetValue(theme.DraftRevisionId.Value, out ThemeRevision? draft);
        return Task.FromResult(draft);
    }

    public Task<ThemeRevision?> GetPublishedAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!_themes.TryGetValue(themeId, out ThemeRecord? theme) || theme.PublishedRevisionId is null)
        {
            return Task.FromResult<ThemeRevision?>(null);
        }

        _revisions.TryGetValue(theme.PublishedRevisionId.Value, out ThemeRevision? published);
        return Task.FromResult(published);
    }

    public Task<IReadOnlyList<ThemeRevision>> ListRevisionsAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        IReadOnlyList<ThemeRevision> list = _revisions.Values
            .Where(r => string.Equals(r.ThemeId, themeId, StringComparison.Ordinal))
            .OrderByDescending(r => r.RevisionNumber)
            .ToArray();
        return Task.FromResult(list);
    }

    public Task<ThemeRecord> UpsertThemeAsync(ThemeMetadata metadata, long? expectedRowVersion, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            if (_themes.TryGetValue(metadata.Id, out ThemeRecord? existing))
            {
                EnsureVersion(existing.RowVersion, expectedRowVersion, metadata.Id);
                ThemeRecord updated = existing with
                {
                    Metadata = metadata with { IsBuiltIn = false },
                    RowVersion = existing.RowVersion + 1,
                    UpdatedUtc = now,
                };
                _themes[metadata.Id] = updated;
                return Task.FromResult(updated);
            }

            ThemeRecord created = new(
                Metadata: metadata with { IsBuiltIn = false },
                PublishedRevisionId: null,
                DraftRevisionId: null,
                RowVersion: 1,
                CreatedUtc: now,
                UpdatedUtc: now);
            _themes[metadata.Id] = created;
            return Task.FromResult(created);
        }
    }

    public Task<ThemeRevision> SaveDraftAsync(
        string themeId,
        ThemeConfiguration configuration,
        string? changeDescription,
        string? createdBy,
        long expectedThemeRowVersion,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            ThemeRecord theme = RequireTheme(themeId);
            EnsureVersion(theme.RowVersion, expectedThemeRowVersion, themeId);
            int next = _revisions.Values.Where(r => r.ThemeId == themeId).Select(r => r.RevisionNumber).DefaultIfEmpty(0).Max() + 1;
            string json = ThemeDocumentSerializer.SerializeConfiguration(configuration);
            ThemeRevision draft = new(
                RevisionId: Guid.NewGuid(),
                ThemeId: themeId,
                RevisionNumber: next,
                State: ThemeRevisionState.Draft,
                Configuration: configuration,
                ConfigurationHash: ThemeDocumentSerializer.ComputeHash(json),
                ChangeDescription: changeDescription,
                CreatedBy: createdBy,
                CreatedUtc: DateTimeOffset.UtcNow);
            _revisions[draft.RevisionId] = draft;
            _themes[themeId] = theme with
            {
                DraftRevisionId = draft.RevisionId,
                RowVersion = theme.RowVersion + 1,
                UpdatedUtc = DateTimeOffset.UtcNow,
            };
            return Task.FromResult(draft);
        }
    }

    public Task<ThemeRevision> PublishAsync(
        string themeId,
        Guid draftRevisionId,
        long expectedThemeRowVersion,
        string? publishedBy,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            ThemeRecord theme = RequireTheme(themeId);
            EnsureVersion(theme.RowVersion, expectedThemeRowVersion, themeId);
            if (!_revisions.TryGetValue(draftRevisionId, out ThemeRevision? draft) ||
                draft.State != ThemeRevisionState.Draft ||
                !string.Equals(draft.ThemeId, themeId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Draft revision '{draftRevisionId}' is not valid for theme '{themeId}'.");
            }

            if (theme.PublishedRevisionId is Guid previousId &&
                _revisions.TryGetValue(previousId, out ThemeRevision? previous))
            {
                _revisions[previousId] = previous with { State = ThemeRevisionState.Archived };
            }

            ThemeRevision published = draft with { State = ThemeRevisionState.Published };
            _revisions[published.RevisionId] = published;
            _themes[themeId] = theme with
            {
                PublishedRevisionId = published.RevisionId,
                DraftRevisionId = null,
                RowVersion = theme.RowVersion + 1,
                UpdatedUtc = DateTimeOffset.UtcNow,
            };
            _ = publishedBy;
            return Task.FromResult(published);
        }
    }

    public Task<ThemeActivation> ActivateAsync(
        ThemeSiteScope scope,
        string themeId,
        Guid publishedRevisionId,
        long? expectedActivationRowVersion,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            ThemeRecord theme = RequireTheme(themeId);
            if (theme.PublishedRevisionId != publishedRevisionId)
            {
                throw new InvalidOperationException("Activation requires the theme's current published revision.");
            }

            if (_activations.TryGetValue(scope.ScopeId, out ThemeActivation? existing))
            {
                EnsureVersion(existing.RowVersion, expectedActivationRowVersion, scope.ScopeId);
            }

            ThemeActivation activation = new(
                SiteScopeId: scope.ScopeId,
                ActiveThemeId: themeId,
                PublishedRevisionId: publishedRevisionId,
                RowVersion: (existing?.RowVersion ?? 0) + 1,
                UpdatedUtc: DateTimeOffset.UtcNow,
                UpdatedBy: updatedBy);
            _activations[scope.ScopeId] = activation;
            return Task.FromResult(activation);
        }
    }

    public Task<ThemeActivation?> GetActivationAsync(ThemeSiteScope scope, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _activations.TryGetValue(scope.ScopeId, out ThemeActivation? activation);
        return Task.FromResult(activation);
    }

    public Task<IReadOnlyList<ThemeActivation>> ListActivationsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<ThemeActivation>>(_activations.Values.ToArray());
    }

    public Task<ThemeRevision> RollbackAsync(
        string themeId,
        Guid targetRevisionId,
        long expectedThemeRowVersion,
        string? rolledBackBy,
        string? changeDescription,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            ThemeRecord theme = RequireTheme(themeId);
            EnsureVersion(theme.RowVersion, expectedThemeRowVersion, themeId);
            if (!_revisions.TryGetValue(targetRevisionId, out ThemeRevision? target) ||
                !string.Equals(target.ThemeId, themeId, StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"Revision '{targetRevisionId}' is not part of theme '{themeId}'.");
            }

            ThemeRevision draft = SaveDraftAsync(
                themeId,
                target.Configuration,
                changeDescription ?? $"Rollback to revision {target.RevisionNumber}",
                rolledBackBy,
                theme.RowVersion,
                cancellationToken).GetAwaiter().GetResult();

            ThemeRecord refreshed = RequireTheme(themeId);
            return PublishAsync(themeId, draft.RevisionId, refreshed.RowVersion, rolledBackBy, cancellationToken);
        }
    }

    private ThemeRecord RequireTheme(string themeId)
    {
        if (!_themes.TryGetValue(themeId, out ThemeRecord? theme))
        {
            throw new KeyNotFoundException($"Theme '{themeId}' was not found in the store.");
        }

        return theme;
    }

    private static void EnsureVersion(long actual, long? expected, string subject)
    {
        if (expected is not null && expected.Value != actual)
        {
            throw new InvalidOperationException(
                $"Optimistic concurrency conflict for '{subject}'. Expected row version {expected}, actual {actual}.");
        }
    }
}
