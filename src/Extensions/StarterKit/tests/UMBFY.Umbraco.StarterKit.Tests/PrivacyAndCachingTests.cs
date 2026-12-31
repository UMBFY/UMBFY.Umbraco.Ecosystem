using System.Reflection;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Privacy;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Web;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

public sealed class PrivacyAndCachingTests
{
    // ------------------------------------------------------------------ analytics settings

    [Theory]
    [InlineData("Google Analytics 4", AnalyticsProvider.GoogleAnalytics)]
    [InlineData("ga4", AnalyticsProvider.GoogleAnalytics)]
    [InlineData("Google Tag Manager", AnalyticsProvider.GoogleTagManager)]
    [InlineData("Plausible (cookieless)", AnalyticsProvider.Plausible)]
    [InlineData("Matomo", AnalyticsProvider.Matomo)]
    [InlineData("None", AnalyticsProvider.None)]
    [InlineData("", AnalyticsProvider.None)]
    [InlineData(null, AnalyticsProvider.None)]
    [InlineData("[]", AnalyticsProvider.None)]
    [InlineData("[\"Plausible (cookieless)\"]", AnalyticsProvider.Plausible)]
    [InlineData("something else", AnalyticsProvider.None)]
    public void AnalyticsProvider_ParsesLabelsAndIds(string? value, AnalyticsProvider expected) =>
        Assert.Equal(expected, AnalyticsProviders.Parse(value));

    [Fact]
    public void AnalyticsProvider_OptionsExcludeNone_AndEveryOptionParses()
    {
        Assert.DoesNotContain(AnalyticsProviders.NoneLabel, AnalyticsProviders.Options);
        Assert.All(AnalyticsProviders.Options, o => Assert.NotEqual(AnalyticsProvider.None, AnalyticsProviders.Parse(o)));
        Assert.Equal(
            new[]
            {
                AnalyticsProvider.GoogleAnalytics,
                AnalyticsProvider.GoogleTagManager,
                AnalyticsProvider.Plausible,
                AnalyticsProvider.Matomo,
            }.OrderBy(p => p),
            AnalyticsProviders.Options.Select(AnalyticsProviders.Parse).OrderBy(p => p));
    }

    [Theory]
    [InlineData(AnalyticsProvider.GoogleAnalytics, " g-abc123xyz ", null, "G-ABC123XYZ", null)]
    [InlineData(AnalyticsProvider.GoogleTagManager, "GTM-K9X2PQ", null, "GTM-K9X2PQ", null)]
    [InlineData(AnalyticsProvider.Plausible, "Example.com", null, "example.com", "https://plausible.io/")]
    [InlineData(AnalyticsProvider.Plausible, "a.com, b.co.uk", "https://stats.example.com", "a.com,b.co.uk", "https://stats.example.com/")]
    [InlineData(AnalyticsProvider.Matomo, "3", "https://analytics.example.com/matomo", "3", "https://analytics.example.com/matomo/")]
    [InlineData(AnalyticsProvider.Matomo, "1", "http://localhost:8080/", "1", "http://localhost:8080/")]
    public void Analytics_ValidSettings_AreNormalised(AnalyticsProvider provider, string id, string? host, string expectedId, string? expectedHost)
    {
        (AnalyticsProvider p, string? i, string? h, string? problem) = UmbfyConsentSettingsFactory.Validate(provider, id, host);
        Assert.Equal(provider, p);
        Assert.Equal(expectedId, i);
        Assert.Equal(expectedHost, h);
        Assert.Null(problem);
    }

    [Theory]
    [InlineData(AnalyticsProvider.GoogleAnalytics, "UA-12345-1", null)]
    [InlineData(AnalyticsProvider.GoogleAnalytics, "G-ABC\"><script>", null)]
    [InlineData(AnalyticsProvider.GoogleTagManager, "G-ABC123", null)]
    [InlineData(AnalyticsProvider.Plausible, "not a domain", null)]
    [InlineData(AnalyticsProvider.Plausible, "example.com", "http://stats.example.com")]
    [InlineData(AnalyticsProvider.Matomo, "abc", "https://a.example.com")]
    [InlineData(AnalyticsProvider.Matomo, "1", null)]
    [InlineData(AnalyticsProvider.Matomo, "1", "javascript:alert(1)")]
    [InlineData(AnalyticsProvider.Matomo, "1", "https://user:pass@a.example.com/")]
    [InlineData(AnalyticsProvider.Matomo, "1", "https://a.example.com/?x=1")]
    public void Analytics_InvalidSettings_SwitchAnalyticsOff_WithAReason(AnalyticsProvider provider, string id, string? host)
    {
        (AnalyticsProvider p, string? i, string? h, string? problem) = UmbfyConsentSettingsFactory.Validate(provider, id, host);
        Assert.Equal(AnalyticsProvider.None, p);
        Assert.Null(i);
        Assert.Null(h);
        Assert.False(string.IsNullOrWhiteSpace(problem));
    }

    [Fact]
    public void Consent_RequiredOnlyForCookieSettingProviders()
    {
        Assert.True(AnalyticsProviders.RequiresConsent(AnalyticsProvider.GoogleAnalytics));
        Assert.True(AnalyticsProviders.RequiresConsent(AnalyticsProvider.GoogleTagManager));
        Assert.True(AnalyticsProviders.RequiresConsent(AnalyticsProvider.Matomo));
        Assert.False(AnalyticsProviders.RequiresConsent(AnalyticsProvider.Plausible));
        Assert.False(AnalyticsProviders.RequiresConsent(AnalyticsProvider.None));
    }

    // ------------------------------------------------------------------ banner markup

    [Fact]
    public void Markup_RendersNothing_WhenNothingIsConfigured() =>
        Assert.Equal(string.Empty, UmbfyConsentMarkup.Render(UmbfyConsentSettings.Disabled, isPreview: false));

    [Fact]
    public void Markup_Banner_HasEqualAcceptAndReject_AndIsHiddenUntilScriptRuns()
    {
        string html = UmbfyConsentMarkup.Render(Settings(AnalyticsProvider.GoogleAnalytics, "G-ABC1234", null), isPreview: false);

        Assert.Contains("id=\"umbfy-consent\"", html);
        Assert.Contains("hidden>", html);
        string accept = Regex.Match(html, "<button[^>]*data-umbfy-consent=\"accept\"[^>]*>").Value;
        string reject = Regex.Match(html, "<button[^>]*data-umbfy-consent=\"reject\"[^>]*>").Value;
        Assert.Equal(ClassOf(accept), ClassOf(reject));
        Assert.Contains(UmbfyConsentMarkup.ScriptPath, html);

        // No Google URL in the server HTML: the script is only requested after consent.
        Assert.DoesNotContain("googletagmanager", html);
    }

    [Fact]
    public void Markup_Config_CarriesValidatedSettings()
    {
        string html = UmbfyConsentMarkup.Render(Settings(AnalyticsProvider.Matomo, "7", "https://m.example.com/"), isPreview: false);
        JsonElement config = Config(html);
        Assert.Equal("matomo", config.GetProperty("provider").GetString());
        Assert.Equal("7", config.GetProperty("id").GetString());
        Assert.Equal("https://m.example.com/", config.GetProperty("host").GetString());
        Assert.True(config.GetProperty("banner").GetBoolean());
        Assert.Equal(UmbfyConsentMarkup.CookieName, config.GetProperty("cookie").GetString());
    }

    [Fact]
    public void Markup_Preview_NeverTracks_AndExplainsInvalidSettings()
    {
        UmbfyConsentSettings settings = Settings(AnalyticsProvider.GoogleAnalytics, "G-ABC1234", null) with { Problem = "check" };
        string html = UmbfyConsentMarkup.Render(settings, isPreview: true);
        Assert.Equal("none", Config(html).GetProperty("provider").GetString());
        Assert.Contains("umbfy-preview-note", html);

        string live = UmbfyConsentMarkup.Render(settings, isPreview: false);
        Assert.DoesNotContain("umbfy-preview-note", live);
    }

    [Fact]
    public void Markup_Plausible_LoadsWithoutBanner()
    {
        string html = UmbfyConsentMarkup.Render(Settings(AnalyticsProvider.Plausible, "example.com", "https://plausible.io/") with { ShowBanner = false }, isPreview: false);
        Assert.DoesNotContain("id=\"umbfy-consent\"", html);
        Assert.Equal("plausible", Config(html).GetProperty("provider").GetString());
    }

    [Fact]
    public void Markup_EncodesEditorText_AndLinks()
    {
        UmbfyConsentSettings settings = Settings(AnalyticsProvider.None, null, null) with
        {
            ShowBanner = true,
            BannerText = "<script>alert(1)</script> & cookies",
            PolicyLink = new UmbfyLink(UmbfyLinkKind.Internal, "Policy \"x\"", "/privacy?a=1&b=2"),
        };
        string html = UmbfyConsentMarkup.Render(settings, isPreview: false);
        Assert.DoesNotContain("<script>alert", html);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt; &amp; cookies", html);
        Assert.Contains("href=\"/privacy?a=1&amp;b=2\"", html);
        Assert.Contains("Policy &quot;x&quot;", html);
    }

    // ------------------------------------------------------------------ output cache

    [Fact]
    public async Task OutputCache_BypassesLookupAndStorageWhenInqivoIsInstalled()
    {
        OutputCacheContext context = new() { HttpContext = Request(typeof(UmbfyPageController)) };
        IOutputCachePolicy policy = new UmbfyOutputCachePolicy(new StaticOptionsMonitor(new StarterKitOptions()),
            new InqivoFormIntegrationTests.Descriptors("InqivoForm"));
        await policy.CacheRequestAsync(context, CancellationToken.None);
        Assert.True(context.EnableOutputCaching);
        Assert.False(context.AllowCacheLookup);
        Assert.False(context.AllowCacheStorage);
    }

    [Fact]
    public async Task OutputCache_CachesAnonymousUmbfyPages()
    {
        OutputCacheContext context = await RunPolicyAsync(Request(typeof(UmbfyPageController)));
        Assert.True(context.EnableOutputCaching);
        Assert.True(context.AllowCacheLookup);
        Assert.True(context.AllowCacheStorage);
        Assert.Contains(UmbfyOutputCachePolicy.Tag, context.Tags);
        Assert.True(context.CacheVaryByRules.VaryByHost);
        Assert.Equal(TimeSpan.FromSeconds(600), context.ResponseExpirationTimeSpan);
    }

    [Fact]
    public async Task OutputCache_IgnoresOtherEndpoints()
    {
        OutputCacheContext context = await RunPolicyAsync(Request(typeof(OtherController)));
        Assert.False(context.EnableOutputCaching);
        Assert.Empty(context.Tags);
    }

    [Fact]
    public async Task OutputCache_CanBeDisabled()
    {
        OutputCacheContext context = await RunPolicyAsync(Request(typeof(UmbfyHomeController)), o => o.OutputCache.Enabled = false);
        Assert.False(context.EnableOutputCaching);
    }

    [Theory]
    [InlineData("POST", null, null)]
    [InlineData("GET", ".AspNetCore.Identity.Application", null)]
    [InlineData("GET", "UMB_PREVIEW", null)]
    [InlineData("GET", "cart_id", null)]
    [InlineData("GET", null, "Bearer abc")]
    public async Task OutputCache_SkipsPersonalRequests(string method, string? cookie, string? authorization)
    {
        HttpContext http = Request(typeof(UmbfyPageController), method);
        if (cookie is not null)
        {
            http.Request.Headers.Cookie = cookie + "=1";
        }

        if (authorization is not null)
        {
            http.Request.Headers.Authorization = authorization;
        }

        OutputCacheContext context = await RunPolicyAsync(http, o => o.OutputCache.BypassCookies.Add("cart_"));
        Assert.False(context.AllowCacheLookup);
        Assert.False(context.AllowCacheStorage);
    }

    [Fact]
    public async Task OutputCache_ConsentAndAntiforgeryCookies_DoNotBypass()
    {
        HttpContext http = Request(typeof(UmbfyPageController));
        http.Request.Headers.Cookie = "umbfy_consent=x; .AspNetCore.Antiforgery.abc=y";
        OutputCacheContext context = await RunPolicyAsync(http);
        Assert.True(context.AllowCacheLookup);
    }

    [Theory]
    [InlineData(404, false)]
    [InlineData(200, true)]
    public async Task OutputCache_StoresOnlySuccessfulResponses(int status, bool stored)
    {
        HttpContext http = Request(typeof(UmbfyPageController));
        OutputCacheContext context = await RunPolicyAsync(http);
        http.Response.StatusCode = status;
        await ((IOutputCachePolicy)Policy()).ServeResponseAsync(context, CancellationToken.None);
        Assert.Equal(stored, context.AllowCacheStorage);
    }

    [Fact]
    public async Task OutputCache_NeverStoresResponsesThatSetCookies()
    {
        HttpContext http = Request(typeof(UmbfyPageController));
        OutputCacheContext context = await RunPolicyAsync(http);
        http.Response.StatusCode = 200;
        http.Response.Headers.SetCookie = "a=b";
        await ((IOutputCachePolicy)Policy()).ServeResponseAsync(context, CancellationToken.None);
        Assert.False(context.AllowCacheStorage);
    }

    // ------------------------------------------------------------------ helpers

    private static UmbfyConsentSettings Settings(AnalyticsProvider provider, string? id, string? host) =>
        new(provider, id, host, AnalyticsProviders.RequiresConsent(provider), UmbfyConsentSettings.DefaultBannerText, null, null);

    private static string ClassOf(string tag) => Regex.Match(tag, "class=\"([^\"]*)\"").Groups[1].Value;

    private static JsonElement Config(string html)
    {
        string json = Regex.Match(html, "<script type=\"application/json\" id=\"umbfy-consent-config\">(.*?)</script>").Groups[1].Value;
        return JsonDocument.Parse(json).RootElement;
    }

    private static UmbfyOutputCachePolicy Policy(Action<StarterKitOptions>? configure = null)
    {
        StarterKitOptions options = new();
        configure?.Invoke(options);
        return new UmbfyOutputCachePolicy(new StaticOptionsMonitor(options));
    }

    private static async Task<OutputCacheContext> RunPolicyAsync(HttpContext http, Action<StarterKitOptions>? configure = null)
    {
        OutputCacheContext context = new() { HttpContext = http };
        await ((IOutputCachePolicy)Policy(configure)).CacheRequestAsync(context, CancellationToken.None);
        return context;
    }

    private static DefaultHttpContext Request(Type controller, string method = "GET")
    {
        DefaultHttpContext http = new() { RequestServices = new ServiceCollection().BuildServiceProvider() };
        http.Request.Method = method;
        http.Request.Host = new HostString("www.example.com");
        http.Request.Path = "/about/";
        ControllerActionDescriptor action = new() { ControllerTypeInfo = controller.GetTypeInfo() };
        http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(action), "page"));
        return http;
    }

    private sealed class OtherController;

    private sealed class StaticOptionsMonitor(StarterKitOptions value) : IOptionsMonitor<StarterKitOptions>
    {
        public StarterKitOptions CurrentValue => value;

        public StarterKitOptions Get(string? name) => value;

        public IDisposable? OnChange(Action<StarterKitOptions, string?> listener) => null;
    }
}
