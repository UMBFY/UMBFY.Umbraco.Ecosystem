using UMBFY.Umbraco.StarterKit.Core;

namespace UMBFY.Umbraco.StarterKit.ThemeEngine;

/// <summary>
/// Result of a theme import (dry-run or applied).
/// </summary>
public sealed record ThemeImportResult(
    bool Success,
    bool DryRun,
    string ThemeId,
    IReadOnlyList<string> Diagnostics,
    ThemePackageDocument? Document);

/// <summary>
/// Validates and materializes portable theme JSON packages.
/// Import never activates or publishes.
/// </summary>
public sealed class ThemeImportExportService
{
    private readonly ThemeConfigurationValidator _validator;
    private readonly IThemeRegistry _registry;

    public ThemeImportExportService(ThemeConfigurationValidator validator, IThemeRegistry registry)
    {
        _validator = validator;
        _registry = registry;
    }

    public string Export(ThemeMetadata metadata, ThemeConfiguration configuration)
    {
        ThemePackageDocument document = new(
            SchemaVersion: StarterKitSchemaVersions.ThemePackage,
            Metadata: metadata with { IsBuiltIn = false },
            Configuration: configuration);
        return ThemeDocumentSerializer.SerializePackage(document);
    }

    public ThemeImportResult Analyze(string json, bool allowOverwriteExisting)
    {
        List<string> diagnostics = [];
        ThemePackageDocument document;
        try
        {
            document = ThemeDocumentSerializer.DeserializePackage(json);
        }
        catch (Exception ex)
        {
            return new ThemeImportResult(false, true, string.Empty, [ex.Message], null);
        }

        if (!string.Equals(document.SchemaVersion, StarterKitSchemaVersions.ThemePackage, StringComparison.Ordinal))
        {
            diagnostics.Add($"Unsupported theme package schema '{document.SchemaVersion}'.");
        }

        if (string.IsNullOrWhiteSpace(document.Metadata.Id))
        {
            diagnostics.Add("Theme id must not be empty.");
        }

        if (document.Metadata.IsBuiltIn ||
            string.Equals(document.Metadata.Id, StarterKitConstants.DefaultThemeId, StringComparison.Ordinal))
        {
            diagnostics.Add("Import must not overwrite the built-in neutral theme id.");
        }

        if (_registry.TryGet(document.Metadata.Id, out ThemeDefinition? existing) &&
            existing is not null &&
            existing.Metadata.IsBuiltIn)
        {
            diagnostics.Add($"Theme id '{document.Metadata.Id}' is a built-in theme and cannot be imported over.");
        }
        else if (_registry.TryGet(document.Metadata.Id, out _) && !allowOverwriteExisting)
        {
            diagnostics.Add($"Theme id '{document.Metadata.Id}' already exists (conflict).");
        }

        if (document.Metadata.ParentThemeId is string parentId &&
            !_registry.TryGet(parentId, out _))
        {
            diagnostics.Add($"Parent theme '{parentId}' is not registered.");
        }

        if (!string.Equals(document.Metadata.Id, document.Configuration.ThemeId, StringComparison.Ordinal))
        {
            diagnostics.Add("Metadata id and configuration ThemeId must match.");
        }

        ThemeConfigurationValidationResult validation = _validator.Validate(document.Configuration);
        if (!validation.IsValid)
        {
            diagnostics.AddRange(validation.Errors);
        }

        bool success = diagnostics.Count == 0;
        return new ThemeImportResult(success, true, document.Metadata.Id, diagnostics, success ? document : document);
    }
}
