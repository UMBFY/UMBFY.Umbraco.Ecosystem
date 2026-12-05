using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

public static class ContextIntelligenceFreshness
{
    public static Task<bool> IsFreshAsync(
        ContextIntelligenceJobContext context,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore? knowledge,
        CancellationToken cancellationToken = default) =>
        IsFreshAsync(context, profiles, knowledge, contentReader: null, cancellationToken);

    public static async Task<bool> IsFreshAsync(
        ContextIntelligenceJobContext context,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore? knowledge,
        IGenerationContentReader? contentReader,
        CancellationToken cancellationToken = default) =>
        await GetStaleReasonAsync(context, profiles, knowledge, contentReader, cancellationToken).ConfigureAwait(false) is null;

    public static Task<string?> GetStaleReasonAsync(
        ContextIntelligenceJobContext context,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore? knowledge,
        CancellationToken cancellationToken = default) =>
        GetStaleReasonAsync(context, profiles, knowledge, contentReader: null, cancellationToken);

    public static async Task<string?> GetStaleReasonAsync(
        ContextIntelligenceJobContext context,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore? knowledge,
        IGenerationContentReader? contentReader,
        CancellationToken cancellationToken = default)
    {
        if (!context.IncludeBusinessContext)
            return BusinessDiscoveryFailureCodes.KnowledgeStale;

        if (!string.Equals(
                context.ContextAssemblyPolicyVersion,
                ContextIntelligenceConstants.AssemblyPolicyVersion,
                StringComparison.Ordinal))
        {
            return BusinessDiscoveryFailureCodes.KnowledgeStale;
        }

        if (!string.Equals(context.PromptTemplateVersion, GenerationPromptTemplates.BusinessAwareVersion, StringComparison.Ordinal))
            return BusinessDiscoveryFailureCodes.KnowledgeStale;

        BusinessProfileDto? profile = await profiles.GetProfileAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
            return BusinessDiscoveryFailureCodes.ProfileMissing;
        if (string.Equals(profile.Status, BusinessProfileStatus.Archived, StringComparison.Ordinal))
            return BusinessDiscoveryFailureCodes.ProfileArchived;
        if (!BusinessProfileStatus.IsEligibleForAiContext(profile.Status))
            return BusinessDiscoveryFailureCodes.ProfileNotEligible;
        if (profile.Revision != context.ProfileRevision)
            return BusinessDiscoveryFailureCodes.KnowledgeStale;

        BusinessSiteAssignmentDto? assignment =
            await profiles.GetAssignmentBySiteAsync(context.SiteRootKey, cancellationToken).ConfigureAwait(false);
        if (assignment is null || assignment.ProfileId != context.ProfileId)
            return BusinessDiscoveryFailureCodes.WebsiteUnassigned;

        string generationCulture = context.Culture?.Trim() ?? string.Empty;

        if (context.CultureOverrideId != Guid.Empty)
        {
            IReadOnlyList<BusinessCultureOverrideDto> overrides =
                await profiles.ListCultureOverridesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
            BusinessCultureOverrideDto? cultureOverride =
                overrides.FirstOrDefault(o => o.Id == context.CultureOverrideId);
            if (cultureOverride is null || cultureOverride.Revision != context.CultureOverrideRevision)
                return BusinessDiscoveryFailureCodes.KnowledgeStale;

            if (!string.IsNullOrWhiteSpace(generationCulture)
                && !string.Equals(cultureOverride.Culture, generationCulture, StringComparison.OrdinalIgnoreCase))
            {
                return BusinessDiscoveryFailureCodes.KnowledgeStale;
            }
        }
        else if (!string.IsNullOrWhiteSpace(generationCulture))
        {
            // Culture override created after enqueue when freeze had none for the explicit generation culture.
            BusinessCultureOverrideDto? created =
                await profiles.GetCultureOverrideAsync(context.ProfileId, generationCulture, cancellationToken).ConfigureAwait(false);
            if (created is not null)
                return BusinessDiscoveryFailureCodes.KnowledgeStale;
        }

        IReadOnlyList<KnowledgeSourceDto> sources =
            await profiles.ListKnowledgeSourcesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        var byId = sources.ToDictionary(s => s.Id);

        foreach (Guid sourceId in context.AuthorizedKnowledgeSourceIds.Length > 0
                     ? context.AuthorizedKnowledgeSourceIds
                     : context.KnowledgeSourceIds.Concat(context.ManualKnowledgeSourceIds).Distinct())
        {
            if (context.ExcludedKnowledgeSourceIds.Contains(sourceId))
                return BusinessDiscoveryFailureCodes.SourceMissing;

            if (!byId.TryGetValue(sourceId, out KnowledgeSourceDto? source))
                return BusinessDiscoveryFailureCodes.SourceMissing;

            string fingerprint = source.ContentFingerprint ?? string.Empty;
            if (context.SourceFingerprints.TryGetValue(sourceId, out string? expectedFp)
                && !string.Equals(fingerprint, expectedFp, StringComparison.Ordinal))
            {
                return BusinessDiscoveryFailureCodes.KnowledgeStale;
            }

            if (context.ManualSourceRevisions.TryGetValue(sourceId, out int expectedManual)
                && source.Revision != expectedManual)
            {
                return BusinessDiscoveryFailureCodes.KnowledgeStale;
            }

            if (context.ContentVersionIds.TryGetValue(sourceId, out string? expectedVersion)
                && !string.IsNullOrEmpty(expectedVersion)
                && source.ContentKey != Guid.Empty)
            {
                if (contentReader is null)
                    return BusinessDiscoveryFailureCodes.KnowledgeStale;

                GenerationContentSnapshot? live = await contentReader
                    .GetAsync(source.ContentKey, string.IsNullOrEmpty(source.Culture) ? null : source.Culture, cancellationToken)
                    .ConfigureAwait(false);
                string current = live?.ContentVersionId ?? string.Empty;
                if (!string.Equals(current, expectedVersion, StringComparison.Ordinal))
                    return BusinessDiscoveryFailureCodes.KnowledgeStale;
            }
        }

        if (knowledge is not null)
        {
            foreach (ContextIntelligenceFrozenKnowledgeItem frozen in context.TransmittedKnowledgeItems
                         .Concat(context.SelectedKnowledgeItems))
            {
                IReadOnlyList<KnowledgeItemDto> items =
                    await knowledge.ListItemsBySourceAsync(frozen.SourceId, cancellationToken).ConfigureAwait(false);
                KnowledgeItemDto? item = items.FirstOrDefault(i => i.Id == frozen.ItemId);
                if (item is null)
                    return BusinessDiscoveryFailureCodes.KnowledgeStale;
                if (!string.Equals(item.ContentFingerprint, frozen.ContentFingerprint, StringComparison.Ordinal))
                    return BusinessDiscoveryFailureCodes.KnowledgeStale;
                if (!string.IsNullOrEmpty(frozen.SourceRevision)
                    && !string.Equals(item.SourceRevision, frozen.SourceRevision, StringComparison.Ordinal))
                {
                    return BusinessDiscoveryFailureCodes.KnowledgeStale;
                }
            }
        }

        return null;
    }
}
