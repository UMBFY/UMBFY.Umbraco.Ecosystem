using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Health.Models;
using UMBFY.Umbraco.ContentStudio.Persistence;
using UMBFY.Umbraco.ContentStudio.Persistence.Dtos;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

public sealed record ResolvedContextKnowledge(
    IReadOnlyList<KnowledgeSourceDto> Sources,
    IReadOnlyList<KnowledgeItemDto> RankedItems,
    IReadOnlyDictionary<Guid, string> ManualNotes,
    IReadOnlyList<Guid> ContentSourceIds,
    IReadOnlyList<Guid> ManualSourceIds,
    IReadOnlyList<ContextIntelligenceExcludedSource> Excluded,
    IReadOnlyList<ContextIntelligenceSelectedKnowledge> AvailableItems,
    IReadOnlyList<ContextIntelligenceSelectedKnowledge> SelectedItems)
{
    public static ResolvedContextKnowledge Empty { get; } = new(
        [], [], new Dictionary<Guid, string>(), [], [], [], [], []);
}

public static class ContextIntelligenceKnowledgeSelector
{
    public static async Task<ResolvedContextKnowledge> ResolveAsync(
        Guid profileId,
        Guid siteRootKey,
        string culture,
        string generationObjective,
        IReadOnlyList<string> requestedRoles,
        IReadOnlyList<Guid>? excludedSourceIds,
        IBusinessProfileStore profiles,
        IKnowledgeExtractionStore knowledge,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<KnowledgeSourceDto> all =
            await profiles.ListKnowledgeSourcesAsync(profileId, cancellationToken).ConfigureAwait(false);
        var excludedSet = (excludedSourceIds ?? []).Where(id => id != Guid.Empty).ToHashSet();
        var excluded = new List<ContextIntelligenceExcludedSource>();
        var sources = new List<KnowledgeSourceDto>();
        var items = new List<KnowledgeItemDto>();
        var manualNotes = new Dictionary<Guid, string>();
        var manualIds = new List<Guid>();
        var contentIds = new List<Guid>();

        HashSet<string> relevantRoles = ContextIntelligenceDocumentText
            .RelevantRolesForObjective(generationObjective)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string role in requestedRoles)
            relevantRoles.Add(role);

        foreach (KnowledgeSourceDto source in all)
        {
            if (source.SiteRootKey != siteRootKey)
                continue;
            if (excludedSet.Contains(source.Id))
            {
                excluded.Add(new ContextIntelligenceExcludedSource { Id = source.Id, Reason = "excluded-by-request" });
                continue;
            }

            if (string.Equals(source.SourceKind, KnowledgeSourceKind.Manual, StringComparison.Ordinal))
            {
                if (!CultureMatches(source.Culture, culture))
                {
                    excluded.Add(new ContextIntelligenceExcludedSource { Id = source.Id, Reason = "culture-mismatch" });
                    continue;
                }

                sources.Add(source);
                manualIds.Add(source.Id);
                if (!string.IsNullOrWhiteSpace(source.ManualText))
                    manualNotes[source.Id] = source.ManualText!;
                continue;
            }

            if (IsExcludedSourceStatus(source.Status))
            {
                excluded.Add(new ContextIntelligenceExcludedSource { Id = source.Id, Reason = source.Status });
                continue;
            }

            if (!CultureMatches(source.Culture, culture))
            {
                excluded.Add(new ContextIntelligenceExcludedSource { Id = source.Id, Reason = "culture-mismatch" });
                continue;
            }

            sources.Add(source);
            contentIds.Add(source.Id);

            IReadOnlyList<KnowledgeItemDto> sourceItems =
                await knowledge.ListItemsBySourceAsync(source.Id, cancellationToken).ConfigureAwait(false);
            foreach (KnowledgeItemDto item in sourceItems)
            {
                if (string.Equals(item.ExtractionStatus, KnowledgeItemExtractionStatus.Failed, StringComparison.Ordinal)
                    || string.Equals(item.ExtractionStatus, KnowledgeItemExtractionStatus.Truncated, StringComparison.Ordinal))
                {
                    continue;
                }

                if (!CultureMatches(item.Culture, culture))
                    continue;

                items.Add(item);
            }
        }

        var availableViews = items.Select(ToSelectedView).ToArray();

        IReadOnlyList<KnowledgeItemDto> ranked = items
            .Select(item => (Item: item, Score: ScoreItem(item, relevantRoles, generationObjective)))
            .OrderByDescending(x => x.Score)
            .ThenByDescending(x => x.Item.ExtractedUtc)
            .Select(x => x.Item)
            .ToArray();

        IReadOnlyList<ContextIntelligenceSelectedKnowledge> selectedViews = ranked.Select(ToSelectedView).ToArray();

        return new ResolvedContextKnowledge(
            sources,
            ranked,
            manualNotes,
            contentIds,
            manualIds,
            excluded,
            availableViews,
            selectedViews);
    }

    private static ContextIntelligenceSelectedKnowledge ToSelectedView(KnowledgeItemDto item) =>
        new()
        {
            SourceId = item.SourceId,
            ItemId = item.Id,
            SemanticRole = item.SemanticRole,
            ContentFingerprint = item.ContentFingerprint,
            SourceRevision = item.SourceRevision,
        };

    private static int ScoreItem(KnowledgeItemDto item, HashSet<string> relevantRoles, string objective)
    {
        int score = 0;
        if (!string.IsNullOrWhiteSpace(item.SemanticRole) && relevantRoles.Contains(item.SemanticRole))
            score += 50;

        if (objective.Contains("seo", StringComparison.OrdinalIgnoreCase)
            && (string.Equals(item.SemanticRole, SemanticRole.SeoTitle, StringComparison.OrdinalIgnoreCase)
                || string.Equals(item.SemanticRole, SemanticRole.SeoDescription, StringComparison.OrdinalIgnoreCase)))
        {
            score += 30;
        }

        if (objective.Contains("brand", StringComparison.OrdinalIgnoreCase)
            && string.Equals(item.SemanticRole, "brandVoice", StringComparison.OrdinalIgnoreCase))
        {
            score += 25;
        }

        score += Math.Clamp((int)(DateTime.UtcNow - item.ExtractedUtc).TotalDays, 0, 30);
        return score;
    }

    private static bool CultureMatches(string itemCulture, string targetCulture)
    {
        if (string.IsNullOrWhiteSpace(targetCulture))
            return true;
        if (string.IsNullOrWhiteSpace(itemCulture))
            return true;
        return string.Equals(itemCulture, targetCulture, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsExcludedSourceStatus(string status) =>
        string.Equals(status, KnowledgeSourceStatus.Failed, StringComparison.Ordinal)
        || string.Equals(status, KnowledgeSourceStatus.Inaccessible, StringComparison.Ordinal)
        || string.Equals(status, KnowledgeSourceStatus.Invalidated, StringComparison.Ordinal)
        || string.Equals(status, KnowledgeSourceStatus.Missing, StringComparison.Ordinal);
}