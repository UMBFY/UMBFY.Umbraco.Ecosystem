using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

public static class ContextIntelligenceFreshness
{
    public static async Task<bool> IsFreshAsync(
        ContextIntelligenceJobContext context,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore? knowledge,
        CancellationToken cancellationToken = default) =>
        await GetStaleReasonAsync(context, profiles, knowledge, cancellationToken).ConfigureAwait(false) is null;

    public static async Task<string?> GetStaleReasonAsync(
        ContextIntelligenceJobContext context,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore? knowledge,
        CancellationToken cancellationToken = default)
    {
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

        if (context.CultureOverrideId != Guid.Empty)
        {
            IReadOnlyList<BusinessCultureOverrideDto> overrides =
                await profiles.ListCultureOverridesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
            BusinessCultureOverrideDto? cultureOverride =
                overrides.FirstOrDefault(o => o.Id == context.CultureOverrideId);
            if (cultureOverride is null || cultureOverride.Revision != context.CultureOverrideRevision)
                return BusinessDiscoveryFailureCodes.KnowledgeStale;
        }

        IReadOnlyList<KnowledgeSourceDto> sources =
            await profiles.ListKnowledgeSourcesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        var byId = sources.ToDictionary(s => s.Id);

        foreach (Guid sourceId in context.KnowledgeSourceIds.Concat(context.ManualKnowledgeSourceIds).Distinct())
        {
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
        }

        if (knowledge is not null && context.ItemFingerprints.Count > 0)
        {
            var currentItems = new Dictionary<Guid, KnowledgeItemDto>();
            foreach (Guid sourceId in context.KnowledgeSourceIds)
            {
                IReadOnlyList<KnowledgeItemDto> items =
                    await knowledge.ListItemsBySourceAsync(sourceId, cancellationToken).ConfigureAwait(false);
                foreach (KnowledgeItemDto item in items)
                    currentItems[item.Id] = item;
            }

            foreach (KeyValuePair<Guid, string> expectedItem in context.ItemFingerprints)
            {
                if (!currentItems.TryGetValue(expectedItem.Key, out KnowledgeItemDto? item))
                    return BusinessDiscoveryFailureCodes.KnowledgeStale;
                if (!string.Equals(item.ContentFingerprint, expectedItem.Value, StringComparison.Ordinal))
                    return BusinessDiscoveryFailureCodes.KnowledgeStale;
            }
        }

        return null;
    }
}