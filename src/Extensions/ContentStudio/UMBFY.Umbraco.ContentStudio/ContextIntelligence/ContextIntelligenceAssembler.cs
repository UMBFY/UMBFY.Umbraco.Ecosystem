using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;
using Umbraco.Cms.Core.Models.Membership;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

public sealed class ContextIntelligenceAssembler : IContextIntelligenceAssembler
{
    private readonly IBusinessProfileStore _profiles;
    private readonly IKnowledgeExtractionStore _knowledge;
    private readonly IBusinessProfileService _profileService;
    private readonly IBusinessCultureCatalog _cultures;
    private readonly IBusinessWebsiteRootValidator _websiteRoots;
    private readonly IContentStudioAccessService _access;
    private readonly IAiTransmissionConsentService _consent;
    private readonly IAiConnectionStore _connections;
    public ContextIntelligenceAssembler(
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IBusinessProfileService profileService,
        IBusinessCultureCatalog cultures,
        IBusinessWebsiteRootValidator websiteRoots,
        IContentStudioAccessService access,
        IAiTransmissionConsentService consent,
        IAiConnectionStore connections)
    {
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
    }

    public Task<ContextIntelligenceBundle> AssembleAsync(
        ContextIntelligenceRequest request,
        bool includeBusinessContext,
        IUser user,
        CancellationToken cancellationToken = default) =>
        BuildBundleAsync(request, includeBusinessContext, user, manifestOnly: false, cancellationToken);

    public async Task<ContextIntelligenceBundle?> AssembleFromJobContextAsync(
        ContextIntelligenceJobContext jobContext,
        GenerationPlan plan,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        var request = new ContextIntelligenceRequest
        {
            SiteRootKey = jobContext.SiteRootKey,
            ContentTypeKey = jobContext.ContentTypeKey,
            Culture = plan.Culture,
            SchemaFingerprint = plan.SchemaFingerprint,
            MappingRevision = jobContext.MappingRevision,
            RequestedRoles = plan.Items.Select(i => i.Role).ToArray(),
            GenerationObjective = jobContext.GenerationObjective,
            AudienceHint = jobContext.AudienceHint,
            ExcludedKnowledgeSourceIds = [],
            ProviderConnectionId = Guid.Empty,
        };

        ContextIntelligenceBundle bundle = await BuildBundleAsync(
                request,
                includeBusinessContext: true,
                user,
                manifestOnly: false,
                cancellationToken,
                expectedManifest: jobContext)
            .ConfigureAwait(false);
        return bundle.Included ? bundle : null;
    }

    public async Task<ContextIntelligencePreflightView> PreflightAsync(
        ContextIntelligencePreflightRequest request,
        GenerationPlan? plan,
        IUser user,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(user);

        var blockers = new List<string>();
        var warnings = new List<string>();
        string objective = GenerationObjectives.Normalize(request.GenerationObjective);
        string culture = request.Culture?.Trim() ?? string.Empty;

        if (!request.IncludeBusinessContext)
        {
            return new ContextIntelligencePreflightView
            {
                BusinessContextAvailable = false,
                BusinessContextRequested = false,
                SiteRootKey = request.SiteRootKey,
                Culture = culture,
                BrandGuidelinesIncluded = false,
                SelectedKnowledge = [],
                ExcludedSources = [],
                GenerationObjective = objective,
                DataTransmissionCategories = [],
                ConsentRecorded = false,
                ConsentIncludesBusinessKnowledge = false,
                RequiresConsentAcknowledgement = false,
                EstimatedContextChars = 0,
                EstimatedTokens = 0,
                Blockers = blockers,
                Warnings = warnings,
            };
        }

        BusinessSiteAssignmentDto? assignment =
            await _profiles.GetAssignmentBySiteAsync(request.SiteRootKey, cancellationToken).ConfigureAwait(false);
        BusinessProfileDto? profile = assignment is null
            ? null
            : await _profiles.GetProfileAsync(assignment.ProfileId, cancellationToken).ConfigureAwait(false);

        if (profile is null)
            warnings.Add("No Active business profile is assigned to this website.");
        else if (!BusinessProfileStatus.IsEligibleForAiContext(profile.Status))
            warnings.Add($"Business profile status is {profile.Status}; only Active profiles qualify.");

        bool consentIncludesBi = false;
        bool consentRecorded = false;
        bool requiresConsent = true;
        AiConnectionDto? connection = null;
        if (request.ProviderConnectionId != Guid.Empty)
        {
            connection = await _connections.GetConnectionAsync(request.ProviderConnectionId, cancellationToken)
                .ConfigureAwait(false);
            consentRecorded = await _consent
                .HasValidConsentAsync(request.ProviderConnectionId, request.SiteRootKey, cancellationToken)
                .ConfigureAwait(false);
            if (consentRecorded)
            {
                AiConsentDto? row = await _connections
                    .GetActiveConsentAsync(request.ProviderConnectionId, request.SiteRootKey, cancellationToken)
                    .ConfigureAwait(false);
                row ??= await _connections
                    .GetActiveConsentAsync(
                        request.ProviderConnectionId,
                        ContentStudioPersistenceConstants.InstallationWideSentinel,
                        cancellationToken)
                    .ConfigureAwait(false);
                consentIncludesBi = row is not null
                    && ParseCategories(row.DataCategoriesJson).Contains(AiConsentDataCategory.BusinessKnowledgeText, StringComparer.Ordinal);
                requiresConsent = !consentIncludesBi;
            }
        }

        if (request.IncludeBusinessContext && !consentIncludesBi)
            blockers.Add("Consent must include business knowledge text before using business context.");

        ContextIntelligenceBundle bundle = await BuildBundleAsync(
                new ContextIntelligenceRequest
                {
                    SiteRootKey = request.SiteRootKey,
                    ContentTypeKey = plan?.ContentTypeKey ?? Guid.Empty,
                    Culture = culture,
                    SchemaFingerprint = plan?.SchemaFingerprint ?? string.Empty,
                    MappingRevision = plan?.MappingRevision ?? 0,
                    RequestedRoles = request.RequestedRoles ?? plan?.Items.Select(i => i.Role).ToArray() ?? [],
                    GenerationObjective = objective,
                    AudienceHint = request.AudienceHint,
                    ExcludedKnowledgeSourceIds = request.ExcludedKnowledgeSourceIds,
                    ProviderConnectionId = request.ProviderConnectionId,
                },
                includeBusinessContext: true,
                user,
                manifestOnly: false,
                cancellationToken)
            .ConfigureAwait(false);

        if (!bundle.Included && profile is not null && !BusinessProfileStatus.IsEligibleForAiContext(profile.Status))
            blockers.Add("Business profile is not Active.");

        int estimatedTokens = Math.Clamp(bundle.TotalChars / 4, 64, 32_000);
        return new ContextIntelligencePreflightView
        {
            BusinessContextAvailable = bundle.Included,
            BusinessContextRequested = true,
            BusinessProfileId = profile?.Id,
            BusinessProfileDisplayName = profile?.DisplayName,
            BusinessProfileStatus = profile?.Status,
            SiteRootKey = request.SiteRootKey,
            Culture = culture,
            BrandGuidelinesIncluded = bundle.Selection.BrandGuidelinesIncluded,
            SelectedKnowledge = bundle.Selection.SelectedKnowledge,
            ExcludedSources = bundle.Selection.ExcludedSources,
            GenerationObjective = objective,
            ProviderId = connection?.ProviderId,
            ModelId = connection?.ModelId,
            DataTransmissionCategories =
            [
                AiConsentDataCategory.MappedTextFields,
                AiConsentDataCategory.BriefText,
                AiConsentDataCategory.BusinessKnowledgeText,
            ],
            ConsentRecorded = consentRecorded,
            ConsentIncludesBusinessKnowledge = consentIncludesBi,
            RequiresConsentAcknowledgement = requiresConsent,
            EstimatedContextChars = bundle.TotalChars,
            EstimatedTokens = estimatedTokens,
            Warnings = warnings,
            Blockers = blockers,
        };
    }

    private async Task<ContextIntelligenceBundle> BuildBundleAsync(
        ContextIntelligenceRequest request,
        bool includeBusinessContext,
        IUser user,
        bool manifestOnly,
        CancellationToken cancellationToken,
        ContextIntelligenceJobContext? expectedManifest = null)
    {
        if (!includeBusinessContext)
            return EmptyBundle();

        BusinessSiteAssignmentDto? assignment =
            await _profiles.GetAssignmentBySiteAsync(request.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (assignment is null)
            return EmptyBundle();

        BusinessProfileDto? profile =
            await _profiles.GetProfileAsync(assignment.ProfileId, cancellationToken).ConfigureAwait(false);
        if (profile is null || !BusinessProfileStatus.IsEligibleForAiContext(profile.Status))
            return EmptyBundle();

        try
        {
            await _websiteRoots.EnsureWebsiteRootAsync(request.SiteRootKey, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileValidationException)
        {
            return EmptyBundle();
        }

        if (!await _access.CanBrowseAsync(user, request.SiteRootKey, cancellationToken).ConfigureAwait(false))
            return EmptyBundle();

        string culture = request.Culture;
        try
        {
            if (!string.IsNullOrWhiteSpace(culture))
                await _cultures.EnsureUserMayAccessCultureAsync(user, culture, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileServiceException)
        {
            return EmptyBundle();
        }

        if (request.ProviderConnectionId != Guid.Empty)
        {
            string? consentFailure = await ValidateConsentAsync(request.ProviderConnectionId, request.SiteRootKey, cancellationToken)
                .ConfigureAwait(false);
            if (consentFailure is not null)
                return EmptyBundle();
        }

        BusinessDocument business = await _profileService
            .GetEffectiveBusinessAsync(profile.Id, culture, user, cancellationToken)
            .ConfigureAwait(false);
        BrandDocument brand = await _profileService
            .GetEffectiveBrandAsync(profile.Id, culture, user, cancellationToken)
            .ConfigureAwait(false);

        BusinessCultureOverrideDto? cultureOverride = null;
        if (!string.IsNullOrWhiteSpace(culture))
        {
            cultureOverride = await _profiles.GetCultureOverrideAsync(profile.Id, culture, cancellationToken)
                .ConfigureAwait(false);
        }

        ResolvedContextKnowledge knowledge = await ContextIntelligenceKnowledgeSelector.ResolveAsync(
                profile.Id,
                request.SiteRootKey,
                culture,
                request.GenerationObjective,
                request.RequestedRoles,
                request.ExcludedKnowledgeSourceIds,
                _profiles,
                _knowledge,
                cancellationToken)
            .ConfigureAwait(false);

        if (expectedManifest is not null)
        {
            foreach (Guid sourceId in expectedManifest.KnowledgeSourceIds.Concat(expectedManifest.ManualKnowledgeSourceIds))
            {
                if (!knowledge.Sources.Any(s => s.Id == sourceId))
                    return EmptyBundle();
            }
        }

        var segments = new List<ContextIntelligenceBusinessSegment>();
        int remaining = ContextIntelligenceConstants.MaxTotalBusinessSegmentsChars;
        int biBudget = ContextIntelligenceConstants.MaxBusinessIntelligenceChars;

        string facts = ContextIntelligenceDocumentText.BuildApprovedFacts(business, Math.Min(remaining, biBudget / 4));
        if (facts.Length > 0)
        {
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "business-facts", Text = facts });
            remaining -= facts.Length;
            biBudget -= facts.Length;
        }

        string businessText = ContextIntelligenceDocumentText.BuildBusinessSummary(business, Math.Min(remaining, biBudget / 2));
        bool businessIncluded = businessText.Length > 0;
        if (businessIncluded)
        {
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "business-profile", Text = businessText });
            remaining -= businessText.Length;
            biBudget -= businessText.Length;
        }

        string brandText = ContextIntelligenceDocumentText.BuildBrandGuidelines(brand, Math.Min(remaining, biBudget / 2));
        bool brandIncluded = brandText.Length > 0;
        if (brandIncluded)
        {
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "brand-guidelines", Text = brandText });
            remaining -= brandText.Length;
            biBudget -= brandText.Length;
        }

        var sourceFingerprints = knowledge.Sources.ToDictionary(
            s => s.Id,
            s => s.ContentFingerprint ?? string.Empty);
        var manualRevisions = knowledge.ManualSourceIds.ToDictionary(
            id => id,
            id => knowledge.Sources.First(s => s.Id == id).Revision);

        foreach (KnowledgeItemDto item in knowledge.Items)
        {
            if (remaining <= 0 || biBudget <= 0)
                break;
            string text = item.ExtractedText ?? string.Empty;
            if (text.Length == 0)
                continue;
            int take = Math.Min(text.Length, Math.Min(remaining, Math.Min(biBudget, 4_000)));
            string slice = take < text.Length ? text[..take] : text;
            string label = string.IsNullOrWhiteSpace(item.SemanticRole)
                ? $"knowledge:{item.PropertyAlias}"
                : $"knowledge:{item.SemanticRole}";
            segments.Add(new ContextIntelligenceBusinessSegment { Label = label, Text = slice });
            remaining -= slice.Length;
            biBudget -= slice.Length;
        }

        foreach (KeyValuePair<Guid, string> manual in knowledge.ManualNotes)
        {
            if (remaining <= 0 || biBudget <= 0)
                break;
            int take = Math.Min(manual.Value.Length, Math.Min(remaining, 2_000));
            if (take == 0)
                continue;
            string slice = manual.Value[..take];
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "knowledge:manual", Text = slice });
            remaining -= slice.Length;
            biBudget -= slice.Length;
        }

        if (!string.IsNullOrWhiteSpace(request.AudienceHint))
        {
            string hint = request.AudienceHint.Trim();
            if (hint.Length > 500)
                hint = hint[..500];
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "audience-hint", Text = hint });
        }

        var manifest = new ContextIntelligenceManifest
        {
            ProfileId = profile.Id,
            ProfileRevision = profile.Revision,
            CultureOverrideId = cultureOverride?.Id ?? Guid.Empty,
            CultureOverrideRevision = cultureOverride?.Revision ?? 0,
            SiteRootKey = request.SiteRootKey,
            KnowledgeSourceIds = knowledge.ContentSourceIds,
            ManualKnowledgeSourceIds = knowledge.ManualSourceIds,
            KnowledgeItemFingerprints = knowledge.SelectedItems.ToDictionary(i => i.ItemId, i => i.ContentFingerprint),
            SourceFingerprints = sourceFingerprints,
            ManualSourceRevisions = manualRevisions,
            SemanticMappingFingerprint = request.SchemaFingerprint,
            ContentTypeKey = request.ContentTypeKey,
            GenerationObjective = GenerationObjectives.Normalize(request.GenerationObjective),
            AudienceHint = request.AudienceHint,
        };

        int totalChars = segments.Sum(s => s.Text.Length);
        return new ContextIntelligenceBundle
        {
            Included = segments.Count > 0 || businessIncluded || brandIncluded,
            Segments = segments,
            Manifest = manifest,
            Selection = new ContextIntelligenceSelection
            {
                SelectedKnowledge = knowledge.SelectedItems,
                ExcludedSources = knowledge.Excluded,
                BrandGuidelinesIncluded = brandIncluded,
                BusinessProfileIncluded = businessIncluded,
                ApprovedFactsIncluded = facts.Length > 0,
            },
            TotalChars = totalChars,
        };
    }

    private static ContextIntelligenceBundle EmptyBundle() =>
        new()
        {
            Included = false,
            Segments = [],
            Manifest = new ContextIntelligenceManifest
            {
                KnowledgeItemFingerprints = new Dictionary<Guid, string>(),
                SourceFingerprints = new Dictionary<Guid, string>(),
                ManualSourceRevisions = new Dictionary<Guid, int>(),
            },
            Selection = new ContextIntelligenceSelection(),
            TotalChars = 0,
        };

    private async Task<string?> ValidateConsentAsync(
        Guid connectionId,
        Guid siteRootKey,
        CancellationToken cancellationToken)
    {
        if (!await _consent.HasValidConsentAsync(connectionId, siteRootKey, cancellationToken).ConfigureAwait(false))
            return BusinessDiscoveryFailureCodes.ConsentRequired;

        AiConsentDto? row = await _connections.GetActiveConsentAsync(connectionId, siteRootKey, cancellationToken)
                .ConfigureAwait(false)
            ?? await _connections.GetActiveConsentAsync(
                connectionId,
                ContentStudioPersistenceConstants.InstallationWideSentinel,
                cancellationToken)
                .ConfigureAwait(false);
        if (row is null)
            return BusinessDiscoveryFailureCodes.ConsentRequired;

        return ParseCategories(row.DataCategoriesJson).Contains(AiConsentDataCategory.BusinessKnowledgeText, StringComparer.Ordinal)
            ? null
            : BusinessDiscoveryFailureCodes.ConsentCategoryMissing;
    }

    private static IReadOnlyList<string> ParseCategories(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<string[]>(json) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }
}