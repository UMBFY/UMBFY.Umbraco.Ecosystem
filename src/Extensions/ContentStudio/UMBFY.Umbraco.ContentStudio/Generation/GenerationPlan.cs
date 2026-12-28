using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Generation;

/// <summary>Roles that may participate in M3.4 write-capable text generation when mapped Valid.</summary>
public static class GenerationSupportedRoles
{
    public static IReadOnlyList<string> TextRoles { get; } =
    [
        SemanticRole.PageHeading,
        SemanticRole.SupportingHeading,
        SemanticRole.MainContent,
        SemanticRole.SeoTitle,
        SemanticRole.SeoDescription,
        SemanticRole.SocialTitle,
        SemanticRole.SocialDescription,
    ];

    public static bool IsSupported(string role) =>
        TextRoles.Contains(role, StringComparer.Ordinal);
}

/// <summary>Editor kinds that may be generated in M3.4.</summary>
public static class GenerationSupportedEditorKinds
{
    public static bool IsTextPrimitive(string kind) =>
        kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.RichText;
}

public sealed class GenerationPlan
{
    public required Guid ContentKey { get; init; }
    public required Guid ContentTypeKey { get; init; }
    public required string ContentTypeAlias { get; init; }
    public required string Culture { get; init; }
    public required string ContentVersionId { get; init; }
    public DateTime? ContentUpdateUtc { get; init; }
    public required string SchemaFingerprint { get; init; }
    public required int MappingRevision { get; init; }
    public required IReadOnlyList<GenerationPlanItem> Items { get; init; }
    public required IReadOnlyList<GenerationUnsupportedTarget> Unsupported { get; init; }
}

public sealed class GenerationPlanItem
{
    public required string Role { get; init; }
    public required Guid PropertyTypeKey { get; init; }
    public required string PropertyAlias { get; init; }
    public required string EditorKind { get; init; }
    public required string PropertyEditorAlias { get; init; }
    public required string BindingFingerprint { get; init; }
    public required bool Mandatory { get; init; }
    public int? MaxChars { get; init; }
    public string? ValidationRegExp { get; init; }
    public string? CurrentValue { get; init; }

    /// <summary>The field's name in the page editor.</summary>
    public string? Name { get; init; }
}

public sealed class GenerationUnsupportedTarget
{
    public required string Role { get; init; }
    public string? PropertyAlias { get; init; }
    public required string Reason { get; init; }
}
