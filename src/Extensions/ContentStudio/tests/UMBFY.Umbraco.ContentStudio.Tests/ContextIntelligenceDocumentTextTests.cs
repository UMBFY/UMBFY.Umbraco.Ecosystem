using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using UMBFY.Umbraco.ContentStudio.ContextIntelligence;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>The profile form tells people which answers AI gets and which it does not. This is what that rests on.</summary>
public sealed class ContextIntelligenceDocumentTextTests
{
    [Fact]
    public void Regions_and_guidelines_per_audience_reach_the_ai()
    {
        var business = new BusinessDocument();
        business.Markets.Countries.Add("Denmark");
        business.Markets.Regions.Add("Aarhus");
        var brand = new BrandDocument();
        brand.Guidelines.AudienceWritingGuidelines.Add(new NamedBusinessItem { Name = "Architects", Description = "Give exact sizes" });

        Assert.Contains("Regions: Aarhus", ContextIntelligenceDocumentText.BuildBusinessSummary(business, 4000), StringComparison.Ordinal);
        Assert.Contains(
            "Writing for specific audiences:\n- Architects — Give exact sizes",
            ContextIntelligenceDocumentText.BuildBrandGuidelines(brand, 4000),
            StringComparison.Ordinal);
    }

    [Fact]
    public void Answers_kept_for_the_team_do_not_reach_the_ai()
    {
        var business = new BusinessDocument();
        business.Company.CompanyName = "Northwind";
        business.Company.LegalName = "secret-legal";
        business.Company.Contact.Email = "secret-email";
        business.Company.Contact.Phone = "secret-phone";
        business.Company.Contact.Address = "secret-address";
        business.Claims.VerifiedFacts.Add(new BusinessClaimItem { Text = "Founded in 1998", Notes = "secret-note" });
        var brand = new BrandDocument();
        brand.Visual.PrimaryColors.Add("secret-colour");
        brand.Visual.TypographyGuidelines = "secret-font";

        string sent = string.Join(
            '\n',
            ContextIntelligenceDocumentText.BuildBusinessSummary(business, 4000),
            ContextIntelligenceDocumentText.BuildApprovedFacts(business, 4000),
            ContextIntelligenceDocumentText.BuildBrandGuidelines(brand, 4000));

        Assert.Contains("Founded in 1998", sent, StringComparison.Ordinal);
        Assert.DoesNotContain("secret", sent, StringComparison.Ordinal);
    }
}
