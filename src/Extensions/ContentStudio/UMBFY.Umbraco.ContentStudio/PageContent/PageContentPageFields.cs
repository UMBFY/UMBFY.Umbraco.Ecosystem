using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Semantics;

namespace UMBFY.Umbraco.ContentStudio.PageContent;

/// <summary>
/// The page's own text fields, such as its heading and SEO description. Only fields an administrator has mapped to a
/// role are written; Content Studio does not guess what a document property is for.
/// </summary>
public static class PageContentPageFields
{
    public static async Task<IReadOnlyList<PageContentField>> ResolveAsync(
        ISemanticMappingService mappings,
        ComponentIntelligenceEntry documentType,
        Guid siteRootKey,
        string? culture,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(mappings);
        ArgumentNullException.ThrowIfNull(documentType);

        SemanticEffectiveMappingsResponse effective = await mappings
            .GetEffectiveAsync(documentType.Key, siteRootKey, culture, cancellationToken)
            .ConfigureAwait(false);

        var fields = new List<PageContentField>();
        foreach (string role in GenerationSupportedRoles.TextRoles)
        {
            SemanticMappingView? mapping = effective.Mappings.FirstOrDefault(m => m.Role == role && m.IsWriteEligible);
            ComponentPropertyIntelligence? property = mapping is null
                ? null
                : documentType.Properties.FirstOrDefault(p =>
                    string.Equals(p.Alias, mapping.PropertyAlias, StringComparison.OrdinalIgnoreCase));

            // Two roles may share one property; the first role writes it.
            if (property is { Supported: true }
                && GenerationSupportedEditorKinds.IsTextPrimitive(property.Kind)
                && fields.All(f => f.Alias != property.Alias))
            {
                fields.Add(PageContentFieldPlanner.TextField(property, role));
            }
        }

        return fields;
    }
}
