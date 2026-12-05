namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public static class BusinessDiscoveryScopes
{
    public const string Company = "company";
    public const string ProductsServices = "products-services";
    public const string Expertise = "expertise";
    public const string Audiences = "audiences";
    public const string IndustriesMarkets = "industries-markets";
    public const string Positioning = "positioning";
    public const string Objectives = "objectives";
    public const string BrandIdentity = "brand-identity";
    public const string BrandVoice = "brand-voice";
    public const string SeoContext = "seo-context";
    public const string Contact = "contact";
    public const string ApprovedClaimsReview = "approved-claims-review";
    public const string MissingInformation = "missing-information";

    public static readonly IReadOnlyList<string> All =
    [
        Company,
        ProductsServices,
        Expertise,
        Audiences,
        IndustriesMarkets,
        Positioning,
        Objectives,
        BrandIdentity,
        BrandVoice,
        SeoContext,
        Contact,
        ApprovedClaimsReview,
        MissingInformation,
    ];

    private static readonly HashSet<string> Known = new(All, StringComparer.Ordinal);

    public static bool IsKnown(string? scope) =>
        !string.IsNullOrWhiteSpace(scope) && Known.Contains(scope.Trim());
}