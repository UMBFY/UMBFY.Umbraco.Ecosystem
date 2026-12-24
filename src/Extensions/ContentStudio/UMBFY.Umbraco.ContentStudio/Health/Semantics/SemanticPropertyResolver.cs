using UMBFY.Umbraco.ContentStudio.Discovery.Models;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.Health.Semantics;

/// <summary>
/// Resolves semantic roles to property aliases.
/// Precedence: explicit (culture → all cultures → composition → installation default) → automatic (one clear match)
/// → suggested → unmapped.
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

        List<SemanticSuggestionCandidate> candidates = RankCandidates(documentType, role);
        if (ClearMatch(candidates) is { } clear)
        {
            return new SemanticPropertyMapping(
                Role: role,
                PropertyAlias: clear.PropertyAlias,
                Confidence: SemanticMappingConfidence.Automatic,
                Property: clear.Property,
                Reason: clear.Reason,
                Source: SemanticMappingSource.Automatic,
                Status: SemanticMappingStatus.Valid,
                BindingFingerprint: BindingFingerprint.ForProperty(documentType, clear.Property, role));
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
        // Backward-compatible: first ranked candidate per role (legacy callers).
        return SuggestDetailed(documentType)
            .Where(s => s.Primary is not null)
            .Select(s => s.Primary!)
            .ToArray();
    }

    /// <summary>
    /// Deterministic Content Mapping suggestions with strength categories and ranked alternatives.
    /// Does not invent statistical confidence percentages.
    /// </summary>
    public IReadOnlyList<SemanticSuggestionSet> SuggestDetailed(ContentTypeProfile documentType)
    {
        ArgumentNullException.ThrowIfNull(documentType);
        List<SemanticSuggestionSet> sets = [];
        foreach (string role in SemanticRole.PropertyRoles)
        {
            List<SemanticSuggestionCandidate> candidates = RankCandidates(documentType, role);
            if (candidates.Count == 0)
                continue;

            string setStrength = ClearMatch(candidates) is null
                && candidates.Count > 1
                && StrengthRank(candidates[0].Strength) <= StrengthRank(SemanticSuggestionStrength.Moderate)
                && StrengthRank(candidates[1].Strength) <= StrengthRank(SemanticSuggestionStrength.Moderate)
                    ? SemanticSuggestionStrength.Ambiguous
                    : candidates[0].Strength;

            SemanticSuggestionCandidate primary = candidates[0];
            var mapping = new SemanticPropertyMapping(
                Role: role,
                PropertyAlias: primary.PropertyAlias,
                Confidence: setStrength == SemanticSuggestionStrength.Ambiguous
                    ? SemanticMappingConfidence.Ambiguous
                    : SemanticMappingConfidence.Suggested,
                Property: primary.Property,
                Reason: primary.Reason,
                Source: "Suggested",
                Status: setStrength == SemanticSuggestionStrength.Ambiguous
                    ? SemanticMappingStatus.Ambiguous
                    : SemanticMappingStatus.Valid);

            sets.Add(new SemanticSuggestionSet(
                Role: role,
                Strength: setStrength,
                Primary: mapping,
                Alternatives: candidates));
        }

        return sets;
    }

    /// <summary>Every property that may fit the role, best first: strength order, then alias.</summary>
    private static List<SemanticSuggestionCandidate> RankCandidates(ContentTypeProfile documentType, string role)
    {
        List<SemanticSuggestionCandidate> candidates = [];
        foreach (PropertyCapability property in documentType.Properties)
        {
            if (!TryRankSuggestion(role, property, out string strength, out string reason))
                continue;

            candidates.Add(new SemanticSuggestionCandidate(
                Role: role,
                PropertyAlias: property.Alias,
                Property: property,
                Strength: strength,
                Reason: reason,
                GenerationWriteCompatible: IsGenerationWriteCompatible(role, property)));
        }

        return candidates
            .OrderBy(c => StrengthRank(c.Strength))
            .ThenBy(c => c.PropertyAlias, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// The one property that is safe to use without asking: the only strong match, in an editor Content Studio can
    /// write. Two strong matches are a real choice, so a person (or AI) decides.
    /// </summary>
    private static SemanticSuggestionCandidate? ClearMatch(IReadOnlyList<SemanticSuggestionCandidate> ranked)
    {
        SemanticSuggestionCandidate[] strong =
            [.. ranked.Where(c => c.Strength == SemanticSuggestionStrength.Strong).Take(2)];
        return strong is [{ GenerationWriteCompatible: true, Property.Supported: true } only] ? only : null;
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

        List<(SemanticMappingDto Row, CompositionRef Composition)> matches = [];
        foreach (CompositionRef composition in compositions)
        {
            SemanticMappingDto? cultureSpecific = Find(
                rows, siteRootKey, composition.Key, role, cultureKey, requireExactCulture: true);
            if (cultureSpecific is not null)
            {
                matches.Add((cultureSpecific, composition));
                continue;
            }

            if (cultureKey != ContentStudioPersistenceConstants.AllCulturesSentinel)
            {
                SemanticMappingDto? allCultures = Find(
                    rows, siteRootKey, composition.Key, role,
                    ContentStudioPersistenceConstants.AllCulturesSentinel, requireExactCulture: true);
                if (allCultures is not null)
                    matches.Add((allCultures, composition));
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
                Source: SemanticMappingSource.Explicit,
                CompositionInherited: true);
        }

        // A person decided this once on the composition; it counts for every type that uses it.
        return FromDto(matches[0].Row, documentType, matches[0].Composition);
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

    private static SemanticPropertyMapping FromDto(
        SemanticMappingDto dto,
        ContentTypeProfile documentType,
        CompositionRef? inheritedFrom = null)
    {
        bool compositionInherited = inheritedFrom is not null;
        // An inherited row was fingerprinted against the composition it was made on, not against this type.
        ContentTypeProfile owner = inheritedFrom is null
            ? documentType
            : new ContentTypeProfile
            {
                Key = inheritedFrom.Key,
                Alias = inheritedFrom.Alias,
                Name = inheritedFrom.Alias,
                IsElement = documentType.IsElement,
                Properties = documentType.Properties,
                Compositions = [],
            };

        if (string.Equals(dto.Disposition, SemanticMappingDisposition.None, StringComparison.OrdinalIgnoreCase))
        {
            string noneFingerprint = BindingFingerprint.ForNone(owner, dto.Role);
            string noneStatus = BindingFingerprint.EvaluateStatus(
                dto.BindingFingerprint, noneFingerprint, propertyStillResolves: true, kindStillSupported: true);
            return new SemanticPropertyMapping(
                Role: dto.Role,
                PropertyAlias: null,
                Confidence: SemanticMappingConfidence.ExplicitNone,
                Property: null,
                Reason: compositionInherited
                    ? "Decided on a composition: this role is intentionally unmapped."
                    : "Explicit mapping: this type intentionally has no property for this role.",
                Source: dto.Source,
                Status: noneStatus,
                MappingId: dto.Id,
                Revision: dto.Revision,
                BindingFingerprint: dto.BindingFingerprint,
                CompositionInherited: compositionInherited);
        }

        PropertyCapability? property = FindProperty(documentType, dto.PropertyAlias);
        bool resolves = property is not null;
        bool kindOk = property is null
            || SemanticRoleCompatibility.IsKindPlausible(dto.Role, property.Kind);
        string live = property is null
            ? string.Empty
            : BindingFingerprint.ForProperty(owner, property, dto.Role);
        string status = resolves
            ? BindingFingerprint.EvaluateStatus(dto.BindingFingerprint, live, resolves, kindOk)
            : SemanticMappingStatus.Broken;

        string confidence = compositionInherited
            ? SemanticMappingConfidence.CompositionInherited
            : SemanticMappingConfidence.Explicit;

        // Health may still use NeedsReview/Broken as explicit evidence; generation must refuse non-Valid rows.
        return new SemanticPropertyMapping(
            Role: dto.Role,
            PropertyAlias: dto.PropertyAlias,
            Confidence: confidence,
            Property: property,
            Reason: status switch
            {
                SemanticMappingStatus.Broken =>
                    $"Explicit mapping to '{dto.PropertyAlias}' is broken (property missing or unsupported).",
                SemanticMappingStatus.NeedsReview =>
                    $"Explicit mapping to '{dto.PropertyAlias}' needs review (schema drift).",
                _ when compositionInherited =>
                    $"Mapped to '{dto.PropertyAlias}' on the composition '{inheritedFrom!.Alias}'.",
                _ => $"Explicit mapping (source={dto.Source}, revision={dto.Revision}).",
            },
            Source: dto.Source,
            Status: status,
            MappingId: dto.Id,
            Revision: dto.Revision,
            BindingFingerprint: dto.BindingFingerprint,
            CompositionInherited: compositionInherited);
    }

    private static PropertyCapability? FindProperty(ContentTypeProfile documentType, string? alias) =>
        string.IsNullOrWhiteSpace(alias)
            ? null
            : documentType.Properties.FirstOrDefault(p =>
                string.Equals(p.Alias, alias, StringComparison.OrdinalIgnoreCase));

    internal static bool MatchesSuggestion(string role, PropertyCapability property) =>
        TryRankSuggestion(role, property, out _, out _);

    /// <summary>
    /// Ranks a property as a deterministic suggestion for <paramref name="role"/>.
    /// Strength categories are explanatory only — never statistical percentages.
    /// </summary>
    internal static bool TryRankSuggestion(
        string role,
        PropertyCapability property,
        out string strength,
        out string reason)
    {
        strength = SemanticSuggestionStrength.Weak;
        reason = string.Empty;
        string alias = property.Alias;
        string kind = property.Kind;
        string name = property.Name ?? string.Empty;

        bool AliasExact(params string[] needles) =>
            needles.Any(n => string.Equals(alias, n, StringComparison.OrdinalIgnoreCase));
        bool AliasSoft(params string[] needles) =>
            needles.Any(n => alias.Contains(n, StringComparison.OrdinalIgnoreCase));
        bool NameSoft(params string[] needles) =>
            needles.Any(n => name.Contains(n, StringComparison.OrdinalIgnoreCase));

        switch (role)
        {
            case SemanticRole.PageHeading when kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText:
                if (AliasExact("pageTitle", "heading", "headline", "heroTitle", "title"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a common page heading field ({kind}).";
                    return true;
                }

                if (AliasSoft("pageTitle", "heading", "headline", "heroTitle", "title") || NameSoft("heading", "title", "headline"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests a heading ('{alias}' / '{name}', {kind}).";
                    return true;
                }

                return false;

            case SemanticRole.SupportingHeading when kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText:
                if (AliasExact("subHeading", "standfirst", "subtitle", "supportingHeading"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a common supporting heading ({kind}).";
                    return true;
                }

                if (AliasSoft("subHeading", "standfirst", "subtitle", "supportingHeading")
                    || NameSoft("subheading", "subtitle", "standfirst"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests a supporting heading ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.MainContent:
                if (kind is PropertyEditorKind.RichText or PropertyEditorKind.LongText
                    && AliasExact("mainContent", "bodyText", "articleText", "pageContent", "content"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a common main content field ({kind}).";
                    return true;
                }

                if (kind is PropertyEditorKind.RichText or PropertyEditorKind.LongText
                    && (AliasSoft("mainContent", "bodyText", "articleText", "pageContent", "content")
                        || NameSoft("main content", "body", "article")))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests main content ('{alias}' / '{name}', {kind}).";
                    return true;
                }

                // Block Grid may be mapped for health, but is not M3 generation-write compatible.
                if (kind is PropertyEditorKind.BlockGrid
                    && (AliasSoft("mainContent", "bodyText", "articleText", "pageContent", "content")
                        || NameSoft("main content", "body", "article")))
                {
                    strength = SemanticSuggestionStrength.Weak;
                    reason =
                        $"Weak match: Block Grid property '{alias}' may describe main content for health, but Block Grid generation is not available in this release.";
                    return true;
                }

                return false;

            case SemanticRole.SeoTitle when kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText or PropertyEditorKind.Unknown:
                if (AliasExact("seoTitle", "metaTitle", "browserTitle"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a common SEO title field.";
                    return true;
                }

                if (AliasSoft("seoTitle", "metaTitle", "browserTitle", "ogTitle") || NameSoft("seo title", "meta title"))
                {
                    strength = AliasSoft("ogTitle") ? SemanticSuggestionStrength.Weak : SemanticSuggestionStrength.Moderate;
                    reason = AliasSoft("ogTitle")
                        ? $"Weak match: '{alias}' may be social title rather than SEO title."
                        : $"Moderate match: alias/name suggests an SEO title ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.SeoDescription when kind is PropertyEditorKind.LongText or PropertyEditorKind.ShortText or PropertyEditorKind.Unknown:
                if (AliasExact("seoDescription", "metaDescription", "metaDesc"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a common SEO description field.";
                    return true;
                }

                if (AliasSoft("seoDescription", "metaDescription", "metaDesc", "ogDescription")
                    || NameSoft("seo description", "meta description"))
                {
                    strength = AliasSoft("ogDescription") ? SemanticSuggestionStrength.Weak : SemanticSuggestionStrength.Moderate;
                    reason = AliasSoft("ogDescription")
                        ? $"Weak match: '{alias}' may be social description rather than SEO description."
                        : $"Moderate match: alias/name suggests an SEO description ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.CanonicalUrl:
                if (AliasExact("canonical", "canonicalUrl"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a canonical URL field.";
                    return true;
                }

                if (AliasSoft("canonical", "canonicalUrl") || NameSoft("canonical"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests a canonical URL ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.Robots:
                if (AliasExact("robots", "noIndex", "hideFromSearch", "indexability"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a robots/indexability field.";
                    return true;
                }

                if (AliasSoft("robots", "noIndex", "hideFromSearch", "indexability") || NameSoft("robots", "no index"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests robots/indexability ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.SocialImage when kind is PropertyEditorKind.MediaPicker:
                if (AliasExact("shareImage", "ogImage", "socialImage", "sharingImage"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a social image media picker.";
                    return true;
                }

                if (AliasSoft("shareImage", "ogImage", "socialImage", "sharingImage") || NameSoft("social image", "og image"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests a social image ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.SocialTitle:
                if (AliasExact("ogTitle", "socialTitle", "shareTitle"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a social title field.";
                    return true;
                }

                if (AliasSoft("ogTitle", "socialTitle", "shareTitle") || NameSoft("social title", "og title"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests a social title ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.SocialDescription:
                if (AliasExact("ogDescription", "socialDescription", "shareDescription"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a social description field.";
                    return true;
                }

                if (AliasSoft("ogDescription", "socialDescription", "shareDescription")
                    || NameSoft("social description", "og description"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests a social description ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.ImageAltText:
                if (AliasExact("altText", "alternativeText", "imageAlt"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is an image alt-text field.";
                    return true;
                }

                if (AliasSoft("altText", "alternativeText", "imageAlt") || NameSoft("alt text", "alternative text"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests image alt text ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.CtaText when kind is PropertyEditorKind.ShortText or PropertyEditorKind.LongText:
                if (AliasExact("ctaText", "ctaLabel", "buttonText", "callToAction"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a CTA label field.";
                    return true;
                }

                if (AliasSoft("ctaText", "ctaLabel", "buttonText", "callToAction") || NameSoft("call to action", "button text"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests CTA text ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            case SemanticRole.CtaDestination when kind is PropertyEditorKind.MultiUrlPicker
                or PropertyEditorKind.ContentPicker or PropertyEditorKind.ShortText:
                if (AliasExact("ctaLink", "ctaUrl", "ctaDestination", "buttonLink"))
                {
                    strength = SemanticSuggestionStrength.Strong;
                    reason = $"Strong match: property alias '{alias}' is a CTA destination field ({kind}).";
                    return true;
                }

                if (AliasSoft("ctaLink", "ctaUrl", "ctaDestination", "buttonLink") || NameSoft("cta link", "button link"))
                {
                    strength = SemanticSuggestionStrength.Moderate;
                    reason = $"Moderate match: alias/name suggests a CTA destination ('{alias}' / '{name}').";
                    return true;
                }

                return false;

            default:
                return false;
        }
    }

    internal static bool IsGenerationWriteCompatible(string role, PropertyCapability property) =>
        role switch
        {
            // M3 generation writes text primitives only — Block Grid is deferred to M4.
            SemanticRole.MainContent => property.Kind is PropertyEditorKind.RichText or PropertyEditorKind.LongText,
            _ => SemanticRoleCompatibility.IsKindPlausible(role, property.Kind),
        };

    private static int StrengthRank(string strength) =>
        strength switch
        {
            SemanticSuggestionStrength.Strong => 0,
            SemanticSuggestionStrength.Moderate => 1,
            SemanticSuggestionStrength.Weak => 2,
            SemanticSuggestionStrength.Ambiguous => 3,
            _ => 9,
        };
}

public sealed record SemanticSuggestionCandidate(
    string Role,
    string PropertyAlias,
    PropertyCapability Property,
    string Strength,
    string Reason,
    bool GenerationWriteCompatible);

public sealed record SemanticSuggestionSet(
    string Role,
    string Strength,
    SemanticPropertyMapping? Primary,
    IReadOnlyList<SemanticSuggestionCandidate> Alternatives);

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
    string? BindingFingerprint = null,
    bool CompositionInherited = false)
{
    /// <summary>
    /// True when generation may write using this mapping: a Valid decision by a person, on this type or on one of its
    /// compositions, or one clear automatic match. The text still needs review before it is saved as a draft.
    /// </summary>
    public bool IsWriteEligible =>
        Confidence is SemanticMappingConfidence.Explicit
            or SemanticMappingConfidence.CompositionInherited
            or SemanticMappingConfidence.Automatic
        && Status == SemanticMappingStatus.Valid
        && !string.IsNullOrWhiteSpace(PropertyAlias);
}
