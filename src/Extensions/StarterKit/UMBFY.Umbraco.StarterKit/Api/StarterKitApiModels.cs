using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Api;

public sealed class StarterKitThemeListResponse
{
    public required StarterKitThemeSummary[] Items { get; init; }

    public required StarterKitPermissionsResponse Permissions { get; init; }
}

public sealed class StarterKitThemeDetailResponse
{
    public required StarterKitThemeSummary Theme { get; init; }

    public required string[] InheritanceChain { get; init; }

    public required string PreferredColorScheme { get; init; }

    public required StarterKitColorPreview[] ColorPreviews { get; init; }

    public Guid? DraftRevisionId { get; init; }

    public required StarterKitPermissionsResponse Permissions { get; init; }
}

public sealed class StarterKitThemeSummary
{
    public required string Id { get; init; }

    public required string Name { get; init; }

    public required string Version { get; init; }

    public required string Category { get; init; }

    public required string Description { get; init; }

    public required bool IsBuiltIn { get; init; }

    public string? ParentThemeId { get; init; }

    public required string[] AvailableColorSchemes { get; init; }

    public required string DefaultColorScheme { get; init; }
}

public sealed class StarterKitColorPreview
{
    public required string TokenId { get; init; }

    public required string Category { get; init; }

    public required string LightValue { get; init; }

    public string? DarkValue { get; init; }
}

public sealed class StarterKitPermissionsResponse
{
    public required bool CanRead { get; init; }

    public required bool CanEditDraft { get; init; }

    public required bool CanPublish { get; init; }

    public required bool CanActivate { get; init; }

    public required bool CanRollback { get; init; }
}

public sealed class StarterKitSaveDraftRequest
{
    public required ThemeConfiguration Configuration { get; init; }

    public required long ExpectedRowVersion { get; init; }

    public string? ChangeDescription { get; init; }
}

public sealed class StarterKitPublishRequest
{
    public required Guid DraftRevisionId { get; init; }

    public required long ExpectedRowVersion { get; init; }
}

public sealed class StarterKitActivateRequest
{
    public required string ThemeId { get; init; }

    public string? SiteScopeId { get; init; }

    public long? ExpectedRowVersion { get; init; }
}

public sealed class StarterKitThemeRevisionResponse
{
    public required Guid RevisionId { get; init; }

    public required string ThemeId { get; init; }

    public required int RevisionNumber { get; init; }

    public required string State { get; init; }

    public required string ConfigurationHash { get; init; }

    public string? ChangeDescription { get; init; }

    public required DateTimeOffset CreatedUtc { get; init; }
}

public sealed class StarterKitActivationResponse
{
    public required string SiteScopeId { get; init; }

    public required string ActiveThemeId { get; init; }

    public required Guid PublishedRevisionId { get; init; }

    public required long RowVersion { get; init; }
}

public sealed class StarterKitValidatePropertyValueRequest
{
    public required string EditorAlias { get; init; }

    public required string Json { get; init; }
}

public sealed class StarterKitValidatePropertyValueResponse
{
    public required bool IsValid { get; init; }

    public required string[] Errors { get; init; }
}

public sealed class StarterKitPropertyEditorCatalogResponse
{
    public required StarterKitPropertyEditorItem[] Items { get; init; }
}

public sealed class StarterKitPropertyEditorItem
{
    public required string Alias { get; init; }

    public required string Name { get; init; }

    public required string Group { get; init; }

    public required string Icon { get; init; }

    public required string Description { get; init; }
}
