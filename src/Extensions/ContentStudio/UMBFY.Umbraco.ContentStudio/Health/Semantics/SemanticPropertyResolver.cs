using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Health.Semantics;

/// <summary>
/// Resolves semantic roles to property aliases.
/// Precedence: explicit (culture → all cultures → composition → installation default) → suggested → unmapped.
/// Constructor-supplied maps remain for unit tests; production DI wires <see cref="ISemanticMappingStore"/>.
/// </summary>
public sealed class SemanticPropertyResolver
{
    private readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> _explicitByDocType;
    private readonly ISemanticMappingStore? _store;

    public SemanticPropertyResolver(
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>>? explicitByDocType = null,
        ISemanticMappingStore? store = null)
    {
        _explicitByDocType = explicitByDocType
            ?? new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
        _store = store;
    }

    /// <summary>DI constructor used by the health pipeline and management APIs.</summary>
    public SemanticPropertyResolver(ISemanticMappingStore store)
        : this(null, store)
    {
    }

    public SemanticPropertyMapping Resolve(ContentTypeProfile documentType, string role) =>
        Resolve(documentType, role, siteRootKey: Guid.Empty, culture: null, compositionMappings: null);

    public SemanticPropertyMapping Resolve(
        ContentTypeProfile documentType,
        string role,
        Guid siteRootKey,
        string? culture,
        IReadOnlyList<SemanticMappingDto>? compositionMappings = null,
        IReadOnlyList<SemanticMappingDto>? typeMappings = null)
    {
        ArgumentNullException.ThrowIfNull(documentType);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);

        if (string.Equals(role, SemanticRole.ComponentPurpose, StringComparison.Ordinal))
        {
            return new SemanticPropertyMapping(
                Role: role,
                PropertyAlias: null,
                Confidence: SemanticMappingConfidence.Unmapped,
                Property: null,
                Reason: "componentPurpose is guidance-only and is not resolved as a property mapping.");
        }

        // In-memory constructor maps (tests / transitional) win only when no store rows apply.
        SemanticPropertyMapping? fromStore = ResolveFromStore(
            documentType, role, siteRootKey, culture, compositionMappings, typeMappings);
        if (fromStore is not null)
            return fromStore;

        if (_explicitByDocType.TryGetValue(documentType.Alias, out IReadOnlyDictionary<string, string>? map)
            && map.TryGetValue(role, out string? explicitAlias)
            && !string.IsNullOrWhiteSpace(explicitAlias))
        {
            PropertyCapability? property = FindProperty(documentType, explicitAlias);
            return new SemanticPropertyMapping(
                Role: role,
                PropertyAlias: explicitAlias,
                Confidence: SemanticMappingConfidence.Explicit,
                Property: property,
                Reason: "Explicit site guidance mapping.",
                Source: SemanticMappingSource.Explicit,
                Status: SemanticMappingStatus.Valid);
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
                    Reason: $"Suggested from alias/editor kind '{property.Alias}' / '{property.PropertyEditorAlias}'.",
                    Source: "Suggested",
                    Status: SemanticMappingStatus.Valid);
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
        SemanticRole.PropertyRoles.Select(role => Resolve(documentType, role)).ToArray();

    public IReadOnlyList<SemanticPropertyMapping> Suggest(ContentTypeProfile documentType)
    {
        ArgumentNullException.ThrowIfNull(documentType);
        List<SemanticPropertyMapping> suggestions = [];
        foreach (string role in SemanticRole.PropertyRoles)
        {
            foreach (PropertyCapability property in documentType.Properties)
            {
                if (MatchesSuggestion(role, property))
                {
                    suggestions.Add(new SemanticPropertyMapping(
                        Role: role,
                        PropertyAlias: property.Alias,
                        Confidence: SemanticMappingConfidence.Suggested,
                        Property: property,
                        Reason: $"Suggested from alias/editor kind '{property.Alias}' / '{property.PropertyEditorAlias}'.",
                        Source: "Suggested",
                        Status: SemanticMappingStatus.Valid));
                    break;
                }
            }
        }

        return suggestions;
    }

    private SemanticPropertyMapping? ResolveFromStore(
        ContentTypeProfile documentType,
        string role,
        Guid siteRootKey,
        string? culture,
        IReadOnlyList<SemanticMappingDto>? compositionMappings,
        IReadOnlyList<SemanticMappingDto>? typeMappings)
    {
        if (_store is null && typeMappings is null && compositionMappings is null)
            return null;

        string cultureKey = NPocoSemanticMappingStore.NormalizeCulture(culture);
        IReadOnlyList<SemanticMappingDto> rows = typeMappings
            ?? (_store is null
                ? Array.Empty<SemanticMappingDto>()
                : _store.ListMappingsAsync(cancellationToken: CancellationToken.None).GetAwaiter().GetResult());

        // 1–2: site + document type + culture, then all cultures
        SemanticPropertyMapping? hit = TryTypeLevel(rows, siteRootKey, documentType, role, cultureKey);
        if (hit is not null)
            return hit;

        // 3: compositions (deterministic by key); conflict → Ambiguous
        hit = TryCompositionLevel(
            compositionMappings ?? rows,
            siteRootKey,
            documentType,
            role,
            cultureKey);
        if (hit is not null)
            return hit;

        // 4: installation default (Guid.Empty) when caller asked for a specific site
        if (siteRootKey != Guid.Empty)
        {
            hit = TryTypeLevel(rows, Guid.Empty, documentType, role, cultureKey);
            if (hit is not null)
                return hit;

            hit = TryCompositionLevel(
                compositionMappings ?? rows,
                Guid.Empty,
                documentType,
                role,
                cultureKey);
            if (hit is not null)
                return hit;
        }

        return null;
    }

    private static SemanticPropertyMapping? TryTypeLevel(
        IReadOnlyList<SemanticMappingDto> rows,
        Guid siteRootKey,
        ContentTypeProfile documentType,
        string role,
        string cultureKey)
    {
        SemanticMappingDto? cultureSpecific = Find(
            rows, siteRootKey, documentType.Key, role, cultureKey, requireExactCulture: true);
        if (cultureSpecific is not null)
            return FromDto(cultureSpecific, documentType);

        if (cultureKey != ContentStudioPersistenceConstants.AllCulturesSentinel)
        {
            SemanticMappingDto? allCultures = Find(
                rows, siteRootKey, documentType.Key, role,
                ContentStudioPersistenceConstants.AllCulturesSentinel, requireExactCulture: true);
            if (allCultures is not null)
                return FromDto(allCultures, documentType);
        }

        return null;
    }

    private static SemanticPropertyMapping? TryCompositionLevel(
        IReadOnlyList<SemanticMappingDto> rows,
        Guid siteRootKey,
        ContentTypeProfile documentType,
        string role,
        string cultureKey)
    {
        List<CompositionRef> compositions = documentType.Compositions
            .OrderBy(c => c.Key)
            .ToList();
        if (compositions.Count == 0)
            return null;

        List<SemanticMappingDto> matches = [];
        foreach (CompositionRef composition in compositions)
        {
            SemanticMappingDto? cultureSpecific = Find(
                rows, siteRootKey, composition.Key, role, cultureKey, requireExactCulture: true);
            if (cultureSpecific is not null)
            {
                matches.Add(cultureSpecific);
                continue;
            }

            if (cultureKey != ContentStudioPersistenceConstants.AllCulturesSentinel)
            {
                SemanticMappingDto? allCultures = Find(
                    rows, siteRootKey, composition.Key, role,
                    ContentStudioPersistenceConstants.AllCulturesSentinel, requireExactCulture: true);
                if (allCultures is not null)
                    matches.Add(allCultures);
            }
        }

        if (matches.Count == 0)
            return null;

        if (matches.Count > 1)
        {
            return new SemanticPropertyMapping(
                Role: role,
                PropertyAlias: null,
                Confidence: SemanticMappingConfidence.Ambiguous,
                Property: null,
                Reason: $"Ambiguous: {matches.Count} composition mappings conflict for role '{role}'.",
                Status: SemanticMappingStatus.Ambiguous,
                Source: SemanticMappingSource.Explicit);
        }

        return FromDto(matches[0], documentType);
    }

    private static SemanticMappingDto? Find(
        IReadOnlyList<SemanticMappingDto> rows,
        Guid siteRootKey,
        Guid contentTypeKey,
        string role,
        string culture,
        bool requireExactCulture)
    {
        return rows.FirstOrDefault(r =>
            r.SiteRootKey == siteRootKey
            && r.ContentTypeKey == contentTypeKey
            && string.Equals(r.Role, role, StringComparison.Ordinal)
            && (!requireExactCulture || string.Equals(r.Culture, culture, StringComparison.OrdinalIgnoreCase)));
    }

    private static SemanticPropertyMapping FromDto(SemanticMappingDto dto, ContentTypeProfile documentType)
    {
        if (string.Equals(dto.Disposition, SemanticMappingDisposition.None, StringComparison.OrdinalIgnoreCase))
        {
            string noneFingerprint = BindingFingerprint.ForNone(documentType, dto.Role);
            string noneStatus = BindingFingerprint.EvaluateStatus(
                dto.BindingFingerprint, noneFingerprint, propertyStillResolves: true, kindStillSupported: true);
            return new SemanticPropertyMapping(
                Role: dto.Role,
                PropertyAlias: null,
                Confidence: SemanticMappingConfidence.ExplicitNone,
                Property: null,
                Reason: "Explicit mapping: this type intentionally has no property for this role.",
                Source: dto.Source,
                Status: noneStatus,
                MappingId: dto.Id,
                Revision: dto.Revision,
                BindingFingerprint: dto.BindingFingerprint);
        }

        PropertyCapability? property = FindProperty(documentType, dto.PropertyAlias);
        bool resolves = property is not null;
        bool kindOk = property is null
            || SemanticRoleCompatibility.IsKindPlausible(dto.Role, property.Kind);
        string live = property is null
            ? string.Empty
            : BindingFingerprint.ForProperty(documentType, property, dto.Role);
        string status = resolves
            ? BindingFingerprint.EvaluateStatus(dto.BindingFingerprint, live, resolves, kindOk)
            : SemanticMappingStatus.Broken;

        // Health may still use NeedsReview/Broken as explicit evidence; generation must refuse non-Valid.
        return new SemanticPropertyMapping(
            Role: dto.Role,
            PropertyAlias: dto.PropertyAlias,
            Confidence: SemanticMappingConfidence.Explicit,
            Property: property,
            Reason: status switch
            {
                SemanticMappingStatus.Broken =>
                    $"Explicit mapping to '{dto.PropertyAlias}' is broken (property missing or unsupported).",
                SemanticMappingStatus.NeedsReview =>
                    $"Explicit mapping to '{dto.PropertyAlias}' needs review (schema drift).",
                _ => $"Explicit mapping (source={dto.Source}, revision={dto.Revision}).",
            },
            Source: dto.Source,
            Status: status,
            MappingId: dto.Id,
            Revision: dto.Revision,
            BindingFingerprint: dto.BindingFingerprint);
    }

    private static PropertyCapability? FindProperty(ContentTypeProfile documentType, string? alias) =>
        string.IsNullOrWhiteSpace(alias)
            ? null
            : documentType.Properties.FirstOrDefault(p =>
                string.Equals(p.Alias, alias, StringComparison.OrdinalIgnoreCase));

    internal static bool MatchesSuggestion(string role, PropertyCapability property)
    {
        string alias = property.Alias;
        string kind = property.Kind;

        return role switch
        {
            SemanticRole.PageHeading => AliasContains(alias, "pageTitle", "heading", "headline", "heroTitle", "title")
                                        && kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText,
            SemanticRole.SupportingHeading => AliasContains(alias, "subHeading", "standfirst", "subtitle", "supportingHeading")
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
            SemanticRole.CtaText => AliasContains(alias, "ctaText", "ctaLabel", "buttonText", "callToAction")
                                    && kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText,
            SemanticRole.CtaDestination => AliasContains(alias, "ctaLink", "ctaUrl", "ctaDestination", "buttonLink")
                                           && kind is PropertyEditorKind.MultiUrlPicker or PropertyEditorKind.ContentPicker
                                               or PropertyEditorKind.ShortText,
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
    string Reason,
    string? Source = null,
    string? Status = null,
    Guid? MappingId = null,
    int? Revision = null,
    string? BindingFingerprint = null)
{
    /// <summary>True when generation may write using this mapping (explicit + Valid only).</summary>
    public bool IsWriteEligible =>
        Confidence == SemanticMappingConfidence.Explicit
        && Status == SemanticMappingStatus.Valid
        && !string.IsNullOrWhiteSpace(PropertyAlias);
}
