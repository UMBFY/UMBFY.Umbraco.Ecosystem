using System.Text;
using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.AI.Abstractions.Contracts;
using UMBFY.Umbraco.ContentStudio.ComponentIntelligence;

namespace UMBFY.Umbraco.ContentStudio.PagePlanning;

public static class PagePlanPromptTemplates
{
    public const string Version = "page-plan-v1";

    public static string BuildInstructions(PagePlanSubmitRequest request, ScopedComponentIntelligenceCatalogue scoped)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(scoped);

        var sb = new StringBuilder();
        sb.AppendLine("You are Content Studio Page Composer. Return ONLY JSON matching the provided schema.");
        sb.AppendLine("Use only the listed component keys. Never invent aliases, property names, or Block Grid JSON.");
        sb.AppendLine("Prefer root placement unless an area key is listed. Leave optional UUID fields empty when unused.");
        sb.AppendLine($"Intent: {request.IntentKind}.");
        if (!string.IsNullOrWhiteSpace(request.PageObjective))
            sb.AppendLine($"Objective: {request.PageObjective.Trim()}");
        if (!string.IsNullOrWhiteSpace(request.TargetAudience))
            sb.AppendLine($"Audience: {request.TargetAudience.Trim()}");
        sb.AppendLine($"Available components ({scoped.AllowedComponents.Count}):");
        foreach (ComponentIntelligenceEntry component in scoped.AllowedComponents.Take(40))
        {
            sb.Append("- ")
                .Append(component.Key.ToString("D"))
                .Append(" | ")
                .Append(component.Name)
                .Append(" (")
                .Append(component.Alias)
                .Append(") readiness=")
                .Append(component.GenerationReadiness)
                .AppendLine();
        }

        return sb.ToString();
    }

    public static IReadOnlyList<AiUntrustedSegment> BuildUntrustedSegments(
        PagePlanSubmitRequest request,
        ScopedComponentIntelligenceCatalogue scoped)
    {
        var segments = new List<AiUntrustedSegment>();
        if (!string.IsNullOrWhiteSpace(request.Brief))
            segments.Add(new AiUntrustedSegment("editorial-brief", request.Brief.Trim()));
        if (!string.IsNullOrWhiteSpace(request.PageName))
            segments.Add(new AiUntrustedSegment("page-name", request.PageName.Trim()));

        var allowed = scoped.AllowedComponents.Select(c => new
        {
            key = c.Key.ToString("D"),
            name = c.Name,
            alias = c.Alias,
            readiness = c.GenerationReadiness,
        });
        segments.Add(new AiUntrustedSegment(
            "allowed-components",
            JsonSerializer.Serialize(allowed)));

        DocumentCompositionProperty? composition = scoped.CompositionProperties.FirstOrDefault();
        if (composition is not null)
        {
            segments.Add(new AiUntrustedSegment(
                "composition-property",
                JsonSerializer.Serialize(new
                {
                    propertyTypeKey = composition.PropertyTypeKey.ToString("D"),
                    dataTypeKey = composition.DataTypeKey.ToString("D"),
                    propertyAlias = composition.PropertyAlias,
                })));
        }

        return segments;
    }
}
