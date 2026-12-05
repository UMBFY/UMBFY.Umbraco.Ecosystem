using System.Text.Json;
using UMBFY.Umbraco.ContentStudio.BusinessDiscovery;
using Xunit;

namespace UMBFY.Umbraco.ContentStudio.Tests;

public sealed class BusinessDiscoveryOutputValidatorTests
{
    private static readonly Guid SourceId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    private static readonly Guid ItemId = Guid.Parse("22222222-2222-2222-2222-222222222222");

    [Fact]
    public void Validate_AcceptsSourceSupportedSuggestion_WithAuthorizedEvidence()
    {
        IReadOnlySet<string> paths = BusinessDiscoveryFieldCatalog.FieldPathsForScopes([BusinessDiscoveryScopes.Company]);
        string json = JsonSerializer.Serialize(new
        {
            suggestions = new[]
            {
                new
                {
                    fieldPath = "business.company.companyName",
                    operationType = "set",
                    proposedValue = "Acme",
                    evidenceClass = BusinessDiscoveryEvidenceClass.SourceSupported,
                    reason = "Listed on the about page.",
                    knowledgeSourceIds = new[] { SourceId.ToString("D") },
                    knowledgeItemIds = new[] { ItemId.ToString("D") },
                },
            },
        });

        BusinessDiscoveryValidationResult result = BusinessDiscoveryOutputValidator.Validate(
            json,
            paths,
            new HashSet<Guid> { SourceId },
            new HashSet<Guid> { ItemId },
            missingInformationScopeRequested: false);

        Assert.True(result.Accepted);
        Assert.Single(result.Suggestions!);
    }

    [Fact]
    public void Validate_RejectsDuplicateFieldPaths()
    {
        IReadOnlySet<string> paths = BusinessDiscoveryFieldCatalog.FieldPathsForScopes([BusinessDiscoveryScopes.Company]);
        string json = """
                      {
                        "suggestions": [
                          {
                            "fieldPath": "business.company.companyName",
                            "operationType": "set",
                            "proposedValue": "A",
                            "evidenceClass": "Inferred",
                            "reason": "guess",
                            "knowledgeSourceIds": [],
                            "knowledgeItemIds": []
                          },
                          {
                            "fieldPath": "business.company.companyName",
                            "operationType": "set",
                            "proposedValue": "B",
                            "evidenceClass": "Inferred",
                            "reason": "guess",
                            "knowledgeSourceIds": [],
                            "knowledgeItemIds": []
                          }
                        ]
                      }
                      """;

        BusinessDiscoveryValidationResult result = BusinessDiscoveryOutputValidator.Validate(
            json,
            paths,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            missingInformationScopeRequested: true);

        Assert.False(result.Accepted);
        Assert.Contains("Duplicate", result.FailureReason!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Validate_RejectsConfidencePercentages()
    {
        IReadOnlySet<string> paths = BusinessDiscoveryFieldCatalog.FieldPathsForScopes([BusinessDiscoveryScopes.Company]);
        string json = """
                      {
                        "suggestions": [
                          {
                            "fieldPath": "business.company.companyName",
                            "operationType": "set",
                            "proposedValue": "Acme",
                            "evidenceClass": "Inferred",
                            "reason": "95% confidence this is accurate",
                            "knowledgeSourceIds": [],
                            "knowledgeItemIds": []
                          }
                        ]
                      }
                      """;

        BusinessDiscoveryValidationResult result = BusinessDiscoveryOutputValidator.Validate(
            json,
            paths,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            missingInformationScopeRequested: true);

        Assert.False(result.Accepted);
    }

    [Fact]
    public void Validate_AllowsMissingInformation_WithEmptyValue_InMissingScope()
    {
        IReadOnlySet<string> paths = BusinessDiscoveryFieldCatalog.FieldPathsForScopes(
            [BusinessDiscoveryScopes.MissingInformation]);
        string json = """
                      {
                        "suggestions": [
                          {
                            "fieldPath": "business.company.companyName",
                            "operationType": "clear-missing",
                            "proposedValue": "",
                            "evidenceClass": "MissingInformation",
                            "reason": "No company name found in evidence.",
                            "knowledgeSourceIds": [],
                            "knowledgeItemIds": []
                          }
                        ]
                      }
                      """;

        BusinessDiscoveryValidationResult result = BusinessDiscoveryOutputValidator.Validate(
            json,
            paths,
            new HashSet<Guid>(),
            new HashSet<Guid>(),
            missingInformationScopeRequested: true);

        Assert.True(result.Accepted);
    }
}