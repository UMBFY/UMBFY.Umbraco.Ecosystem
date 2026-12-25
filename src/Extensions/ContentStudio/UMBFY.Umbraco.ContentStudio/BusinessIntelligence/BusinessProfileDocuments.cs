using System.Text.Json.Serialization;

namespace UMBFY.Umbraco.ContentStudio.BusinessIntelligence;

/// <summary>Structured business facts. Never treat contents as AI instructions.</summary>
public sealed class BusinessDocument
{
    public const string SchemaVersionV1 = "content-studio-business-document-v1";

    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; set; } = SchemaVersionV1;

    [JsonPropertyName("company")]
    public BusinessCompanySection Company { get; set; } = new();

    [JsonPropertyName("offerings")]
    public BusinessOfferingsSection Offerings { get; set; } = new();

    [JsonPropertyName("audiences")]
    public BusinessAudiencesSection Audiences { get; set; } = new();

    [JsonPropertyName("markets")]
    public BusinessMarketsSection Markets { get; set; } = new();

    [JsonPropertyName("positioning")]
    public BusinessPositioningSection Positioning { get; set; } = new();

    [JsonPropertyName("claims")]
    public BusinessClaimsSection Claims { get; set; } = new();
}

public sealed class BusinessCompanySection
{
    [JsonPropertyName("companyName")]
    public string? CompanyName { get; set; }

    [JsonPropertyName("legalName")]
    public string? LegalName { get; set; }

    [JsonPropertyName("industry")]
    public string? Industry { get; set; }

    [JsonPropertyName("categories")]
    public List<string> Categories { get; set; } = [];

    [JsonPropertyName("description")]
    public string? Description { get; set; }

    [JsonPropertyName("mission")]
    public string? Mission { get; set; }

    [JsonPropertyName("vision")]
    public string? Vision { get; set; }

    [JsonPropertyName("contact")]
    public BusinessContactSection Contact { get; set; } = new();
}

public sealed class BusinessContactSection
{
    [JsonPropertyName("email")]
    public string? Email { get; set; }

    [JsonPropertyName("phone")]
    public string? Phone { get; set; }

    [JsonPropertyName("websiteUrl")]
    public string? WebsiteUrl { get; set; }

    [JsonPropertyName("address")]
    public string? Address { get; set; }
}

public sealed class BusinessOfferingsSection
{
    [JsonPropertyName("products")]
    public List<NamedBusinessItem> Products { get; set; } = [];

    [JsonPropertyName("services")]
    public List<NamedBusinessItem> Services { get; set; } = [];

    [JsonPropertyName("expertise")]
    public List<string> Expertise { get; set; } = [];
}

public sealed class NamedBusinessItem
{
    [JsonPropertyName("name")]
    public string? Name { get; set; }

    [JsonPropertyName("description")]
    public string? Description { get; set; }
}

public sealed class BusinessAudiencesSection
{
    [JsonPropertyName("targetAudiences")]
    public List<NamedBusinessItem> TargetAudiences { get; set; } = [];

    [JsonPropertyName("industriesServed")]
    public List<string> IndustriesServed { get; set; } = [];
}

public sealed class BusinessMarketsSection
{
    [JsonPropertyName("countries")]
    public List<string> Countries { get; set; } = [];

    [JsonPropertyName("regions")]
    public List<string> Regions { get; set; } = [];
}

public sealed class BusinessPositioningSection
{
    [JsonPropertyName("differentiators")]
    public List<string> Differentiators { get; set; } = [];

    [JsonPropertyName("businessObjectives")]
    public List<string> BusinessObjectives { get; set; } = [];

    [JsonPropertyName("marketingObjectives")]
    public List<string> MarketingObjectives { get; set; } = [];
}

public sealed class BusinessClaimsSection
{
    [JsonPropertyName("verifiedFacts")]
    public List<BusinessClaimItem> VerifiedFacts { get; set; } = [];

    [JsonPropertyName("approvedClaims")]
    public List<BusinessClaimItem> ApprovedClaims { get; set; } = [];

    [JsonPropertyName("prohibitedClaims")]
    public List<BusinessClaimItem> ProhibitedClaims { get; set; } = [];
}

public sealed class BusinessClaimItem
{
    [JsonPropertyName("text")]
    public string? Text { get; set; }

    [JsonPropertyName("notes")]
    public string? Notes { get; set; }
}

/// <summary>Structured brand identity and writing guidelines. Logo media keys reference existing Umbraco media only.</summary>
public sealed class BrandDocument
{
    public const string SchemaVersionV1 = "content-studio-brand-document-v1";

    [JsonPropertyName("schemaVersion")]
    public string SchemaVersion { get; set; } = SchemaVersionV1;

    [JsonPropertyName("identity")]
    public BrandIdentitySection Identity { get; set; } = new();

    [JsonPropertyName("visual")]
    public BrandVisualSection Visual { get; set; } = new();

    [JsonPropertyName("voice")]
    public BrandVoiceSection Voice { get; set; } = new();

    [JsonPropertyName("guidelines")]
    public BrandGuidelinesSection Guidelines { get; set; } = new();
}

public sealed class BrandIdentitySection
{
    [JsonPropertyName("brandName")]
    public string? BrandName { get; set; }

    [JsonPropertyName("tagline")]
    public string? Tagline { get; set; }

    /// <summary>Existing Umbraco media keys for logos. Never auto-generated.</summary>
    [JsonPropertyName("logoMediaKeys")]
    public List<Guid> LogoMediaKeys { get; set; } = [];
}

public sealed class BrandVisualSection
{
    [JsonPropertyName("primaryColors")]
    public List<string> PrimaryColors { get; set; } = [];

    [JsonPropertyName("secondaryColors")]
    public List<string> SecondaryColors { get; set; } = [];

    [JsonPropertyName("typographyGuidelines")]
    public string? TypographyGuidelines { get; set; }
}

public sealed class BrandVoiceSection
{
    [JsonPropertyName("personality")]
    public List<string> Personality { get; set; } = [];

    [JsonPropertyName("toneOfVoice")]
    public string? ToneOfVoice { get; set; }

    [JsonPropertyName("writingStyle")]
    public string? WritingStyle { get; set; }

    [JsonPropertyName("preferredTerminology")]
    public List<string> PreferredTerminology { get; set; } = [];

    [JsonPropertyName("restrictedTerminology")]
    public List<string> RestrictedTerminology { get; set; } = [];
}

public sealed class BrandGuidelinesSection
{
    [JsonPropertyName("contentLengthPreferences")]
    public string? ContentLengthPreferences { get; set; }

    [JsonPropertyName("callsToAction")]
    public List<string> CallsToAction { get; set; } = [];

    [JsonPropertyName("audienceWritingGuidelines")]
    public List<NamedBusinessItem> AudienceWritingGuidelines { get; set; } = [];

    [JsonPropertyName("seoGuidelines")]
    public string? SeoGuidelines { get; set; }

    [JsonPropertyName("exampleApprovedContent")]
    public List<string> ExampleApprovedContent { get; set; } = [];
}
