namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Resolves parent→child theme inheritance into an effective configuration.
/// </summary>
public interface IThemeInheritanceResolver
{
    /// <summary>
    /// Resolves an effective theme definition (tokens merged) by walking parent links.
    /// </summary>
    ThemeDefinition ResolveInherited(string themeId);

    /// <summary>
    /// Resolves full effective theme including provenance and presets.
    /// </summary>
    EffectiveTheme ResolveEffective(string themeId);
}

/// <summary>
/// Website color-scheme policy selection (light / dark / system).
/// </summary>
public interface IThemeVariantSelector
{
    ThemeDefinition SelectVariant(string themeId, string colorScheme);
}

/// <summary>
/// Future contract for preview environments (Design Studio).
/// </summary>
public interface IThemePreviewContext
{
    string? PreviewThemeId { get; }
}

/// <summary>
/// Rollback via new revision derived from a prior snapshot (SK-02: use <see cref="IThemeManagementService.RollbackAsync"/>).
/// </summary>
public interface IThemeRollbackService
{
    void Snapshot(string themeId);

    void Rollback(string themeId, string snapshotId);
}
