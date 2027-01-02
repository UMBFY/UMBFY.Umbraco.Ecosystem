using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using UMBFY.Umbraco.Shared.DependencyInjection;
using UMBFY.Umbraco.StarterKit.PropertyRules;
using UMBFY.Umbraco.StarterKit.AssetPipeline;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Compilation;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Http;
using UMBFY.Umbraco.StarterKit.AssetPipeline.Storage;
using UMBFY.Umbraco.StarterKit.Backoffice;
using UMBFY.Umbraco.StarterKit.Components;
using UMBFY.Umbraco.StarterKit.Components.Assets;
using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Global;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.Components.Demo;
using UMBFY.Umbraco.StarterKit.Components.Marketing;
using UMBFY.Umbraco.StarterKit.Components.Models;
using UMBFY.Umbraco.StarterKit.Components.Rendering;
using UMBFY.Umbraco.StarterKit.Components.Schema;
using UMBFY.Umbraco.StarterKit.Components.Site;
using UMBFY.Umbraco.StarterKit.Core;
using UMBFY.Umbraco.Internal.Persistence;
using UMBFY.Umbraco.StarterKit.DesignSystem;
using UMBFY.Umbraco.StarterKit.HubRegistration;
using UMBFY.Umbraco.StarterKit.Instagram;
using UMBFY.Umbraco.StarterKit.PropertyEditors;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Forms;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Published;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Rendering;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Settings;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Site;
using UMBFY.Umbraco.StarterKit.SiteBuilder.Web;
using UMBFY.Umbraco.StarterKit.StarterSites;
using UMBFY.Umbraco.StarterKit.StarterSites.Showcase;
using UMBFY.Umbraco.StarterKit.ThemeEngine;
using Umbraco.Cms.Core.Composing;
using Umbraco.Cms.Core.DependencyInjection;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Routing;
using Umbraco.Cms.Web.Common.ApplicationBuilder;
using Umbraco.Extensions;

namespace UMBFY.Umbraco.StarterKit.Composers;

/// <summary>
/// Registers Starter Kit services with Umbraco.
/// </summary>
public sealed class StarterKitComposer : IComposer
{
    public void Compose(IUmbracoBuilder builder)
    {
        // UMBFY backoffice branding (login screen and header) on by default; the site's own configuration wins.
        StarterKitHubDefaults.Apply(builder.Config);

        builder.Services
            .AddOptions<StarterKitOptions>()
            .Bind(builder.Config.GetSection(StarterKitOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton<IValidateOptions<StarterKitOptions>, StarterKitOptionsValidator>();
        builder.Services.AddSingleton<IStarterKitModule, StarterKitModule>();
        builder.Services.AddUmbfyPackage<StarterKitUmbfyPackage>();

        // On SQLite, Umbraco's relations update after a save can fail with "database is locked"; see the type.
        SqliteWriterFirstRelations.Register(builder.Services);
        builder.Services.AddMemoryCache();
        builder.Services.AddSingleton<DesignTokenValidator>();
        builder.Services.AddSingleton<AppearanceResolver>();
        builder.Services.AddSingleton<ThemeConfigurationValidator>();
        builder.Services.AddSingleton<PropertyEditorValueValidator>();
        builder.Services.AddSingleton<IThemeRegistry, ThemeRegistry>();
        builder.Services.AddSingleton<IThemeInheritanceResolver, ThemeInheritanceResolver>();
        builder.Services.AddSingleton<IThemeResolver, ThemeResolver>();
        builder.Services.AddSingleton<IThemeVariantSelector, ThemeColorSchemeResolver>();
        builder.Services.AddSingleton<IThemeAuthorizationService, ThemeAuthorizationService>();
        // Production default: backoffice-aware gate (deny when unauthenticated).
        builder.Services.AddSingleton<IBuiltInThemes, BuiltInThemes>();

        // The intro/outro rules this package offers UMBFY Property Rules. Scoped: it reads the live
        // element types. Nothing here depends on that package being installed.
        builder.Services.AddScoped<IStarterKitPropertyRulesService, StarterKitPropertyRulesService>();
        builder.Services.AddSingleton<IInteractionTrackingExtensionPoint, NullInteractionTrackingExtensionPoint>();
        builder.Services.AddSingleton<IComponentRegistry, ComponentRegistry>();
        builder.Services.AddSingleton<IComponentCatalog, ComponentCatalog>();
        builder.Services.AddSingleton<IComponentPlayground, ComponentPlayground>();
        builder.Services.AddSingleton<IComponentVariantResolver, ComponentVariantResolver>();
        builder.Services.AddSingleton<IUmbfyLinkResolver, UmbfyLinkResolver>();
        builder.Services.AddSingleton<IButtonGroupResolver, ButtonGroupResolver>();
        builder.Services.AddSingleton<INavigationResolver, NavigationResolver>();
        builder.Services.AddSingleton<ISocialLinkResolver, SocialLinkResolver>();
        builder.Services.AddSingleton<IBreadcrumbBuilder, BreadcrumbBuilder>();
        builder.Services.AddSingleton<ISiteConfigurationStore, InMemorySiteConfigurationStore>();
        builder.Services.AddSingleton<ISiteConfigurationResolver, SiteConfigurationResolver>();
        builder.Services.AddSingleton<ITextSectionContentMapper, TextSectionContentMapper>();
        builder.Services.AddSingleton<IComponentAssetDependencyResolver, ComponentAssetDependencyResolver>();

        // #438: stylesheets registered layouts bring with them; filled at start-up, read when a page renders one.
        builder.Services.AddSingleton<CustomLayoutStylesheets>();
        builder.Services.AddSingleton<ICustomLayoutStylesheets>(sp => sp.GetRequiredService<CustomLayoutStylesheets>());
        builder.Services.AddSingleton<ComponentRenderingDiagnostics>();
        builder.Services.AddSingleton<IFoundationComponentRenderer, FoundationComponentRenderer>();
        builder.Services.AddSingleton<ITextSectionMarkupRenderer>(sp =>
            new TextSectionMarkupRenderer(sp.GetRequiredService<IFoundationMarkupRenderer>()));
        builder.Services.AddSingleton<IFoundationMarkupRenderer, FoundationMarkupRenderer>();
        builder.Services.AddSingleton<IMarketingItemNormalizer, MarketingItemNormalizer>();
        builder.Services.AddSingleton<IMarketingMarkupRenderer, MarketingMarkupRenderer>();
        builder.Services.AddSingleton<IComponentLibraryDocument, ComponentLibraryDocument>();
        builder.Services.AddSingleton<IStarterKitSchemaFolderInstaller, StarterKitSchemaFolderInstaller>();
        builder.Services.AddSingleton<StarterKitDataTypeInstaller>();
        builder.Services.AddSingleton<IStarterKitDataTypeInstaller>(sp => sp.GetRequiredService<StarterKitDataTypeInstaller>());
        builder.Services.AddSingleton<IStarterKitSiteBuilderDataTypes>(sp => sp.GetRequiredService<StarterKitDataTypeInstaller>());
        builder.Services.AddSingleton<IStarterKitSchemaValidator, StarterKitSchemaValidator>();
        builder.Services.AddSingleton<IStarterKitSchemaUsageProbe, StarterKitSchemaUsageProbe>();
        builder.Services.AddSingleton<IStarterKitContentTypeFreshness, StarterKitContentTypeFreshness>();
        builder.Services.AddSingleton<IStarterKitSchemaRetirement, StarterKitSchemaRetirement>();
        builder.Services.AddSingleton<IStarterKitComponentSchemaInstaller, StarterKitComponentSchemaInstaller>();
        builder.Services.AddSingleton<ICssGenerator, CssVariableGenerator>();
        builder.Services.AddSingleton<BackofficeRegistrationStrategy>();
        builder.Services.AddSingleton<IThemeProvider, NeutralTestTheme>();
        builder.Services.AddSingleton<IThemeProvider, BrandThemeProvider>();

        // SK-04 asset pipeline
        builder.Services.AddSingleton<AssetPipelineDiagnostics>();
        builder.Services.AddSingleton<ICssOptimizer, CssOptimizer>();
        builder.Services.AddSingleton<IThemeCssCompiler, ThemeCssCompiler>();
        builder.Services.AddSingleton<AssetPipelineOptionsAccessor>();
        builder.Services.AddSingleton<LocalFileAssetStorageProvider>();
        builder.Services.AddSingleton<IAssetStorageProvider>(sp => sp.GetRequiredService<LocalFileAssetStorageProvider>());
        builder.Services.AddSingleton<ISharedAssetStorageProvider>(sp => sp.GetRequiredService<LocalFileAssetStorageProvider>());

        // Site Builder: published content -> components -> HTML (request-scoped; uses the published cache).
        builder.Services.AddSingleton<ISiteBuilderMarkupRenderer, SiteBuilderMarkupRenderer>();
        builder.Services.AddScoped<IUmbfyMediaResolver, UmbfyMediaResolver>();
        builder.Services.AddScoped<SiteBuilder.Design.IActiveSectionStyles, SiteBuilder.Design.ActiveSectionStyles>();
        builder.Services.AddScoped<IBlockAppearanceMapper, BlockAppearanceMapper>();
        builder.Services.AddScoped<BlockMappingServices>();
        builder.Services.AddScoped<IUmbfyBlockMapper, TextSectionBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, HeroBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, HeroSliderBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, MarketingBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, LayoutBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, UtilityBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, ContactFormBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, SiteBuilder.Search.SearchResultsBlockMapper>();
        builder.Services.AddScoped<SiteBuilder.Search.ISiteSearch, SiteBuilder.Search.ExamineSiteSearch>();
        builder.Services.AddScoped<IUmbfyBlockMapper, SiteBuilder.Marketing.NewsletterBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, SiteBuilder.Footers.FooterBuilderBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapper, SiteBuilder.Header.HeaderBuilderBlockMapper>();
        builder.Services.AddScoped<IUmbfyBlockMapperRegistry, UmbfyBlockMapperRegistry>();
        builder.Services.AddScoped<IUmbfyBlockRenderer, UmbfyBlockRenderer>();
        builder.Services.AddScoped<IUmbfySiteContextFactory, UmbfySiteContextFactory>();
        builder.Services.AddHttpClient();
        builder.Services.AddSingleton<SiteBuilder.Themes.IUmbfyThemeAssets, SiteBuilder.Themes.UmbfyThemeAssets>();
        builder.Services.AddSingleton<SiteBuilder.Themes.ThemePreviewStore>();

        // Site essentials: contact forms, sitemap/robots, per-site 404.
        builder.Services.AddSingleton<ContactFormTimingTokens>();
        builder.Services.AddSingleton<IUmbfyFormTexts, UmbfyFormTexts>();
        builder.Services.AddSingleton<Components.Marketing.IUmbfyEmbedPolicy, Components.Marketing.UmbfyEmbedPolicy>();

        // 0.99 licensing: plans and domain licences decide which blocks, modules, looks and kits are on.
        builder.Services.TryAddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<Licensing.IUmbfyLicensing, Licensing.UmbfyLicensing>();
        builder.Services.AddSingleton<Licensing.IUmbfyLicenceIssuer, Licensing.UmbfyLicenceIssuer>();
        builder.Services.AddScoped<Licensing.IUmbfyRequestEntitlements, Licensing.UmbfyRequestEntitlements>();
        builder.Services.AddHostedService<Licensing.UmbfyLicenceCacheEviction>();
        builder.Services.AddHostedService<Licensing.UmbfyHubLicenceRefresh>();
        builder.Services.AddSingleton<Licensing.IStarterKitAllowances, Licensing.StarterKitAllowances>();
        builder.AddNotificationHandler<ContentSavingNotification, Licensing.StarterKitPageAllowanceHandler>();
        builder.AddNotificationHandler<ContentSavedNotification, Licensing.StarterKitPageAllowanceHandler>();
        builder.AddNotificationHandler<ContentCopyingNotification, Licensing.StarterKitPageAllowanceHandler>();
        builder.AddNotificationHandler<ContentCopiedNotification, Licensing.StarterKitPageAllowanceHandler>();
        builder.Services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(o => o.Filters.Add<Licensing.UmbfyBackofficeLicenceFilter>());
        builder.Services.AddSingleton<IFormSubmissionStore, NPocoFormSubmissionStore>();
        builder.Services.AddSingleton<IEnquiryAccess, EnquiryAccess>();
        builder.Services.AddScoped<ContactFormSubmissionHandler>();
        builder.Services.AddSingleton<IUmbfySiteRootResolver, UmbfySiteRootResolver>();
        builder.Services.AddSingleton<SiteBuilder.Seo.IUmbfySitemap, SiteBuilder.Seo.UmbfySitemap>();

        // Marketing (SK-09): newsletter/CRM connections from configuration, signups with consent records.
        builder.Services.AddHttpClient(SiteBuilder.Marketing.NewsletterProviderBase.HttpClientName, (sp, client) =>
        {
            int seconds = sp.GetRequiredService<IOptions<StarterKitOptions>>().Value.Marketing.TimeoutSeconds;
            client.Timeout = TimeSpan.FromSeconds(Math.Clamp(seconds, 2, 60));
            client.DefaultRequestHeaders.UserAgent.ParseAdd("UMBFY-StarterKit/1.0");
        });
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterProvider, SiteBuilder.Marketing.Providers.MailchimpProvider>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterProvider, SiteBuilder.Marketing.Providers.BrevoProvider>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterProvider, SiteBuilder.Marketing.Providers.HubSpotProvider>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterProvider, SiteBuilder.Marketing.Providers.KlaviyoProvider>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterProvider, SiteBuilder.Marketing.Providers.KitProvider>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterProvider, SiteBuilder.Marketing.Providers.ActiveCampaignProvider>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterProvider, SiteBuilder.Marketing.Providers.MailerLiteProvider>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterProvider, SiteBuilder.Marketing.Providers.WebhookProvider>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.IMarketingConnections, SiteBuilder.Marketing.MarketingConnections>();
        builder.Services.AddSingleton<SiteBuilder.Marketing.INewsletterSignupStore, SiteBuilder.Marketing.NPocoNewsletterSignupStore>();
        builder.Services.AddScoped<SiteBuilder.Marketing.INewsletterService, SiteBuilder.Marketing.NewsletterService>();
        builder.Services.AddScoped<SiteBuilder.Marketing.NewsletterSubmissionHandler>();
        builder.Services.AddHostedService<SiteBuilder.Marketing.NewsletterRetryService>();

        // Instagram Feed (0.100): encrypted tokens, Graph API client, cache, OAuth state, background sync.
        builder.Services.AddSingleton<IInstagramMediaMapper, InstagramMediaMapper>();
        // Storage mode (0.104): Database by default, so connections and snapshots are backed up with the site and
        // shared by every node of a multi-server install. FileSystem keeps the pre-0.104 files for a single server.
        builder.Services.AddSingleton<FileSystemInstagramStateReader>();
        builder.Services.AddSingleton<IInstagramStateImporter, InstagramStateImporter>();
        builder.Services.AddSingleton<InstagramTokenService>();
        builder.Services.AddSingleton<DatabaseInstagramTokenService>();
        builder.Services.AddSingleton<InstagramConnectionStore>();
        builder.Services.AddSingleton<DatabaseInstagramConnectionStore>();
        builder.Services.AddSingleton<IInstagramTokenService>(sp =>
            StarterKitComposerInstagramStorage.Mode(sp) == InstagramStorageMode.FileSystem
                ? sp.GetRequiredService<InstagramTokenService>()
                : sp.GetRequiredService<DatabaseInstagramTokenService>());
        builder.Services.AddSingleton<IInstagramConnectionStore>(sp =>
            StarterKitComposerInstagramStorage.Mode(sp) == InstagramStorageMode.FileSystem
                ? sp.GetRequiredService<InstagramConnectionStore>()
                : sp.GetRequiredService<DatabaseInstagramConnectionStore>());
        builder.Services.AddSingleton<IInstagramCacheService, InstagramCacheService>();
        builder.Services.AddSingleton<IInstagramOAuthStateStore, InstagramOAuthStateStore>();
        builder.Services.AddSingleton<IInstagramTokenRefresh, InstagramTokenRefresh>();
        builder.Services.AddHttpClient<IInstagramApiClient, InstagramApiClient>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(30);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("UMBFY.Umbraco.StarterKit/Instagram");
        });
        builder.Services.AddSingleton<IInstagramFeedService, InstagramFeedService>();
        builder.Services.AddSingleton<IInstagramConnectionService, InstagramConnectionService>();
        builder.Services.AddHostedService<InstagramFeedSyncHostedService>();

        // Website configuration: Site Settings → Home (pre-0.13) → Global Defaults.
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddSingleton<IUmbfySiteSettingsService, UmbfySiteSettingsService>();
        builder.Services.AddSingleton<IWebsiteSettingsProvisioner, WebsiteSettingsProvisioner>();
        builder.Services.AddSingleton<IHeaderFooterConsolidator, HeaderFooterConsolidator>();
        builder.Services.AddSingleton<IGlobalDefaultsRetirement, GlobalDefaultsRetirement>();
        builder.Services.AddSingleton<Components.Marketing.ICountdownDateUpgrade, Components.Marketing.CountdownDateUpgrade>();
        builder.Services.AddSingleton<Components.Schema.ILegacyEyebrowUpgrade, Components.Schema.LegacyEyebrowUpgrade>();
        builder.Services.AddSingleton<ThemeEngine.Designer.INativeThemeBackfill, ThemeEngine.Designer.NativeThemeBackfill>();
        builder.AddNotificationHandler<ContentSavingNotification, WebsiteSettingsNotificationHandler>();
        builder.AddNotificationHandler<ContentSavedNotification, WebsiteSettingsNotificationHandler>();
        builder.AddNotificationHandler<ContentPublishedNotification, WebsiteSettingsNotificationHandler>();
        builder.AddNotificationHandler<ContentMovingToRecycleBinNotification, WebsiteSettingsNotificationHandler>();
        builder.AddNotificationHandler<ContentUnpublishingNotification, WebsiteSettingsNotificationHandler>();
        builder.AddNotificationHandler<ContentSavingNotification, SiteBuilder.Themes.ThemeNotificationHandler>();
        builder.AddNotificationHandler<ContentSavingNotification, Components.Marketing.HtmlEmbedEditGuard>();
        builder.AddNotificationHandler<ContentSavingNotification, SiteBuilder.Seo.StructuredDataSaveValidator>();
        builder.AddNotificationHandler<ContentCacheRefresherNotification, SiteBuilder.Seo.UmbfySitemapCacheHandler>();
        builder.AddNotificationHandler<DomainCacheRefresherNotification, SiteBuilder.Seo.UmbfySitemapCacheHandler>();
        builder.AddNotificationHandler<ContentTypeCacheRefresherNotification, SiteBuilder.Seo.UmbfySitemapCacheHandler>();
        builder.AddNotificationHandler<PublicAccessCacheRefresherNotification, SiteBuilder.Seo.UmbfySitemapCacheHandler>();
        builder.AddNotificationHandler<ContentPublishingNotification, SiteBuilder.Themes.ThemeNotificationHandler>();
        builder.AddNotificationHandler<ContentMovingToRecycleBinNotification, SiteBuilder.Themes.ThemeNotificationHandler>();
        builder.Services.AddUnique<IContentLastChanceFinder, UmbfyNotFoundContentFinder>();

        // Output caching of UMBFY pages, evicted on every server when content changes.
        builder.Services.AddUmbfyOutputCache();
        builder.AddNotificationAsyncHandler<ContentCacheRefresherNotification, UmbfyOutputCacheEvictionHandler>();
        builder.AddNotificationAsyncHandler<MediaCacheRefresherNotification, UmbfyOutputCacheEvictionHandler>();
        builder.AddNotificationAsyncHandler<DomainCacheRefresherNotification, UmbfyOutputCacheEvictionHandler>();
        builder.AddNotificationAsyncHandler<ContentTypeCacheRefresherNotification, UmbfyOutputCacheEvictionHandler>();
        builder.AddNotificationAsyncHandler<DataTypeCacheRefresherNotification, UmbfyOutputCacheEvictionHandler>();
        builder.AddNotificationAsyncHandler<DictionaryCacheRefresherNotification, UmbfyOutputCacheEvictionHandler>();

        // Starter sites: one-click complete websites.
        builder.Services.AddSingleton<IStarterSiteCatalog, EmbeddedStarterSiteCatalog>();
        builder.Services.AddScoped<IStarterSiteImporter, StarterSiteImporter>();
        builder.Services.AddSingleton<IShowcaseBlueprintBuilder, ShowcaseBlueprintBuilder>();
        builder.Services.AddScoped<IShowcaseInstaller, ShowcaseInstaller>();
        builder.Services.AddSingleton<IStarterSiteFirstBoot, StarterSiteFirstBoot>();
        builder.Services.AddScoped<SiteBuilder.Provisioning.ISiteProvisioningService, SiteBuilder.Provisioning.SiteProvisioningService>();
        builder.Services.AddScoped<SiteBuilder.Onboarding.IWebsiteSetupStatusService, SiteBuilder.Onboarding.WebsiteSetupStatusService>();


        builder.Services.AddSingleton<StarterKitProvisioningGate>();
        builder.Services.AddSingleton<IStarterKitSchemaUpgrader, StarterKitSchemaUpgrader>();
        builder.Services.Configure<UmbracoPipelineOptions>(options =>
        {
            options.AddFilter(new UmbracoPipelineFilter(nameof(StarterKitProvisioningGate))
            {
                PrePipeline = app => app.UseMiddleware<StarterKitProvisioningGateMiddleware>(),
            });
            options.AddFilter(new UmbracoPipelineFilter(nameof(ThemeAssetEndpointExtensions))
            {
                PostRouting = app => app.UseUmbfyOutputCache(),
                Endpoints = app => app.UseEndpoints(endpoints =>
                {
                    endpoints.MapUmbfyThemeAssets();
                    endpoints.MapUmbfyContactForm();
                    SiteBuilder.Marketing.NewsletterEndpointExtensions.MapUmbfyNewsletter(endpoints);
                    endpoints.MapUmbfyInstagramOAuth();
                    endpoints.MapUmbfySiteEssentials();
                }),
            });
        });

        builder.Services.AddHostedService<StarterKitBootstrapHostedService>();
        builder.AddNotificationAsyncHandler<UmbracoApplicationStartedNotification, StarterKitSchemaStartupHandler>();
        builder.AddNotificationHandler<UmbracoApplicationStartingNotification, StarterKitSchemaStartupHandler>();
        builder.AddNotificationHandler<UmbracoApplicationStartingNotification, ResponsiveImagesStartupHandler>();
    }
}

/// <summary>Reads the configured Instagram storage mode when the container resolves the stores.</summary>
/// <remarks>
/// The mode decides which implementation is bound, so it is read once per resolution rather than watched: changing
/// it is a deployment decision that takes effect on the next start, like any other registration-time option.
/// </remarks>
internal static class StarterKitComposerInstagramStorage
{
    public static InstagramStorageMode Mode(IServiceProvider services) =>
        services.GetRequiredService<IOptionsMonitor<StarterKitOptions>>().CurrentValue.Instagram.Storage;
}
