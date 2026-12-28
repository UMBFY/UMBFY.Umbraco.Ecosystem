using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.Ai.Consent;
using UMBFY.Umbraco.ContentStudio.Authorization;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Semantics;
using UMBFY.Umbraco.ContentStudio.Licensing;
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
    private readonly IGenerationContentReader _contentReader;
    private readonly IContentStudioPlan? _plan;

    public ContextIntelligenceAssembler(
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        IBusinessProfileService profileService,
        IBusinessCultureCatalog cultures,
        IBusinessWebsiteRootValidator websiteRoots,
        IContentStudioAccessService access,
        IAiTransmissionConsentService consent,
        IAiConnectionStore connections,
        IGenerationContentReader contentReader,
        IContentStudioPlan? plan = null)
    {
        _plan = plan;
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _knowledge = knowledge ?? throw new ArgumentNullException(nameof(knowledge));
        _profileService = profileService ?? throw new ArgumentNullException(nameof(profileService));
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _websiteRoots = websiteRoots ?? throw new ArgumentNullException(nameof(websiteRoots));
        _access = access ?? throw new ArgumentNullException(nameof(access));
        _consent = consent ?? throw new ArgumentNullException(nameof(consent));
        _connections = connections ?? throw new ArgumentNullException(nameof(connections));
        _contentReader = contentReader ?? throw new ArgumentNullException(nameof(contentReader));
    }

    /// <summary>Only for new work. A job that was accepted keeps the profile it was asked for with.</summary>
    public async Task<ContextIntelligenceBundle> AssembleAsync(
        ContextIntelligenceRequest request,
        bool includeBusinessContext,
        IUser user,
        CancellationToken cancellationToken = default) =>
        await BuildBundleAsync(
                request,
                includeBusinessContext && await InPlanAsync(cancellationToken).ConfigureAwait(false),
                user,
                frozenContext: null,
                cancellationToken)
            .ConfigureAwait(false);

    private async Task<bool> InPlanAsync(CancellationToken cancellationToken) =>
        _plan is null || await _plan.HasAsync(ContentStudioFeatures.BrandVoice, cancellationToken).ConfigureAwait(false);

    public Task<ContextIntelligenceBundle?> AssembleFromJobContextAsync(
        ContextIntelligenceJobContext jobContext,
        GenerationPlan plan,
        IUser user,
        CancellationToken cancellationToken = default) =>
        ReconstructFromFrozenAsync(jobContext, plan, user, cancellationToken);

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
            return SanitizedPreflight(request, culture, objective, blockers, warnings);
        }

        bool authOk = await CanAccessBusinessContextShellAsync(request.SiteRootKey, culture, user, cancellationToken)
            .ConfigureAwait(false);
        if (!authOk)
        {
            blockers.Add("Business context is not available for this user or site.");
            return SanitizedPreflight(request, culture, objective, blockers, warnings);
        }

        if (!await InPlanAsync(cancellationToken).ConfigureAwait(false))
        {
            blockers.Add("The business profile is not part of the plan of this website.");
            return SanitizedPreflight(request, culture, objective, blockers, warnings);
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
        bool consentIncludesMapped = false;
        bool consentIncludesBrief = false;
        bool consentRecorded = false;
        bool requiresConsent = true;
        AiConnectionDto? connection = null;
        bool includeBrief = !string.IsNullOrWhiteSpace(plan?.Items.FirstOrDefault()?.CurrentValue);
        if (request.ProviderConnectionId != Guid.Empty)
        {
            connection = await _connections.GetConnectionAsync(request.ProviderConnectionId, cancellationToken)
                .ConfigureAwait(false);
            consentRecorded = await _consent
                .HasValidConsentAsync(request.ProviderConnectionId, request.SiteRootKey, cancellationToken)
                .ConfigureAwait(false);
            if (consentRecorded)
            {
                AiConsentDto? row = await ResolveConsentRowAsync(request.ProviderConnectionId, request.SiteRootKey, cancellationToken)
                    .ConfigureAwait(false);
                IReadOnlyList<string> categories = ParseCategories(row?.DataCategoriesJson ?? "[]");
                consentIncludesBi = categories.Contains(AiConsentDataCategory.BusinessKnowledgeText, StringComparer.Ordinal);
                consentIncludesMapped = categories.Contains(AiConsentDataCategory.MappedTextFields, StringComparer.Ordinal);
                consentIncludesBrief = categories.Contains(AiConsentDataCategory.BriefText, StringComparer.Ordinal);
                requiresConsent = !(consentIncludesBi && consentIncludesMapped);
            }
        }

        if (!consentIncludesMapped)
            blockers.Add("Consent must include mapped text fields before generation.");
        if (!consentIncludesBi)
            blockers.Add("Consent must include business knowledge text before using business context.");

        Guid contentTypeKey = plan?.ContentTypeKey ?? Guid.Empty;
        int mappingRevision = plan?.MappingRevision ?? 0;
        ContextIntelligenceBundle bundle = await BuildBundleAsync(
                new ContextIntelligenceRequest
                {
                    SiteRootKey = request.SiteRootKey,
                    ContentTypeKey = contentTypeKey,
                    Culture = culture,
                    SchemaFingerprint = plan?.SchemaFingerprint ?? string.Empty,
                    SemanticMappingFingerprint = BindingFingerprint.ForMappingFence(contentTypeKey, mappingRevision),
                    MappingRevision = mappingRevision,
                    RequestedRoles = request.RequestedRoles ?? plan?.Items.Select(i => i.Role).ToArray() ?? [],
                    GenerationObjective = objective,
                    AudienceHint = request.AudienceHint,
                    ExcludedKnowledgeSourceIds = request.ExcludedKnowledgeSourceIds,
                    ProviderConnectionId = request.ProviderConnectionId,
                },
                includeBusinessContext: true,
                user,
                frozenContext: null,
                cancellationToken)
            .ConfigureAwait(false);

        if (!bundle.Included && profile is not null && !BusinessProfileStatus.IsEligibleForAiContext(profile.Status))
            blockers.Add("Business profile is not Active.");

        var transmissionCategories = new List<string> { AiConsentDataCategory.MappedTextFields };
        if (bundle.Selection.ApprovedFactsTransmitted
            || bundle.Selection.BusinessProfileTransmitted
            || bundle.Selection.BrandGuidelinesTransmitted
            || bundle.Selection.TransmittedKnowledge.Count > 0
            || bundle.Selection.TransmittedManualSourceIds.Count > 0)
        {
            transmissionCategories.Add(AiConsentDataCategory.BusinessKnowledgeText);
        }

        if (includeBrief)
            transmissionCategories.Add(AiConsentDataCategory.BriefText);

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
            BrandGuidelinesIncluded = bundle.Selection.BrandGuidelinesTransmitted,
            SelectedKnowledge = bundle.Selection.TransmittedKnowledge,
            TransmittedKnowledge = bundle.Selection.TransmittedKnowledge,
            AvailableKnowledge = bundle.Selection.AvailableKnowledge,
            ExcludedSources = bundle.Selection.ExcludedSources,
            KnowledgeSources = bundle.Selection.Sources,
            GenerationObjective = objective,
            ProviderId = connection?.ProviderId,
            ModelId = connection?.ModelId,
            DataTransmissionCategories = transmissionCategories,
            ConsentRecorded = consentRecorded,
            ConsentIncludesBusinessKnowledge = consentIncludesBi,
            RequiresConsentAcknowledgement = requiresConsent,
            EstimatedContextChars = bundle.TotalChars,
            EstimatedTokens = estimatedTokens,
            Warnings = warnings,
            Blockers = blockers,
        };
    }

    private static ContextIntelligencePreflightView SanitizedPreflight(
        ContextIntelligencePreflightRequest request,
        string culture,
        string objective,
        List<string> blockers,
        List<string> warnings) =>
        new()
        {
            BusinessContextAvailable = false,
            BusinessContextRequested = request.IncludeBusinessContext,
            SiteRootKey = request.SiteRootKey,
            Culture = culture,
            BrandGuidelinesIncluded = false,
            SelectedKnowledge = [],
            TransmittedKnowledge = [],
            AvailableKnowledge = [],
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

    private async Task<ContextIntelligenceBundle?> ReconstructFromFrozenAsync(
        ContextIntelligenceJobContext frozen,
        GenerationPlan plan,
        IUser user,
        CancellationToken cancellationToken)
    {
        if (!frozen.IncludeBusinessContext)
            return null;

        if (!string.Equals(
                frozen.ContextAssemblyPolicyVersion,
                ContextIntelligenceConstants.AssemblyPolicyVersion,
                StringComparison.Ordinal))
        {
            return null;
        }

        string expectedMappingFence = BindingFingerprint.ForMappingFence(plan.ContentTypeKey, plan.MappingRevision);
        if (!string.IsNullOrWhiteSpace(frozen.SchemaFingerprint)
            && !string.Equals(frozen.SchemaFingerprint, plan.SchemaFingerprint, StringComparison.Ordinal))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(frozen.SemanticMappingFingerprint)
            || !string.Equals(frozen.SemanticMappingFingerprint, expectedMappingFence, StringComparison.Ordinal)
            || frozen.MappingRevision != plan.MappingRevision)
        {
            return null;
        }

        BusinessProfileDto? profile = await _profiles.GetProfileAsync(frozen.ProfileId, cancellationToken).ConfigureAwait(false);
        if (profile is null || !BusinessProfileStatus.IsEligibleForAiContext(profile.Status))
            return null;
        if (profile.Revision != frozen.ProfileRevision)
            return null;

        try
        {
            await _websiteRoots.EnsureWebsiteRootAsync(frozen.SiteRootKey, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileValidationException)
        {
            return null;
        }

        if (!await _access.CanBrowseAsync(user, frozen.SiteRootKey, cancellationToken).ConfigureAwait(false))
            return null;

        // Prefer explicit frozen generation culture; never infer from knowledge sources.
        string culture = !string.IsNullOrWhiteSpace(frozen.Culture) ? frozen.Culture.Trim() : plan.Culture;
        try
        {
            await EnsureCultureAccessAsync(user, culture, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileServiceException)
        {
            return null;
        }

        foreach (Guid excluded in frozen.ExcludedKnowledgeSourceIds)
        {
            if (frozen.AuthorizedKnowledgeSourceIds.Contains(excluded))
                return null;
        }

        var transmittedItems = new List<ContextIntelligenceSelectedKnowledge>();
        foreach (ContextIntelligenceFrozenKnowledgeItem expected in frozen.TransmittedKnowledgeItems)
        {
            if (!frozen.SelectedKnowledgeItems.Any(i => i.ItemId == expected.ItemId))
                return null;

            KnowledgeItemDto? item = await FindKnowledgeItemAsync(expected.ItemId, expected.SourceId, cancellationToken)
                .ConfigureAwait(false);
            if (item is null)
                return null;
            if (!string.Equals(item.ContentFingerprint, expected.ContentFingerprint, StringComparison.Ordinal))
                return null;
            if (!string.IsNullOrEmpty(expected.SourceRevision)
                && !string.Equals(item.SourceRevision, expected.SourceRevision, StringComparison.Ordinal))
            {
                return null;
            }

            transmittedItems.Add(new ContextIntelligenceSelectedKnowledge
            {
                SourceId = expected.SourceId,
                ItemId = expected.ItemId,
                SemanticRole = expected.SemanticRole,
                ContentFingerprint = expected.ContentFingerprint,
                SourceRevision = item.SourceRevision,
            });
        }

        IReadOnlyList<KnowledgeSourceDto> sources =
            await _profiles.ListKnowledgeSourcesAsync(frozen.ProfileId, cancellationToken).ConfigureAwait(false);
        var byId = sources.ToDictionary(s => s.Id);
        foreach (Guid sourceId in frozen.AuthorizedKnowledgeSourceIds)
        {
            if (!byId.TryGetValue(sourceId, out KnowledgeSourceDto? source))
                return null;
            string fingerprint = source.ContentFingerprint ?? string.Empty;
            if (frozen.SourceFingerprints.TryGetValue(sourceId, out string? expectedFp)
                && !string.Equals(fingerprint, expectedFp, StringComparison.Ordinal))
            {
                return null;
            }

            if (frozen.ManualSourceRevisions.TryGetValue(sourceId, out int expectedManual)
                && source.Revision != expectedManual)
            {
                return null;
            }

            if (frozen.ContentVersionIds.TryGetValue(sourceId, out string? expectedVersion)
                && !string.IsNullOrEmpty(expectedVersion)
                && source.ContentKey != Guid.Empty)
            {
                GenerationContentSnapshot? live = await _contentReader
                    .GetAsync(source.ContentKey, string.IsNullOrEmpty(source.Culture) ? null : source.Culture, cancellationToken)
                    .ConfigureAwait(false);
                if (!string.Equals(live?.ContentVersionId ?? string.Empty, expectedVersion, StringComparison.Ordinal))
                    return null;
            }
        }

        BusinessDocument business = await _profileService
            .GetEffectiveBusinessAsync(profile.Id, culture, user, cancellationToken)
            .ConfigureAwait(false);
        BrandDocument brand = await _profileService
            .GetEffectiveBrandAsync(profile.Id, culture, user, cancellationToken)
            .ConfigureAwait(false);

        var segments = new List<ContextIntelligenceBusinessSegment>();
        if (frozen.ApprovedFactsTransmitted)
        {
            string facts = ContextIntelligenceDocumentText.BuildApprovedFacts(business, 4_000);
            if (facts.Length == 0)
                return null;
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "business-facts", Text = facts });
        }

        if (frozen.BusinessProfileTransmitted)
        {
            string businessText = ContextIntelligenceDocumentText.BuildBusinessSummary(business, 6_000);
            if (businessText.Length == 0)
                return null;
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "business-profile", Text = businessText });
        }

        if (frozen.BrandGuidelinesTransmitted)
        {
            string brandText = ContextIntelligenceDocumentText.BuildBrandGuidelines(brand, 6_000);
            if (brandText.Length == 0)
                return null;
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "brand-guidelines", Text = brandText });
        }

        foreach (ContextIntelligenceSelectedKnowledge selected in transmittedItems)
        {
            KnowledgeItemDto? item = await FindKnowledgeItemAsync(selected.ItemId, selected.SourceId, cancellationToken)
                .ConfigureAwait(false);
            if (item is null || string.IsNullOrEmpty(item.ExtractedText))
                return null;
            string label = string.IsNullOrWhiteSpace(item.SemanticRole)
                ? $"knowledge:{item.PropertyAlias}"
                : $"knowledge:{item.SemanticRole}";
            segments.Add(new ContextIntelligenceBusinessSegment { Label = label, Text = item.ExtractedText });
        }

        foreach (Guid manualId in frozen.TransmittedManualSourceIds)
        {
            if (!byId.TryGetValue(manualId, out KnowledgeSourceDto? manual) || string.IsNullOrWhiteSpace(manual.ManualText))
                return null;
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "knowledge:manual", Text = manual.ManualText });
        }

        if (frozen.AudienceHintTransmitted && !string.IsNullOrWhiteSpace(frozen.AudienceHint))
        {
            string hint = frozen.AudienceHint.Trim();
            if (hint.Length > 500)
                hint = hint[..500];
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "audience-hint", Text = hint });
        }

        var manifest = new ContextIntelligenceManifest
        {
            ProfileId = frozen.ProfileId,
            ProfileRevision = frozen.ProfileRevision,
            CultureOverrideId = frozen.CultureOverrideId,
            CultureOverrideRevision = frozen.CultureOverrideRevision,
            SiteRootKey = frozen.SiteRootKey,
            Culture = culture,
            KnowledgeSourceIds = frozen.KnowledgeSourceIds,
            ManualKnowledgeSourceIds = frozen.ManualKnowledgeSourceIds,
            KnowledgeItemFingerprints = frozen.ItemFingerprints,
            SourceFingerprints = frozen.SourceFingerprints,
            ManualSourceRevisions = frozen.ManualSourceRevisions,
            ContentVersionIds = frozen.ContentVersionIds,
            SchemaFingerprint = frozen.SchemaFingerprint,
            SemanticMappingFingerprint = frozen.SemanticMappingFingerprint,
            ContentTypeKey = frozen.ContentTypeKey,
            ContextAssemblyPolicyVersion = frozen.ContextAssemblyPolicyVersion,
            GenerationObjective = frozen.GenerationObjective,
            AudienceHint = frozen.AudienceHint,
        };

        var selection = new ContextIntelligenceSelection
        {
            AvailableKnowledge = frozen.SelectedKnowledgeItems.Select(FrozenToSelected).ToArray(),
            SelectedKnowledge = frozen.SelectedKnowledgeItems.Select(FrozenToSelected).ToArray(),
            TransmittedKnowledge = transmittedItems,
            ExcludedSources = frozen.ExcludedKnowledgeSourceIds
                .Select(id => new ContextIntelligenceExcludedSource { Id = id, Reason = "excluded-by-request" })
                .ToArray(),
            BudgetExcludedItemIds = frozen.BudgetExcludedKnowledgeItemIds,
            BrandGuidelinesIncluded = frozen.BrandGuidelinesTransmitted,
            BusinessProfileIncluded = frozen.BusinessProfileTransmitted,
            ApprovedFactsIncluded = frozen.ApprovedFactsTransmitted,
            BrandGuidelinesTransmitted = frozen.BrandGuidelinesTransmitted,
            BusinessProfileTransmitted = frozen.BusinessProfileTransmitted,
            ApprovedFactsTransmitted = frozen.ApprovedFactsTransmitted,
            AudienceHintTransmitted = frozen.AudienceHintTransmitted,
            TransmittedManualSourceIds = frozen.TransmittedManualSourceIds,
        };

        return new ContextIntelligenceBundle
        {
            Included = segments.Count > 0,
            Segments = segments,
            Manifest = manifest,
            Selection = selection,
            TotalChars = segments.Sum(s => s.Text.Length),
        };
    }

    private async Task<KnowledgeItemDto?> FindKnowledgeItemAsync(
        Guid itemId,
        Guid sourceId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<KnowledgeItemDto> items =
            await _knowledge.ListItemsBySourceAsync(sourceId, cancellationToken).ConfigureAwait(false);
        return items.FirstOrDefault(i => i.Id == itemId);
    }

    private static ContextIntelligenceSelectedKnowledge FrozenToSelected(ContextIntelligenceFrozenKnowledgeItem item) =>
        new()
        {
            SourceId = item.SourceId,
            ItemId = item.ItemId,
            SemanticRole = item.SemanticRole,
            ContentFingerprint = item.ContentFingerprint,
            SourceRevision = item.SourceRevision,
        };

    private async Task<ContextIntelligenceBundle> BuildBundleAsync(
        ContextIntelligenceRequest request,
        bool includeBusinessContext,
        IUser user,
        ContextIntelligenceJobContext? frozenContext,
        CancellationToken cancellationToken)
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
            await EnsureCultureAccessAsync(user, culture, cancellationToken).ConfigureAwait(false);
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

        var segments = new List<ContextIntelligenceBusinessSegment>();
        int remaining = ContextIntelligenceConstants.MaxTotalBusinessSegmentsChars;
        int biBudget = ContextIntelligenceConstants.MaxBusinessIntelligenceChars;

        bool factsTransmitted = false;
        bool businessTransmitted = false;
        bool brandTransmitted = false;
        bool audienceTransmitted = false;
        var transmittedKnowledge = new List<ContextIntelligenceSelectedKnowledge>();
        var budgetExcluded = new List<Guid>();
        var transmittedManual = new List<Guid>();

        string facts = ContextIntelligenceDocumentText.BuildApprovedFacts(business, Math.Min(remaining, biBudget / 4));
        if (facts.Length > 0 && remaining > 0 && biBudget > 0)
        {
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "business-facts", Text = facts });
            remaining -= facts.Length;
            biBudget -= facts.Length;
            factsTransmitted = true;
        }

        string businessText = ContextIntelligenceDocumentText.BuildBusinessSummary(business, Math.Min(remaining, biBudget / 2));
        if (businessText.Length > 0 && remaining > 0 && biBudget > 0)
        {
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "business-profile", Text = businessText });
            remaining -= businessText.Length;
            biBudget -= businessText.Length;
            businessTransmitted = true;
        }

        string brandText = ContextIntelligenceDocumentText.BuildBrandGuidelines(brand, Math.Min(remaining, biBudget / 2));
        if (brandText.Length > 0 && remaining > 0 && biBudget > 0)
        {
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "brand-guidelines", Text = brandText });
            remaining -= brandText.Length;
            biBudget -= brandText.Length;
            brandTransmitted = true;
        }

        foreach (ContextIntelligenceSelectedKnowledge candidate in knowledge.SelectedItems)
        {
            if (remaining <= 0 || biBudget <= 0)
            {
                budgetExcluded.Add(candidate.ItemId);
                continue;
            }

            KnowledgeItemDto? item = knowledge.RankedItems.FirstOrDefault(i => i.Id == candidate.ItemId);
            if (item is null)
            {
                budgetExcluded.Add(candidate.ItemId);
                continue;
            }

            string text = item.ExtractedText ?? string.Empty;
            if (text.Length == 0)
            {
                budgetExcluded.Add(candidate.ItemId);
                continue;
            }

            int take = Math.Min(text.Length, Math.Min(remaining, Math.Min(biBudget, 4_000)));
            string slice = take < text.Length ? text[..take] : text;
            string label = string.IsNullOrWhiteSpace(item.SemanticRole)
                ? $"knowledge:{item.PropertyAlias}"
                : $"knowledge:{item.SemanticRole}";
            segments.Add(new ContextIntelligenceBusinessSegment { Label = label, Text = slice });
            remaining -= slice.Length;
            biBudget -= slice.Length;
            transmittedKnowledge.Add(candidate);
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
            transmittedManual.Add(manual.Key);
        }

        if (!string.IsNullOrWhiteSpace(request.AudienceHint))
        {
            string hint = request.AudienceHint.Trim();
            if (hint.Length > 500)
                hint = hint[..500];
            segments.Add(new ContextIntelligenceBusinessSegment { Label = "audience-hint", Text = hint });
            audienceTransmitted = true;
        }

        foreach (ContextIntelligenceSelectedKnowledge selected in knowledge.SelectedItems)
        {
            if (transmittedKnowledge.All(t => t.ItemId != selected.ItemId))
                budgetExcluded.Add(selected.ItemId);
        }

        var sourceFingerprints = knowledge.Sources.ToDictionary(
            s => s.Id,
            s => s.ContentFingerprint ?? string.Empty);
        var manualRevisions = knowledge.ManualSourceIds.ToDictionary(
            id => id,
            id => knowledge.Sources.First(s => s.Id == id).Revision);
        var itemFingerprints = knowledge.SelectedItems.ToDictionary(i => i.ItemId, i => i.ContentFingerprint);
        var pageNames = new Dictionary<Guid, string>();
        Dictionary<Guid, string> contentVersionIds = await CaptureLiveContentVersionsAsync(
                knowledge.Sources,
                pageNames,
                user,
                cancellationToken)
            .ConfigureAwait(false);

        string mappingFingerprint = string.IsNullOrWhiteSpace(request.SemanticMappingFingerprint)
            ? BindingFingerprint.ForMappingFence(request.ContentTypeKey, request.MappingRevision)
            : request.SemanticMappingFingerprint;

        var manifest = new ContextIntelligenceManifest
        {
            ProfileId = profile.Id,
            ProfileRevision = profile.Revision,
            CultureOverrideId = cultureOverride?.Id ?? Guid.Empty,
            CultureOverrideRevision = cultureOverride?.Revision ?? 0,
            SiteRootKey = request.SiteRootKey,
            Culture = culture,
            KnowledgeSourceIds = knowledge.ContentSourceIds,
            ManualKnowledgeSourceIds = knowledge.ManualSourceIds,
            KnowledgeItemFingerprints = itemFingerprints,
            SourceFingerprints = sourceFingerprints,
            ManualSourceRevisions = manualRevisions,
            ContentVersionIds = contentVersionIds,
            SchemaFingerprint = request.SchemaFingerprint,
            SemanticMappingFingerprint = mappingFingerprint,
            ContentTypeKey = request.ContentTypeKey,
            GenerationObjective = GenerationObjectives.Normalize(request.GenerationObjective),
            AudienceHint = request.AudienceHint,
        };

        var selection = new ContextIntelligenceSelection
        {
            AvailableKnowledge = knowledge.AvailableItems,
            SelectedKnowledge = knowledge.SelectedItems,
            TransmittedKnowledge = transmittedKnowledge,
            ExcludedSources = knowledge.Excluded,
            Sources =
            [
                .. knowledge.Sources
                    .Select(s => new ContextIntelligenceKnowledgeSource(
                        s.Id,
                        SourceName(s, pageNames),
                        s.Culture ?? string.Empty))
                    .OrderBy(s => s.Name, StringComparer.OrdinalIgnoreCase),
            ],
            BudgetExcludedItemIds = budgetExcluded.Distinct().ToArray(),
            BrandGuidelinesIncluded = brandTransmitted,
            BusinessProfileIncluded = businessTransmitted,
            ApprovedFactsIncluded = factsTransmitted,
            BrandGuidelinesTransmitted = brandTransmitted,
            BusinessProfileTransmitted = businessTransmitted,
            ApprovedFactsTransmitted = factsTransmitted,
            AudienceHintTransmitted = audienceTransmitted,
            TransmittedManualSourceIds = transmittedManual,
        };

        int totalChars = segments.Sum(s => s.Text.Length);
        return new ContextIntelligenceBundle
        {
            Included = segments.Count > 0,
            Segments = segments,
            Manifest = manifest,
            Selection = selection,
            TotalChars = totalChars,
        };
    }

    private async Task<bool> CanAccessBusinessContextShellAsync(
        Guid siteRootKey,
        string culture,
        IUser user,
        CancellationToken cancellationToken)
    {
        try
        {
            await _websiteRoots.EnsureWebsiteRootAsync(siteRootKey, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileValidationException)
        {
            return false;
        }

        if (!await _access.CanBrowseAsync(user, siteRootKey, cancellationToken).ConfigureAwait(false))
            return false;

        try
        {
            await EnsureCultureAccessAsync(user, culture, cancellationToken).ConfigureAwait(false);
        }
        catch (BusinessProfileServiceException)
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// Empty/omitted culture maps to the all-cultures sentinel so callers cannot bypass language checks by omission.
    /// </summary>
    private Task EnsureCultureAccessAsync(IUser user, string? culture, CancellationToken cancellationToken)
    {
        string cultureKey = string.IsNullOrWhiteSpace(culture)
            ? ContentStudioPersistenceConstants.AllCulturesSentinel
            : culture.Trim();
        return _cultures.EnsureUserMayAccessCultureAsync(user, cultureKey, cancellationToken);
    }

    private async Task<Dictionary<Guid, string>> CaptureLiveContentVersionsAsync(
        IReadOnlyList<KnowledgeSourceDto> sources,
        Dictionary<Guid, string> names,
        IUser user,
        CancellationToken cancellationToken)
    {
        var versions = new Dictionary<Guid, string>();
        foreach (KnowledgeSourceDto source in sources)
        {
            if (source.ContentKey == Guid.Empty)
                continue;

            GenerationContentSnapshot? snapshot = await _contentReader
                .GetAsync(source.ContentKey, string.IsNullOrEmpty(source.Culture) ? null : source.Culture, cancellationToken)
                .ConfigureAwait(false);
            if (snapshot is not null && !string.IsNullOrEmpty(snapshot.ContentVersionId))
                versions[source.Id] = snapshot.ContentVersionId;
            if (!string.IsNullOrWhiteSpace(snapshot?.Name)
                && await _access.CanBrowseAsync(user, source.ContentKey, cancellationToken).ConfigureAwait(false))
            {
                names[source.Id] = snapshot.Name;
            }
        }

        return versions;
    }

    /// <summary>The label of a source, or the name of its page. Nothing for a page this person may not see.</summary>
    private static string? SourceName(KnowledgeSourceDto source, Dictionary<Guid, string> pageNames)
    {
        bool visible = source.ContentKey == Guid.Empty || pageNames.ContainsKey(source.Id);
        if (!visible)
            return null;
        return string.IsNullOrWhiteSpace(source.DisplayLabel) ? pageNames.GetValueOrDefault(source.Id) : source.DisplayLabel;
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
                ContentVersionIds = new Dictionary<Guid, string>(),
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

        AiConsentDto? row = await ResolveConsentRowAsync(connectionId, siteRootKey, cancellationToken).ConfigureAwait(false);
        if (row is null)
            return BusinessDiscoveryFailureCodes.ConsentRequired;

        IReadOnlyList<string> categories = ParseCategories(row.DataCategoriesJson);
        if (!categories.Contains(AiConsentDataCategory.BusinessKnowledgeText, StringComparer.Ordinal)
            || !categories.Contains(AiConsentDataCategory.MappedTextFields, StringComparer.Ordinal))
        {
            return BusinessDiscoveryFailureCodes.ConsentCategoryMissing;
        }

        return null;
    }

    private async Task<AiConsentDto?> ResolveConsentRowAsync(
        Guid connectionId,
        Guid siteRootKey,
        CancellationToken cancellationToken) =>
        await _connections.GetActiveConsentAsync(connectionId, siteRootKey, cancellationToken).ConfigureAwait(false)
        ?? await _connections
            .GetActiveConsentAsync(
                connectionId,
                ContentStudioPersistenceConstants.InstallationWideSentinel,
                cancellationToken)
            .ConfigureAwait(false);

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