using UMBFY.Umbraco.StarterKit.Components.Buttons;
using UMBFY.Umbraco.StarterKit.Components.Links;
using UMBFY.Umbraco.StarterKit.ThemeEngine;

namespace UMBFY.Umbraco.StarterKit.Components.Site;

/// <summary>
/// Site-scoped configuration shared by Header/Footer/Branding (not per-page Block Grid).
/// Authoritative for CleanHost demo; SK-08 expands Document Type ownership.
/// </summary>
public sealed record SiteConfiguration(
    string SiteScopeId,
    string SiteName,
    BrandIdentity Brand,
    IReadOnlyList<NavigationItem> PrimaryNavigation,
    HeaderConfiguration Header,
    FooterConfiguration Footer,
    IReadOnlyList<SocialLinkItem> SocialLinks,
    UmbfyButtonGroup? DefaultCta = null,
    string? CopyrightText = null,
    string? ContactText = null,
    string? ThemeId = null)
{
    public static SiteConfiguration CreateDemo(string siteScopeId = ThemeConstants.DefaultSiteScopeId) =>
        new(
            SiteScopeId: siteScopeId,
            SiteName: "UMBFY Demo",
            Brand: BrandIdentity.CreateDemo(),
            PrimaryNavigation:
            [
                new NavigationItem("Home", new UmbfyLinkInput("Home", Url: "/"), Children: null),
                new NavigationItem("About", new UmbfyLinkInput("About", Url: "/about"), Children:
                [
                    new NavigationItem("Team", new UmbfyLinkInput("Team", Url: "/about/team")),
                    new NavigationItem("Story", new UmbfyLinkInput("Story", Url: "/about/story")),
                ]),
                new NavigationItem("Contact", new UmbfyLinkInput("Contact", Url: "/contact")),
            ],
            Header: HeaderConfiguration.CreateDefault(),
            Footer: FooterConfiguration.CreateDefault(),
            SocialLinks:
            [
                new SocialLinkItem("github", new UmbfyLinkInput("GitHub", Url: "https://github.com/UMBFY", Target: "_blank"), "GitHub"),
                new SocialLinkItem("linkedin", new UmbfyLinkInput("LinkedIn", Url: "https://www.linkedin.com/", Target: "_blank"), "LinkedIn"),
            ],
            DefaultCta: null,
            CopyrightText: "© UMBFY Demo. All rights reserved.",
            ContactText: null,
            ThemeId: StarterKitConstants.DefaultThemeId);
}

public sealed record BrandIdentity(
    string? LogoUrl,
    string? AlternateLogoUrl,
    string TextFallback,
    string? AltText,
    string? HomeUrl,
    string LogoSize = "medium",
    bool ShowNameWithLogo = false)
{
    public static BrandIdentity CreateDemo() =>
        new(null, null, "UMBFY", "UMBFY", "/", "medium");

    public bool HasLogo => !string.IsNullOrWhiteSpace(LogoUrl);
}

public sealed record HeaderConfiguration(
    string VariantId,
    bool Sticky,
    bool Transparent,
    bool ShowCta,
    string? BackgroundTokenId,
    string? TextTokenId,
    string ContainerWidth = "wide")
{
    public static HeaderConfiguration CreateDefault() =>
        new("standard", Sticky: true, Transparent: false, ShowCta: true, null, null);
}

public sealed record FooterConfiguration(
    string VariantId,
    string? BackgroundTokenId,
    string? TextTokenId,
    string ContainerWidth = "wide",
    IReadOnlyList<FooterLinkGroup>? LinkGroups = null)
{
    public static FooterConfiguration CreateDefault() =>
        new(
            "multi-column",
            null,
            null,
            LinkGroups:
            [
                new FooterLinkGroup("Product",
                [
                    new UmbfyLinkInput("Features", Url: "/features"),
                    new UmbfyLinkInput("Pricing", Url: "/pricing"),
                ]),
                new FooterLinkGroup("Company",
                [
                    new UmbfyLinkInput("About", Url: "/about"),
                    new UmbfyLinkInput("Contact", Url: "/contact"),
                ]),
                new FooterLinkGroup("Legal",
                [
                    new UmbfyLinkInput("Privacy", Url: "/privacy"),
                    new UmbfyLinkInput("Terms", Url: "/terms"),
                ]),
            ]);
}

public sealed record FooterLinkGroup(string Title, IReadOnlyList<UmbfyLinkInput> Links);

public sealed record NavigationItem(
    string Label,
    UmbfyLinkInput Link,
    IReadOnlyList<NavigationItem>? Children = null,
    string? Icon = null,
    bool Visible = true,
    int SortOrder = 0,
    string? Description = null,
    bool Mega = false,
    bool Heading = false,
    MegaPanelInput? MegaPanel = null,
    bool Dock = false,
    string? DockLabel = null);

/// <summary>
/// Mega menu options of a menu entry (SK-08.4.4): column count (<c>2</c>–<c>4</c>, null = automatic),
/// width (<c>full</c> or null = aligned to the page) and an optional featured panel.
/// </summary>
public sealed record MegaPanelInput(
    int? Columns = null,
    bool FullWidth = false,
    string? FeaturedTitle = null,
    string? FeaturedText = null,
    UmbfyMenuImage? FeaturedImage = null,
    UmbfyLinkInput? FeaturedLink = null);

/// <summary>An image for a menu panel (URL from the media library, alt text, intrinsic size).</summary>
public sealed record UmbfyMenuImage(string Url, string Alt, int? Width = null, int? Height = null);

public sealed record SocialLinkItem(
    string PlatformId,
    UmbfyLinkInput Link,
    string? AccessibleLabel = null,
    string? Icon = null,
    int SortOrder = 0);

/// <summary>
/// Site-scoped configuration store. CleanHost uses in-memory; SK-08 may bind Umbraco content.
/// </summary>
public interface ISiteConfigurationStore
{
    Task<SiteConfiguration?> GetAsync(string siteScopeId, CancellationToken cancellationToken = default);

    Task SetAsync(SiteConfiguration configuration, CancellationToken cancellationToken = default);
}

public sealed class InMemorySiteConfigurationStore : ISiteConfigurationStore
{
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, SiteConfiguration> _items =
        new(StringComparer.Ordinal);

    public Task<SiteConfiguration?> GetAsync(string siteScopeId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(siteScopeId);
        _items.TryGetValue(siteScopeId, out SiteConfiguration? config);
        return Task.FromResult(config);
    }

    public Task SetAsync(SiteConfiguration configuration, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        _items[configuration.SiteScopeId] = configuration;
        return Task.CompletedTask;
    }
}

public interface ISiteConfigurationResolver
{
    Task<SiteConfiguration> ResolveAsync(string siteScopeId, CancellationToken cancellationToken = default);
}

public sealed class SiteConfigurationResolver : ISiteConfigurationResolver
{
    private readonly ISiteConfigurationStore _store;

    public SiteConfigurationResolver(ISiteConfigurationStore store)
    {
        _store = store;
    }

    public async Task<SiteConfiguration> ResolveAsync(string siteScopeId, CancellationToken cancellationToken = default)
    {
        SiteConfiguration? existing = await _store.GetAsync(siteScopeId, cancellationToken).ConfigureAwait(false);
        if (existing is not null)
        {
            return existing;
        }

        SiteConfiguration demo = SiteConfiguration.CreateDemo(siteScopeId);
        await _store.SetAsync(demo, cancellationToken).ConfigureAwait(false);
        return demo;
    }
}
