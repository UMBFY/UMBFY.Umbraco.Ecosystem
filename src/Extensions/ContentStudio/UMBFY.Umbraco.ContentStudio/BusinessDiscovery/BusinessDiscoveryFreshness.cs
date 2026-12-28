using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public static class BusinessDiscoveryFreshness
{
    public static async Task<bool> IsFreshAsync(
        BusinessDiscoveryJobContext context,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore? knowledge,
        CancellationToken cancellationToken = default)
    {
        return await GetStaleReasonAsync(context, profiles, knowledge, cancellationToken).ConfigureAwait(false) is null;
    }

    public static async Task<string?> GetStaleReasonAsync(
        BusinessDiscoveryJobContext context,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore? knowledge,
        CancellationToken cancellationToken = default)
    {
        BusinessProfileDto? profile = await profiles.GetProfileAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        if (profile is null)
            return BusinessDiscoveryFailureCodes.ProfileMissing;
        if (profile.Revision != context.ProfileRevision)
            return BusinessDiscoveryFailureCodes.KnowledgeStale;

        IReadOnlyList<KnowledgeSourceDto> sources =
            await profiles.ListKnowledgeSourcesAsync(context.ProfileId, cancellationToken).ConfigureAwait(false);
        var byId = sources.ToDictionary(s => s.Id);

        foreach (Guid sourceId in context.SourceIds.Concat(context.ManualSourceIds).Distinct())
        {
            if (!byId.TryGetValue(sourceId, out KnowledgeSourceDto? source))
                return BusinessDiscoveryFailureCodes.SourceMissing;

            string fingerprint = source.ContentFingerprint ?? string.Empty;
            if (context.SourceFingerprints.TryGetValue(sourceId, out string? expectedFp)
                && !string.Equals(fingerprint, expectedFp, StringComparison.Ordinal))
            {
                return BusinessDiscoveryFailureCodes.KnowledgeStale;
            }

            if (context.ContentVersionIds.TryGetValue(sourceId, out string? expectedVersion)
                && !string.IsNullOrEmpty(expectedVersion))
            {
                string current = source.SourceRevision ?? string.Empty;
                if (!string.Equals(current, expectedVersion, StringComparison.Ordinal))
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
            foreach (Guid sourceId in context.SourceIds)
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