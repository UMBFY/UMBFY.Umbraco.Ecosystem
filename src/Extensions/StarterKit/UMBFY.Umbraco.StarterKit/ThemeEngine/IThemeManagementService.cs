namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Application service for theme lifecycle (list, draft, publish, activate, rollback, import/export).
/// Mutation methods require <see cref="IThemeMutationGate"/> authorization.
/// </summary>
public interface IThemeManagementService
{
    Task<IReadOnlyList<ThemeDefinition>> ListAvailableThemesAsync(CancellationToken cancellationToken = default);

    Task<EffectiveTheme> GetEffectivePublishedAsync(
        string themeId,
        CancellationToken cancellationToken = default);

    Task<EffectiveTheme> GetEffectiveForSiteAsync(
        ThemeSiteScope scope,
        CancellationToken cancellationToken = default);

    Task<ThemeRevision?> GetDraftAsync(string themeId, CancellationToken cancellationToken = default);

    Task<ThemeRevision?> GetPublishedRevisionAsync(string themeId, CancellationToken cancellationToken = default);

    Task<ThemeRecord> UpsertThemeAsync(
        ThemeMetadata metadata,
        long? expectedRowVersion,
        CancellationToken cancellationToken = default);

    Task<ThemeRevision> SaveDraftAsync(
        string themeId,
        ThemeConfiguration configuration,
        string? changeDescription,
        string? createdBy,
        long expectedThemeRowVersion,
        CancellationToken cancellationToken = default);

    Task<ThemeConfigurationValidationResult> ValidateAsync(
        ThemeConfiguration configuration,
        CancellationToken cancellationToken = default);

    Task<EffectiveTheme> PreviewDraftAsync(
        string themeId,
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
        long? expectedActivationRowVersion,
        string? updatedBy,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ThemeRevision>> GetRevisionHistoryAsync(
        string themeId,
        CancellationToken cancellationToken = default);

    Task<ThemeRevision> RollbackAsync(
        string themeId,
        Guid targetRevisionId,
        long expectedThemeRowVersion,
        string? rolledBackBy,
        string? changeDescription,
        CancellationToken cancellationToken = default);

    Task<string> ExportAsync(string themeId, CancellationToken cancellationToken = default);

    Task<ThemeImportResult> ImportAsync(
        string json,
        bool dryRun,
        CancellationToken cancellationToken = default);
}
