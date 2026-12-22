using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.PropertyRules;

/// <summary>Writes the intro, outro and theme font rules for the types this site actually has.</summary>
public interface IStarterKitPropertyRulesService
{
    /// <summary>The import payload, built from the live element types.</summary>
    RulesExport Build();
}

/// <inheritdoc />
public sealed class StarterKitPropertyRulesService : IStarterKitPropertyRulesService
{
    private readonly IContentTypeService _contentTypes;

    /// <summary>Creates the service.</summary>
    public StarterKitPropertyRulesService(IContentTypeService contentTypes) => _contentTypes = contentTypes;

    /// <inheritdoc />
    public RulesExport Build()
    {
        List<RuleElement> elements = [];

        // 0.105: the Theme too, for its font fields.
        foreach (Guid key in StarterKitComponentSchemaInstaller.IntroOutroCompositionTargets.Append(SiteBuilderAliases.ThemeDocumentTypeKey))
        {
            IContentType? type = _contentTypes.Get(key);
            if (type is null)
            {
                // An element the site has not installed, or one an agency removed. A rule for a type that is
                // not here would only fail the import, so it is left out.
                continue;
            }

            // CompositionPropertyTypes, not PropertyTypes: showIntro, showOutro and heading all arrive through
            // a composition, and the property keys are the ones this site gave them.
            Dictionary<string, Guid> properties = new(StringComparer.OrdinalIgnoreCase);
            foreach (IPropertyType property in type.CompositionPropertyTypes)
            {
                properties[property.Alias] = property.Key;
            }

            elements.Add(new RuleElement(type.Key, type.Alias, properties));
        }

        return StarterKitPropertyRules.Build(elements, DateTimeOffset.UtcNow);
    }
}
