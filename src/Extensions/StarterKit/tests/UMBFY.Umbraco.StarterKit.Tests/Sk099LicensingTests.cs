using System.Security.Cryptography;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.Licensing.Entitlements;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.Licensing;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.StarterSites;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>
/// 0.99 licensing: signed domain licences, the host rules (production, staging/UAT, local development), the grace
/// period, plans and what each host is allowed to show.
/// </summary>
public sealed class Sk099LicensingTests
{
    private const string KeyId = "test-key-1";
    private static readonly RSA Key = RSA.Create(2048);
    private static readonly RSA OtherKey = RSA.Create(2048);
    private static readonly DateTimeOffset Now = new(2026, 10, 23, 12, 0, 0, TimeSpan.Zero);

    private static UmbfyLicenceReader Reader() => new([new TrustedPublicKey(KeyId, Key.ExportSubjectPublicKeyInfoPem())]);

    private static string Issue(
        IEnumerable<string> features,
        string domain = "example.com",
        DateTimeOffset? expires = null,
        RSA? signWith = null,
        string plan = "Business",
        IEnumerable<string>? hosts = null) =>
        new UmbfyLicenceSigner(signWith ?? Key, KeyId).Issue(
            new UmbfyLicenceRequest("Acme Ltd", plan, features, [domain], hosts, expires ?? Now.AddYears(1)),
            Now.AddDays(-30)); // issued a month ago, so licences that have just ended are realistic

    // ------------------------------------------------------------------ hosts

    [Theory]
    [InlineData("example.com", UmbfyHostKind.Production)]
    [InlineData("WWW.Example.com:443", UmbfyHostKind.Production)]
    [InlineData("staging.example.com", UmbfyHostKind.NonProduction)]
    [InlineData("uat.example.com", UmbfyHostKind.NonProduction)]
    [InlineData("uat2.example.com", UmbfyHostKind.NonProduction)]
    [InlineData("preview-eu.example.com", UmbfyHostKind.NonProduction)]
    [InlineData("shop.example.com", UmbfyHostKind.None)]
    [InlineData("staging.eu.example.com", UmbfyHostKind.None)]
    [InlineData("example.com.evil.net", UmbfyHostKind.None)]
    [InlineData("notexample.com", UmbfyHostKind.None)]
    [InlineData("client-uat.azurewebsites.net", UmbfyHostKind.NonProduction)]
    public void Hosts_AreClassifiedAgainstTheLicensedDomain(string host, UmbfyHostKind expected) =>
        Assert.Equal(expected, UmbfyLicenceHosts.Classify(host, ["www.example.com"], ["client-uat.azurewebsites.net"]));

    [Theory]
    [InlineData("localhost", true)]
    [InlineData("127.0.0.1", true)]
    [InlineData("[::1]:5000", true)]
    [InlineData("site.local", true)]
    [InlineData("harbor.test", true)]
    [InlineData("app.localhost", true)]
    [InlineData("example.com", false)]
    [InlineData("client.azurewebsites.net", false)]
    public void DevelopmentHosts_NeedNoLicence(string host, bool development) =>
        Assert.Equal(development, UmbfyLicenceHosts.IsDevelopment(host));

    // ------------------------------------------------------------------ keys

    [Fact]
    public void IssuedKey_ReadsBack_WithDomainsPlanAndFeatures()
    {
        string key = Issue([StarterKitConstants.FeatureGridComponentId, StarterKitConstants.IconListComponentId, "unknown.feature"],
            "https://www.Example.com/", hosts: ["Client-UAT.azurewebsites.net"]);

        Assert.StartsWith(UmbfyLicenceReader.CompactPrefix, key, StringComparison.Ordinal);
        UmbfyLicenceReadResult read = Reader().Read(key, Now);
        Assert.True(read.IsValid, read.Error);
        UmbfyLicence licence = read.Licence!;
        Assert.Equal(["example.com"], licence.Domains);
        Assert.Equal(["client-uat.azurewebsites.net"], licence.NonProductionHosts);
        Assert.Equal("Business", licence.Plan);
        Assert.Equal("Acme Ltd", licence.Customer);
        Assert.Contains(StarterKitConstants.FeatureGridComponentId, licence.Features);
        Assert.DoesNotContain("unknown.feature", licence.Features);
        Assert.False(read.InGrace);
    }

    [Fact]
    public void KeySignedByAnotherKey_IsRejected() =>
        Assert.Contains("not issued by UMBFY", Reader().Read(Issue([], signWith: OtherKey), Now).Error);

    [Fact]
    public void TamperedKey_IsRejected()
    {
        string envelope = UmbfyLicenceReader.Envelope(Issue([StarterKitConstants.IconListComponentId]))!;
        JsonObject json = (JsonObject)JsonNode.Parse(envelope)!;
        JsonObject payload = (JsonObject)JsonNode.Parse(UmbfyLicenceSigner.Base64UrlDecode((string)json["payload"]!))!;
        payload["domains"] = new JsonArray("other.com");
        json["payload"] = UmbfyLicenceSigner.Base64UrlEncode(System.Text.Encoding.UTF8.GetBytes(payload.ToJsonString()));

        Assert.False(Reader().Read(json.ToJsonString(), Now).IsValid);
    }

    [Fact]
    public void ExpiredKey_WorksDuringTheGracePeriod_ThenStops()
    {
        string key = Issue([StarterKitConstants.IconListComponentId], expires: Now.AddDays(-3));
        UmbfyLicenceReadResult grace = Reader().Read(key, Now);
        Assert.True(grace.IsValid);
        Assert.True(grace.InGrace);

        UmbfyLicenceReadResult ended = Reader().Read(key, Now.AddDays(UmbfyLicenceReader.GraceDays));
        Assert.False(ended.IsValid);
        Assert.Contains("expired", ended.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("")]
    [InlineData("hello")]
    [InlineData("UMBFY1.!!!")]
    public void Garbage_IsNotAKey(string key) => Assert.False(Reader().Read(key, Now).IsValid);

    [Fact]
    public void Signer_NeedsADomain() =>
        Assert.Throws<ArgumentException>(() => new UmbfyLicenceSigner(Key, KeyId).Issue(
            new UmbfyLicenceRequest(null, "Plan", [], [" "], null, Now.AddYears(1)), Now));

    [Fact]
    public void ThePackage_ShipsTheUmbfyPublicKey()
    {
        TrustedPublicKey embedded = Assert.Single(UmbfyLicenceReader.EmbeddedKeys());
        Assert.Equal(new StarterKitLicenceIssuerOptions().KeyId, embedded.KeyId);
        Assert.Contains("BEGIN PUBLIC KEY", embedded.PublicKeyPem, StringComparison.Ordinal);
    }

    // ------------------------------------------------------------------ entitlements

    private static (UmbfyLicensing Licensing, FakeKeyValues Store, MutableTime Time) Licensing(params string[] configured)
    {
        FakeKeyValues store = new();
        MutableTime time = new(Now);
        StarterKitOptions options = new();
        foreach (string key in configured)
        {
            options.Licensing.Keys.Add(key);
        }

        return (new UmbfyLicensing(store, new Monitor(options), Reader(), time, NullLogger<UmbfyLicensing>.Instance), store, time);
    }

    [Fact]
    public void WithoutALicence_OnlyTheBasicsShow()
    {
        UmbfyEntitlements free = Licensing().Licensing.ForHost("example.com");

        Assert.Equal(UmbfyLicenceMode.Free, free.Mode);
        Assert.True(free.AllowsElement(SiteBuilderAliases.SectionBlock));
        Assert.True(free.AllowsElement("umbfyHero"));
        Assert.True(free.AllowsElement(SiteBuilderAliases.ContactFormBlock));
        Assert.False(free.AllowsElement("umbfyFeatureGrid"));
        Assert.False(free.ShowsPage(SiteBuilderAliases.ArticleDocumentType));
        Assert.True(free.ShowsPage(SiteBuilderAliases.PageDocumentType));
        Assert.True(free.AllowsElement("umbfyHeaderLogo")); // header and footer items are never licensed
    }

    [Fact]
    public void Development_HasEverything()
    {
        UmbfyEntitlements dev = Licensing().Licensing.ForHost("harbor.test");
        Assert.Equal(UmbfyLicenceMode.Development, dev.Mode);
        Assert.Empty(dev.Locked());
    }

    [Fact]
    public void Plan_ShowsOnlyItsBlocks_OnItsDomainAndStaging()
    {
        (UmbfyLicensing licensing, _, _) = Licensing(Issue([StarterKitConstants.FeatureGridComponentId, UmbfyFeatureCatalog.BlogKey]));

        UmbfyEntitlements live = licensing.ForHost("www.example.com");
        Assert.Equal(UmbfyLicenceMode.Production, live.Mode);
        Assert.Equal("Business", live.Plan);
        Assert.True(live.AllowsElement("umbfyFeatureGrid"));
        Assert.False(live.AllowsElement("umbfyIconList"));
        Assert.True(live.ShowsPage(SiteBuilderAliases.ArticleDocumentType));

        Assert.Equal(UmbfyLicenceMode.NonProduction, licensing.ForHost("uat.example.com").Mode);
        Assert.Equal(UmbfyLicenceMode.Free, licensing.ForHost("other.com").Mode);
    }

    [Fact]
    public void Backoffice_OnAnUnlicensedHost_OffersWhatTheInstallsLicencesInclude()
    {
        (UmbfyLicensing licensing, _, _) = Licensing(Issue([StarterKitConstants.TeamComponentId]));
        UmbfyEntitlements backoffice = licensing.ForBackoffice("cms.agency-hosting.net");
        Assert.True(backoffice.Has(StarterKitConstants.TeamComponentId));
        Assert.False(backoffice.Has(StarterKitConstants.MapComponentId));
    }

    [Fact]
    public void Activate_StoresTheKey_AndADowngradeHidesBlocks()
    {
        (UmbfyLicensing licensing, FakeKeyValues store, _) = Licensing();
        int changes = 0;
        licensing.Changed += (_, _) => changes++;

        UmbfyLicenceActivation business = licensing.Activate(Issue([StarterKitConstants.FeatureGridComponentId, StarterKitConstants.IconListComponentId]), "admin@example.com");
        Assert.True(business.Success, business.Message);
        Assert.True(licensing.ForHost("example.com").AllowsElement("umbfyIconList"));
        Assert.True(store.Values.ContainsKey(UmbfyLicensing.StoreKey));

        // The customer moves to a plan without Icon List: the new key replaces the old one only when it is the same licence;
        // here the old licence is removed and a smaller one added.
        Assert.True(licensing.Remove(business.Licence!.LicenceId));
        Assert.True(licensing.Activate(Issue([StarterKitConstants.FeatureGridComponentId], plan: "Starter"), "admin@example.com").Success);

        UmbfyEntitlements starter = licensing.ForHost("example.com");
        Assert.Equal("Starter", starter.Plan);
        Assert.True(starter.AllowsElement("umbfyFeatureGrid"));
        Assert.False(starter.AllowsElement("umbfyIconList"));
        Assert.True(changes >= 3);
    }

    [Fact]
    public void Activate_RejectsBadKeys_WithAReason()
    {
        UmbfyLicenceActivation result = Licensing().Licensing.Activate("nonsense", "admin");
        Assert.False(result.Success);
        Assert.Contains("licence key", result.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ExpiredLicence_IsInGrace_ThenFree()
    {
        (UmbfyLicensing licensing, _, MutableTime time) = Licensing(Issue([StarterKitConstants.IconListComponentId], expires: Now.AddDays(-1)));
        Assert.Equal(UmbfyLicenceMode.Grace, licensing.ForHost("example.com").Mode);
        Assert.True(licensing.ForHost("example.com").AllowsElement("umbfyIconList"));

        time.Now = Now.AddDays(UmbfyLicenceReader.GraceDays + 1);
        Assert.Equal(UmbfyLicenceMode.Free, licensing.ForHost("example.com").Mode);
    }

    // ------------------------------------------------------------------ UMBFY portal subscription (Hub)

    private static UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseInfo HubInfo(
        UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseState state,
        IReadOnlyList<string>? capabilities,
        string plan = "Portal Business") => new()
    {
        PackageId = StarterKitConstants.PackageId,
        State = state,
        IsUsable = UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseMapper.IsUsableState(state),
        PlanName = plan,
        Capabilities = capabilities,
        ValidUntil = Now.AddMonths(1),
        ManageSubscriptionUrl = "https://portal.example/subscriptions",
    };

    [Fact]
    public void HubSubscription_LicensesHostsWithoutAKey_WithThePlansFeatures()
    {
        (UmbfyLicensing licensing, _, _) = Licensing();
        int changes = 0;
        licensing.Changed += (_, _) => changes++;
        licensing.SetHubLicence(HubInfo(UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseState.Active, [StarterKitConstants.TeamComponentId]));

        UmbfyEntitlements live = licensing.ForHost("client-site.com");
        Assert.Equal(UmbfyLicenceMode.Production, live.Mode);
        Assert.Equal("Portal Business", live.Plan);
        Assert.True(live.FromSubscription);
        Assert.True(live.AllowsElement("umbfyTeam"));
        Assert.False(live.AllowsElement("umbfyMap"));
        Assert.True(licensing.ForBackoffice("cms.client-site.com").Has(StarterKitConstants.TeamComponentId));
        Assert.Equal(1, changes);

        // The same licence again changes nothing.
        licensing.SetHubLicence(HubInfo(UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseState.Active, [StarterKitConstants.TeamComponentId]));
        Assert.Equal(1, changes);
    }

    [Fact]
    public void HubSubscription_WithoutAFeatureList_LicensesTheWholePackage()
    {
        (UmbfyLicensing licensing, _, _) = Licensing();
        licensing.SetHubLicence(HubInfo(UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseState.Trial, null));
        Assert.Empty(licensing.ForHost("client-site.com").Locked());
    }

    [Fact]
    public void HubSubscription_ThatCannotBeUsed_GivesTheBasicsOnly()
    {
        (UmbfyLicensing licensing, _, _) = Licensing();
        licensing.SetHubLicence(HubInfo(UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseState.Suspended, null));
        Assert.Equal(UmbfyLicenceMode.Free, licensing.ForHost("client-site.com").Mode);
        Assert.False(licensing.Hub!.Usable);

        licensing.SetHubLicence(HubInfo(UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseState.Grace, [StarterKitConstants.TeamComponentId]));
        Assert.Equal(UmbfyLicenceMode.Grace, licensing.ForHost("client-site.com").Mode);
    }

    [Fact]
    public void LicenceKey_ForAHost_WinsOverTheHubSubscription()
    {
        (UmbfyLicensing licensing, _, _) = Licensing(Issue([StarterKitConstants.MapComponentId], plan: "Key plan"));
        licensing.SetHubLicence(HubInfo(UMBFY.Umbraco.Shared.Licensing.UmbfyLicenseState.Active, [StarterKitConstants.TeamComponentId]));

        UmbfyEntitlements keyed = licensing.ForHost("example.com");
        Assert.Equal("Key plan", keyed.Plan);
        Assert.True(keyed.AllowsElement("umbfyMap"));
        Assert.False(keyed.AllowsElement("umbfyTeam"));
        Assert.Equal("Portal Business", licensing.ForHost("other-site.com").Plan);
        Assert.Equal(UmbfyLicenceMode.Development, licensing.ForHost("site.test").Mode);
    }

    // ------------------------------------------------------------------ catalogue, plans, kits

    [Fact]
    public void EveryPageBlockRenderer_IsInTheCatalogue_OrDeliberatelyUnlicensed()
    {
        string[] pageBlocks =
        [
            .. new SiteBuilder.Rendering.MarketingBlockMapper(null!, null!).ContentTypeAliases,
            Components.Schema.ComponentSchemaAliases.TextSectionContent,
            Components.Schema.ComponentSchemaAliases.HeroContent,
            SiteBuilderAliases.SectionBlock,
            SiteBuilderAliases.TwoColumnsBlock,
            SiteBuilderAliases.ThreeColumnsBlock,
            SiteBuilderAliases.ImageBlock,
            SiteBuilderAliases.SpacerBlock,
            SiteBuilderAliases.ContactFormBlock,
            SiteBuilderAliases.SearchResultsBlock,
            SiteBuilderAliases.NewsletterBlock,
        ];
        foreach (string alias in pageBlocks)
        {
            Assert.True(UmbfyFeatureCatalog.ForElement(alias) is not null, alias + " has no licence feature");
        }

        Assert.Equal(UmbfyFeatureCatalog.All.Count, UmbfyFeatureCatalog.All.Select(f => f.Key).Distinct(StringComparer.OrdinalIgnoreCase).Count());
    }

    [Fact]
    public void KitRequirements_ListWhatAKitUses()
    {
        EmbeddedStarterSiteCatalog catalog = new();
        IReadOnlyList<string> saas = UmbfyKitRequirements.For(catalog.Find("saas")!);
        Assert.Contains(UmbfyFeatureCatalog.KitKey("saas"), saas);
        Assert.Contains(StarterKitConstants.PricingTableComponentId, saas);
        Assert.Contains(StarterKitConstants.CodeComponentId, saas);
        Assert.Contains(UmbfyFeatureCatalog.BlogKey, saas);
        Assert.DoesNotContain(UmbfyFeatureCatalog.LayoutKey, saas); // Basics are never listed

        Assert.Contains(UmbfyFeatureCatalog.BottomDockKey, UmbfyKitRequirements.For(catalog.Find("local-business")!));
        Assert.DoesNotContain(UmbfyKitRequirements.For(catalog.Find("blank")!), k => k.StartsWith(UmbfyFeatureCatalog.KitPrefix, StringComparison.Ordinal));
    }

    [Fact]
    public void Issuer_SavesPlans_AndIssuesKeysTheReaderAccepts()
    {
        FakeKeyValues store = new();
        StarterKitOptions options = new();
        options.Licensing.Issuer.PrivateKeyPem = Key.ExportRSAPrivateKeyPem();
        options.Licensing.Issuer.KeyId = KeyId;
        (UmbfyLicenceSigner? signer, string? problem) = UmbfyLicenceIssuer.CreateSigner(options.Licensing.Issuer, [KeyId]);
        Assert.NotNull(signer);
        Assert.Null(problem);

        UmbfyLicenceIssuer issuer = new(store, Options.Create(options), new MutableTime(Now), NullLogger<UmbfyLicenceIssuer>.Instance);
        // The test key is not one the package ships, so this issuer is not configured…
        Assert.False(issuer.IsConfigured);
        Assert.Contains("does not trust", issuer.Problem, StringComparison.Ordinal);

        // …but plans and the signer work the same way with a trusted key.
        UmbfyPlan plan = issuer.SavePlan(null, "Business Plus", "Most blocks", [StarterKitConstants.FeatureGridComponentId, UmbfyFeatureCatalog.LayoutKey, "x"]);
        Assert.Equal("business-plus", plan.Id);
        Assert.Equal([StarterKitConstants.FeatureGridComponentId], plan.Features);
        Assert.Equal("business-plus-2", issuer.SavePlan(null, "Business Plus", null, []).Id);
        Assert.True(issuer.DeletePlan("business-plus-2"));
        Assert.Single(issuer.Plans());

        string key = signer!.Issue(new UmbfyLicenceRequest("Acme", plan.Name, plan.Features, ["acme.com"], null, Now.AddYears(1)), Now);
        Assert.True(Reader().Read(key, Now).IsValid);
    }

    [Fact]
    public void Issuer_WithoutAKey_ExplainsWhy()
    {
        (UmbfyLicenceSigner? signer, string? problem) = UmbfyLicenceIssuer.CreateSigner(new StarterKitLicenceIssuerOptions(), ["umbfy-starterkit-2026-1"]);
        Assert.Null(signer);
        Assert.Contains("private signing key", problem, StringComparison.Ordinal);
    }

    /// <summary>
    /// The UMBFY portal's copy of the feature catalogue (plan editor). Regenerate after changing features:
    /// UMBFY_UPDATE_GENERATED=1 dotnet test --filter PortalCapabilityCatalog
    /// </summary>
    [Fact]
    public void PortalCapabilityCatalog_MatchesThePackage()
    {
        EmbeddedStarterSiteCatalog kits = new();
        Dictionary<string, string[]> kitRequirements = kits.All.ToDictionary(
            k => UmbfyFeatureCatalog.KitKey(k.Id),
            k => UmbfyKitRequirements.For(k)
                .Where(r => r != UmbfyFeatureCatalog.KitKey(k.Id) && UmbfyFeatureCatalog.Find(r) is { Core: false })
                .ToArray());
        string expected = System.Text.Json.JsonSerializer.Serialize(
            UmbfyFeatureCatalog.All.Select(f => new
            {
                key = f.Key,
                name = f.Name,
                group = f.Group,
                core = f.Core,
                requires = !f.Core && kitRequirements.TryGetValue(f.Key, out string[]? requires) && requires.Length > 0 ? requires : null,
            }),
            new System.Text.Json.JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
            }) + "\n";
        // WriteIndented breaks lines with Environment.NewLine, so the serializer emits CRLF on
        // Windows and LF elsewhere. The committed catalogue is LF and the comparison below already
        // normalises the file it reads; without the same treatment here the expected side is the one
        // carrying CRLF, and the difference is reported at position 1 with nothing else wrong. This
        // also keeps UMBFY_UPDATE_GENERATED=1 writing the same bytes whichever host regenerates it.
        expected = expected.Replace("\r\n", "\n");
        string path = Path.Combine(RepoRoot(), "src", "Ecosystem", "UMBFY.Ecosystem.Application", "Catalog", StarterKitConstants.PackageId + ".capabilities.json");
        if (Environment.GetEnvironmentVariable("UMBFY_UPDATE_GENERATED") == "1")
        {
            File.WriteAllText(path, expected);
        }

        Assert.True(File.Exists(path), "Missing " + path);
        Assert.Equal(expected, File.ReadAllText(path).Replace("\r\n", "\n"));
    }

    private static string RepoRoot()
    {
        for (DirectoryInfo? dir = new(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (Directory.Exists(Path.Combine(dir.FullName, "src", "Ecosystem")))
            {
                return dir.FullName;
            }
        }

        throw new DirectoryNotFoundException("Could not locate the repository root from " + AppContext.BaseDirectory);
    }

    [Fact]
    public void BackofficeFilter_RemovesLockedBlocks_FromTheConfiguration()
    {
        Guid locked = Guid.NewGuid();
        Guid kept = Guid.NewGuid();
        JsonArray blocks = [new JsonObject { ["contentElementTypeKey"] = locked.ToString() }, new JsonObject { ["contentElementTypeKey"] = kept.ToString() }];

        JsonArray filtered = UmbfyBackofficeLicenceFilter.Filter(blocks, new HashSet<Guid> { locked })!;

        Assert.Single(filtered);
        Assert.Equal(kept.ToString(), (string?)filtered[0]!["contentElementTypeKey"]);
    }

    private sealed class MutableTime(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Monitor(StarterKitOptions value) : IOptionsMonitor<StarterKitOptions>
    {
        public StarterKitOptions CurrentValue => value;

        public StarterKitOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<StarterKitOptions, string?> listener) => null;
    }

    private sealed class FakeKeyValues : IKeyValueService
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? GetValue(string key) => Values.GetValueOrDefault(key);

        public IReadOnlyDictionary<string, string?>? FindByKeyPrefix(string keyPrefix) =>
            Values.Where(v => v.Key.StartsWith(keyPrefix, StringComparison.Ordinal)).ToDictionary(v => v.Key, v => (string?)v.Value);

        public void SetValue(string key, string value) => Values[key] = value;

        public void SetValue(string key, string originValue, string newValue) => Values[key] = newValue;

        public bool TrySetValue(string key, string originValue, string newValue)
        {
            Values[key] = newValue;
            return true;
        }
    }
}
