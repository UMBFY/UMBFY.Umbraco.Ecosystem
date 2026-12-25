using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;
using UMBFY.Umbraco.ContentStudio.PageContent;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

/// <summary>
/// Chooses which blocks the AI is told about. Sites with more blocks than fit in one request get the ones that suit the
/// request best, with at least one for every purpose and with the layouts those blocks need. The result depends only on
/// the schema and the request, because the user confirms the exact request before it is sent.
/// </summary>
internal static class PagePlanComponentSelection
{
    private const int NameWeight = 3;

    /// <param name="Selected">The blocks to offer, in the order they are offered.</param>
    /// <param name="Omitted">Blocks that could be used but did not fit.</param>
    internal sealed record Result(
        IReadOnlyList<ComponentIntelligenceEntry> Selected,
        IReadOnlyList<ComponentIntelligenceEntry> Omitted);

    public static Result Select(ScopedComponentIntelligenceCatalogue scoped, PagePlanSubmitRequest request, int max)
    {
        ArgumentNullException.ThrowIfNull(scoped);
        ArgumentNullException.ThrowIfNull(request);
        HashSet<Guid> preferred = [.. (request.PreferredComponentKeys ?? []).Where(k => k != Guid.Empty)];
        IReadOnlyList<ComponentIntelligenceEntry> usable = Usable(scoped.AllowedComponents);
        ComponentIntelligenceEntry[] all = preferred.Count == 0
            ? [.. usable]
            : [.. usable.OrderByDescending(c => preferred.Contains(c.Key)).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)];
        if (all.Length <= max)
            return new Result(all, []);

        IReadOnlyList<string> wanted = PictureMatch.AllWords(
            request.PageName ?? string.Empty, request.PageObjective ?? string.Empty, request.Brief ?? string.Empty);
        ComponentIntelligenceEntry[] ranked =
        [
            .. all.Where(c => preferred.Contains(c.Key) || !c.Readiness.BlocksAutomaticComposition)
                .OrderByDescending(c => preferred.Contains(c.Key))
                .ThenByDescending(c => Score(c, wanted))
                .ThenByDescending(c => c.GenerationReadiness == GenerationReadiness.Ready)
                .ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase)
                .ThenBy(c => c.Key),
        ];

        var chosen = new HashSet<Guid>();
        Dictionary<Guid, ComponentIntelligenceEntry> byKey = ranked.ToDictionary(c => c.Key);
        foreach (ComponentIntelligenceEntry component in ranked.Where(c => preferred.Contains(c.Key))
                     .Concat(ranked.DistinctBy(c => c.Purpose.PurposeId))
                     .Concat(ranked))
        {
            Guid[] needed = [component.Key, .. Layouts(component, byKey, chosen)];
            if (chosen.Union(needed).Count() <= max)
                chosen.UnionWith(needed);
        }

        return new Result([.. ranked.Where(c => chosen.Contains(c.Key))], [.. ranked.Where(c => !chosen.Contains(c.Key))]);
    }

    /// <summary>What the reviewer is told when blocks were left out. Null when none were.</summary>
    public static string? Notice(Result result)
    {
        ArgumentNullException.ThrowIfNull(result);
        const int shown = 10;
        if (result.Omitted.Count == 0)
            return null;
        string names = string.Join(", ", result.Omitted.Take(shown).Select(c => c.Name));
        string more = result.Omitted.Count > shown ? $" and {result.Omitted.Count - shown} more" : string.Empty;
        return $"This page type allows more blocks than fit in one request. AI chose from the {result.Selected.Count} that suit your request best."
            + $" Not considered: {names}{more}. To use one of these, name it in your description and plan again.";
    }

    /// <summary>Without the blocks that a person switched off for AI, and without those that could only go inside one of them.</summary>
    internal static IReadOnlyList<ComponentIntelligenceEntry> Usable(IReadOnlyList<ComponentIntelligenceEntry> components)
    {
        if (components.All(c => c.AiMayUse))
            return components;
        List<ComponentIntelligenceEntry> usable = [.. components.Where(c => c.AiMayUse)];
        int before;
        do
        {
            before = usable.Count;
            HashSet<Guid> keys = [.. usable.Select(c => c.Key)];
            usable.RemoveAll(c => c.Placement.Count > 0 && c.Placement.All(p => p.AllowAtRoot == false
                && p.AcceptedAreas.Where(a => a.Acceptance != AreaAcceptanceKind.Prohibited).ToArray() is { Length: > 0 } areas
                && areas.All(a => !keys.Contains(a.ParentBlockContentTypeKey))));
        }
        while (usable.Count < before);
        return usable;
    }

    private static int Score(ComponentIntelligenceEntry component, IReadOnlyList<string> wanted) =>
        (NameWeight * PictureMatch.Score(wanted, PictureMatch.Words(component.Name, component.Alias, component.Purpose.DisplayName)))
        + PictureMatch.Score(wanted, PictureMatch.AllWords([.. component.Properties.Select(p => p.Name)]));

    /// <summary>A block that is allowed only inside other blocks is of no use without one of them.</summary>
    private static Guid[] Layouts(
        ComponentIntelligenceEntry component,
        Dictionary<Guid, ComponentIntelligenceEntry> available,
        HashSet<Guid> chosen)
    {
        var needed = new List<Guid>();
        ComponentIntelligenceEntry? current = component;
        while (current is not null && current.Placement.Count > 0 && current.Placement.All(p => p.AllowAtRoot == false))
        {
            Guid[] parents =
            [
                .. current.Placement.SelectMany(p => p.AcceptedAreas)
                    .Where(a => a.Acceptance == AreaAcceptanceKind.Allowed && available.ContainsKey(a.ParentBlockContentTypeKey))
                    .Select(a => a.ParentBlockContentTypeKey),
            ];
            if (parents.Length == 0 || parents.Any(p => chosen.Contains(p) || needed.Contains(p) || p == component.Key))
                break;
            needed.Add(parents[0]);
            current = available[parents[0]];
        }

        return [.. needed];
    }
}
