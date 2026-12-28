using System.Text.Json;
using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

public static class BusinessProfileDocumentSerializer
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false,
    };

    public static string SerializeBusiness(BusinessDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.SchemaVersion = BusinessDocument.SchemaVersionV1;
        return JsonSerializer.Serialize(document, Options);
    }

    public static string SerializeBrand(BrandDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        document.SchemaVersion = BrandDocument.SchemaVersionV1;
        return JsonSerializer.Serialize(document, Options);
    }

    public static BusinessDocument DeserializeBusiness(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new BusinessDocument();

        BusinessDocument? document = JsonSerializer.Deserialize<BusinessDocument>(json, Options);
        if (document is null)
            return new BusinessDocument();

        if (!string.IsNullOrWhiteSpace(document.SchemaVersion)
            && !string.Equals(document.SchemaVersion, BusinessDocument.SchemaVersionV1, StringComparison.Ordinal))
        {
            throw new BusinessProfileValidationException(
                $"Unsupported business document schemaVersion '{document.SchemaVersion}'.");
        }

        document.SchemaVersion = BusinessDocument.SchemaVersionV1;
        document.Company ??= new BusinessCompanySection();
        document.Company.Contact ??= new BusinessContactSection();
        document.Company.Categories ??= [];
        document.Offerings ??= new BusinessOfferingsSection();
        document.Offerings.Products ??= [];
        document.Offerings.Services ??= [];
        document.Offerings.Expertise ??= [];
        document.Audiences ??= new BusinessAudiencesSection();
        document.Audiences.TargetAudiences ??= [];
        document.Audiences.IndustriesServed ??= [];
        document.Markets ??= new BusinessMarketsSection();
        document.Markets.Countries ??= [];
        document.Markets.Regions ??= [];
        document.Positioning ??= new BusinessPositioningSection();
        document.Positioning.Differentiators ??= [];
        document.Positioning.BusinessObjectives ??= [];
        document.Positioning.MarketingObjectives ??= [];
        document.Claims ??= new BusinessClaimsSection();
        document.Claims.VerifiedFacts ??= [];
        document.Claims.ApprovedClaims ??= [];
        document.Claims.ProhibitedClaims ??= [];
        return document;
    }

    public static BrandDocument DeserializeBrand(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new BrandDocument();

        BrandDocument? document = JsonSerializer.Deserialize<BrandDocument>(json, Options);
        if (document is null)
            return new BrandDocument();

        if (!string.IsNullOrWhiteSpace(document.SchemaVersion)
            && !string.Equals(document.SchemaVersion, BrandDocument.SchemaVersionV1, StringComparison.Ordinal))
        {
            throw new BusinessProfileValidationException(
                $"Unsupported brand document schemaVersion '{document.SchemaVersion}'.");
        }

        document.SchemaVersion = BrandDocument.SchemaVersionV1;
        document.Identity ??= new BrandIdentitySection();
        document.Identity.LogoMediaKeys ??= [];
        document.Visual ??= new BrandVisualSection();
        document.Visual.PrimaryColors ??= [];
        document.Visual.SecondaryColors ??= [];
        document.Voice ??= new BrandVoiceSection();
        document.Voice.Personality ??= [];
        document.Voice.PreferredTerminology ??= [];
        document.Voice.RestrictedTerminology ??= [];
        document.Guidelines ??= new BrandGuidelinesSection();
        document.Guidelines.CallsToAction ??= [];
        document.Guidelines.AudienceWritingGuidelines ??= [];
        document.Guidelines.ExampleApprovedContent ??= [];
        return document;
    }

    public static BusinessDocument? DeserializeOptionalBusiness(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : DeserializeBusiness(json);

    public static BrandDocument? DeserializeOptionalBrand(string? json) =>
        string.IsNullOrWhiteSpace(json) ? null : DeserializeBrand(json);
}
