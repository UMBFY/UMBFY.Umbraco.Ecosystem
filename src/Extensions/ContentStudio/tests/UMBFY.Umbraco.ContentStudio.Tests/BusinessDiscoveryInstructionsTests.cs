using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using UMBFY.Umbraco.ContentStudio.BusinessIntelligence;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

/// <summary>AI can only fill in a profile when it is told which fields there are and what belongs in them.</summary>
public sealed class BusinessDiscoveryInstructionsTests
{
    private static readonly IReadOnlySet<string> Everything =
        BusinessDiscoveryFieldCatalog.FieldPathsForScopes([BusinessDiscoveryScopes.MissingInformation]);

    [Fact]
    public void Every_field_is_explained_and_none_is_explained_that_does_not_exist() =>
        Assert.Equal(
            Everything.Order(StringComparer.Ordinal),
            BusinessDiscoveryPromptTemplates.Fields.Keys.Order(StringComparer.Ordinal));

    [Fact]
    public void Only_the_asked_fields_are_named()
    {
        string instructions = BusinessDiscoveryPromptTemplates.BuildInstructions(
            BusinessDiscoveryFieldCatalog.FieldPathsForScopes([BusinessDiscoveryScopes.ProductsServices]), "da-DK", reportMissing: false);

        Assert.Contains("- business.offerings.products (append): things the company sells", instructions, StringComparison.Ordinal);
        Assert.DoesNotContain("brand.voice", instructions, StringComparison.Ordinal);
        Assert.Contains("language da-DK", instructions, StringComparison.Ordinal);
        Assert.Contains("Leave a field out", instructions, StringComparison.Ordinal);
    }

    [Fact]
    public void Missing_answers_are_only_reported_when_asked()
    {
        string instructions = BusinessDiscoveryPromptTemplates.BuildInstructions(Everything, null, reportMissing: true);

        Assert.Contains("evidenceClass MissingInformation", instructions, StringComparison.Ordinal);
        Assert.Contains("language the website is written in", instructions, StringComparison.Ordinal);
    }

    [Fact]
    public void One_unusable_suggestion_does_not_cost_the_others()
    {
        BusinessDiscoveryValidationResult result = Validate(
            ("business.company.industry", "Bakery"), ("made.up", "x"), ("business.company.mission", "A"), ("business.company.mission", "B"),
            ("business.company.mission", "C"));

        Assert.True(result.Accepted);
        Assert.Equal("business.company.industry", Assert.Single(result.Suggestions!).FieldPath);
    }

    [Fact]
    public void A_list_that_comes_line_by_line_is_put_together()
    {
        BusinessDiscoveryValidationResult result = Validate(
            ("business.offerings.products", "Bread"), ("business.offerings.products", "Cakes"), ("business.offerings.products", "Bread"));

        BusinessDiscoveryValidatedSuggestion products = Assert.Single(result.Suggestions!);
        Assert.Equal("Bread\nCakes", products.ProposedValue);
        Assert.Equal(BusinessDiscoveryOperationTypes.Append, products.OperationType);
        Assert.Equal(BusinessDiscoveryValidationStatus.NeedsReview, products.ValidationStatus);
    }

    [Fact]
    public void An_answer_with_only_unusable_suggestions_is_refused() =>
        Assert.False(Validate(("made.up", "x")).Accepted);

    [Theory]
    [InlineData("business.company.industry", "set", "Bakery", "")]
    [InlineData("business.company.industry", "set", "Café", "Café")]
    [InlineData("business.offerings.services", "append", "Catering\n{\"name\":\"Courses\"}", "{\"name\":\"Courses\"}")]
    [InlineData("business.offerings.services", "append", "Catering", "")]
    public void Only_what_the_profile_does_not_say_yet_is_suggested(string path, string operation, string proposed, string expected)
    {
        var business = new BusinessDocument();
        business.Company.Industry = "Bakery";
        business.Offerings.Services.Add(new NamedBusinessItem { Name = "Catering" });

        Assert.Equal(expected, BusinessDiscoveryFieldPathApplier.WhatIsNew(business, new BrandDocument(), path, operation, proposed));
    }

    private static BusinessDiscoveryValidationResult Validate(params (string Path, string Value)[] suggestions) =>
        BusinessDiscoveryOutputValidator.Validate(
            JsonSerializer.Serialize(new
            {
                suggestions = suggestions.Select(s => new
                {
                    fieldPath = s.Path,
                    operationType = "set",
                    proposedValue = s.Value,
                    evidenceClass = BusinessDiscoveryEvidenceClass.Inferred,
                    reason = "From the text.",
                    knowledgeSourceIds = Array.Empty<string>(),
                    knowledgeItemIds = Array.Empty<string>(),
                }),
            }),
            Everything,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            new Dictionary<Guid, Guid>(),
            missingInformationScopeRequested: false);
}
