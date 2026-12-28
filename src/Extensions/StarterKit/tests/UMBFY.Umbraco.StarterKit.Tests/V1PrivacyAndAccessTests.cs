using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using UMBFY.Umbraco.StarterKit.Api;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Sections;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Marketing;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Privacy;
using UMBFY.Umbraco.StarterKit.ThemeEngine.Designer;
using UMBFY.Umbraco.StarterKit.Backoffice;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PropertyEditors;
using Umbraco.Cms.Core.Services;
using Xunit;

namespace UMBFY.Umbraco.StarterKit.Tests;

/// <summary>V1 readiness: who may read or change what, and what a visitor's browser contacts before consent.</summary>
public sealed class V1PrivacyAndAccessTests
{
    private const string Stored = """{"provider":"mailchimp","apiKey":"key-us21","secret":"s","listId":"1"}""";

    private static T Proxy<T>(Func<MethodInfo, object?[]?, object?> handler)
        where T : class
    {
        T proxy = DispatchProxy.Create<T, FakeProxyHandler>();
        ((FakeProxyHandler)(object)proxy).Callback = (method, args) =>
            handler(method, args) ?? (method.ReturnType.IsValueType && method.ReturnType != typeof(void) ? Activator.CreateInstance(method.ReturnType) : null);
        return proxy;
    }

    private static IPublishedPropertyType PropertyType(string editorUiAlias) =>
        Proxy<IPublishedPropertyType>((method, _) => method.Name == "get_EditorUiAlias" ? editorUiAlias : null);

    // ------------------------------------------------------------------ newsletter credentials

    [Fact]
    public void NewsletterCredentials_AreReadByTheServer_AndNeverGivenToTheDeliveryApi()
    {
        NewsletterTargetValueConverter converter = new();
        IPublishedPropertyType type = PropertyType(PropertyEditorCatalog.NewsletterTarget);
        IPublishedElement owner = Fake.Element("umbfySiteConfig");

        Assert.True(converter.IsConverter(type));
        Assert.False(converter.IsConverter(PropertyType("Umb.PropertyEditorUi.TextBox")));

        object? inter = converter.ConvertSourceToIntermediate(owner, type, Stored, preview: false);
        object? value = converter.ConvertIntermediateToObject(owner, type, PropertyCacheLevel.Element, inter, preview: false);
        Assert.Equal("key-us21", NewsletterTargetValue.Parse(Assert.IsType<string>(value))?.ApiKey);
        Assert.Null(converter.ConvertIntermediateToDeliveryApiObject(owner, type, PropertyCacheLevel.Element, inter, preview: false, expanding: false));
        Assert.Null(converter.ConvertIntermediateToDeliveryApiObject(owner, type, PropertyCacheLevel.Element, inter, preview: true, expanding: true));
    }

    // ------------------------------------------------------------------ enquiries

    [Fact]
    public void Enquiries_AreLimited_ToTheStartNodesAndWhatIsBelowThem()
    {
        Assert.Equal(
            " WHERE pageKey IN (SELECT uniqueId FROM umbracoNode WHERE path = @0 OR path LIKE @1 OR path = @2 OR path LIKE @3)",
            EnquiryPages.Where(["-1,10", "-1,20,21"]));

        // The comma keeps -1,100 out of -1,10; a page in the recycle bin (-1,-20,10) starts differently.
        Assert.Equal(["-1,10", "-1,10,%", "-1,20,21", "-1,20,21,%"], EnquiryPages.Args(["-1,10", "-1,20,21"]));
    }

    [Fact]
    public void Enquiries_AreNotFiltered_ForTheWholeContentTree()
    {
        Assert.Empty(EnquiryPages.Where(null));
        Assert.Empty(EnquiryPages.Args(null));
    }

    [Fact]
    public void Enquiries_AreHidden_WhenNobodyIsSignedIn()
    {
        EnquiryAccess access = new(Proxy<IEntityService>((_, _) => null), global::Umbraco.Cms.Core.Cache.AppCaches.Disabled);
        IReadOnlyCollection<string>? within = access.VisiblePaths(null);
        Assert.NotNull(within);
        Assert.Empty(within);
    }

    // ------------------------------------------------------------------ website theme

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AssigningATheme_NeedsUpdateAndPublish_OnTheWebsitesSettings(bool allowed)
    {
        Guid settingsKey = Guid.NewGuid(), folderKey = Guid.NewGuid(), themeKey = Guid.NewGuid();
        IContent settings = Node(settingsKey, 1, SiteBuilderAliases.SiteSettingsDocumentType);
        IContent folder = Node(folderKey, 2, SiteBuilderAliases.DesignsFolderDocumentType);
        IContent theme = Node(themeKey, 3, SiteBuilderAliases.ThemeDocumentType);
        int saves = 0;
        object? resource = null;

        IContentService documents = Proxy<IContentService>((method, args) => method.Name switch
        {
            "GetById" => args![0] is int id ? id switch { 1 => settings, 2 => folder, _ => theme } : null,
            "GetParent" => ReferenceEquals(args![0], folder) ? settings : folder,
            "Save" => Count(ref saves),
            _ => null,
        });
        IIdKeyMap keys = Proxy<IIdKeyMap>((method, args) => method.Name == "GetIdForKey"
            ? Attempt.Succeed((Guid)args![0]! == settingsKey ? 1 : (Guid)args[0]! == folderKey ? 2 : 3)
            : null);
        IAuthorizationService permissions = Proxy<IAuthorizationService>((method, args) =>
        {
            resource = args![1];
            return Task.FromResult(allowed ? AuthorizationResult.Success() : AuthorizationResult.Failed());
        });

        StarterKitThemeDesignerController controller = new(
            null!, documents, keys, null!, null!, null!, null!, null!, null!,
            Proxy<IThemeAuthorizationService>((_, _) => null), permissions)
        {
            ControllerContext = new ControllerContext { HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = new ClaimsPrincipal() } },
        };

        IActionResult result = await controller.Assign(new ThemeDesignerGalleryAssignRequest { FolderKey = folderKey, ThemeKey = themeKey });

        var asked = Assert.IsType<global::Umbraco.Cms.Core.Security.Authorization.ContentPermissionResource>(resource);
        Assert.Equal([settingsKey], asked.ContentKeys.OfType<Guid>());
        Assert.Equal(2, asked.PermissionsToCheck.Count);
        if (allowed)
        {
            Assert.IsType<NoContentResult>(result);
            Assert.True(saves > 0);
        }
        else
        {
            Assert.IsType<ForbidResult>(result);
            Assert.Equal(0, saves);
        }
    }

    private static object? Count(ref int saves)
    {
        saves++;
        return null;
    }

    private static IContent Node(Guid key, int id, string alias)
    {
        ISimpleContentType type = Proxy<ISimpleContentType>((method, _) => method.Name == "get_Alias" ? alias : null);
        return Proxy<IContent>((method, _) => method.Name switch
        {
            "get_Key" => key,
            "get_Id" => id,
            "get_ContentType" => type,
            _ => null,
        });
    }

    // ------------------------------------------------------------------ consent

    [Fact]
    public void CookieBanner_SpeaksTheLanguageOfThePage()
    {
        UmbfyConsentSettings settings = new(AnalyticsProvider.GoogleAnalytics, "G-ABC1234", null, true, null, null, null);
        FormTexts danish = new(new Dictionary<string, string>
        {
            [FormTexts.CookieAccept] = "Accepter alle",
            [FormTexts.CookieReject] = "Afvis alle",
            [FormTexts.CookieText] = "Vi bruger <cookies>.",
            [FormTexts.CookieSettings] = "Cookieindstillinger",
        });

        string html = UmbfyConsentMarkup.Render(settings, isPreview: false, danish);
        Assert.Contains(">Accepter alle</button>", html, StringComparison.Ordinal);
        Assert.Contains(">Afvis alle</button>", html, StringComparison.Ordinal);
        Assert.Contains("Vi bruger &lt;cookies&gt;.", html, StringComparison.Ordinal);
        Assert.Contains("data-umbfy-reopen=\"Cookieindstillinger\"", html, StringComparison.Ordinal);
        Assert.Contains(">Save choices</button>", html, StringComparison.Ordinal);

        // The editor's own text wins over the translation.
        Assert.Contains("Own text", UmbfyConsentMarkup.Render(settings with { BannerText = "Own text" }, isPreview: false, danish), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("video")]
    [InlineData("centered")]
    public async Task HeroVideo_ContactsNobody_UntilConsent_WhenTheWebsiteAsksForIt(string variant)
    {
        HeroContent content = new(
            "Welcome", MediaUrl: "/media/poster.jpg", EmbedUrl: "https://www.youtube.com/embed/aqz-KE-bpKQ",
            MediaKind: MediaSourceKind.YouTube, HeadingLevel: 1, EmbedWaitsForConsent: true);
        (HeroRenderModel hero, _) = await FoundationComponentsTests.CreateFoundationRenderer().BuildHeroAsync(content, variant, "site:default");
        string html = new FoundationMarkupRenderer().RenderHero(hero);

        Assert.Contains("<iframe data-umbfy-hero-player data-umbfy-consent-src=\"https://www.youtube-nocookie.com/embed/", html, StringComparison.Ordinal);
        Assert.DoesNotContain(" src=\"https://www.youtube", html, StringComparison.Ordinal);
        Assert.Contains("umbfy-hero__poster", html, StringComparison.Ordinal);
    }

    [Fact]
    public void Video_WithoutAPoster_LoadsOnlyOnPlay_WhenTheWebsiteAsksForConsent()
    {
        VideoEmbedContent content = new("Tour", ApprovedVideoProvider.Vimeo, "https://player.vimeo.com/video/76979871", WaitsForConsent: true);
        string html = new MarketingMarkupRenderer(new FoundationMarkupRenderer(), new Components.Links.UmbfyLinkResolver()).RenderVideo(new MarketingRenderModel<VideoEmbedContent>(
            content, "responsive", StarterKitConstants.DefaultThemeId, "umbfy-component"));
        Assert.Contains("srcdoc=\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("&lt;img", html, StringComparison.Ordinal);
        Assert.Contains("Play video: Tour", html, StringComparison.Ordinal);
    }

    [Fact]
    public void VideoCover_FromYouTube_IsLeftOut_WhenTheWebsiteAsksForConsent()
    {
        MediaSourceValue video = MediaSourceValue.FromLegacy(null, null, "https://www.youtube.com/watch?v=aqz-KE-bpKQ");
        Assert.StartsWith("https://i.ytimg.com/", video.ResolveUrls(new FakeMediaResolver()).PosterUrl, StringComparison.Ordinal);

        MediaSourceValue asks = video.ResolveUrls(new FakeMediaResolver(), providerCover: false);
        Assert.Null(asks.PosterUrl);
        Assert.Null(asks.ThumbnailUrl);
        Assert.Equal("/media/own.jpg", (video with { PosterUrl = "/media/own.jpg" }).ResolveUrls(new FakeMediaResolver(), providerCover: false).PosterUrl);
    }

    [Fact]
    public void GoogleFonts_AreCopiedToTheWebsite_UnlessTheThemeSaysOtherwise()
    {
        Assert.Equal("self", new RecipeFonts().Hosting);
        Assert.Equal("self", new RecipeFonts { Hosting = "" }.Normalize().Hosting);
        Assert.Equal("google", new RecipeFonts { Hosting = "google" }.Normalize().Hosting);
    }
}
