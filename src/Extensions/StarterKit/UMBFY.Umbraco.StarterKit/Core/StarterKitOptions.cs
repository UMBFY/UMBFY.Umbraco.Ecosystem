namespace UMBFY.Umbraco.StarterKit.Core;

/// <summary>
/// Host configuration for UMBFY Starter Kit.
/// </summary>
public sealed class StarterKitOptions
{
    public const string SectionName = "UMBFY:StarterKit";

    /// <summary>
    /// Theme id resolved when no request-scoped override is active.
    /// </summary>
    public string ActiveThemeId { get; set; } = StarterKitConstants.DefaultThemeId;

    /// <summary>
    /// When true, composer registers the neutral demonstration theme and text-section component.
    /// </summary>
    public bool RegisterBuiltInDefaults { get; set; } = true;

    /// <summary>
    /// Trusted local root for generated theme assets (immutable CSS + manifests).
    /// Defaults to a temp directory when unset.
    /// </summary>
    public string AssetStorageRoot { get; set; } = string.Empty;

    /// <summary>
    /// Optional absolute CDN/origin base URL (https recommended). When empty, assets are
    /// served from the local <c>/assets/umbfy/…</c> endpoint.
    /// </summary>
    public string? AssetPublicBaseUrl { get; set; }

    /// <summary>
    /// When true (default), the Starter Kit schema — data types, components, layout blocks and the
    /// Home / Page document types — is provisioned when Umbraco starts. Provisioning is idempotent,
    /// non-destructive and runs only on the scheduling (or single) server.
    /// </summary>
    public bool AutoInstallComponentSchema { get; set; } = true;

    /// <summary>
    /// When true, the disposable SK-05/06/07 demo document types are also installed (validation hosts).
    /// Default false so production sites only get the real Home / Page document types.
    /// </summary>
    public bool InstallDemoDocumentTypes { get; set; }

    /// <summary>Culture variation for the website's pages (ADR-0023). Off by default.</summary>
    public StarterKitMultilingualOptions Multilingual { get; set; } = new();

    /// <summary>
    /// Publishes a theme's Custom JavaScript (Theme Designer → Advanced) as a hashed file on the website.
    /// Off by default: anyone who can edit a Theme could otherwise run script on every page, so turning it
    /// on is a decision for whoever runs the server, not for content editors.
    /// </summary>
    public bool AllowThemeScripts { get; set; }

    /// <summary>Contact form delivery and abuse protection.</summary>
    public StarterKitFormOptions Forms { get; set; } = new();

    /// <summary>When true (default), /sitemap.xml, /robots.txt and the per-site 404 page are enabled.</summary>
    public bool EnableSiteEssentials { get; set; } = true;

    /// <summary>Output caching of UMBFY pages (<c>UMBFY:StarterKit:OutputCache</c>).</summary>
    public StarterKitOutputCacheOptions OutputCache { get; set; } = new();

    /// <summary>Domain behaviour for every website (<c>UMBFY:StarterKit:Hosting</c>).</summary>
    public StarterKitHostingOptions Hosting { get; set; } = new();

    /// <summary>Newsletter and CRM connections (<c>UMBFY:StarterKit:Marketing</c>).</summary>
    public SiteBuilder.Marketing.StarterKitMarketingOptions Marketing { get; set; } = new();

    /// <summary>Hosts the Safe Embed block may show (<c>UMBFY:StarterKit:Embed</c>, 0.97).</summary>
    public StarterKitEmbedOptions Embed { get; set; } = new();

    /// <summary>The HTML Embed block: third-party HTML and scripts in an isolated frame (<c>UMBFY:StarterKit:HtmlEmbed</c>, 0.101).</summary>
    public StarterKitHtmlEmbedOptions HtmlEmbed { get; set; } = new();

    /// <summary>Licences and, on the UMBFY issuing install only, the signing key (<c>UMBFY:StarterKit:Licensing</c>).</summary>
    public StarterKitLicensingOptions Licensing { get; set; } = new();

    /// <summary>Instagram Feed integration (<c>UMBFY:StarterKit:Instagram</c>, 0.100).</summary>
    public Instagram.StarterKitInstagramOptions Instagram { get; set; } = new();

    /// <summary>A starter site created once, on the first start of a new installation (<c>UMBFY:StarterKit:FirstBoot</c>, 0.104).</summary>
    public StarterKitFirstBootOptions FirstBoot { get; set; } = new();

    /// <summary>The Component Showcase (<c>UMBFY:StarterKit:Showcase</c>).</summary>
    public StarterKitShowcaseOptions Showcase { get; set; } = new();
}

/// <summary>What the Component Showcase contains.</summary>
public sealed class StarterKitShowcaseOptions
{
    /// <summary>
    /// Adds pages under every component with one example of each option (backgrounds, looks, settings, motion), for
    /// checking a theme or a release. Off by default: it is many more pages than a website needs. Turn it on and use
    /// Install Component Showcase again; pages that exist are left alone.
    /// </summary>
    public bool AllOptions { get; set; }
}

/// <summary>
/// 0.104: creates a complete website from a starter site on the first start of a new installation, so a site
/// provisioned by automation (a new client repository, a staging slot) comes up with content and no backoffice
/// click. It runs once per database: never when a website already exists, never again after it ran.
/// </summary>
public sealed class StarterKitFirstBootOptions
{
    /// <summary>Starter site id (<c>agency</c>, <c>saas</c>, <c>local-business</c>, <c>consultant</c>, <c>blank</c>). Empty: off.</summary>
    public string? Kit { get; set; }

    /// <summary>Theme id; empty uses the kit's default look.</summary>
    public string? Theme { get; set; }

    /// <summary>Website name; empty uses the kit's name.</summary>
    public string? SiteName { get; set; }

    /// <summary>Optional host name assigned to the new website, for example <c>www.example.com</c>.</summary>
    public string? Hostname { get; set; }

    /// <summary>True when a kit is configured.</summary>
    public bool Enabled => !string.IsNullOrWhiteSpace(Kit);
}

/// <summary>0.99: Starter Kit licensing (<c>UMBFY:StarterKit:Licensing</c>).</summary>
public sealed class StarterKitLicensingOptions
{
    /// <summary>
    /// Licence keys deployed with the site (in addition to the ones pasted in the backoffice), e.g. from Key Vault or
    /// an environment variable, so a new server is licensed before anyone opens the backoffice.
    /// </summary>
    public IList<string> Keys { get; set; } = [];

    /// <summary>Issuing licences: only on the install that sells them, where the private signing key is configured.</summary>
    public StarterKitLicenceIssuerOptions Issuer { get; set; } = new();
}

/// <summary>The private key that signs licences. Never commit it: use user secrets, Key Vault or an environment variable.</summary>
public sealed class StarterKitLicenceIssuerOptions
{
    /// <summary>The PEM text of the RSA private key.</summary>
    public string? PrivateKeyPem { get; set; }

    /// <summary>Or a path to a PEM file holding the private key.</summary>
    public string? PrivateKeyFile { get; set; }

    /// <summary>The id of the key; its public half must ship in the package (<c>Licensing/Keys/{KeyId}.public.pem</c>).</summary>
    public string KeyId { get; set; } = "umbfy-starterkit-2026-1";
}

/// <summary>
/// The approved hosts for the Safe Embed block (0.97). Only an <c>https</c> address on one of these hosts is ever put
/// in a frame; anything else is not shown to visitors.
/// </summary>
public sealed class StarterKitEmbedOptions
{
    /// <summary>Well-known embed providers approved unless <see cref="IncludeDefaultHosts"/> is false.</summary>
    public static IReadOnlyList<string> DefaultHosts { get; } =
    [
        "calendly.com",
        "docs.google.com",
        "www.google.com",
        "maps.google.com",
        "forms.office.com",
        "forms.microsoft.com",
        "*.typeform.com",
        "tally.so",
        "www.youtube-nocookie.com",
        "player.vimeo.com",
        "open.spotify.com",
        "w.soundcloud.com",
        "codepen.io",
        "codesandbox.io",
        "stackblitz.com",
        "airtable.com",
        "www.figma.com",
        "embed.figma.com",
        "miro.com",
        "www.loom.com",
        "app.powerbi.com",
        "datawrapper.dwcdn.net",
        "www.openstreetmap.org",
    ];

    /// <summary>
    /// Extra approved hosts for the whole installation, e.g. "widgets.example.com" or "*.example.com" (sub-domains,
    /// not example.com itself).
    /// </summary>
    public IList<string> AllowedHosts { get; set; } = [];

    /// <summary>Also approve <see cref="DefaultHosts"/> (default true). Set false to approve only <see cref="AllowedHosts"/>.</summary>
    public bool IncludeDefaultHosts { get; set; } = true;

    /// <summary>The effective approved host patterns.</summary>
    public IEnumerable<string> EffectiveHosts => IncludeDefaultHosts ? DefaultHosts.Concat(AllowedHosts) : AllowedHosts;
}

/// <summary>
/// The HTML Embed block (0.101): pasted HTML and scripts (weather, review, booking widgets) run in a sandboxed frame with
/// an opaque origin, so they can never read the site's cookies, pages or backoffice (ADR-0017).
/// </summary>
public sealed class StarterKitHtmlEmbedOptions
{
    /// <summary>Off hides every HTML Embed block on the site (preview explains why). Default on.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// User group aliases allowed to add or change the HTML of an HTML Embed block (default: administrators). Other
    /// editors can still move, hide or delete the block and edit its heading, but a save that changes its HTML is refused.
    /// </summary>
    public IList<string> EditorGroups { get; set; } = ["admin"];

    /// <summary>Longest HTML accepted (characters). Longer code is not shown.</summary>
    public int MaxLength { get; set; } = 50_000;
}

/// <summary>Domain behaviour shared by every website in the installation.</summary>
public sealed class StarterKitHostingOptions
{
    /// <summary>Hosts treated as test/staging unless <see cref="IncludeDefaultNonProductionHosts"/> is false.</summary>
    public static IReadOnlyList<string> DefaultNonProductionHosts { get; } = ["localhost", "127.0.0.1", "*.azurewebsites.net", "*.umbraco.io"];

    /// <summary>
    /// Extra test and staging hosts for the whole installation ("*.example.com" matches sub-domains). On
    /// these hosts pages are hidden from search engines, never redirected to the primary domain and never
    /// tracked. Sites can add their own under Site Settings › Domains.
    /// </summary>
    public IList<string> NonProductionHosts { get; set; } = [];

    /// <summary>Also treat <see cref="DefaultNonProductionHosts"/> as test/staging hosts (default true).</summary>
    public bool IncludeDefaultNonProductionHosts { get; set; } = true;

    /// <summary>The effective list of installation-wide test/staging host patterns.</summary>
    public IEnumerable<string> EffectiveNonProductionHosts =>
        IncludeDefaultNonProductionHosts ? DefaultNonProductionHosts.Concat(NonProductionHosts) : NonProductionHosts;
}

/// <summary>Output caching of pages rendered by the UMBFY page controllers.</summary>
public sealed class StarterKitOutputCacheOptions
{
    /// <summary>Cache anonymous page views in memory. Evicted automatically on publish, on every server.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Maximum age of a cached page; publishing evicts sooner.</summary>
    public int DurationSeconds { get; set; } = 600;

    /// <summary>
    /// Adds <c>UseOutputCache()</c> to the Umbraco pipeline. Set to false when the site already
    /// calls <c>app.UseOutputCache()</c> itself.
    /// </summary>
    public bool UseMiddleware { get; set; } = true;

    /// <summary>Requests carrying a cookie that starts with one of these names are never cached (e.g. a cart cookie).</summary>
    public IList<string> BypassCookies { get; set; } = [];
}

/// <summary>Contact form configuration (<c>UMBFY:StarterKit:Forms</c>).</summary>
public sealed class StarterKitFormOptions
{
    /// <summary>Fallback recipient when neither the form nor the Home page sets one.</summary>
    public string? DefaultRecipient { get; set; }

    /// <summary>Sender address. Defaults to Umbraco's <c>Global:Smtp:From</c>.</summary>
    public string? FromAddress { get; set; }

    /// <summary>Store submissions in the database (shown in the backoffice). Default true.</summary>
    public bool StoreSubmissions { get; set; } = true;

    /// <summary>Submissions faster than this are treated as bots.</summary>
    public int MinimumFillSeconds { get; set; } = 3;

    /// <summary>Maximum submissions per visitor (IP) within <see cref="RateLimitWindowMinutes"/>.</summary>
    public int MaxSubmissionsPerWindow { get; set; } = 5;

    public int RateLimitWindowMinutes { get; set; } = 10;
}

/// <summary>
/// <c>UMBFY:StarterKit:Multilingual</c> (ADR-0023). When <see cref="Enabled"/> is true, the next start makes Home,
/// Page and Article, and the SEO and Navigation compositions, vary by culture: one name, one page content and one set
/// of search fields per language. Existing values move to the default language. Turning it off again changes
/// nothing: a type that varies keeps varying, because going back would merge every translation into one value.
/// </summary>
public sealed class StarterKitMultilingualOptions
{
    public bool Enabled { get; set; }
}
