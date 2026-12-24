namespace UMBFY.Umbraco.StarterKit.SiteBuilder.Onboarding;

/// <summary>
/// What the Getting Started checklist knows about one website. Read from the website's content (Home, its Site
/// Settings, Navigation and domains); nothing about setup progress is stored, so a step is done exactly when the
/// website has it, however it was done (wizard, kit, by hand or by a script).
/// </summary>
public sealed record WebsiteSetupFacts(
    Guid HomeKey,
    string HomeName,
    bool HomePublished,
    bool HomeHasUnpublishedChanges,
    int HomeBlockCount,
    Guid? SettingsKey,
    string? SiteName,
    bool HasLogo,
    bool HasTheme,
    Guid? HeaderKey,
    Guid? FooterKey,
    Guid? MenuKey,
    int MenuItemCount,
    bool HasDomain,
    int ManualMenuLinks = 0,
    int VisibleChildPages = 0)
{
    /// <summary>
    /// The website shows a main menu: the Menu's entries, else the manual links in Site Settings, else the
    /// automatic menu built from Home's visible sub-pages (an empty Menu is the automatic menu, SK-08.10).
    /// </summary>
    public bool HasMainMenu => MenuItemCount > 0 || ManualMenuLinks > 0 || VisibleChildPages > 0;
}

/// <summary>Where a step's action opens in the backoffice.</summary>
public enum WebsiteSetupTarget
{
    /// <summary>The Starter Sites dashboard (create or clone a website).</summary>
    StarterSites,

    /// <summary>The document in <see cref="WebsiteSetupStep.TargetKey"/>.</summary>
    Document,
}

/// <summary>One item of the checklist.</summary>
public sealed record WebsiteSetupStep(
    string Id,
    string Title,
    string Description,
    bool Done,
    bool Optional,
    string? Hint,
    string ActionLabel,
    WebsiteSetupTarget Target,
    Guid? TargetKey);

/// <summary>The checklist of one website.</summary>
public sealed record WebsiteSetup(Guid HomeKey, string Name, IReadOnlyList<WebsiteSetupStep> Steps)
{
    /// <summary>Required steps done.</summary>
    public int Completed => Steps.Count(s => s.Done && !s.Optional);

    /// <summary>Required steps.</summary>
    public int Required => Steps.Count(s => !s.Optional);

    public bool IsComplete => Completed == Required;
}

/// <summary>
/// SK v1 (#267) Getting Started: turns <see cref="WebsiteSetupFacts"/> into the ordered checklist the
/// dashboard shows. Pure, so the rules are unit-tested without Umbraco.
/// </summary>
public static class WebsiteSetupGuide
{
    public const string Branding = "branding";
    public const string Look = "look";
    public const string Menu = "menu";
    public const string HeaderFooter = "header-footer";
    public const string Homepage = "homepage";
    public const string Domain = "domain";
    public const string Publish = "publish";

    public static WebsiteSetup Evaluate(WebsiteSetupFacts f)
    {
        ArgumentNullException.ThrowIfNull(f);
        Guid? settings = f.SettingsKey;
        string name = string.IsNullOrWhiteSpace(f.SiteName) ? f.HomeName : f.SiteName!.Trim();
        bool hasSettings = settings is not null;
        const string noSettings = "This website has no Site Settings. Open Home and pick its Site Settings first.";

        List<WebsiteSetupStep> steps =
        [
            new(
                Branding,
                "Add your company name and logo",
                "Shown in the header, footer, browser tab and search results.",
                hasSettings && !string.IsNullOrWhiteSpace(f.SiteName) && f.HasLogo,
                Optional: false,
                Hint: !hasSettings ? noSettings
                    : string.IsNullOrWhiteSpace(f.SiteName) ? "Site Settings › Company: Site Name is empty."
                    : !f.HasLogo ? "Site Settings › Company: no logo yet; the site name is shown instead." : null,
                "Open Site Settings",
                WebsiteSetupTarget.Document,
                settings ?? f.HomeKey),
            new(
                Look,
                "Choose the look",
                "Pick a theme in Site Settings › Design, or design your own under Designs: colours, fonts, spacing, buttons, sections and effects, each on its own tab.",
                hasSettings && f.HasTheme,
                Optional: false,
                Hint: !hasSettings ? noSettings : !f.HasTheme ? "No theme picked: the website uses the neutral fallback look." : null,
                "Open Site Settings",
                WebsiteSetupTarget.Document,
                settings ?? f.HomeKey),
            new(
                Menu,
                "Build the main menu",
                "The pages visitors reach from the header, the phone menu and the Bottom Dock. An empty menu lists Home's visible pages automatically.",
                f.HasMainMenu,
                Optional: false,
                Hint: f.HasMainMenu ? null : "The menu is empty and Home has no visible pages yet: add pages below Home or entries to the menu.",
                "Open the menu",
                WebsiteSetupTarget.Document,
                f.MenuKey ?? settings ?? f.HomeKey),
            new(
                HeaderFooter,
                "Set the header and footer",
                "The Website Header (Site Settings › Header & Menu) and Website Footer (Site Settings › Footer) are used on every page; a page can still pick its own.",
                hasSettings && f.HeaderKey is not null && f.FooterKey is not null,
                Optional: false,
                Hint: !hasSettings ? noSettings
                    : f.HeaderKey is null && f.FooterKey is null ? "Neither a Website Header nor a Website Footer is picked."
                    : f.HeaderKey is null ? "No Website Header is picked."
                    : f.FooterKey is null ? "No Website Footer is picked." : null,
                "Open Site Settings",
                WebsiteSetupTarget.Document,
                settings ?? f.HomeKey),
            new(
                Homepage,
                "Write the home page",
                "Add blocks to Home: a Hero, your services or products, and a call to action.",
                f.HomeBlockCount > 0,
                Optional: false,
                Hint: f.HomeBlockCount == 0 ? "Home has no blocks yet." : null,
                "Open Home",
                WebsiteSetupTarget.Document,
                f.HomeKey),
            new(
                Domain,
                "Connect a domain",
                "Needed when the website runs on its own domain or one installation hosts several websites.",
                f.HasDomain,
                Optional: true,
                Hint: f.HasDomain ? null : "No domain yet. Fine for a single website or while you build it.",
                "Open Site Settings",
                WebsiteSetupTarget.Document,
                settings ?? f.HomeKey),
            new(
                Publish,
                "Review and publish",
                "Publish Home (with its pages) when everything above looks right.",
                f.HomePublished && !f.HomeHasUnpublishedChanges,
                Optional: false,
                Hint: !f.HomePublished ? "Home is not published, so visitors can't see the website."
                    : f.HomeHasUnpublishedChanges ? "Home has changes that are not published yet." : null,
                "Open Home",
                WebsiteSetupTarget.Document,
                f.HomeKey),
        ];

        return new WebsiteSetup(f.HomeKey, name, steps);
    }

    /// <summary>The step shown when the installation has no website yet.</summary>
    public static WebsiteSetupStep CreateWebsite(bool canCreate) => new(
        "create",
        "Create your website",
        "Start from a ready-made starter site (pages, menus, header, footer and a look) or from the Blank kit.",
        Done: false,
        Optional: false,
        Hint: canCreate ? null : "Only administrators can create websites. Ask one to create it for you.",
        "Open Starter Sites",
        WebsiteSetupTarget.StarterSites,
        TargetKey: null);
}
