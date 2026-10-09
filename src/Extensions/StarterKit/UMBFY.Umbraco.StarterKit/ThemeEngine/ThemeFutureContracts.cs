namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Future-facing contracts for theme inheritance, versioning, preview, and rollback.
/// These are intentionally unimplemented in SK-00; they document planned extension points.
/// </summary>
public interface IThemeInheritanceResolver
{
    /// <summary>
    /// Resolves an effective theme by walking parent theme links. Not implemented in SK-00.
    /// </summary>
    ThemeDefinition ResolveInherited(string themeId);
}

/// <summary>
/// Future contract for light/dark variant selection. Not implemented in SK-00.
/// </summary>
public interface IThemeVariantSelector
{
    ThemeDefinition SelectVariant(string themeId, string colorScheme);
}

/// <summary>
/// Future contract for preview environments. Not implemented in SK-00.
/// </summary>
public interface IThemePreviewContext
{
    string? PreviewThemeId { get; }
}

/// <summary>
/// Future contract for theme rollback. Not implemented in SK-00.
/// </summary>
public interface IThemeRollbackService
{
    void Snapshot(string themeId);

    void Rollback(string themeId, string snapshotId);
}
