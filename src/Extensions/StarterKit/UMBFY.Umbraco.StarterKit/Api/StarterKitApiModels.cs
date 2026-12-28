
namespace UMBFY.Umbraco.StarterKit.Api;

public sealed class StarterKitThemeListResponse
{
    public required StarterKitThemeSummary[] Items { get; init; }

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

public sealed class StarterKitPermissionsResponse
{
    public required bool CanRead { get; init; }

    public required bool CanEditDraft { get; init; }

    public required bool CanPublish { get; init; }

    public required bool CanActivate { get; init; }

    public required bool CanRollback { get; init; }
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
