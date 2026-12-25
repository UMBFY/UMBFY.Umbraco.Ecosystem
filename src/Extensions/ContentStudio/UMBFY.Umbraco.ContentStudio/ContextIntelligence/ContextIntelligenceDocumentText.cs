using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.Generation;
using UMBFY.Umbraco.ContentStudio.Health.Models;

namespace UMBFY.Umbraco.ContentStudio.ContextIntelligence;

/// <summary>Serializes effective business/brand documents into plain text for untrusted segments.</summary>
public static class ContextIntelligenceDocumentText
{
    public static string BuildApprovedFacts(BusinessDocument business, int maxChars)
    {
        var lines = new List<string>();
        foreach (BusinessClaimItem fact in business.Claims.VerifiedFacts)
        {
            if (string.IsNullOrWhiteSpace(fact.Text))
                continue;
            lines.Add($"- {fact.Text.Trim()}");
        }

        foreach (BusinessClaimItem claim in business.Claims.ApprovedClaims)
        {
            if (string.IsNullOrWhiteSpace(claim.Text))
                continue;
            lines.Add($"- {claim.Text.Trim()}");
        }

        if (business.Claims.ProhibitedClaims.Count > 0)
        {
            lines.Add("Do not use these prohibited claims:");
            foreach (BusinessClaimItem prohibited in business.Claims.ProhibitedClaims)
            {
                if (string.IsNullOrWhiteSpace(prohibited.Text))
                    continue;
                lines.Add($"- {prohibited.Text.Trim()}");
            }
        }

        return Truncate(string.Join('\n', lines), maxChars);
    }

    public static string BuildBusinessSummary(BusinessDocument business, int maxChars)
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(business.Company.CompanyName))
            lines.Add($"Company: {business.Company.CompanyName}");
        if (!string.IsNullOrWhiteSpace(business.Company.Description))
            lines.Add($"Description: {business.Company.Description}");
        if (!string.IsNullOrWhiteSpace(business.Company.Industry))
            lines.Add($"Industry: {business.Company.Industry}");
        if (business.Company.Categories.Count > 0)
            lines.Add($"Categories: {string.Join(", ", business.Company.Categories)}");
        if (!string.IsNullOrWhiteSpace(business.Company.Mission))
            lines.Add($"Mission: {business.Company.Mission}");
        if (!string.IsNullOrWhiteSpace(business.Company.Vision))
            lines.Add($"Vision: {business.Company.Vision}");

        AppendNamedItems(lines, "Products", business.Offerings.Products);
        AppendNamedItems(lines, "Services", business.Offerings.Services);
        if (business.Offerings.Expertise.Count > 0)
            lines.Add($"Expertise: {string.Join(", ", business.Offerings.Expertise)}");
        AppendNamedItems(lines, "Audiences", business.Audiences.TargetAudiences);
        if (business.Audiences.IndustriesServed.Count > 0)
            lines.Add($"Industries served: {string.Join(", ", business.Audiences.IndustriesServed)}");
        if (business.Markets.Countries.Count > 0)
            lines.Add($"Markets: {string.Join(", ", business.Markets.Countries)}");
        if (business.Markets.Regions.Count > 0)
            lines.Add($"Regions: {string.Join(", ", business.Markets.Regions)}");
        if (business.Positioning.Differentiators.Count > 0)
            lines.Add($"Differentiators: {string.Join(", ", business.Positioning.Differentiators)}");
        if (business.Positioning.BusinessObjectives.Count > 0)
            lines.Add($"Business objectives: {string.Join(", ", business.Positioning.BusinessObjectives)}");
        if (business.Positioning.MarketingObjectives.Count > 0)
            lines.Add($"Marketing objectives: {string.Join(", ", business.Positioning.MarketingObjectives)}");

        return Truncate(string.Join('\n', lines), maxChars);
    }

    public static string BuildBrandGuidelines(BrandDocument brand, int maxChars)
    {
        var lines = new List<string>();
        if (!string.IsNullOrWhiteSpace(brand.Identity.BrandName))
            lines.Add($"Brand: {brand.Identity.BrandName}");
        if (!string.IsNullOrWhiteSpace(brand.Identity.Tagline))
            lines.Add($"Tagline: {brand.Identity.Tagline}");
        if (brand.Voice.Personality.Count > 0)
            lines.Add($"Personality: {string.Join(", ", brand.Voice.Personality)}");
        if (!string.IsNullOrWhiteSpace(brand.Voice.ToneOfVoice))
            lines.Add($"Tone: {brand.Voice.ToneOfVoice}");
        if (!string.IsNullOrWhiteSpace(brand.Voice.WritingStyle))
            lines.Add($"Writing style: {brand.Voice.WritingStyle}");
        if (brand.Voice.PreferredTerminology.Count > 0)
            lines.Add($"Preferred terms: {string.Join(", ", brand.Voice.PreferredTerminology)}");
        if (brand.Voice.RestrictedTerminology.Count > 0)
            lines.Add($"Avoid terms: {string.Join(", ", brand.Voice.RestrictedTerminology)}");
        if (!string.IsNullOrWhiteSpace(brand.Guidelines.ContentLengthPreferences))
            lines.Add($"Length: {brand.Guidelines.ContentLengthPreferences}");
        if (brand.Guidelines.CallsToAction.Count > 0)
            lines.Add($"CTA guidance: {string.Join(", ", brand.Guidelines.CallsToAction)}");
        if (!string.IsNullOrWhiteSpace(brand.Guidelines.SeoGuidelines))
            lines.Add($"SEO: {brand.Guidelines.SeoGuidelines}");
        AppendNamedItems(lines, "Writing for specific audiences", brand.Guidelines.AudienceWritingGuidelines);
        if (brand.Guidelines.ExampleApprovedContent.Count > 0)
        {
            lines.Add("Example approved content:");
            foreach (string example in brand.Guidelines.ExampleApprovedContent.Take(3))
            {
                if (!string.IsNullOrWhiteSpace(example))
                    lines.Add($"- {example.Trim()}");
            }
        }

        return Truncate(string.Join('\n', lines), maxChars);
    }

    public static IReadOnlyList<string> RelevantRolesForObjective(string objective) =>
        objective switch
        {
            GenerationObjectives.ImproveSeoTitle => [SemanticRole.SeoTitle],
            GenerationObjectives.ImproveSeoDescription => [SemanticRole.SeoDescription],
            GenerationObjectives.ImproveHeadings => [SemanticRole.PageHeading],
            GenerationObjectives.GenerateCta => [SemanticRole.MainContent, SemanticRole.PageHeading],
            GenerationObjectives.RewriteBrandVoice => GenerationSupportedRoles.TextRoles,
            _ => GenerationSupportedRoles.TextRoles,
        };

    private static void AppendNamedItems(List<string> lines, string label, IReadOnlyList<NamedBusinessItem> items)
    {
        if (items.Count == 0)
            return;
        lines.Add($"{label}:");
        foreach (NamedBusinessItem item in items.Take(12))
        {
            if (string.IsNullOrWhiteSpace(item.Name))
                continue;
            string desc = string.IsNullOrWhiteSpace(item.Description) ? string.Empty : $" — {item.Description}";
            lines.Add($"- {item.Name}{desc}");
        }
    }

    private static string Truncate(string value, int max) =>
        value.Length <= max ? value : value[..max];
}