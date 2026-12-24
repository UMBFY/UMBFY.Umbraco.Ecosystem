using Microsoft.Extensions.Logging;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Services.OperationStatus;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Components.Schema;

/// <summary>
/// 0.106 (ADR-0023): <c>UMBFY:StarterKit:Multilingual:Enabled</c> makes the website's pages vary by culture.
/// </summary>
/// <remarks>
/// Pages, articles and the home page get one name per language, and so do the fields a translator changes: the
/// page content (the whole Block Grid, so each language has its own blocks), the search title and description, the
/// menu title, an article's summary and text. Pictures, dates, toggles, layouts and the Site Settings link stay
/// shared. Elements stay invariant: a block belongs to one language's grid.
///
/// Umbraco moves the values a page already has to the default language when a type starts to vary, so a website
/// that had one language keeps it, now as the default. The step only ever turns variation on: a type that already
/// varies is the site's own choice and is left alone, and turning the option off later changes nothing, because
/// going back would collapse every translation into one value.
/// </remarks>
public sealed partial class StarterKitComponentSchemaInstaller
{
    /// <summary>The package's document types and compositions that vary, and the properties of each that do.</summary>
    internal static readonly IReadOnlyList<(Guid Key, string Alias, string[] Properties)> CultureVariantTypes =
    [
        (SiteBuilderAliases.SeoCompositionKey, SiteBuilderAliases.SeoComposition,
            [SiteBuilderAliases.MetaTitle, SiteBuilderAliases.MetaDescription, SiteBuilderAliases.StructuredDataExtra]),
        (SiteBuilderAliases.NavigationCompositionKey, SiteBuilderAliases.NavigationComposition,
            [SiteBuilderAliases.NavigationTitle]),
        (SiteBuilderAliases.HomeDocumentTypeKey, SiteBuilderAliases.HomeDocumentType,
            [SiteBuilderAliases.BlocksProperty]),
        (SiteBuilderAliases.PageDocumentTypeKey, SiteBuilderAliases.PageDocumentType,
            [SiteBuilderAliases.BlocksProperty]),
        (SiteBuilderAliases.ArticleDocumentTypeKey, SiteBuilderAliases.ArticleDocumentType,
            [SiteBuilderAliases.ArticleExcerpt, SiteBuilderAliases.ArticleBody, SiteBuilderAliases.BlocksProperty]),
    ];

    private async Task EnsureCultureVariationAsync(List<string> created, List<string> diagnostics, CancellationToken cancellationToken)
    {
        List<IContentType> types = [];
        foreach ((Guid key, string alias, _) in CultureVariantTypes)
        {
            if (ResolveExistingContentType(key, alias) is { } type)
            {
                types.Add(type);
            }
        }

        // A type that already varies by culture was set up that way by the site, or by an earlier run: leave it.
        List<IContentType> invariant = [.. types.Where(t => !t.VariesByCulture())];
        if (invariant.Count == 0)
        {
            diagnostics.Add("multilingual:already-culture-variant");
            return;
        }

        // A property can only vary on a type that varies, and a composition's varying property on every type that
        // composes it: first the types (the package's own, then any of the site's that compose its compositions),
        // then their properties.
        HashSet<Guid> owned = [.. CultureVariantTypes.Select(t => t.Key)];
        List<IContentType> composers = [];
        foreach (IContentType composition in invariant.Where(t => t.Alias is SiteBuilderAliases.SeoComposition or SiteBuilderAliases.NavigationComposition))
        {
            composers.AddRange(_contentTypes.GetComposedOf(composition.Id)
                .Where(c => !owned.Contains(c.Key) && !c.VariesByCulture() && composers.All(x => x.Key != c.Key)));
        }

        foreach (IContentType type in invariant.Concat(composers))
        {
            type.Variations = ContentVariation.Culture;
            await SaveCultureVariationAsync(type, created, cancellationToken).ConfigureAwait(false);
            if (!owned.Contains(type.Key))
            {
                _logger.LogInformation(
                    "UMBFY Starter Kit multilingual: '{Alias}' composes a Starter Kit composition, so it now varies by culture as well. Its own properties are unchanged.",
                    type.Alias);
            }
        }

        foreach ((Guid key, string alias, string[] properties) in CultureVariantTypes)
        {
            if (invariant.All(t => t.Key != key) || ResolveExistingContentType(key, alias) is not { } type)
            {
                continue;
            }

            bool changed = false;
            foreach (IPropertyType property in type.PropertyTypes.Where(p => properties.Contains(p.Alias, StringComparer.Ordinal) && !p.VariesByCulture()))
            {
                property.Variations = ContentVariation.Culture;
                changed = true;
            }

            if (changed)
            {
                await SaveCultureVariationAsync(type, created, cancellationToken).ConfigureAwait(false);
            }
        }

        diagnostics.Add("multilingual:culture-variant");
    }

    private async Task SaveCultureVariationAsync(IContentType type, List<string> created, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Attempt<ContentTypeOperationStatus> result =
            await _contentTypes.UpdateAsync(type, Constants.Security.SuperUserKey).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException(
                $"UMBFY Starter Kit multilingual: '{type.Alias}' could not be made to vary by culture ({result.Result}).");
        }

        created.Add($"culture-variation:{type.Alias}");
    }
}
