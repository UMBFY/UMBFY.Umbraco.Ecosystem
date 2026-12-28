namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>Why a host has the features it has.</summary>
public enum UmbfyLicenceMode
{
    /// <summary>No licence covers the host: only the Basics.</summary>
    Free = 0,

    /// <summary>The licensed production domain.</summary>
    Production = 1,

    /// <summary>A staging, UAT or test host of the licensed domain.</summary>
    NonProduction = 2,

    /// <summary>The licence has expired and is in its grace period.</summary>
    Grace = 3,

    /// <summary>A local development host: every feature, no licence needed.</summary>
    Development = 4,
}

/// <summary>The features available on one host (or, in the backoffice, across this install's licences).</summary>
public sealed record UmbfyEntitlements(
    UmbfyLicenceMode Mode,
    IReadOnlySet<string> Features,
    string? Plan = null,
    string? Customer = null,
    string? LicenceId = null,
    DateTimeOffset? ExpiresUtc = null,
    bool FromSubscription = false)
{
    public static UmbfyEntitlements Free { get; } = new(UmbfyLicenceMode.Free, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    public static UmbfyEntitlements Development { get; } = new(UmbfyLicenceMode.Development, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>True when the feature is on: development hosts have everything; Basics are always on.</summary>
    public bool Has(string featureKey) =>
        Mode == UmbfyLicenceMode.Development ||
        UmbfyFeatureCatalog.CoreKeys.Contains(featureKey) ||
        Features.Contains(featureKey);

    /// <summary>True when a block of this element type may be shown (blocks outside the catalogue are never licensed).</summary>
    public bool AllowsElement(string elementAlias) =>
        UmbfyFeatureCatalog.ForElement(elementAlias) is not { } feature || Has(feature.Key);

    /// <summary>False for pages of a module the plan does not include (article pages without Blog &amp; articles).</summary>
    public bool ShowsPage(string contentTypeAlias) =>
        !string.Equals(contentTypeAlias, SiteBuilder.SiteBuilderAliases.ArticleDocumentType, StringComparison.Ordinal) ||
        Has(UmbfyFeatureCatalog.BlogKey);

    /// <summary>Keys of the catalogue features that are off.</summary>
    public IReadOnlyList<string> Locked() => UmbfyFeatureCatalog.All.Where(f => !Has(f.Key)).Select(f => f.Key).ToArray();
}

/// <summary>The features of the current request's host (resolved once per request).</summary>
public interface IUmbfyRequestEntitlements
{
    UmbfyEntitlements Current { get; }
}

public sealed class UmbfyRequestEntitlements : IUmbfyRequestEntitlements
{
    private readonly Microsoft.AspNetCore.Http.IHttpContextAccessor _http;
    private readonly IUmbfyLicensing _licensing;
    private UmbfyEntitlements? _current;

    public UmbfyRequestEntitlements(Microsoft.AspNetCore.Http.IHttpContextAccessor http, IUmbfyLicensing licensing)
    {
        _http = http;
        _licensing = licensing;
    }

    // No request (background work, tests): no host to licence, so nothing is held back.
    public UmbfyEntitlements Current => _current ??= _http.HttpContext is { } context
        ? _licensing.ForHost(context.Request.Host.Host)
        : UmbfyEntitlements.Development;
}
