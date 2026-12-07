using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Umbraco.Cms.Core.Services;

namespace UMBFY.Umbraco.StarterKit.Licensing;

/// <summary>A plan (package) you sell: a name and the features it includes.</summary>
public sealed record UmbfyPlan(string Id, string Name, string? Description, IReadOnlyList<string> Features, DateTimeOffset UpdatedUtc);

/// <summary>A licence issued from this install (the key is kept so it can be copied again).</summary>
public sealed record UmbfyIssuedLicence(
    string LicenceId,
    string? Customer,
    string Plan,
    IReadOnlyList<string> Features,
    IReadOnlyList<string> Domains,
    IReadOnlyList<string> NonProductionHosts,
    DateTimeOffset IssuedUtc,
    DateTimeOffset ExpiresUtc,
    string Key,
    string? IssuedBy);

/// <summary>What the issuer asks for.</summary>
public sealed record UmbfyIssueRequest(
    string PlanId,
    string? Customer,
    IReadOnlyList<string> Domains,
    IReadOnlyList<string>? NonProductionHosts,
    DateTimeOffset ExpiresUtc);

/// <summary>
/// 0.99: the UMBFY side of licensing. Only on an install where <c>UMBFY:StarterKit:Licensing:Issuer</c> holds the
/// private signing key: plans (which features a package includes) and the licences issued from them. Plans and the
/// issue log live in Umbraco's key-value store; the private key never leaves configuration.
/// </summary>
public interface IUmbfyLicenceIssuer
{
    /// <summary>True when a usable private key is configured.</summary>
    bool IsConfigured { get; }

    /// <summary>Why issuing is not available (no key, unreadable key, or a key the package does not trust).</summary>
    string? Problem { get; }

    IReadOnlyList<UmbfyPlan> Plans();

    UmbfyPlan SavePlan(string? id, string name, string? description, IEnumerable<string> features);

    bool DeletePlan(string id);

    IReadOnlyList<UmbfyIssuedLicence> Issued();

    UmbfyIssuedLicence Issue(UmbfyIssueRequest request, string? actor);
}

public sealed class UmbfyLicenceIssuer : IUmbfyLicenceIssuer
{
    internal const string PlansKey = "Umbfy.StarterKit.Licensing.Plans";
    internal const string IssuedKey = "Umbfy.StarterKit.Licensing.Issued";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IKeyValueService _store;
    private readonly TimeProvider _time;
    private readonly ILogger<UmbfyLicenceIssuer> _logger;
    private readonly UmbfyLicenceSigner? _signer;
    private readonly Lock _gate = new();

    public UmbfyLicenceIssuer(IKeyValueService store, IOptions<StarterKitOptions> options, TimeProvider time, ILogger<UmbfyLicenceIssuer> logger)
    {
        _store = store;
        _time = time;
        _logger = logger;
        (_signer, Problem) = CreateSigner(options.Value.Licensing.Issuer, UmbfyLicenceReader.EmbeddedKeys().Select(k => k.KeyId));
    }

    public bool IsConfigured => _signer is not null;

    public string? Problem { get; }

    public IReadOnlyList<UmbfyPlan> Plans() => Read<UmbfyPlan>(PlansKey).OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase).ToArray();

    public UmbfyPlan SavePlan(string? id, string name, string? description, IEnumerable<string> features)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("A plan needs a name.", nameof(name));
        }

        lock (_gate)
        {
            List<UmbfyPlan> plans = Read<UmbfyPlan>(PlansKey);
            string planId = string.IsNullOrWhiteSpace(id) ? UniqueId(name, plans) : id.Trim();
            UmbfyPlan plan = new(
                planId,
                name.Trim(),
                string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
                UmbfyFeatureCatalog.Normalize(features).Where(k => !UmbfyFeatureCatalog.CoreKeys.Contains(k)).ToArray(),
                _time.GetUtcNow());
            plans.RemoveAll(p => p.Id == planId);
            plans.Add(plan);
            Write(PlansKey, plans);
            return plan;
        }
    }

    public bool DeletePlan(string id)
    {
        lock (_gate)
        {
            List<UmbfyPlan> plans = Read<UmbfyPlan>(PlansKey);
            if (plans.RemoveAll(p => p.Id == id) == 0)
            {
                return false;
            }

            Write(PlansKey, plans);
            return true;
        }
    }

    public IReadOnlyList<UmbfyIssuedLicence> Issued() => Read<UmbfyIssuedLicence>(IssuedKey).OrderByDescending(i => i.IssuedUtc).ToArray();

    public UmbfyIssuedLicence Issue(UmbfyIssueRequest request, string? actor)
    {
        if (_signer is null)
        {
            throw new InvalidOperationException(Problem ?? "Issuing licences is not configured on this install.");
        }

        UmbfyPlan plan = Plans().FirstOrDefault(p => p.Id == request.PlanId)
                         ?? throw new ArgumentException("Choose a plan.", nameof(request));
        string[] domains = request.Domains.Select(UmbfyLicenceHosts.NormalizeDomain).Where(d => d.Length > 0).Distinct().ToArray();
        if (domains.Length == 0)
        {
            throw new ArgumentException("Enter the production domain, e.g. example.com.", nameof(request));
        }

        if (domains.Any(UmbfyLicenceHosts.IsDevelopment) || domains.Any(d => !d.Contains('.', StringComparison.Ordinal)))
        {
            throw new ArgumentException("Enter a real production domain such as example.com (local development hosts never need a licence).", nameof(request));
        }

        DateTimeOffset now = _time.GetUtcNow();
        if (request.ExpiresUtc <= now)
        {
            throw new ArgumentException("The end date must be in the future.", nameof(request));
        }

        string[] hosts = (request.NonProductionHosts ?? []).Select(UmbfyLicenceHosts.Normalize).Where(h => h.Length > 0).Distinct().ToArray();
        string licenceId = "sk-" + Guid.NewGuid().ToString("N")[..16];
        string key = _signer.Issue(new UmbfyLicenceRequest(request.Customer, plan.Name, plan.Features, domains, hosts, request.ExpiresUtc, licenceId), now);
        UmbfyIssuedLicence issued = new(
            licenceId,
            string.IsNullOrWhiteSpace(request.Customer) ? null : request.Customer.Trim(),
            plan.Name,
            plan.Features,
            domains,
            hosts,
            now,
            request.ExpiresUtc,
            key,
            actor);
        lock (_gate)
        {
            List<UmbfyIssuedLicence> log = Read<UmbfyIssuedLicence>(IssuedKey);
            log.Add(issued);
            Write(IssuedKey, log);
        }

        _logger.LogInformation("UMBFY licence {LicenceId} ({Plan}) issued for {Domains} by {Actor}", licenceId, plan.Name, string.Join(", ", domains), actor);
        return issued;
    }

    /// <summary>The signer for the configured private key, or why there is none.</summary>
    internal static (UmbfyLicenceSigner? Signer, string? Problem) CreateSigner(StarterKitLicenceIssuerOptions options, IEnumerable<string> trustedKeyIds)
    {
        string? pem = options.PrivateKeyPem;
        if (string.IsNullOrWhiteSpace(pem) && !string.IsNullOrWhiteSpace(options.PrivateKeyFile))
        {
            if (!File.Exists(options.PrivateKeyFile))
            {
                return (null, "The private key file in UMBFY:StarterKit:Licensing:Issuer:PrivateKeyFile does not exist.");
            }

            pem = File.ReadAllText(options.PrivateKeyFile);
        }

        if (string.IsNullOrWhiteSpace(pem))
        {
            return (null, "Issuing licences needs the UMBFY private signing key (UMBFY:StarterKit:Licensing:Issuer).");
        }

        if (!trustedKeyIds.Contains(options.KeyId, StringComparer.Ordinal))
        {
            return (null, "The package does not trust the key id \"" + options.KeyId + "\": licences signed with it would be rejected.");
        }

        try
        {
            RSA rsa = RSA.Create();
            rsa.ImportFromPem(pem);
            return (new UmbfyLicenceSigner(rsa, options.KeyId), null);
        }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException)
        {
            return (null, "The configured private signing key cannot be read.");
        }
    }

    private static string UniqueId(string name, List<UmbfyPlan> plans)
    {
        StringBuilder slug = new();
        foreach (char c in name.Trim().ToLowerInvariant())
        {
            slug.Append(char.IsAsciiLetterOrDigit(c) ? c : '-');
        }

        string id = string.Join('-', slug.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        id = id.Length == 0 ? "plan" : id;
        string candidate = id;
        for (int i = 2; plans.Any(p => p.Id == candidate); i++)
        {
            candidate = id + "-" + i;
        }

        return candidate;
    }

    private List<T> Read<T>(string key)
    {
        try
        {
            string? json = _store.GetValue(key);
            return string.IsNullOrWhiteSpace(json) ? [] : JsonSerializer.Deserialize<List<T>>(json, Json) ?? [];
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Stored licensing data {Key} could not be read.", key);
            return [];
        }
    }

    private void Write<T>(string key, List<T> items) => _store.SetValue(key, JsonSerializer.Serialize(items, Json));
}

/// <summary>The features a starter kit uses, so a plan that includes the kit can include them too.</summary>
public static class UmbfyKitRequirements
{
    public static IReadOnlyList<string> For(StarterSiteBlueprint kit)
    {
        HashSet<string> keys = new(StringComparer.OrdinalIgnoreCase) { UmbfyFeatureCatalog.KitKey(kit.Id) };
        if (UmbfyFeatureCatalog.Find(kit.DefaultTheme) is not null)
        {
            keys.Add(kit.DefaultTheme);
        }

        foreach (BlueprintPage page in kit.AllPages())
        {
            if (page.Type == BlueprintPage.ArticleType)
            {
                keys.Add(UmbfyFeatureCatalog.BlogKey);
            }

            foreach (JsonNode? block in page.Blocks)
            {
                AddBlock(block as JsonObject, keys);
            }
        }

        if (kit.Home.Values["headerDesign"] is JsonObject design && (string?)design["dock"] is "phone" or "tablet" or "always")
        {
            keys.Add(UmbfyFeatureCatalog.BottomDockKey);
        }

        return UmbfyFeatureCatalog.Normalize(keys).Where(k => !UmbfyFeatureCatalog.CoreKeys.Contains(k)).ToArray();
    }

    private static void AddBlock(JsonObject? block, HashSet<string> keys)
    {
        if (block is null)
        {
            return;
        }

        string? type = (string?)block["type"];
        string? alias = type is null ? null : BlueprintValueConverter.BlockTypes.GetValueOrDefault(type, type);
        if (alias is not null && UmbfyFeatureCatalog.ForElement(alias) is { } feature)
        {
            keys.Add(feature.Key);
        }

        if (block["areas"] is JsonObject areas)
        {
            foreach ((string _, JsonNode? children) in areas)
            {
                foreach (JsonNode? child in children as JsonArray ?? [])
                {
                    AddBlock(child as JsonObject, keys);
                }
            }
        }
    }
}
