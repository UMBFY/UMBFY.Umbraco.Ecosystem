namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Persistence boundary for managed (non-built-in) themes.
/// </summary>
public interface IThemeStore
{
    Task<IReadOnlyList<ThemeRecord>> ListThemesAsync(CancellationToken cancellationToken = default);

    Task<ThemeRecord?> GetThemeAsync(string themeId, CancellationToken cancellationToken = default);

    Task<ThemeRevision?> GetRevisionAsync(Guid revisionId, CancellationToken cancellationToken = default);

    Task<ThemeRevision?> GetDraftAsync(string themeId, CancellationToken cancellationToken = default);

    Task<ThemeRevision?> GetPublishedAsync(string themeId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ThemeRevision>> ListRevisionsAsync(string themeId, CancellationToken cancellationToken = default);

    Task<ThemeRecord> UpsertThemeAsync(ThemeMetadata metadata, long? expectedRowVersion, CancellationToken cancellationToken = default);

    Task<ThemeRevision> SaveDraftAsync(
        string themeId,
        ThemeConfiguration configuration,
        string? changeDescription,
        string? createdBy,
        long expectedThemeRowVersion,
        CancellationToken cancellationToken = default);

    Task<ThemeRevision> PublishAsync(
        string themeId,
        Guid draftRevisionId,
        long expectedThemeRowVersion,
        string? publishedBy,
        CancellationToken cancellationToken = default);

    Task<ThemeActivation> ActivateAsync(
        ThemeSiteScope scope,
        string themeId,
        Guid publishedRevisionId,
        long? expectedActivationRowVersion,
        string? updatedBy,
        CancellationToken cancellationToken = default);

    Task<ThemeActivation?> GetActivationAsync(ThemeSiteScope scope, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ThemeActivation>> ListActivationsAsync(CancellationToken cancellationToken = default);

    Task<ThemeRevision> RollbackAsync(
        string themeId,
        Guid targetRevisionId,
        long expectedThemeRowVersion,
        string? rolledBackBy,
        string? changeDescription,
        CancellationToken cancellationToken = default);
}
