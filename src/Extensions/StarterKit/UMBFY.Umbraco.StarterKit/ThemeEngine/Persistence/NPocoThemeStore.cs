using UMBFY.Umbraco.StarterKit.Core;
using Umbraco.Cms.Infrastructure.Persistence;
using Umbraco.Cms.Infrastructure.Scoping;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine.Persistence;

/// <summary>
/// NPoco-backed theme store using Umbraco scopes (SQLite + SQL Server).
/// </summary>
public sealed class NPocoThemeStore : IThemeStore
{
    private readonly IScopeProvider _scopeProvider;

    public NPocoThemeStore(IScopeProvider scopeProvider)
    {
        _scopeProvider = scopeProvider;
    }

    public Task<IReadOnlyList<ThemeRecord>> ListThemesAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        List<ThemeDefinitionDto> rows = scope.Database.Fetch<ThemeDefinitionDto>(
            $"SELECT * FROM {ThemeConstants.ThemesTableName} ORDER BY themeId ASC");
        scope.Complete();
        return Task.FromResult<IReadOnlyList<ThemeRecord>>(rows.Select(ToRecord).ToArray());
    }

    public Task<ThemeRecord?> GetThemeAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        ThemeDefinitionDto? row = scope.Database.SingleOrDefault<ThemeDefinitionDto>(
            $"SELECT * FROM {ThemeConstants.ThemesTableName} WHERE themeId = @0",
            themeId);
        scope.Complete();
        return Task.FromResult(row is null ? null : ToRecord(row));
    }

    public Task<ThemeRevision?> GetRevisionAsync(Guid revisionId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        ThemeRevisionDto? row = scope.Database.SingleOrDefault<ThemeRevisionDto>(
            $"SELECT * FROM {ThemeConstants.RevisionsTableName} WHERE revisionId = @0",
            revisionId);
        scope.Complete();
        return Task.FromResult(row is null ? null : ToRevision(row));
    }

    public Task<ThemeRevision?> GetDraftAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        ThemeDefinitionDto? theme = scope.Database.SingleOrDefault<ThemeDefinitionDto>(
            $"SELECT * FROM {ThemeConstants.ThemesTableName} WHERE themeId = @0",
            themeId);
        if (theme?.DraftRevisionId is null)
        {
            scope.Complete();
            return Task.FromResult<ThemeRevision?>(null);
        }

        ThemeRevisionDto? draft = scope.Database.SingleOrDefault<ThemeRevisionDto>(
            $"SELECT * FROM {ThemeConstants.RevisionsTableName} WHERE revisionId = @0",
            theme.DraftRevisionId.Value);
        scope.Complete();
        return Task.FromResult(draft is null ? null : ToRevision(draft));
    }

    public Task<ThemeRevision?> GetPublishedAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        ThemeDefinitionDto? theme = scope.Database.SingleOrDefault<ThemeDefinitionDto>(
            $"SELECT * FROM {ThemeConstants.ThemesTableName} WHERE themeId = @0",
            themeId);
        if (theme?.PublishedRevisionId is null)
        {
            scope.Complete();
            return Task.FromResult<ThemeRevision?>(null);
        }

        ThemeRevisionDto? published = scope.Database.SingleOrDefault<ThemeRevisionDto>(
            $"SELECT * FROM {ThemeConstants.RevisionsTableName} WHERE revisionId = @0",
            theme.PublishedRevisionId.Value);
        scope.Complete();
        return Task.FromResult(published is null ? null : ToRevision(published));
    }

    public Task<IReadOnlyList<ThemeRevision>> ListRevisionsAsync(string themeId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        List<ThemeRevisionDto> rows = scope.Database.Fetch<ThemeRevisionDto>(
            $"SELECT * FROM {ThemeConstants.RevisionsTableName} WHERE themeId = @0 ORDER BY revisionNumber DESC",
            themeId);
        scope.Complete();
        return Task.FromResult<IReadOnlyList<ThemeRevision>>(rows.Select(ToRevision).ToArray());
    }

    public Task<ThemeRecord> UpsertThemeAsync(ThemeMetadata metadata, long? expectedRowVersion, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        IUmbracoDatabase db = scope.Database;
        DateTime now = DateTime.UtcNow;
        ThemeDefinitionDto? existing = db.SingleOrDefault<ThemeDefinitionDto>(
            $"SELECT * FROM {ThemeConstants.ThemesTableName} WHERE themeId = @0",
            metadata.Id);

        if (existing is not null)
        {
            EnsureVersion(existing.RowVersion, expectedRowVersion, metadata.Id);
            existing.Name = metadata.Name;
            existing.Description = metadata.Description;
            existing.ProductVersion = metadata.Version;
            existing.SchemaVersion = StarterKitSchemaVersions.ThemeConfiguration;
            existing.ParentThemeId = metadata.ParentThemeId;
            existing.Category = metadata.ResolvedCategory;
            existing.Publisher = metadata.Publisher;
            existing.MetadataJson = SerializeMetadata(metadata with { IsBuiltIn = false });
            existing.RowVersion += 1;
            existing.UpdatedUtc = now;
            db.Update(existing);
            scope.Complete();
            return Task.FromResult(ToRecord(existing));
        }

        ThemeDefinitionDto created = new()
        {
            ThemeId = metadata.Id,
            Name = metadata.Name,
            Description = metadata.Description,
            ProductVersion = metadata.Version,
            SchemaVersion = StarterKitSchemaVersions.ThemeConfiguration,
            ParentThemeId = metadata.ParentThemeId,
            Category = metadata.ResolvedCategory,
            Publisher = metadata.Publisher,
            MetadataJson = SerializeMetadata(metadata with { IsBuiltIn = false }),
            PublishedRevisionId = null,
            DraftRevisionId = null,
            RowVersion = 1,
            CreatedUtc = now,
            UpdatedUtc = now,
        };
        db.Insert(created);
        scope.Complete();
        return Task.FromResult(ToRecord(created));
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
        using IScope scope = _scopeProvider.CreateScope();
        IUmbracoDatabase db = scope.Database;
        ThemeDefinitionDto theme = RequireTheme(db, themeId);
        EnsureVersion(theme.RowVersion, expectedThemeRowVersion, themeId);

        int next = db.ExecuteScalar<int>(
            $"SELECT COALESCE(MAX(revisionNumber), 0) FROM {ThemeConstants.RevisionsTableName} WHERE themeId = @0",
            themeId) + 1;

        string json = ThemeDocumentSerializer.SerializeConfiguration(configuration);
        ThemeRevisionDto draft = new()
        {
            RevisionId = Guid.NewGuid(),
            ThemeId = themeId,
            RevisionNumber = next,
            State = (int)ThemeRevisionState.Draft,
            ConfigurationJson = json,
            ConfigurationHash = ThemeDocumentSerializer.ComputeHash(json),
            ChangeDescription = changeDescription,
            CreatedBy = createdBy,
            CreatedUtc = DateTime.UtcNow,
        };
        db.Insert(draft);

        theme.DraftRevisionId = draft.RevisionId;
        theme.RowVersion += 1;
        theme.UpdatedUtc = DateTime.UtcNow;
        db.Update(theme);

        scope.Complete();
        return Task.FromResult(ToRevision(draft));
    }

    public Task<ThemeRevision> PublishAsync(
        string themeId,
        Guid draftRevisionId,
        long expectedThemeRowVersion,
        string? publishedBy,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        IUmbracoDatabase db = scope.Database;
        ThemeDefinitionDto theme = RequireTheme(db, themeId);
        EnsureVersion(theme.RowVersion, expectedThemeRowVersion, themeId);

        ThemeRevisionDto? draft = db.SingleOrDefault<ThemeRevisionDto>(
            $"SELECT * FROM {ThemeConstants.RevisionsTableName} WHERE revisionId = @0",
            draftRevisionId);
        if (draft is null ||
            draft.State != (int)ThemeRevisionState.Draft ||
            !string.Equals(draft.ThemeId, themeId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Draft revision '{draftRevisionId}' is not valid for theme '{themeId}'.");
        }

        if (theme.PublishedRevisionId is Guid previousId)
        {
            ThemeRevisionDto? previous = db.SingleOrDefault<ThemeRevisionDto>(
                $"SELECT * FROM {ThemeConstants.RevisionsTableName} WHERE revisionId = @0",
                previousId);
            if (previous is not null)
            {
                previous.State = (int)ThemeRevisionState.Archived;
                db.Update(previous);
            }
        }

        draft.State = (int)ThemeRevisionState.Published;
        db.Update(draft);

        theme.PublishedRevisionId = draft.RevisionId;
        theme.DraftRevisionId = null;
        theme.RowVersion += 1;
        theme.UpdatedUtc = DateTime.UtcNow;
        db.Update(theme);

        _ = publishedBy;
        scope.Complete();
        return Task.FromResult(ToRevision(draft));
    }

    public Task<ThemeActivation> ActivateAsync(
        ThemeSiteScope scopeId,
        string themeId,
        Guid publishedRevisionId,
        long? expectedActivationRowVersion,
        string? updatedBy,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        IUmbracoDatabase db = scope.Database;
        ThemeDefinitionDto theme = RequireTheme(db, themeId);
        if (theme.PublishedRevisionId != publishedRevisionId)
        {
            throw new InvalidOperationException("Activation requires the theme's current published revision.");
        }

        ThemeActivationDto? existing = db.SingleOrDefault<ThemeActivationDto>(
            $"SELECT * FROM {ThemeConstants.ActivationsTableName} WHERE siteScopeId = @0",
            scopeId.ScopeId);

        if (existing is not null)
        {
            EnsureVersion(existing.RowVersion, expectedActivationRowVersion, scopeId.ScopeId);
            existing.ActiveThemeId = themeId;
            existing.PublishedRevisionId = publishedRevisionId;
            existing.RowVersion += 1;
            existing.UpdatedUtc = DateTime.UtcNow;
            existing.UpdatedBy = updatedBy;
            db.Update(existing);
            scope.Complete();
            return Task.FromResult(ToActivation(existing));
        }

        ThemeActivationDto created = new()
        {
            SiteScopeId = scopeId.ScopeId,
            ActiveThemeId = themeId,
            PublishedRevisionId = publishedRevisionId,
            RowVersion = 1,
            UpdatedUtc = DateTime.UtcNow,
            UpdatedBy = updatedBy,
        };
        db.Insert(created);
        scope.Complete();
        return Task.FromResult(ToActivation(created));
    }

    public Task<ThemeActivation?> GetActivationAsync(ThemeSiteScope siteScope, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        ThemeActivationDto? row = scope.Database.SingleOrDefault<ThemeActivationDto>(
            $"SELECT * FROM {ThemeConstants.ActivationsTableName} WHERE siteScopeId = @0",
            siteScope.ScopeId);
        scope.Complete();
        return Task.FromResult(row is null ? null : ToActivation(row));
    }

    public Task<IReadOnlyList<ThemeActivation>> ListActivationsAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using IScope scope = _scopeProvider.CreateScope();
        List<ThemeActivationDto> rows = scope.Database.Fetch<ThemeActivationDto>(
            $"SELECT * FROM {ThemeConstants.ActivationsTableName}");
        scope.Complete();
        return Task.FromResult<IReadOnlyList<ThemeActivation>>(rows.Select(ToActivation).ToArray());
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
        using IScope scope = _scopeProvider.CreateScope();
        IUmbracoDatabase db = scope.Database;
        ThemeDefinitionDto theme = RequireTheme(db, themeId);
        EnsureVersion(theme.RowVersion, expectedThemeRowVersion, themeId);

        ThemeRevisionDto? target = db.SingleOrDefault<ThemeRevisionDto>(
            $"SELECT * FROM {ThemeConstants.RevisionsTableName} WHERE revisionId = @0",
            targetRevisionId);
        if (target is null || !string.Equals(target.ThemeId, themeId, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Revision '{targetRevisionId}' is not part of theme '{themeId}'.");
        }

        ThemeConfiguration configuration = ThemeDocumentSerializer.DeserializeConfiguration(target.ConfigurationJson);
        int next = db.ExecuteScalar<int>(
            $"SELECT COALESCE(MAX(revisionNumber), 0) FROM {ThemeConstants.RevisionsTableName} WHERE themeId = @0",
            themeId) + 1;
        string json = ThemeDocumentSerializer.SerializeConfiguration(configuration);
        ThemeRevisionDto draft = new()
        {
            RevisionId = Guid.NewGuid(),
            ThemeId = themeId,
            RevisionNumber = next,
            State = (int)ThemeRevisionState.Draft,
            ConfigurationJson = json,
            ConfigurationHash = ThemeDocumentSerializer.ComputeHash(json),
            ChangeDescription = changeDescription ?? $"Rollback to revision {target.RevisionNumber}",
            CreatedBy = rolledBackBy,
            CreatedUtc = DateTime.UtcNow,
        };
        db.Insert(draft);

        if (theme.PublishedRevisionId is Guid previousId)
        {
            ThemeRevisionDto? previous = db.SingleOrDefault<ThemeRevisionDto>(
                $"SELECT * FROM {ThemeConstants.RevisionsTableName} WHERE revisionId = @0",
                previousId);
            if (previous is not null)
            {
                previous.State = (int)ThemeRevisionState.Archived;
                db.Update(previous);
            }
        }

        draft.State = (int)ThemeRevisionState.Published;
        db.Update(draft);

        theme.PublishedRevisionId = draft.RevisionId;
        theme.DraftRevisionId = null;
        theme.RowVersion += 1;
        theme.UpdatedUtc = DateTime.UtcNow;
        db.Update(theme);

        scope.Complete();
        return Task.FromResult(ToRevision(draft));
    }

    private static ThemeDefinitionDto RequireTheme(IUmbracoDatabase db, string themeId)
    {
        ThemeDefinitionDto? theme = db.SingleOrDefault<ThemeDefinitionDto>(
            $"SELECT * FROM {ThemeConstants.ThemesTableName} WHERE themeId = @0",
            themeId);
        return theme ?? throw new KeyNotFoundException($"Theme '{themeId}' was not found in the store.");
    }

    private static void EnsureVersion(long actual, long? expected, string subject)
    {
        if (expected is not null && expected.Value != actual)
        {
            throw new InvalidOperationException(
                $"Optimistic concurrency conflict for '{subject}'. Expected row version {expected}, actual {actual}.");
        }
    }

    private static string SerializeMetadata(ThemeMetadata metadata) =>
        ThemeDocumentSerializer.SerializePackage(
            new ThemePackageDocument(
                StarterKitSchemaVersions.ThemePackage,
                metadata,
                ThemeConfiguration.CreateNeutral() with { ThemeId = metadata.Id }));

    private static ThemeRecord ToRecord(ThemeDefinitionDto dto)
    {
        ThemeMetadata metadata = TryReadMetadata(dto);
        return new ThemeRecord(
            Metadata: metadata,
            PublishedRevisionId: dto.PublishedRevisionId,
            DraftRevisionId: dto.DraftRevisionId,
            RowVersion: dto.RowVersion,
            CreatedUtc: new DateTimeOffset(DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc)),
            UpdatedUtc: new DateTimeOffset(DateTime.SpecifyKind(dto.UpdatedUtc, DateTimeKind.Utc)));
    }

    private static ThemeMetadata TryReadMetadata(ThemeDefinitionDto dto)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(dto.MetadataJson) && dto.MetadataJson.Contains("\"metadata\"", StringComparison.OrdinalIgnoreCase))
            {
                ThemePackageDocument doc = ThemeDocumentSerializer.DeserializePackage(dto.MetadataJson);
                return doc.Metadata with { IsBuiltIn = false };
            }
        }
        catch
        {
            // Fall through to column projection.
        }

        return new ThemeMetadata(
            Id: dto.ThemeId,
            Name: dto.Name,
            Version: dto.ProductVersion,
            ParentThemeId: dto.ParentThemeId,
            Description: dto.Description ?? string.Empty,
            Category: dto.Category,
            Publisher: dto.Publisher,
            IsBuiltIn: false);
    }

    private static ThemeRevision ToRevision(ThemeRevisionDto dto) =>
        new(
            RevisionId: dto.RevisionId,
            ThemeId: dto.ThemeId,
            RevisionNumber: dto.RevisionNumber,
            State: (ThemeRevisionState)dto.State,
            Configuration: ThemeDocumentSerializer.DeserializeConfiguration(dto.ConfigurationJson),
            ConfigurationHash: dto.ConfigurationHash,
            ChangeDescription: dto.ChangeDescription,
            CreatedBy: dto.CreatedBy,
            CreatedUtc: new DateTimeOffset(DateTime.SpecifyKind(dto.CreatedUtc, DateTimeKind.Utc)));

    private static ThemeActivation ToActivation(ThemeActivationDto dto) =>
        new(
            SiteScopeId: dto.SiteScopeId,
            ActiveThemeId: dto.ActiveThemeId,
            PublishedRevisionId: dto.PublishedRevisionId,
            RowVersion: dto.RowVersion,
            UpdatedUtc: new DateTimeOffset(DateTime.SpecifyKind(dto.UpdatedUtc, DateTimeKind.Utc)),
            UpdatedBy: dto.UpdatedBy);
}
