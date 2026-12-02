using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.Health.Semantics;

/// <summary>
/// Resolves semantic roles to property aliases. Explicit site guidance (in-memory only for M2) wins over
/// suggested alias heuristics. Never claims a suggested mapping is definitive.
/// </summary>
public sealed class SemanticPropertyResolver
{
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _explicitByDocType;

    public SemanticPropertyResolver(IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? explicitByDocType = null)
    {
        _explicitByDocType = explicitByDocType
            ?? new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
    }

    public SemanticPropertyMapping Resolve(ContentTypeProfile documentType, string role)
    {
        ArgumentNullException.ThrowIfNull(documentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);

        if (_explicitByDocType.TryGetValue(documentType.Alias, out IReadOnlyDictionary<string, string>? map)
            && map.TryGetValue(role, out string? explicitAlias)
            && !string.IsNullOrWhiteSpace(explicitAlias))
        {
            PropertyCapability? property = documentType.Properties.FirstOrDefault(p =>
                string.Equals(p.Alias, explicitAlias, StringComparison.OrdinalIgnoreCase));
            return new SemanticPropertyMapping(
                Role: role,
                PropertyAlias: explicitAlias,
                Confidence: SemanticMappingConfidence.Explicit,
                Property: property,
                Reason: "Explicit site guidance mapping.");
        }

        foreach (PropertyCapability property in documentType.Properties)
        {
            if (MatchesSuggestion(role, property))
            {
                return new SemanticPropertyMapping(
                    Role: role,
                    PropertyAlias: property.Alias,
                    Confidence: SemanticMappingConfidence.Suggested,
                    Property: property,
                    Reason: $"Suggested from alias/editor kind '{property.Alias}' / '{property.PropertyEditorAlias}'.");
            }
        }

        return new SemanticPropertyMapping(
            Role: role,
            PropertyAlias: null,
            Confidence: SemanticMappingConfidence.Unmapped,
            Property: null,
            Reason: "No explicit or suggested mapping for this role.");
    }

    public IReadOnlyList<SemanticPropertyMapping> ResolveAll(ContentTypeProfile documentType) =>
        new[]
        {
            SemanticRole.PageHeading,
            SemanticRole.MainContent,
            SemanticRole.SeoTitle,
            SemanticRole.SeoDescription,
            SemanticRole.CanonicalUrl,
            SemanticRole.Robots,
            SemanticRole.SocialImage,
            SemanticRole.SocialTitle,
            SemanticRole.SocialDescription,
            SemanticRole.ImageAltText,
        }.Select(role => Resolve(documentType, role)).ToArray();

    private static bool MatchesSuggestion(string role, PropertyCapability property)
    {
        string alias = property.Alias;
        string editor = property.PropertyEditorAlias;
        string kind = property.Kind;

        return role switch
        {
            SemanticRole.PageHeading => AliasContains(alias, "pageTitle", "heading", "headline", "heroTitle", "title")
                                        && kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText,
            SemanticRole.MainContent => AliasContains(alias, "mainContent", "bodyText", "articleText", "pageContent", "content")
                                        && kind is PropertyEditorKind.RichText or PropertyEditorKind.LongText or PropertyEditorKind.BlockGrid,
            SemanticRole.SeoTitle => AliasContains(alias, "seoTitle", "metaTitle", "browserTitle", "ogTitle")
                                     && kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.Unknown,
            SemanticRole.SeoDescription => AliasContains(alias, "seoDescription", "metaDescription", "metaDesc", "ogDescription")
                                           && kind is PropertyEditorKind.LongText or PropertyEditorKind.ShortText or PropertyEditorKind.Unknown,
            SemanticRole.CanonicalUrl => AliasContains(alias, "canonical", "canonicalUrl"),
            SemanticRole.Robots => AliasContains(alias, "robots", "noIndex", "hideFromSearch", "indexability"),
            SemanticRole.SocialImage => AliasContains(alias, "shareImage", "ogImage", "socialImage", "sharingImage")
                                        && kind is PropertyEditorKind.MediaPicker,
            SemanticRole.SocialTitle => AliasContains(alias, "ogTitle", "socialTitle", "shareTitle"),
            SemanticRole.SocialDescription => AliasContains(alias, "ogDescription", "socialDescription", "shareDescription"),
            SemanticRole.ImageAltText => AliasContains(alias, "altText", "alternativeText", "imageAlt"),
            _ => false,
        };
    }

    private static bool AliasContains(string alias, params string[] needles) =>
        needles.Any(n => alias.Contains(n, StringComparison.OrdinalIgnoreCase));
}

public sealed record SemanticPropertyMapping(
    string Role,
    string? PropertyAlias,
    string Confidence,
    PropertyCapability? Property,
    string Reason);
