using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.PagePlanning;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using UMBFY.Umbraco.ContentStudio.Proposals;
using UMBFY.Umbraco.ContentStudio.Semantics;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.Translation;

/// <summary>The texts stored in one proposal item. <see cref="Applied"/> holds the ids that were saved to the page.</summary>
internal sealed record TranslationGroup(string SourceCulture, IReadOnlyList<TranslationText> Texts, IReadOnlyList<string>? Applied = null);

/// <summary>One page, read for one pair of languages.</summary>
internal sealed record TranslationSnapshot(TranslationPage Page, string SchemaFingerprint, IReadOnlyDictionary<string, string> States, TranslationMap Map)
{
    public required IReadOnlyList<TranslationText> Texts { get; init; }

    /// <summary>The page's field for the search title, if it has one that can be written.</summary>
    public string? SearchTitleAlias { get; init; }

    /// <summary>Missing and outdated texts, or every text when existing ones are to be replaced.</summary>
    public IReadOnlyList<TranslationText> ToTranslate(bool replace) =>
        replace ? Texts : [.. Texts.Where(t => States[t.Id] != TranslationTextStates.Existing)];
}

/// <summary>
/// Loads what can be translated, after checking that the person may edit this page in both languages. Used when a
/// translation is requested, made, read and applied, so all four see the same texts under the same rules.
/// </summary>
public sealed class TranslationSource
{
    private const int EarlierTranslations = 20;

    private readonly ITranslationContent _content;
    private readonly IComponentIntelligenceService _components;
    private readonly ISemanticMappingService _mappings;
    private readonly IContentStudioAccessService _access;
    private readonly IBusinessCultureCatalog _cultures;
    private readonly IBusinessProfileStore _profiles;
    private readonly IProposalStore _proposals;

    public TranslationSource(
        ITranslationContent content,
        IComponentIntelligenceService components,
        ISemanticMappingService mappings,
        IContentStudioAccessService access,
        IBusinessCultureCatalog cultures,
        IBusinessProfileStore profiles,
        IProposalStore proposals)
    {
        _content = content ?? throw new ArgumentNullException(nameof(content));
        _components = components ?? throw new ArgumentNullException(nameof(components));
        _mappings = mappings ?? throw new ArgumentNullException(nameof(mappings));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _proposals = proposals ?? throw new ArgumentNullException(nameof(proposals));
    }

    internal async Task EnsureAllowedAsync(IUser user, Guid contentKey, string source, string target, CancellationToken cancellationToken)
    {
        if (!await _access.CanBrowseAsync(user, contentKey, cancellationToken).ConfigureAwait(false)
            || !await _access.CanUpdateAsync(user, contentKey, cancellationToken).ConfigureAwait(false))
        {
            throw new PagePlanningForbiddenException("You do not have permission to edit this page.");
        }

        try
        {
            // A page without languages has no culture to check.
            foreach (string culture in new[] { source, target }.Distinct(StringComparer.OrdinalIgnoreCase).Where(c => c.Length > 0))
                await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileForbiddenException ex)
        {
            throw new PagePlanningForbiddenException(ex.Message);
        }
        catch (BusinessProfileValidationException ex)
        {
            throw new PagePlanningValidationException(ex.Message);
        }
    }

    /// <remarks>Pass accepted translations to get them back as <see cref="TranslationMap.Writes"/>.</remarks>
    internal async Task<TranslationSnapshot> LoadAsync(
        IUser user,
        Guid siteRootKey,
        Guid contentKey,
        string source,
        string target,
        bool replace,
        CancellationToken cancellationToken,
        IReadOnlyDictionary<string, string>? accepted = null)
    {
        await EnsureAllowedAsync(user, contentKey, source, target, cancellationToken).ConfigureAwait(false);
        ComponentIntelligenceCatalogue catalogue = await _components.GetCatalogueAsync(cancellationToken).ConfigureAwait(false);
        TranslationPage page = _content.Read(contentKey, source, target, catalogue) ?? throw new PagePlanningNotFoundException();
        if (page.SiteRootKey != siteRootKey)
            throw new PagePlanningValidationException("This page does not belong to the selected website.");
        bool rewrite = string.Equals(source, target, StringComparison.OrdinalIgnoreCase);
        if (rewrite && page.VariesByCulture == (source.Length == 0))
            throw new PagePlanningValidationException("Choose the language to improve.");
        if (!rewrite && !page.VariesByCulture)
            throw new PagePlanningValidationException("Pages of this type have one version for all languages. A developer can turn on language variants for the document type.");
        if (string.IsNullOrWhiteSpace(page.SourceName))
            throw new PagePlanningValidationException(rewrite ? "This page does not exist in this language yet." : "This page does not exist in the language you want to translate from.");

        SemanticEffectiveMappingsResponse mapped = await _mappings
            .GetEffectiveAsync(page.Type.Key, siteRootKey, source, cancellationToken)
            .ConfigureAwait(false);
        Dictionary<string, string> roles = mapped.Mappings
            .Where(m => !string.IsNullOrEmpty(m.PropertyAlias))
            .GroupBy(m => m.PropertyAlias!, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Role, StringComparer.Ordinal);
        TranslationMap map = TranslationMap.Create(catalogue, page.Properties, source, target, replace, roles, accepted);

        TranslationText name = new()
        {
            Id = TranslationMap.PageNameId,
            GroupId = TranslationMap.PageGroup,
            GroupName = string.Empty,
            Name = string.Empty,
            Kind = PropertyEditorKind.ShortText,
            MaxChars = 255,
            Source = page.SourceName,
            Existing = page.TargetName ?? string.Empty,
        };

        // The page name is part of the address, so better text leaves it alone.
        TranslationText[] texts = rewrite ? [.. map.Texts] : [name, .. map.Texts];
        IReadOnlyDictionary<string, string> earlier = await EarlierSourcesAsync(contentKey, source, target, cancellationToken).ConfigureAwait(false);
        return new TranslationSnapshot(
            page,
            catalogue.SchemaFingerprint,
            texts.ToDictionary(
                t => t.Id,
                t => string.IsNullOrWhiteSpace(t.Existing) ? TranslationTextStates.Missing
                    : earlier.TryGetValue(t.Id, out string? original) ? original != t.Source ? TranslationTextStates.Outdated : TranslationTextStates.Existing

                    // The original words stand in for a text that was not accepted yet.
                    : t.Existing == t.Source ? TranslationTextStates.Missing
                    : TranslationTextStates.Existing,
                StringComparer.Ordinal),
            map)
        {
            Texts = texts,
            SearchTitleAlias = mapped.Mappings.FirstOrDefault(m => m.Role == SemanticRole.SeoTitle && m.IsWriteEligible)?.PropertyAlias,
        };
    }

    /// <summary>
    /// The page name as search title, for a page whose original has no search title to translate. A title that a person
    /// wrote for the target language stays; one that is the old page name follows the new one.
    /// </summary>
    internal static StoredWrite? SearchTitle(TranslationSnapshot page, string? name)
    {
        StoredProperty? title = page.Page.Properties.FirstOrDefault(p => p.Type.Alias == page.SearchTitleAlias);
        string? existing = title?.Target?.ToString();
        return title is { Varies: true, Type.Kind: PropertyEditorKind.ShortText }
            && !string.IsNullOrWhiteSpace(name)
            && string.IsNullOrWhiteSpace(title.Source?.ToString())
            && (string.IsNullOrWhiteSpace(existing) || existing == page.Page.TargetName)
            && existing != name
            && !(title.Type.Constraints?.MaxChars is int max and > 0 && name.Length > max)
                ? new StoredWrite(title.Type.Alias, Shared: false, name)
                : null;
    }

    /// <summary>Names from the brand profile that stay the same in every language.</summary>
    internal async Task<IReadOnlyList<string>> KeepTermsAsync(Guid siteRootKey, CancellationToken cancellationToken)
    {
        BusinessSiteAssignmentDto? assignment = await _profiles.GetAssignmentBySiteAsync(siteRootKey, cancellationToken).ConfigureAwait(false);
        BusinessProfileDto? profile = assignment is null
            ? null
            : await _profiles.GetProfileAsync(assignment.ProfileId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
            return [];
        string?[] names =
        [
            BusinessProfileDocumentSerializer.DeserializeBrand(profile.BrandDocumentJson).Identity.BrandName,
            BusinessProfileDocumentSerializer.DeserializeBusiness(profile.BusinessDocumentJson).Company.CompanyName,
        ];
        return [.. names.Where(n => !string.IsNullOrWhiteSpace(n)).Select(n => n!.Trim()).Distinct(StringComparer.Ordinal)];
    }

    internal static IReadOnlyList<TranslationGroup> ReadGroups(IReadOnlyList<ProposalItemDto> items) =>
    [
        .. items.OrderBy(i => i.SortOrder).Select(i =>
            JsonSerializer.Deserialize<TranslationGroup>(i.ConstraintsJson)
            ?? throw new PagePlanningValidationException("The stored translation could not be read.")),
    ];

    /// <summary>The original of each text when it was last translated here.</summary>
    private async Task<IReadOnlyDictionary<string, string>> EarlierSourcesAsync(
        Guid contentKey, string source, string target, CancellationToken cancellationToken)
    {
        ProposalListResult applied = await _proposals.ListAsync(
                new ProposalListQuery
                {
                    ContentKey = contentKey,
                    State = ProposalStates.Applied,
                    Culture = target,
                    CultureScoped = true,
                    Take = EarlierTranslations,
                },
                cancellationToken)
            .ConfigureAwait(false);

        var sources = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (ProposalDto proposal in applied.Items.Where(p => p.PromptTemplateVersion == PagePlanPromptTemplates.TranslationVersion))
        {
            foreach (TranslationGroup group in ReadGroups(await _proposals.ListItemsAsync(proposal.Id, cancellationToken).ConfigureAwait(false)))
            {
                if (!string.Equals(group.SourceCulture, source, StringComparison.OrdinalIgnoreCase))
                    continue;

                // Newest first, so an older translation never replaces a newer one.
                foreach (TranslationText text in group.Texts.Where(t => group.Applied?.Contains(t.Id) == true))
                    sources.TryAdd(text.Id, text.Source);
            }
        }

        return sources;
    }
}
