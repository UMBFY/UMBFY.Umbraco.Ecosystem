namespace UMBFY.Umbraco.ContentStudio.BusinessDiscovery;

public sealed record BusinessDiscoveryFieldDefinition(
    string FieldPath,
    string DocumentKind,
    string OperationType,
    bool AllowsAppend);

public static class BusinessDiscoveryFieldCatalog
{
    private static readonly IReadOnlyList<BusinessDiscoveryFieldDefinition> Fields =
    [
        Def("business.company.companyName", Business, Set),
        Def("business.company.legalName", Business, Set),
        Def("business.company.industry", Business, Set),
        Def("business.company.categories", Business, Append, append: true),
        Def("business.company.description", Business, Set),
        Def("business.company.mission", Business, Set),
        Def("business.company.vision", Business, Set),
        Def("business.offerings.products", Business, Append, append: true),
        Def("business.offerings.services", Business, Append, append: true),
        Def("business.offerings.expertise", Business, Append, append: true),
        Def("business.audiences.targetAudiences", Business, Append, append: true),
        Def("business.audiences.industriesServed", Business, Append, append: true),
        Def("business.markets.countries", Business, Append, append: true),
        Def("business.markets.regions", Business, Append, append: true),
        Def("business.positioning.differentiators", Business, Append, append: true),
        Def("business.positioning.businessObjectives", Business, Append, append: true),
        Def("business.positioning.marketingObjectives", Business, Append, append: true),
        Def("business.company.contact.email", Business, Set),
        Def("business.company.contact.phone", Business, Set),
        Def("business.company.contact.websiteUrl", Business, Set),
        Def("business.company.contact.address", Business, Set),
        Def("business.claims.verifiedFacts", Business, Append, append: true),
        Def("business.claims.approvedClaims", Business, Append, append: true),
        Def("business.claims.prohibitedClaims", Business, Append, append: true),
        Def("brand.identity.brandName", Brand, Set),
        Def("brand.identity.tagline", Brand, Set),
        Def("brand.voice.personality", Brand, Append, append: true),
        Def("brand.voice.toneOfVoice", Brand, Set),
        Def("brand.voice.writingStyle", Brand, Set),
        Def("brand.voice.preferredTerminology", Brand, Append, append: true),
        Def("brand.voice.restrictedTerminology", Brand, Append, append: true),
        Def("brand.guidelines.seoGuidelines", Brand, Set),
        Def("brand.guidelines.contentLengthPreferences", Brand, Set),
        Def("brand.guidelines.callsToAction", Brand, Append, append: true),
        Def("brand.guidelines.exampleApprovedContent", Brand, Append, append: true),
    ];

    private static readonly Dictionary<string, BusinessDiscoveryFieldDefinition> ByPath =
        Fields.ToDictionary(f => f.FieldPath, StringComparer.Ordinal);

    private static readonly Dictionary<string, HashSet<string>> ScopePaths = BuildScopeMap();

    public static bool TryGet(string fieldPath, out BusinessDiscoveryFieldDefinition definition) =>
        ByPath.TryGetValue(fieldPath, out definition!);

    public static IReadOnlySet<string> FieldPathsForScopes(IEnumerable<string> scopes)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (string scope in scopes)
        {
            if (!BusinessDiscoveryScopes.IsKnown(scope))
                continue;
            if (ScopePaths.TryGetValue(scope, out HashSet<string>? paths))
            {
                foreach (string path in paths)
                    result.Add(path);
            }
        }

        return result;
    }

    private static Dictionary<string, HashSet<string>> BuildScopeMap()
    {
        var map = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        void Add(string scope, params string[] paths)
        {
            if (!map.TryGetValue(scope, out HashSet<string>? set))
            {
                set = new HashSet<string>(StringComparer.Ordinal);
                map[scope] = set;
            }

            foreach (string path in paths)
                set.Add(path);
        }

        Add(BusinessDiscoveryScopes.Company,
            "business.company.companyName",
            "business.company.legalName",
            "business.company.industry",
            "business.company.categories",
            "business.company.description",
            "business.company.mission",
            "business.company.vision");
        Add(BusinessDiscoveryScopes.ProductsServices, "business.offerings.products", "business.offerings.services");
        Add(BusinessDiscoveryScopes.Expertise, "business.offerings.expertise");
        Add(BusinessDiscoveryScopes.Audiences, "business.audiences.targetAudiences");
        Add(BusinessDiscoveryScopes.IndustriesMarkets,
            "business.audiences.industriesServed",
            "business.markets.countries",
            "business.markets.regions");
        Add(BusinessDiscoveryScopes.Positioning, "business.positioning.differentiators");
        Add(BusinessDiscoveryScopes.Objectives,
            "business.positioning.businessObjectives",
            "business.positioning.marketingObjectives");
        Add(BusinessDiscoveryScopes.Contact,
            "business.company.contact.email",
            "business.company.contact.phone",
            "business.company.contact.websiteUrl",
            "business.company.contact.address");
        Add(BusinessDiscoveryScopes.ApprovedClaimsReview,
            "business.claims.verifiedFacts",
            "business.claims.approvedClaims",
            "business.claims.prohibitedClaims");
        Add(BusinessDiscoveryScopes.BrandIdentity, "brand.identity.brandName", "brand.identity.tagline");
        Add(BusinessDiscoveryScopes.BrandVoice,
            "brand.voice.personality",
            "brand.voice.toneOfVoice",
            "brand.voice.writingStyle",
            "brand.voice.preferredTerminology",
            "brand.voice.restrictedTerminology");
        Add(BusinessDiscoveryScopes.SeoContext, "brand.guidelines.seoGuidelines");
        Add(BusinessDiscoveryScopes.MissingInformation, Fields.Select(f => f.FieldPath).ToArray());

        return map;
    }

    private const string Business = BusinessDiscoveryDocumentKinds.Business;
    private const string Brand = BusinessDiscoveryDocumentKinds.Brand;
    private const string Set = BusinessDiscoveryOperationTypes.Set;
    private const string Append = BusinessDiscoveryOperationTypes.Append;

    private static BusinessDiscoveryFieldDefinition Def(
        string path,
        string kind,
        string op,
        bool append = false) =>
        new(path, kind, op, append);
}